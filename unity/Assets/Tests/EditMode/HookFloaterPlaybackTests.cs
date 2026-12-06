using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Replay;
using Basketball.Unity.SpatialTrial;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 훅슛·플로터 연출 (규칙 판 30): 훅슛은 공이 골대 반대쪽 몸 뒤로 돌아갔다 머리 위로 놓이고,
    // 플로터는 골대 쪽으로 걸음을 이어 가며 일찍 놓아 보통 슛보다 높이 뜬다
    public sealed class HookFloaterPlaybackTests
    {
        private const float NormalShotPeak = 1.7f;   // 보통 슛 공 크기의 꼭대기 (1 + ShotBallGrowth)

        private static SpatialPlayback Playback(ulong seed)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, roleBasedPlay: true, inboundPasses: true, spatialBalance12: true,
                lastShotsAndDeepThrees: true, catchFirst: true, passTravel: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
                matchups: true, shotSense: true, driveFinish: true, rimFinishRates: true, paintZones: true);
            GameResult r = SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
            return new SpatialPlayback(r, r.Home.Team, r.Away.Team);
        }

        private static Vector2 PoseOf(SpatialPlayback p, float cursor, int id, List<PlayerPose> poses)
        {
            p.PlayersAt(cursor, poses);
            return poses.First(x => x.Id == id).Position;
        }

        [Test]
        public void Hook_SwingsTheBallBehindTheBody_ThenReleasesOverhead()
        {
            var poses = new List<PlayerPose>();
            int hooks = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                SpatialPlayback p = Playback(seed);
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsHook(leg)) continue;
                    int shooter = p.Result.Trace.BallHolderId(leg);
                    if (shooter == 0) continue;
                    float release = leg + p.ReleaseAt(leg);
                    Assert.That(p.ReleaseAt(leg), Is.EqualTo(SpatialPlayback.HookReleaseAt));
                    Vector2 body = PoseOf(p, release, shooter, poses);
                    Vector2 rim = p.BallAt(leg + p.RimAt(leg));
                    Vector2 ball = p.BallAt(release);
                    Assert.That(Vector2.Dot(ball - body, rim - body), Is.LessThan(0f), $"frame {leg}: 놓는 순간 공은 골대 반대쪽 몸 뒤에");
                    Assert.That(Vector2.Distance(ball, body), Is.LessThan(2.5f), $"frame {leg}: 공은 손에서 멀지 않다");
                    Assert.That(p.BallScaleAt(release), Is.GreaterThan(1.2f), $"frame {leg}: 머리 위로 들어 올린다");
                    hooks++;
                }
            }
            Assert.That(hooks, Is.GreaterThan(0));
        }

        [Test]
        public void Floater_KeepsStridingToTheRim_AndFloatsHigherThanAJumpShot()
        {
            var poses = new List<PlayerPose>();
            int floaters = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                SpatialPlayback p = Playback(seed);
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsFloater(leg)) continue;
                    int shooter = p.Result.Trace.BallHolderId(leg);
                    if (shooter == 0) continue;
                    Assert.That(p.ReleaseAt(leg), Is.EqualTo(SpatialPlayback.FloaterReleaseAt));
                    Vector2 rim = p.BallAt(leg + p.RimAt(leg));
                    Vector2 start = PoseOf(p, leg + 0.001f, shooter, poses);
                    Vector2 landed = PoseOf(p, leg + 0.45f, shooter, poses);
                    if ((start - rim).magnitude > 3.5f)
                    {
                        Assert.That((landed - rim).magnitude, Is.LessThan((start - rim).magnitude - 0.5f), $"frame {leg}: 띄우며 골대 쪽으로 간다");
                    }
                    float peak = Enumerable.Range(0, 20).Select(i => p.BallScaleAt(leg + p.ReleaseAt(leg) + (p.RimAt(leg) - p.ReleaseAt(leg)) * i / 20f)).Max();
                    Assert.That(peak, Is.GreaterThan(NormalShotPeak + 0.2f), $"frame {leg}: 보통 슛보다 높이 뜬다");
                    floaters++;
                }
            }
            Assert.That(floaters, Is.GreaterThan(0));
        }
    }
}
