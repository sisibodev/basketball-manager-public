using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.SpatialTrial;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 공이 죽은 장면(교체·턴오버·일반 파울·자유투 대형·슈팅 파울 뒤 레인)은 선수가 미끄러지지 않게 그 프레임 사이의 뒷부분을 늘려 재생한다.
    // 슛 비행처럼 앞부분은 그대로다
    public sealed class DeadBallPaceTests
    {
        private static GameResult Game(ulong seed, bool latest)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = latest
                ? new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
                    inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true, passTravel: true, reactiveDefense: true,
                    reboundCarom: true, bodySpacing: true, inertia: true, matchups: true, shotSense: true, tacticBalance19: true, stoppageInbounds: true, timeoutInbounds: true, driveFinish: true)
                : new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true);   // 규칙 판 10 무렵
            return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
        }

        private static SpatialPlayback Playback(GameResult r) => new SpatialPlayback(r, r.Home.Team, r.Away.Team);

        // 프레임 사이 f에서 교체 선수가 걷는 가장 먼 거리 (들어오는 선수는 기록석에서 자리로, 나가는 선수는 자리에서 기록석으로)
        private static float FarthestWalk(SpatialPlayback p, int f)
        {
            float far = 0f;
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = p.PlayerId(f + 1, side, slot), left = p.PlayerId(f, side, slot);
                    bool inBefore = false, stays = false;
                    for (int k = 0; k < 5; k++)
                    {
                        if (p.PlayerId(f, side, k) == id) inBefore = true;
                        if (p.PlayerId(f + 1, side, k) == left) stays = true;
                    }
                    Vector2 end = p.StandSpot(f + 1, id, out Vector2 stand) ? stand : p.PlayerAt(f + 1, side, slot);
                    if (!inBefore) far = Mathf.Max(far, Vector2.Distance(SpatialPlayback.ScorersTable, end));
                    if (!stays && left != 0) far = Mathf.Max(far, Vector2.Distance(p.PlayerAt(f, side, slot), SpatialPlayback.ScorersTable));
                }
            }
            return far;
        }

        [TestCase(1UL, false)]
        [TestCase(2UL, true)]
        public void Substitutions_WalkInFromTheTable_AtAWalkingPace(ulong seed, bool latest)
        {
            GameResult r = Game(seed, latest);
            SpatialPlayback p = Playback(r);
            int checkedLegs = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                if (r.Events[e].Type != GameEventType.Substitution) continue;
                int f = p.EventLeg(e);
                if (f >= p.LastFrame || p.HasTimeout(f) || p.CrossesPeriod(f)) continue;   // 작전 타임·쿼터 사이 교체는 벤치 걸음
                float from = p.TailFrom(f) < 1f ? p.TailFrom(f) : 0f;
                float seconds = p.SecondsIn(f, from, 1f);
                Assert.That(seconds, Is.GreaterThanOrEqualTo(Mathf.Min(FarthestWalk(p, f) / SpatialPlayback.ResetSpeed, SpatialPlayback.MaxTailSeconds) - 0.05f),
                    $"frame {f}: {FarthestWalk(p, f):F0}ft in {seconds:F2}s");
                checkedLegs++;
            }
            Assert.That(checkedLegs, Is.GreaterThan(3), "games have in-play substitutions");
        }

        [TestCase(1UL, false)]
        [TestCase(1UL, true)]
        public void DeadBallFrames_NeverSlidePlayersFasterThanAWalk_ButLiveShotsKeepTheirPace(ulong seed, bool latest)
        {
            SpatialPlayback p = Playback(Game(seed, latest));
            int tails = 0;
            for (int f = 0; f < p.LastFrame; f++)
            {
                if (p.TailFrom(f) >= 1f) continue;
                tails++;
                // 레인 없는 자유투 뒤 죽은 공은 3점 선 밖에서 인바운드 자리까지 걷는 거리가 길어 상한이 따로 있다
                float cap = p.IsDeadBallAfterFreeThrow(f) ? SpatialPlayback.DeadMaxTailSeconds : SpatialPlayback.MaxTailSeconds;
                Assert.That(p.TailSeconds(f), Is.LessThanOrEqualTo(cap + 1e-4f), $"frame {f}");
                if (p.IsShotLeg(f))
                {
                    // 슛은 공이 림에 닿을 때까지 원래 빠르기: 늘린 부분은 그 뒤다
                    Assert.That(p.TailFrom(f), Is.GreaterThanOrEqualTo(p.RimAt(f) - 1e-4f).Or.GreaterThanOrEqualTo(0.9f - 1e-4f), $"shot frame {f}");
                    Assert.That(p.SecondsIn(f, 0f, p.TailFrom(f)), Is.EqualTo(p.TailFrom(f) * p.FrameSeconds(f)).Within(1e-4f));
                }
            }
            Assert.That(tails, Is.GreaterThan(5), "fouls, turnovers and substitutions get a walking pace");
        }

        [Test]
        public void PlayTime_AddsUpAcrossTheSlowedTail_AndAdvanceCursorIsItsInverse()
        {
            SpatialPlayback p = Playback(Game(1, latest: true));
            int f = Enumerable.Range(0, p.LastFrame).First(x => p.TailFrom(x) < 1f && p.TailFrom(x) > 0f);
            float a = p.TailFrom(f);
            Assert.That(p.SecondsIn(f, 0f, 1f), Is.EqualTo(a * p.FrameSeconds(f) + p.TailSeconds(f)).Within(1e-4f));
            Assert.That(p.PlaySeconds(f, f + 1), Is.EqualTo(p.SecondsIn(f, 0f, 1f)).Within(1e-4f));
            foreach (float s in new[] { 0.1f, a * p.FrameSeconds(f), p.SecondsIn(f, 0f, 1f) * 0.8f })
                Assert.That(p.PlaySeconds(f, p.AdvanceCursor(f, s)), Is.EqualTo(s).Within(1e-3f));
            Assert.That(p.AdvanceCursor(p.LastFrame - 0.5f, 1000f), Is.EqualTo(p.LastFrame));
        }
    }
}
