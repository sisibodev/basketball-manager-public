using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using Basketball.Unity.SpatialTrial;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 게임 화면이 위치 기반 시뮬의 좌표로 재생한다: 시계·중계가 앞으로만 가고, 자유투 대형 1초, 작전 타임 벤치, 쿼터 사이 멈춤, 후반 진영 교대, 소리
    public sealed class TraceReplayTests
    {
        private static readonly string[] SoundKeys =
        {
            SoundSettings.Key, SoundSettings.VolumeKey, SoundSettings.CrowdKey, SoundSettings.RimKey,
            "sound.kind.dribble", "sound.kind.shot", "sound.kind.whistle", "sound.kind.applause",
        };

        private GameObject _root;
        private (string key, bool had, int value)[] _saved;

        [SetUp]
        public void SetUp()
        {
            _saved = SoundKeys.Select(k => (k, PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k))).ToArray();
            foreach (string k in SoundKeys) PlayerPrefs.DeleteKey(k);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            foreach ((string key, bool had, int value) in _saved)
            {
                if (had) PlayerPrefs.SetInt(key, value);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        private static GameResult TracedGame(ulong seed)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, quarterlyCoaching: true);
            return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
        }

        // 작전 타임이 있는 경기 (AI 감독이 상대 득점 흐름에 부른다)
        private static GameResult GameWithTimeout()
        {
            for (ulong seed = 1; seed < 40; seed++)
            {
                GameResult r = TracedGame(seed);
                if (r.Events.Any(e => e.Type == GameEventType.Timeout)) return r;
            }
            Assert.Fail("no AI timeout in 40 games");
            return null;
        }

        private ReplayView NewView(GameResult result, int leftBench = GameResult.HomeSide)
        {
            _root = new GameObject("TraceReplay");
            var view = _root.AddComponent<ReplayView>();
            view.Init(ReplayTimeline.Build(result), Color.white, Color.red);
            view.Playing = false;
            view.LeftBenchSide = leftBench;
            return view;
        }

        [Test]
        public void TracedGame_PlaysOnItsPositions_AndTheClockAndFeedOnlyMoveForward()
        {
            ReplayView view = NewView(TracedGame(7));
            Assert.That(view.TraceMode, Is.True);
            Assert.That(view.Script, Is.Null, "no invented choreography");

            SpatialPlayback p = view.Trace.Playback;
            TestContext.WriteLine($"frames {p.FrameCount}, play {p.PlaySeconds(0f, p.LastFrame):0}s at 1x");
            float time = view.TimeDs;
            int index = view.FrameIndex, steps = 0;
            while (!view.Finished && steps++ < 20000)
            {
                view.Step(0.5f);
                Assert.That(view.TimeDs, Is.GreaterThanOrEqualTo(time - 0.01f), "clock never goes back");
                Assert.That(view.FrameIndex, Is.GreaterThanOrEqualTo(index), "feed never goes back");
                time = view.TimeDs;
                index = view.FrameIndex;
            }
            Assert.That(view.Finished, Is.True, $"cursor {view.Trace.Cursor} of {view.Trace.Playback.LastFrame}, {view.Trace.Now}, time {view.TimeDs} of {view.Timeline.LengthDs}");
            Assert.That(view.FrameIndex, Is.EqualTo(view.Timeline.Frames.Count - 1));
            Assert.That(view.Tokens.Count(t => t.Visible), Is.EqualTo(10));
        }

        // 경기 끝 버저비터: 시계가 0이 된 뒤에도 공이 림에 닿을 때까지 날아가고, 그 다음에야 경기가 끝난다 (2026-11-16 플레이 테스트)
        [Test]
        public void BuzzerBeater_FliesToTheRim_BeforeTheGameEnds()
        {
            GameResult game = null;
            for (ulong seed = 1; seed < 80 && game == null; seed++)
            {
                GameResult r = TracedGame(seed);
                var p = new SpatialPlayback(r, r.Home.Team, r.Away.Team);
                if (p.IsShotLeg(p.LastFrame - 1)) game = r;
            }
            Assume.That(game, Is.Not.Null, "no game ending on a shot in 80 seeds");
            ReplayView view = NewView(game);

            bool flewAfterZero = false;
            int steps = 0;
            while (!view.Finished && steps++ < 200000)
            {
                view.Step(0.05f);
                if (!view.Finished && view.TimeDs >= view.Timeline.LengthDs) flewAfterZero = true;
            }
            Assert.That(view.Finished, Is.True);
            Assert.That(view.Trace.AtEnd, Is.True, "the last scene is shown to the end");
            Assert.That(flewAfterZero, Is.True, "the clock reads 0 while the ball is still in the air");
        }

        // 마지막 자유투가 들어가든 안 들어가든, 공이 떠 있는 동안 레인 선수들은 림 쪽으로 몸을 넣어 자리를 다툰다
        [Test]
        public void LastFreeThrow_LanePlayersBoxOut_WhileTheBallIsUp_EvenWhenItGoesIn()
        {
            ReplayView view = NewView(TracedGame(7));
            SpatialPlayback p = view.Trace.Playback;
            var poses = new System.Collections.Generic.List<PlayerPose>();
            int made = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                GameEvent ev = view.Timeline.Frames[e].Event;
                int leg = p.EventLeg(e);
                if (ev.Type != GameEventType.FreeThrow || !p.IsLastFreeThrowLeg(leg)) continue;
                Vector2 rim = CourtLayout.Basket(ev.Team == GameResult.HomeSide ? 1 : -1);
                p.PlayersAt(leg, poses);
                var before = poses.Where(x => x.Id != ev.PlayerId && (x.Position - rim).magnitude < 15f).ToDictionary(x => x.Id, x => (x.Position - rim).magnitude);
                if (before.Count < 4) continue;   // 레인에 줄 서지 않는 자유투 (테크니컬 등)
                p.PlayersAt(leg + SpatialPlayback.RimLegShare, poses);
                // 림 바로 밑(4ft)까지는 들어가지 않으니, 그보다 바깥에 선 선수만 본다
                foreach (PlayerPose pose in poses.Where(x => before.ContainsKey(x.Id) && before[x.Id] > 4.5f))
                {
                    Assert.That((pose.Position - rim).magnitude, Is.LessThan(before[pose.Id] - 0.25f), $"player {pose.Id} steps in before the ball lands (made {ev.Made}, from {before[pose.Id]:0.0}ft)");
                }
                if (ev.Made) made++;
            }
            Assert.That(made, Is.GreaterThan(0), "a made last free throw with a lane");
        }

        // 슛이 떠 있는 동안 다른 선수들은 결과를 모른다: 공이 림에 닿기 전까지는 다음 자리(득점 뒤 대형이든 리바운드 자리든)로 가지 않고
        // 처음 자리에서 몇 걸음(몸싸움·가던 방향) 안에 있다
        [Test]
        public void WhileTheShotIsUp_NobodyMovesTowardTheResult()
        {
            ReplayView view = NewView(TracedGame(7));
            SpatialPlayback p = view.Trace.Playback;
            var start = new System.Collections.Generic.List<PlayerPose>();
            var atRim = new System.Collections.Generic.List<PlayerPose>();
            int legs = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                GameEvent ev = view.Timeline.Frames[e].Event;
                int f = p.EventLeg(e);
                if ((ev.Type != GameEventType.Shot && ev.Type != GameEventType.FreeThrow) || f >= p.LastFrame || !p.WaitsForRim(f)) continue;
                p.PlayersAt(f, start);
                p.PlayersAt(f + p.RimAt(f) - 0.01f, atRim);
                int shooter = ev.PlayerId;
                foreach (PlayerPose pose in atRim)
                {
                    if (pose.Id == shooter) continue;
                    PlayerPose before = start.FirstOrDefault(x => x.Id == pose.Id);
                    if (before.Id != pose.Id) continue;
                    Assert.That((pose.Position - before.Position).magnitude, Is.LessThanOrEqualTo(4.01f),
                        $"leg {f} player {pose.Id} ({ev.Type}, layup {p.IsLayup(f)}, stands {p.StandSpot(f, pose.Id, out _)}/{p.StandSpot(f + 1, pose.Id, out _)})");
                }
                legs++;
            }
            Assert.That(legs, Is.GreaterThan(50));
        }

        // 내 플레이 넘기기는 한 화면에 0.1초도 안 되게 조금씩 앞으로 건너뛴다. 경기 시작에서도 어디서든 시계가 앞으로 가야 한다
        [Test]
        public void TinySeeksForward_AlwaysMoveTheClock()
        {
            ReplayView view = NewView(TracedGame(7));
            int steps = 0;
            while (!view.Finished && steps++ < 20000)
            {
                float before = view.TimeDs;
                view.Seek(before + 0.8f);
                Assert.That(view.TimeDs, Is.GreaterThan(before), $"stuck at {before} (cursor {view.Trace.Cursor})");
            }
            Assert.That(view.Finished, Is.True);
        }

        [Test]
        public void MadeShot_ShowsInTheFeedAndScore_OnlyWhenTheBallReachesTheRim()
        {
            ReplayView view = NewView(TracedGame(7));
            SpatialPlayback p = view.Trace.Playback;
            int shot = Enumerable.Range(0, p.EventCount).First(e => view.Timeline.Frames[e].Event.Type == GameEventType.Shot && view.Timeline.Frames[e].Event.Made
                && p.EventLeg(e) > 20 && p.EventAt(e) > p.EventLeg(e) + 0.2f);
            view.Seek(p.TimeDsAt(p.EventLeg(shot)));
            int steps = 0;
            while (view.Trace.Cursor < p.EventAt(shot) - 0.05f && steps++ < 200)
            {
                Assert.That(view.FrameIndex, Is.LessThan(shot), "not before the ball lands");
                view.Step(0.05f);
            }
            while (view.Trace.Cursor < p.EventAt(shot) + 0.01f && steps++ < 400) view.Step(0.05f);
            Assert.That(view.FrameIndex, Is.GreaterThanOrEqualTo(shot));
            Assert.That(view.PendingPoints(), Is.EqualTo((0, 0)));
        }

        [Test]
        public void FreeThrowLineUp_TakesOneSecond_WhateverThePlayersSpeed()
        {
            GameResult game = TracedGame(7);
            var p = new SpatialPlayback(game, game.Home.Team, game.Away.Team);
            int lineUps = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                if (game.Events[e].Type != GameEventType.FreeThrow) continue;
                int leg = p.EventLeg(e);
                // 레인으로 서는 프레임 사이: 바로 앞이 슛(앤드원)·앞 자유투·점프볼이 아닌 첫 자유투
                if (leg < 1 || p.IsShotLeg(leg - 1) || p.IsTip(leg - 1)) continue;
                float expected = p.IsNoLaneFreeThrow(leg) ? SpatialPlayback.NoLaneLineUpSeconds : SpatialPlayback.FreeThrowLineUpSeconds;
                Assert.That(p.FrameSeconds(leg - 1), Is.EqualTo(expected), $"free throw at frame {leg}");
                lineUps++;
            }
            Assert.That(lineUps, Is.GreaterThan(0));
        }

        // 보통 자유투: 레인 네 칸씩 말고 나머지는 3점 선 밖에 벌려 선다 (겹쳐 서서 한 명이 가려 보이지 않게)
        [Test]
        public void LaneFreeThrows_OthersStandBehindTheArc_AndNobodyHidesBehindAnother()
        {
            GameResult game = TracedGame(7);
            var p = new SpatialPlayback(game, game.Home.Team, game.Away.Team);
            var poses = new System.Collections.Generic.List<PlayerPose>();
            int checkedThrows = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                if (game.Events[e].Type != GameEventType.FreeThrow) continue;
                int leg = p.EventLeg(e);
                if (p.IsNoLaneFreeThrow(leg)) continue;
                p.PlayersAt(leg, poses);
                // 교체로 들고 나는 선수(기록석에 함께 선다)는 빼고, 그 자유투 동안 코트에 있는 선수끼리
                bool OnFloor(int id, int frame) => Enumerable.Range(0, 2).Any(s => Enumerable.Range(0, 5).Any(q => p.PlayerId(frame, s, q) == id));
                var court = poses.Where(x => OnFloor(x.Id, leg) && OnFloor(x.Id, leg + 1)).ToList();
                for (int a = 0; a < court.Count; a++)
                {
                    for (int b = a + 1; b < court.Count; b++)
                    {
                        Assert.That(Vector2.Distance(court[a].Position, court[b].Position), Is.GreaterThan(2.5f), $"frame {leg}: {court[a].Id} and {court[b].Id} overlap");
                    }
                }
                checkedThrows++;
            }
            Assert.That(checkedThrows, Is.GreaterThan(5));
        }

        // 경기 중 교체: 나가는 선수는 기록석으로 걸어 나가고 들어오는 선수는 기록석에서 걸어 들어온다 (갑자기 사라지거나 나타나지 않는다)
        [Test]
        public void Substitution_PlayersWalkOffAndOn_InsteadOfVanishing()
        {
            GameResult game = TracedGame(7);
            var p = new SpatialPlayback(game, game.Home.Team, game.Away.Team);
            var poses = new System.Collections.Generic.List<PlayerPose>();
            int subs = 0;
            for (int f = 0; f < p.LastFrame && subs < 5; f++)
            {
                for (int side = 0; side < 2; side++)
                {
                    for (int slot = 0; slot < 5; slot++)
                    {
                        int outId = p.PlayerId(f, side, slot);
                        bool stays = Enumerable.Range(0, 5).Any(s => p.PlayerId(f + 1, side, s) == outId);
                        if (stays) continue;
                        p.PlayersAt(f + 0.5f, poses);
                        PlayerPose leaving = poses.FirstOrDefault(x => x.Id == outId);
                        Assert.That(leaving.Id, Is.EqualTo(outId), $"frame {f}: the player going off is still shown halfway");
                        p.PlayersAt(f + 0.999f, poses);
                        Assert.That(Vector2.Distance(poses.First(x => x.Id == outId).Position, SpatialPlayback.ScorersTable), Is.LessThan(0.5f), "reaches the scorer's table");
                        subs++;
                    }
                }
            }
            Assert.That(subs, Is.GreaterThan(0));
        }

        [Test]
        public void TechnicalAndFlagrantFreeThrows_NobodyInTheLane_OthersStandBehindTheArc()
        {
            int checkedThrows = 0;
            for (ulong seed = 1; seed < 60 && checkedThrows < 3; seed++)
            {
                GameResult game = TracedGame(seed);
                var p = new SpatialPlayback(game, game.Home.Team, game.Away.Team);
                var poses = new System.Collections.Generic.List<PlayerPose>();
                for (int e = 0; e < p.EventCount; e++)
                {
                    if (game.Events[e].Type != GameEventType.FreeThrow) continue;
                    int leg = p.EventLeg(e);
                    if (!p.IsNoLaneFreeThrow(leg)) continue;
                    int shooterId = p.Result.Trace.BallHolderId(leg);
                    p.PlayersAt(leg, poses);
                    Vector2 shooter = poses.First(x => x.Id == shooterId).Position;
                    Vector2 rim = CourtLayout.Basket(shooter.x >= 0f ? 1 : -1);
                    foreach (PlayerPose pose in poses.Where(x => x.Id != shooterId))
                    {
                        Assert.That(Vector2.Distance(pose.Position, rim), Is.GreaterThan(24f), $"seed {seed} frame {leg}: 레인이 아니라 3점 선 밖");
                        Assert.That(Mathf.Abs(pose.Position.y), Is.LessThan(25f), "코트 안");
                    }
                    checkedThrows++;
                }
            }
            Assert.That(checkedThrows, Is.GreaterThan(0), "테크니컬·플래그런트·수비 3초 자유투가 있는 경기");
        }

        [Test]
        public void Timeout_BothTeamsWalkToTheirBenchBelowTheSideline_AndTheCardWaitsForThem()
        {
            GameResult game = GameWithTimeout();
            ReplayView view = NewView(game, leftBench: GameResult.AwaySide);
            SpatialPlayback p = view.Trace.Playback;
            int timeout = Enumerable.Range(0, p.EventCount).First(e => game.Events[e].Type == GameEventType.Timeout);
            int leg = p.EventLeg(timeout);
            view.Seek(p.TimeDsAt(leg));

            int steps = 0;
            while (view.Trace.Now != TraceDriver.Phase.Bench && steps++ < 400)
            {
                if (Mathf.FloorToInt(view.Trace.Cursor) == leg) Assert.That(view.TacticCardsWaiting, Is.True, "no card before the players reach the bench");
                Assert.That(view.FrameIndex, Is.LessThan(timeout));
                view.Step(0.1f);
            }
            Assert.That(view.Trace.Now, Is.EqualTo(TraceDriver.Phase.Bench));
            Assert.That(view.TacticCardsWaiting, Is.False);
            Assert.That(view.FrameIndex, Is.GreaterThanOrEqualTo(timeout), "the timeout shows once they are seated");

            ReplayTimeline timeline = view.Timeline;
            foreach (PlayerToken token in view.Tokens.Where(t => t.Visible))
            {
                Assert.That(token.Position.y, Is.LessThan(-CourtLayout.HalfWidth), "below the sideline");
                bool away = timeline.SideOf(token.PlayerId) == GameResult.AwaySide;
                Assert.That(token.Position.x < 0f, Is.EqualTo(away), "away bench is on the left in this view");
            }

            float clock = view.TimeDs;
            while (view.Trace.Now != TraceDriver.Phase.Play && steps++ < 800) view.Step(0.1f);
            Assert.That(view.Trace.Cursor, Is.EqualTo(leg + 1).Within(1e-3f), "back in the next formation");
            Assert.That(view.TimeDs, Is.EqualTo(clock).Within(0.6f), "the clock stood still during the timeout");
        }

        // 리바운드·스틸 뒤의 작전 타임도 벤치에 닿았을 때 이미 보인다 (전에는 다시 나와 대형을 잡은 뒤에 카드가 떴다)
        [Test]
        public void EveryTimeout_IsVisibleOnceThePlayersReachTheBench()
        {
            int checkedTimeouts = 0;
            for (ulong seed = 1; seed < 12 && checkedTimeouts < 12; seed++)
            {
                GameResult game = TracedGame(seed);
                ReplayView view = NewView(game);
                SpatialPlayback p = view.Trace.Playback;
                foreach (int timeout in Enumerable.Range(0, p.EventCount).Where(e => game.Events[e].Type == GameEventType.Timeout).ToList())
                {
                    int leg = p.EventLeg(timeout);
                    if (p.CrossesPeriod(leg)) continue;
                    view.Seek(p.TimeDsAt(leg));
                    int steps = 0;
                    while (view.Trace.Now != TraceDriver.Phase.Bench && steps++ < 400) view.Step(0.1f);
                    Assert.That(view.Trace.Now, Is.EqualTo(TraceDriver.Phase.Bench), $"seed {seed} timeout {timeout}");
                    Assert.That(view.FrameIndex, Is.GreaterThanOrEqualTo(timeout), $"seed {seed}: the timeout at frame {leg} shows on the bench ({p.TimeoutAt(leg):0.00})");
                    checkedTimeouts++;
                }
                Object.DestroyImmediate(_root);
                _root = null;
            }
            TestContext.WriteLine($"timeouts checked: {checkedTimeouts}");
            Assert.That(checkedTimeouts, Is.GreaterThan(3));
        }

        // 3점 슈터는 선수 원이 선에 덮이지 않게 선 밖에서 쏜다 (판정은 시뮬 좌표 그대로)
        [Test]
        public void ThreePointShooters_StandClearlyOutsideTheLine()
        {
            GameResult game = TracedGame(7);
            var p = new SpatialPlayback(game, game.Home.Team, game.Away.Team);
            var poses = new System.Collections.Generic.List<PlayerPose>();
            int threes = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                GameEvent shot = game.Events[e];
                if (shot.Type != GameEventType.Shot || shot.Shot != ShotKind.Three) continue;
                int leg = p.EventLeg(e);
                p.PlayersAt(leg, poses);
                Vector2 at = poses.First(q => q.Id == shot.PlayerId).Position;
                int dir = p.OffenseSide(leg) == GameResult.HomeSide ? 1 : -1;
                float gap = CourtLayout.ThreeGap(at, dir);
                Assert.That(gap, Is.GreaterThanOrEqualTo(CourtLayout.ThreeClearCornerY - CourtLayout.CornerThreeY - 0.05f), $"three at frame {leg}: {gap:0.00}ft outside");
                threes++;
            }
            Assert.That(threes, Is.GreaterThan(10));
        }

        [Test]
        public void QuarterEnd_PausesOnTheBuzzer_ThenOpensTheNextQuarterFormation()
        {
            ReplayView view = NewView(TracedGame(7));
            SpatialPlayback p = view.Trace.Playback;
            int last = Enumerable.Range(0, p.LastFrame).First(f => p.CrossesPeriod(f) && p.Period(f) == 1);
            view.Seek(p.TimeDsAt(last));
            int steps = 0;
            while (view.Trace.Now == TraceDriver.Phase.Play && view.Trace.Cursor <= last && steps++ < 200) view.Step(0.1f);
            Assert.That(view.Trace.Now, Is.EqualTo(TraceDriver.Phase.QuarterBreak));
            Assert.That(view.TacticCardsWaiting, Is.True, "second-quarter cards wait for the new formation");

            while (view.Trace.Now == TraceDriver.Phase.QuarterBreak && steps++ < 400) view.Step(0.1f);
            Assert.That(view.Trace.Now, Is.EqualTo(TraceDriver.Phase.PeriodOpen), "the new quarter waits in its formation before it starts");
            Assert.That(view.Trace.Cursor, Is.EqualTo(last + 1).Within(1e-4f), "jumps straight to the new formation");
            Assert.That(view.Frame.Period, Is.EqualTo(2));
            int fullQuarter = view.Timeline.Frames.First(f => f.Event.Type == GameEventType.PeriodStart && f.Period == 2).ClockDs;
            Assert.That(ReplayHud.ClockDs(view), Is.EqualTo(fullQuarter), "the clock shows the full quarter while its cards show");
            Assert.That(view.TacticCardsWaiting, Is.False, "the quarter's cards show now, before play");

            while (view.Trace.Now != TraceDriver.Phase.Play && steps++ < 400) view.Step(0.1f);
            Assert.That(view.Trace.Cursor, Is.EqualTo(last + 1).Within(1e-3f), "play starts from that formation");
        }

        [Test]
        public void JumpShot_ShooterStandsUntilTheBallReachesTheRim_AndDoesNotRiseBeforeTheCatch()
        {
            GameResult game = TracedGame(7);
            ReplayView view = NewView(game);
            SpatialPlayback p = view.Trace.Playback;
            int shot = Enumerable.Range(0, p.EventCount).First(e => game.Events[e].Type == GameEventType.Shot && game.Events[e].Shot != ShotKind.Rim
                && game.Events[e].Style == PlayStyle.None && p.EventLeg(e) > 40 && !p.IsFade(p.EventLeg(e)) && !p.CrossesPeriod(p.EventLeg(e))
                && !game.Events.Skip(e + 1).Take(1).Any(x => x.Type == GameEventType.Block));
            int leg = p.EventLeg(shot), shooter = game.Events[shot].PlayerId;
            view.Seek(p.TimeDsAt(leg));
            int steps = 0;
            while (view.Trace.Cursor < leg + 0.02f && steps++ < 400) view.Step(0.01f);
            PlayerToken token = view.Tokens.First(t => t.PlayerId == shooter);
            Vector2 set = token.Position;
            Assert.That(token.Lift, Is.LessThan(0.2f), "not in the air when the shot starts (caught on the floor)");
            float top = 0f;
            while (view.Trace.Cursor < leg + p.RimAt(leg) - 0.02f && steps++ < 800)
            {
                view.Step(0.01f);
                Assert.That(Vector2.Distance(token.Position, set), Is.LessThan(0.01f), "jump shooters stay put until the ball reaches the rim");
                top = Mathf.Max(top, token.Lift);
            }
            Assert.That(top, Is.GreaterThan(0.9f), "and jump to shoot");
        }

        [Test]
        public void SecondHalf_SwitchesEnds_LikeTheOldReplay()
        {
            GameResult game = TracedGame(7);
            ReplayView view = NewView(game);
            SpatialPlayback p = view.Trace.Playback;
            foreach (int period in new[] { 1, 3 })
            {
                int shot = Enumerable.Range(0, p.EventCount).First(e => game.Events[e].Type == GameEventType.Shot && game.Events[e].Made && !game.Events[e].Dunk
                    && game.Events[e].Team == GameResult.HomeSide && game.Events[e].Period == period && p.EventLeg(e) > 5 && !p.CrossesPeriod(p.EventLeg(e)));
                int leg = p.EventLeg(shot);
                view.Seek(p.TimeDsAt(leg));
                int steps = 0;
                while (view.Trace.Cursor < leg + p.RimAt(leg) && steps++ < 400) view.Step(0.02f);
                float expected = PlayScript.DirOf(GameResult.HomeSide, period) * CourtLayout.BasketX;
                Assert.That(view.BallPosition.x, Is.EqualTo(expected).Within(4f), $"home shoots at the {(expected > 0 ? "right" : "left")} basket in period {period}");
            }
        }

        [Test]
        public void ThreeSecondCount_ShowsAfterOneSecondInThePaint_AndNeverPassesTheViolation()
        {
            ReplayView view = NewView(TracedGame(7));
            float most = 0f;
            int shown = 0;
            for (int i = 0; i < 3000 && !view.Finished; i++)
            {
                view.Step(0.25f);
                foreach (PlayerToken token in view.Tokens.Where(t => t.Visible))
                {
                    float s = view.ThreeSecondsShown(token.PlayerId);
                    if (s <= 0f) continue;
                    shown++;
                    most = Mathf.Max(most, s);
                    Assert.That(s, Is.GreaterThanOrEqualTo(ReplayView.ThreeSecondsShownFrom));
                }
            }
            TestContext.WriteLine($"counts shown {shown}, longest {most:0.0}s");
            Assert.That(shown, Is.GreaterThan(0), "someone lingers in the paint");
            Assert.That(most, Is.LessThanOrEqualTo(3.5f), "the sim calls three seconds before the count runs away");
        }

        [Test]
        public void Sound_PlaysCuesGoingForward_AndStaysQuietWhenSeekingBack()
        {
            ReplayView view = NewView(TracedGame(7));
            ReplaySound sound = view.GetComponent<ReplaySound>();
            for (int i = 0; i < 400; i++)
            {
                view.Step(0.25f);
                sound.Tick();
            }
            int played = sound.Played;
            Assert.That(played, Is.GreaterThan(0), "shots, whistles and dribbles go off while playing");

            view.Seek(0f);
            sound.Tick();
            view.Seek(view.Timeline.LengthDs / 2f);
            sound.Tick();
            Assert.That(sound.Played, Is.EqualTo(played), "jumping around plays nothing");
        }
    }
}
