using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 스텝백 연출: 드리블과 속도가 되는 선수가 자기 드리블로 만든 점프슛에서 파고들다 급히 멈춰 뒤로 빠지며 쏜다 (경기 기록은 그대로)
    public sealed class StepBackTests
    {
        private const float Dt = 0.1f;
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private static List<(PlayScript script, ReplayTimeline timeline)> Games(int count)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var games = new List<(PlayScript, ReplayTimeline)>();
            for (int seed = 0; seed < count; seed++)
            {
                Team home = league.Teams[seed % league.Teams.Count];
                Team away = league.Teams[(seed + 1) % league.Teams.Count];
                ReplayTimeline timeline = ReplayTimeline.Build(GameSimulator.Simulate(new GameSetup(home, away, (ulong)(seed + 50))));
                games.Add((PlayScript.Build(timeline), timeline));
            }
            return games;
        }

        private static IEnumerable<int> StepBackIndexes(PlayScript script)
        {
            for (int k = 0; k < script.Beats.Count; k++)
            {
                if (script.Beats[k].Ball == BallAct.Shot && script.Beats[k].StepBack) yield return k;
            }
        }

        [Test]
        public void Chance_NeedsBothDribbleAndSpeed_AndGrowsWithThem()
        {
            Assert.That(PlayScript.StepBackChancePct(PlayScript.StepBackMinDribble - 1, 99, false), Is.EqualTo(0));
            Assert.That(PlayScript.StepBackChancePct(99, PlayScript.StepBackMinSpeed - 1, false), Is.EqualTo(0));
            int atTheBar = PlayScript.StepBackChancePct(PlayScript.StepBackMinDribble, PlayScript.StepBackMinSpeed, false);
            Assert.That(atTheBar, Is.GreaterThan(0));
            Assert.That(PlayScript.StepBackChancePct(85, 75, false), Is.GreaterThan(atTheBar));
            Assert.That(PlayScript.StepBackChancePct(99, 99, false), Is.LessThanOrEqualTo(60));
        }

        [Test]
        public void PullUpStyle_StepsBackMoreOften_ButStillNeedsTheBar()
        {
            Assert.That(PlayScript.StepBackChancePct(80, 75, true), Is.GreaterThan(PlayScript.StepBackChancePct(80, 75, false)));
            Assert.That(PlayScript.StepBackChancePct(PlayScript.StepBackMinDribble - 1, 90, true), Is.EqualTo(0));
        }

        [Test]
        public void OnlyGoodHandlers_StepBack_OnTheirOwnJumpShots()
        {
            int seen = 0;
            foreach ((PlayScript script, ReplayTimeline timeline) in Games(12))
            {
                foreach (int k in StepBackIndexes(script))
                {
                    seen++;
                    Beat shot = script.Beats[k];
                    Player shooter = timeline.PlayerOf(shot.Holder);
                    Assert.That(shooter.Ratings[RatingId.Dribble], Is.GreaterThanOrEqualTo(PlayScript.StepBackMinDribble));
                    Assert.That(shooter.Ratings[RatingId.Speed], Is.GreaterThanOrEqualTo(PlayScript.StepBackMinSpeed));
                    Assert.That(shot.PullUp, "a jump shot or a three");
                    Assert.That(shot.Blocker, Is.EqualTo(0), "a blocked shot stays as it was");
                    Assert.That(shot.Sprint, Is.False, "no fast breaks");
                    Assert.That(script.Beats[k - 1].Ball, Is.EqualTo(BallAct.Hold), "the shooter dribbled into it");
                    Assert.That(script.Beats[k - 1].Holder, Is.EqualTo(shot.Holder));
                    Assert.That(script.Beats[k - 2].Ball, Is.EqualTo(BallAct.Hold));
                    Assert.That(script.Beats[k - 2].Holder, Is.EqualTo(shot.Holder));
                }
            }
            TestContext.WriteLine($"{seen} step-backs in 12 games");
            Assert.That(seen, Is.GreaterThan(0), "12 games have step-backs");
        }

        // 파고들어 간 자리는 슛 자리보다 3~4피트 골대 쪽이고, 슛 자리는 그대로 (3점은 선 밖)
        [Test]
        public void Script_DrivesIn_ThenLandsOnTheShotSpot()
        {
            foreach ((PlayScript script, _) in Games(12))
            {
                foreach (int k in StepBackIndexes(script))
                {
                    Beat shot = script.Beats[k], retreat = script.Beats[k - 1], drive = script.Beats[k - 2];
                    Vector2 rim = CourtLayout.Basket(shot.Dir);
                    Assert.That(Vector2.Distance(retreat.To, shot.From), Is.LessThan(0.01f), "lands on the shot spot");
                    Assert.That(Vector2.Distance(retreat.From, drive.To), Is.LessThan(0.01f));
                    float depth = Vector2.Distance(shot.From, rim) - Vector2.Distance(drive.To, rim);
                    Assert.That(depth, Is.InRange(3f, 4f), "drives 3-4 feet past the shot spot");
                    Assert.That(Vector2.Distance(drive.From, rim), Is.GreaterThan(Vector2.Distance(drive.To, rim)), "drives toward the rim");
                    if (shot.Three) Assert.That(CourtLayout.ThreeGap(shot.From, shot.Dir), Is.GreaterThan(0f), "a three lands beyond the line");
                }
            }
        }

        [Test]
        public void TheSameGame_StepsBackTheSameWay()
        {
            List<int> Times() => Games(4).SelectMany(g => StepBackIndexes(g.script).Select(k => g.script.Beats[k].StartDs * 100 + g.script.Beats[k].Holder)).ToList();
            List<int> first = Times();
            Assert.That(first, Is.Not.Empty);
            Assert.That(Times(), Is.EqualTo(first));
        }

        [Test]
        public void StepBackShots_MatchTheRecord()
        {
            foreach ((PlayScript script, ReplayTimeline timeline) in Games(12))
            {
                foreach (int k in StepBackIndexes(script))
                {
                    Beat shot = script.Beats[k];
                    List<GameEvent> recorded = timeline.Frames.Where(f => f.TimeDs == shot.EventDs).Select(f => f.Event).ToList();
                    GameEvent e = recorded.First(x => x.Type == GameEventType.Shot);
                    Assert.That(e.PlayerId, Is.EqualTo(shot.Holder), "the recorded shooter");
                    Assert.That(e.Made, Is.EqualTo(shot.Made), "the recorded result");
                    Assert.That(e.Shot == ShotKind.Three, Is.EqualTo(shot.Three), "the recorded shot kind");
                    Assert.That(e.Shot, Is.Not.EqualTo(ShotKind.Rim));
                    Assert.That(e.FastBreak, Is.False);
                    Assert.That(recorded.Any(x => x.Type == GameEventType.Pass || x.Type == GameEventType.Block || x.Type == GameEventType.Foul), Is.False, "no assisted, blocked or fouled shots");
                }
            }
        }

        // 화면에서: 파고들었다가 3피트 안팎 물러나 멈춘 뒤 공을 놓고, 그때 수비는 평소보다 멀리 떨어져 있다
        [Test]
        public void OnScreen_TheShooterRetreats_AndTheDefenderIsLeftBehind()
        {
            var stepBackGaps = new List<float>();
            var otherGaps = new List<float>();
            var retreats = new List<float>();
            int moving = 0;
            _root = new GameObject("Replay");
            foreach ((_, ReplayTimeline timeline) in Games(12).Where(g => StepBackIndexes(g.script).Any()).Take(3))
            {
                ReplayView view = new GameObject("Players").AddComponent<ReplayView>();
                view.transform.SetParent(_root.transform, false);
                view.Init(timeline, Color.blue, Color.red);
                view.Playing = false;
                view.Seek(0f);
                Beat released = null;
                bool tracking = false;
                float closest = float.MaxValue;
                Vector2 before = Vector2.zero;
                while (view.TimeDs < view.Timeline.LengthDs - 1f)
                {
                    view.Step(Dt);
                    Beat b = view.Script.At(view.TimeDs);
                    if (b.Holder == 0) continue;
                    PlayerToken holder = view.Tokens.FirstOrDefault(t => t.PlayerId == b.Holder);
                    if (holder == null) continue;
                    Vector2 rim = CourtLayout.Basket(b.Dir);
                    if (b.StepBack)
                    {
                        if (!tracking) closest = float.MaxValue;
                        tracking = true;
                        closest = Mathf.Min(closest, Vector2.Distance(holder.Position, rim));
                    }
                    if (b.Ball == BallAct.Shot && b.PullUp && view.BallInFlight && b != released && b.CourtFrame != null)
                    {
                        released = b;
                        IReadOnlyList<int> defenders = b.CourtFrame.OnCourt(1 - b.Side);
                        float gap = view.Tokens.Where(t => defenders.Contains(t.PlayerId)).Min(t => Vector2.Distance(t.Position, holder.Position));
                        if (b.StepBack)
                        {
                            stepBackGaps.Add(gap);
                            retreats.Add(Vector2.Distance(holder.Position, rim) - closest);
                            if ((holder.Position - before).magnitude > 0.3f) moving++;
                            tracking = false;
                            TestContext.WriteLine($"step-back t={view.TimeDs:F0} three={b.Three} retreat={retreats[retreats.Count - 1]:F1}ft gap={gap:F1}ft");
                        }
                        else
                        {
                            otherGaps.Add(gap);
                        }
                    }
                    before = holder.Position;
                }
            }
            TestContext.WriteLine($"{stepBackGaps.Count} step-backs: gap {stepBackGaps.DefaultIfEmpty().Average():F1}ft, retreat {retreats.DefaultIfEmpty().Average():F1}ft; other pull-ups {otherGaps.Count}: gap {otherGaps.DefaultIfEmpty().Average():F1}ft; moving at release {moving}");
            Assert.That(stepBackGaps, Is.Not.Empty, "this game has step-backs");
            Assert.That(retreats.Average(), Is.GreaterThan(2.5f), "the shooter visibly backs off");
            Assert.That(stepBackGaps.Average(), Is.GreaterThan(otherGaps.Average() + 1f), "the defender is left further away than on other pull-ups");
            Assert.That(moving, Is.EqualTo(0), "the shooter stops before the ball leaves");
        }
    }
}
