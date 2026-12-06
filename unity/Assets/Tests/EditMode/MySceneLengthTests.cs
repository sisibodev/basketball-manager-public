using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.PlayerMode;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 내 활약 장면이 끝나는 때 (2026-11-08 정리): 결과가 바로 나는 일은 짧게, 어시스트·내 파울 자유투는 결과까지, 가까운 장면은 잇는다
    public sealed class MySceneLengthTests
    {
        private static ReplayTimeline Timeline(ulong seed)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, quarterlyCoaching: true);
            return ReplayTimeline.Build(SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result);
        }

        private static IEnumerable<(ReplayTimeline tl, int player)> Players()
        {
            for (ulong seed = 3; seed <= 4; seed++)
            {
                ReplayTimeline tl = Timeline(seed);
                foreach (int id in tl.Frames.Select(f => f.Event.PlayerId).Where(id => id > 0).Distinct().Take(10)) yield return (tl, id);
            }
        }

        [Test]
        public void Assists_PlayUntilTheTeammatesShotGoesIn()
        {
            int assists = 0;
            foreach ((ReplayTimeline tl, int player) in Players())
            {
                IReadOnlyList<MyScene> scenes = MyScenes.Find(tl, player, MyScenes.TraceTailDs);
                IReadOnlyList<ReplayFrame> frames = tl.Frames;
                for (int i = 0; i + 1 < frames.Count; i++)
                {
                    GameEvent pass = frames[i].Event, next = frames[i + 1].Event;
                    // 박스 스코어에 어시스트로 들어간 패스 (2초 안의 슛)
                    if (pass.Type != GameEventType.Pass || pass.PlayerId != player || next.Type != GameEventType.Shot || tl.AssisterOf(i + 1) != player) continue;
                    int scene = MyScenes.At(scenes, frames[i].TimeDs);
                    Assert.That(scene, Is.GreaterThanOrEqualTo(0));
                    Assert.That(scenes[scene].EndDs, Is.GreaterThanOrEqualTo(System.Math.Min(tl.LengthDs, frames[i + 1].TimeDs + MyScenes.MadeTailDs)), "the assist scene shows the basket");
                    assists++;
                }
            }
            Assert.That(assists, Is.GreaterThan(0));
        }

        // 박스 스코어에 들어간 내 어시스트는 모두 내 장면 안에 든다 (패스와 슛 사이에 파울·교체가 끼어도)
        [Test]
        public void EveryAssistInTheBoxScore_IsInAScene()
        {
            int assists = 0;
            foreach ((ReplayTimeline tl, int player) in Players())
            {
                IReadOnlyList<MyScene> scenes = MyScenes.Find(tl, player, MyScenes.TraceTailDs);
                for (int k = 0; k < tl.Frames.Count; k++)
                {
                    if (tl.AssisterOf(k) != player) continue;
                    int pass = Enumerable.Range(0, k).Last(j => tl.Frames[j].Event.Type == GameEventType.Pass);
                    Assert.That(MyScenes.At(scenes, tl.Frames[pass].TimeDs), Is.GreaterThanOrEqualTo(0), $"assist pass at {tl.Frames[pass].TimeDs}");
                    assists++;
                }
            }
            Assert.That(assists, Is.GreaterThan(0));
        }

        [Test]
        public void MyFoulGivingFreeThrows_PlaysToTheLastFreeThrow()
        {
            int fouls = 0;
            foreach ((ReplayTimeline tl, int player) in Players())
            {
                IReadOnlyList<MyScene> scenes = MyScenes.Find(tl, player, MyScenes.TraceTailDs);
                IReadOnlyList<ReplayFrame> frames = tl.Frames;
                for (int i = 0; i < frames.Count; i++)
                {
                    GameEvent e = frames[i].Event;
                    if (e.Type != GameEventType.Foul || e.PlayerId != player) continue;
                    int t = frames[i].TimeDs;
                    if (!frames.Any(f => f.TimeDs == t && f.Event.Type == GameEventType.FreeThrow)) continue;
                    int scene = MyScenes.At(scenes, t);
                    Assert.That(scene, Is.GreaterThanOrEqualTo(0));
                    Assert.That(scenes[scene].EndDs - t, Is.GreaterThan(MyScenes.QuickTailDs), "the scene waits for the free throws");
                    fouls++;
                }
            }
            Assert.That(fouls, Is.GreaterThan(0));
        }

        [Test]
        public void QuickPlays_EndSoon_AndNearbyScenesJoin()
        {
            int quick = 0;
            foreach ((ReplayTimeline tl, int player) in Players())
            {
                IReadOnlyList<MyScene> scenes = MyScenes.Find(tl, player, MyScenes.TraceTailDs);
                foreach (MyScene s in scenes.Where(s => s.Label == "수비 리바운드" || s.Label == "턴오버"))
                {
                    Assert.That(s.EndDs - s.EventDs, Is.LessThanOrEqualTo(MyScenes.QuickTailDs), s.Label);
                    quick++;
                }
                for (int i = 1; i < scenes.Count; i++)
                {
                    Assert.That(scenes[i].StartDs - scenes[i - 1].EndDs, Is.GreaterThan(MyScenes.JoinGapDs), "close scenes play as one");
                }
            }
            Assert.That(quick, Is.GreaterThan(0));
        }
    }
}
