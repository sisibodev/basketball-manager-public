using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 경기 보기: 공격 단위 플레이 대본을 따라 공과 맞물려 움직이고, 기록된 슈터가 기록된 시각에 슛한다
    public sealed class MotionTests
    {
        private const float Dt = 0.1f;   // 경기 시간 0.1초씩 (10x 재생의 한 프레임 정도)
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private ReplayView NewView()
        {
            _root = new GameObject("Replay");
            var bootstrap = _root.AddComponent<ReplayBootstrap>();
            bootstrap.PackOverride = BaselinePack.Load();
            bootstrap.Build();
            bootstrap.View.Playing = false;
            return bootstrap.View;
        }

        // 파울 슛과 자유투는 기록 시각이 같아도 소리는 화면에서 공이 닿을 때 차례로 난다 (빗나간 슛에 자유투 그물 소리가 겹치지 않게)
        [Test]
        public void ShotAndFreeThrowSounds_LandInTurn_NotAtTheSameMoment()
        {
            ReplayView view = NewView();
            IReadOnlyList<ReplayFrame> frames = view.Timeline.Frames;
            int checkedThrows = 0;
            for (int i = 1; i < frames.Count; i++)
            {
                if (frames[i].Event.Type != GameEventType.FreeThrow) continue;
                for (int k = i - 1; k >= 0 && frames[k].TimeDs == frames[i].TimeDs; k--)
                {
                    GameEventType type = frames[k].Event.Type;
                    if (type != GameEventType.Shot && type != GameEventType.FreeThrow) continue;
                    Assert.That(view.Script.LandDs(i, -1f), Is.GreaterThan(view.Script.LandDs(k, -1f)), frames[i].Text);
                    Assert.That(view.Script.LandDs(k, -1f), Is.GreaterThan(0f), frames[k].Text);
                    checkedThrows++;
                    break;
                }
            }
            Assert.That(checkedThrows, Is.GreaterThan(0), "a game has fouled shots or free throw pairs");
        }

        [Test]
        public void Script_CoversTheWholeGame_InOrder()
        {
            ReplayView view = NewView();
            IReadOnlyList<Beat> beats = view.Script.Beats;

            Assert.That(beats[0].StartDs, Is.EqualTo(0));
            for (int i = 1; i < beats.Count; i++)
            {
                Assert.That(beats[i].StartDs, Is.GreaterThanOrEqualTo(beats[i - 1].StartDs), $"beat {i} starts before beat {i - 1}");
                Assert.That(beats[i].StartDs, Is.LessThanOrEqualTo(beats[i - 1].EndDs + 1), $"gap before beat {i}");
            }
            Assert.That(beats[beats.Count - 1].EndDs, Is.GreaterThanOrEqualTo(view.Timeline.LengthDs - 1));
        }

        [Test]
        public void RecordedShooter_HasTheBall_JustBeforeEachShot()
        {
            ReplayView view = NewView();
            var shots = view.Timeline.Frames.Select(f => f.Event).Where(e => e.Type == GameEventType.Shot).ToList();
            int ok = 0;
            foreach (GameEvent e in shots)
            {
                Beat before = view.Script.At(e.TimeDs - 1);
                bool shooterHasIt = (before.Ball == BallAct.Hold && before.Holder == e.PlayerId) || (before.Ball == BallAct.Pass && before.Receiver == e.PlayerId);
                Beat at = view.Script.At(e.TimeDs);
                if (shooterHasIt && at.Ball == BallAct.Shot && at.Holder == e.PlayerId) ok++;
            }
            TestContext.WriteLine($"shots following the script: {ok}/{shots.Count}");
            Assert.That(ok, Is.GreaterThanOrEqualTo(shots.Count * 9 / 10), "the ball reaches the recorded shooter before nearly every shot");
        }

        [Test]
        public void BallHolder_IsAlwaysOnTheAttackingTeam()
        {
            ReplayView view = NewView();
            foreach (Beat b in view.Script.Beats.Where(b => b.Ball == BallAct.Hold && b.EndDs > b.StartDs))
            {
                Assert.That(view.Timeline.SideOf(b.Holder), Is.EqualTo(b.Side), $"holder {b.Holder} at {b.StartDs}");
            }
        }

        [Test]
        public void Possessions_MoveTheBall_WithManyPasses()
        {
            ReplayView view = NewView();
            int passes = view.Script.Beats.Count(b => b.Ball == BallAct.Pass && b.Holder != 0);
            int shots = view.Timeline.Frames.Count(f => f.Event.Type == GameEventType.Shot);
            TestContext.WriteLine($"passes {passes}, shots {shots}");
            Assert.That(passes, Is.GreaterThan(shots), "more than one pass per shot on average");
        }

        [Test]
        public void Players_KeepMoving_DuringAPossession()
        {
            ReplayView view = NewView();
            view.Seek(view.Timeline.PeriodStartDs(2) + 900f);
            var last = view.Tokens.Where(t => t.Visible).ToDictionary(t => t.PlayerId, t => t.Position);
            var path = last.Keys.ToDictionary(id => id, _ => 0f);

            for (int i = 0; i < 80; i++)   // 8초
            {
                view.Step(Dt);
                foreach (PlayerToken t in view.Tokens.Where(t => t.Visible && last.ContainsKey(t.PlayerId)))
                {
                    path[t.PlayerId] += (t.Position - last[t.PlayerId]).magnitude;
                    last[t.PlayerId] = t.Position;
                }
            }
            int moving = path.Values.Count(d => d > 4f);
            Assert.That(moving, Is.GreaterThanOrEqualTo(8), $"most of the ten players move over 8 seconds (paths: {string.Join(", ", path.Values.Select(d => d.ToString("0.0")))})");
        }

        // 속공 질주: 공 가진 선수가 토막 절반 전에 거리 대부분을 달리고, 수비는 공 뒤에서 뒤쫓는다
        [Test]
        public void FastBreak_HandlerSprintsAhead_DefendersChaseFromBehind()
        {
            ReplayView view = NewView();
            Beat sprint = view.Script.Beats.FirstOrDefault(b => b.Sprint && b.EndDs - b.StartDs >= 20 && (b.To - b.From).magnitude > 30f);
            if (sprint == null) Assert.Inconclusive("no long fast break in this game");
            Assert.That(ReplayView.SprintCurve(0.9f) - ReplayView.SprintCurve(0.8f), Is.GreaterThan(ReplayView.SprintCurve(0.2f) - ReplayView.SprintCurve(0.1f)), "keeps speeding up into the shot");

            view.Seek(sprint.StartDs);
            while (view.TimeDs < sprint.StartDs + (sprint.EndDs - sprint.StartDs) * 0.6f) view.Step(Dt);
            PlayerToken holder = view.Tokens.First(t => t.PlayerId == sprint.Holder);
            Vector2 basket = CourtLayout.Basket(sprint.Dir);
            int side = view.Timeline.SideOf(holder.PlayerId);
            float mine = (basket - holder.Position).magnitude;
            var defenders = view.Tokens.Where(t => t.Visible && view.Timeline.SideOf(t.PlayerId) != side).Select(t => (basket - t.Position).magnitude).ToList();
            TestContext.WriteLine($"holder {mine:0.0} ft from the rim, defenders {string.Join(", ", defenders.Select(d => d.ToString("0.0")))}");
            Assert.That(defenders.Count(d => d < mine), Is.LessThanOrEqualTo(sprint.DefSpots.Count + 1), "only the defenders who were behind the steal got back ahead of the break");
        }

        [Test]
        public void FastBreak_ShootsOnArrival_BeforeDefendersGetBack()
        {
            ReplayView view = NewView();
            IReadOnlyList<Beat> beats = view.Script.Beats;
            int checkedShots = 0;
            for (int k = 1; k < beats.Count; k++)
            {
                Beat shot = beats[k], run = beats[k - 1];
                if (shot.Ball != BallAct.Shot || !shot.Sprint || run.Ball != BallAct.Hold || run.EndDs - run.StartDs < 20) continue;
                if (!view.Timeline.Frames.Any(f => f.Event.Type == GameEventType.Steal && f.TimeDs <= run.StartDs && f.TimeDs >= run.StartDs - 12)) continue;   // 수비 리바운드 뒤에는 이미 앞에 있는 수비가 있다
                Assert.That(run.Sprint, Is.True, "the run lasts until the shot");
                Assert.That(run.Holder, Is.EqualTo(shot.Holder));
                Assert.That((run.To - shot.From).magnitude, Is.LessThan(6f), "the run ends where the shot goes up");
                view.Seek(run.StartDs);
                while (view.TimeDs < shot.StartDs) view.Step(Dt);
                Vector2 basket = CourtLayout.Basket(shot.Dir);
                PlayerToken shooter = view.Tokens.First(t => t.PlayerId == shot.Holder);
                int side = view.Timeline.SideOf(shooter.PlayerId);
                float mine = (basket - shooter.Position).magnitude;
                int ahead = view.Tokens.Count(t => t.Visible && view.Timeline.SideOf(t.PlayerId) != side && !run.DefSpots.ContainsKey(t.PlayerId) && (basket - t.Position).magnitude < mine);
                Assert.That(ahead, Is.LessThanOrEqualTo(1), "chasers stay behind when the shot goes up");
                checkedShots++;
            }
            if (checkedShots == 0) Assert.Inconclusive("no long fast break in this game");
        }

        // 슛이 떠 있는 동안 미리 달려가므로 리바운드 토막이 시작될 때 잡을 선수는 거의 그 자리에 있다
        [Test]
        public void Rebounders_AreAlreadyNearTheLandingSpot_WhenTheBallComesDown()
        {
            ReplayView view = NewView();
            var far = new List<float>();
            foreach (Beat b in view.Script.Beats.Where(b => b.Ball == BallAct.Pass && b.Holder == 0 && b.Spots.ContainsKey(b.Receiver) && b.EndDs > b.StartDs))
            {
                view.Seek(b.StartDs - 30f);
                for (float ds = b.StartDs - 30f; ds < b.StartDs; ds += 1f) view.Step(0.1f);
                far.Add((view.Tokens.First(t => t.PlayerId == b.Receiver).Position - b.Spots[b.Receiver]).magnitude);
            }
            far.Sort();
            TestContext.WriteLine($"{far.Count} rebounds, median {far[far.Count / 2]:0.0} ft, p90 {far[far.Count * 9 / 10]:0.0} ft");
            Assert.That(far[far.Count / 2], Is.LessThan(5f));
            Assert.That(far[far.Count * 9 / 10], Is.LessThan(12f));
        }

        // 공이 빈 자리에 먼저 닿았다가 선수 손으로 순간이동하지 않는다
        [Test]
        public void PassesEnd_NearTheReceiver()
        {
            ReplayView view = NewView();
            view.Seek(0f);
            var gaps = new List<float>();
            Beat prev = null;
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt / 3f);
                Beat b = view.Script.At(view.TimeDs);
                if (prev != null && prev != b && prev.Ball == BallAct.Pass && prev.Holder != 0 && !prev.Inbound && prev.EndDs > prev.StartDs)
                {
                    PlayerToken r = view.Tokens.FirstOrDefault(t => t.PlayerId == prev.Receiver);
                    if (r != null && r.Visible) gaps.Add((r.Position - view.BallPosition).magnitude);
                }
                prev = b;
            }
            gaps.Sort();
            TestContext.WriteLine($"{gaps.Count} passes, median {gaps[gaps.Count / 2]:0.0} ft, p99 {gaps[gaps.Count * 99 / 100]:0.0} ft, max {gaps[gaps.Count - 1]:0.0} ft");
            Assert.That(gaps[gaps.Count * 99 / 100], Is.LessThan(12f));
        }

        // 공 없는 선수가 4초 안에 같은 자리로 되돌아오면 수비수까지 함께 지그재그로 움직인다
        [Test]
        public void OffBallPlayers_DoNotSwingBackAndForth()
        {
            const float swingFt = 6f;
            const int windowDs = 40;
            ReplayView view = NewView();
            var moves = new Dictionary<int, List<(int t, Vector2 spot)>>();
            int side = -1, swings = 0;
            foreach (Beat b in view.Script.Beats.Where(b => b.Side >= 0 && !b.Transition && !b.Inbound && (b.Ball == BallAct.Hold || b.Ball == BallAct.Pass)))
            {
                if (b.Side != side) moves.Clear();
                side = b.Side;
                foreach (var kv in b.Spots.Where(kv => kv.Key != b.Holder && kv.Key != b.Receiver))
                {
                    if (!moves.TryGetValue(kv.Key, out List<(int t, Vector2 spot)> list)) moves[kv.Key] = list = new List<(int, Vector2)> { (b.StartDs, kv.Value) };
                    if ((list[list.Count - 1].spot - kv.Value).magnitude < swingFt) continue;
                    if (list.Count >= 2 && (list[list.Count - 2].spot - kv.Value).magnitude < swingFt && b.StartDs - list[list.Count - 2].t <= windowDs) swings++;
                    list.Add((b.StartDs, kv.Value));
                }
            }
            TestContext.WriteLine($"{swings} swings");
            Assert.That(swings, Is.LessThan(MaxSwingsPerGame));
        }

        // 같은 팀 선수들이 어느 장면에서도 한 점에 겹치지 않는다 (속공·도움 수비·인바운드)
        [Test]
        public void Teammates_DoNotPileUpOnOneSpot()
        {
            const float closeFt = 2.5f;
            ReplayView view = NewView();
            view.Seek(0f);
            int piles = 0;
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt);
                foreach (int side in new[] { GameResult.HomeSide, GameResult.AwaySide })
                {
                    List<Vector2> team = view.Tokens.Where(t => t.Visible && view.Timeline.SideOf(t.PlayerId) == side).Select(t => t.Position).ToList();
                    if (team.Any(a => team.Count(o => (o - a).magnitude < closeFt) >= 3)) piles++;
                }
            }
            TestContext.WriteLine($"{piles} frames with a pile");
            Assert.That(piles, Is.LessThanOrEqualTo(MaxPileFramesPerGame));
        }

        // 3점슛: 공이 떠나는 순간 선수 원이 3점 선에 닿지 않는다
        [Test]
        public void Threes_LeaveTheHandBeyondTheLine()
        {
            float radius = (PlayerToken.Diameter + PlayerToken.RingWidth) / 2f;
            ReplayView view = NewView();
            view.Seek(0f);
            int threes = 0;
            float closest = float.MaxValue;
            Beat measured = null;
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt);
                Beat b = view.Script.At(view.TimeDs);
                if (b != measured && b.Ball == BallAct.Shot && b.Three && view.BallInFlight)
                {
                    threes++;
                    measured = b;
                    closest = Mathf.Min(closest, CourtLayout.ThreeGap(view.Tokens.First(t => t.PlayerId == b.Holder).Position, b.Dir));
                }
            }
            TestContext.WriteLine($"{threes} threes, closest {closest:0.00} ft from the line, token radius {radius:0.00}");
            Assert.That(threes, Is.GreaterThan(0));
            Assert.That(closest, Is.GreaterThanOrEqualTo(radius));
        }

        private const int MaxPileFramesPerGame = 5;   // 0.1초 프레임: 최고 속도 제한 때문에 비키는 데 잠깐 걸리는 경우만 남는다
        private const int MaxSwingsPerGame = 40;   // 고치기 전 143회, 고친 뒤 28회. 공이 코앞에 와서 비키는 경우는 남는다

        [Test]
        public void Reposition_IsSlowerThanASprint_ButTheBallPlayersStillRun()
        {
            var b = new Beat { Ball = BallAct.Hold, Holder = 1, Rusher = 2 };
            Assert.That(ReplayView.OffenseSpeed(b, 1), Is.EqualTo(1f));
            Assert.That(ReplayView.OffenseSpeed(b, 2), Is.EqualTo(1f));
            Assert.That(ReplayView.OffenseSpeed(b, 3), Is.LessThan(0.7f));
            Assert.That(ReplayView.OffenseSpeed(new Beat { Ball = BallAct.Hold, Transition = true }, 3), Is.EqualTo(1f));
        }

        [Test]
        public void Passes_FlyInAStraightLine_ToWhereTheReceiverWillBe()
        {
            ReplayView view = NewView();
            int checkedPasses = 0;
            foreach (Beat b in view.Script.Beats.Where(b => b.Ball == BallAct.Pass && !b.Rattle && !b.Inbound && b.EndDs - b.StartDs >= 5 && b.Spots.ContainsKey(b.Receiver)).Take(40))
            {
                float len = b.EndDs - b.StartDs;
                view.Seek(b.StartDs + len * 0.05f);
                Vector2 start = view.BallPosition;
                view.Seek(b.StartDs + len * 0.45f);
                Vector2 mid = view.BallPosition;
                view.Seek(b.StartDs + len * 0.9f);
                Vector2 later = view.BallPosition;
                if ((mid - start).magnitude < 0.2f) continue;
                Vector2 line = (later - start).normalized;
                Assert.That(Mathf.Abs(line.x * (mid - start).y - line.y * (mid - start).x), Is.LessThan(0.15f), $"pass at {b.StartDs} stays on its line");
                checkedPasses++;
            }
            Assert.That(checkedPasses, Is.GreaterThan(0));
        }

        [Test]
        public void Dunks_AreMadeRimShots_RunQuick_AndFromNextToTheRim()
        {
            ReplayView view = NewView();
            IReadOnlyList<ReplayFrame> frames = view.Timeline.Frames;
            int dunks = 0;
            foreach (ReplayFrame f in frames.Where(f => f.Event.Type == GameEventType.Shot && f.Event.Dunk))
            {
                dunks++;
                Assert.That(f.Event.Made, Is.True);
                Assert.That(f.Event.Shot, Is.EqualTo(ShotKind.Rim));
                Beat b = view.Script.At(f.TimeDs);
                Assert.That((b.From - CourtLayout.Basket(b.Dir)).magnitude, Is.LessThan(3f));
            }
            TestContext.WriteLine($"{dunks} dunks");
            Assert.That(dunks, Is.GreaterThan(0), "a full game has dunks");
        }

        [Test]
        public void StealBreak_SendsOnlyTheDefendersBehindTheBallBack()
        {
            ReplayView view = NewView();
            foreach (ReplayFrame f in view.Timeline.Frames.Where(f => f.Event.Type == GameEventType.Steal))
            {
                Beat run = view.Script.Beats.FirstOrDefault(b => b.Sprint && b.Ball == BallAct.Hold && b.StartDs >= f.TimeDs && b.StartDs <= f.TimeDs + 8);
                if (run == null) continue;
                int back = FastBreakRules.DefendersBack(f.Event.Zone);
                Assert.That(run.DefSpots.Count, Is.EqualTo(back), $"steal at {f.Event.Zone}");
                Assert.That(run.DefSpots.ContainsKey(f.Event.OtherId), Is.False, "the player who lost the ball chases from behind");
            }
        }

        [Test]
        public void FreeThrowsAndShots_AlwaysShowTheShooter_EvenWithASubstitutionAtTheSameMoment()
        {
            ReplayView view = NewView();
            foreach (Beat b in view.Script.Beats.Where(b => b.Ball == BallAct.Shot && b.EndDs > b.StartDs))
            {
                view.Seek((b.StartDs + b.EndDs) / 2f);
                Assert.That(view.Tokens.First(t => t.PlayerId == b.Holder).Visible, Is.True, $"shooter {b.Holder} at {b.StartDs}");
            }
        }

        [Test]
        public void EveryShot_FollowsTheBallToTheShooter_WithoutSkippingAPass()
        {
            ReplayView view = NewView();
            IReadOnlyList<Beat> beats = view.Script.Beats;
            for (int k = 1; k < beats.Count; k++)
            {
                Beat shot = beats[k], prev = beats[k - 1];
                if (shot.Ball != BallAct.Shot || shot.Holder == 0 || shot.EventDs < 0 || prev.EndDs <= prev.StartDs) continue;
                if (prev.Ball == BallAct.Shot || prev.Ball == BallAct.Dead) continue;   // 자유투 연속, 쿼터 시작
                if (view.Timeline.Frames.Any(f => f.TimeDs == shot.EventDs && f.Event.Type == GameEventType.FreeThrow && f.Event.PlayerId == shot.Holder)) continue;   // 자유투는 공을 받아 던진다
                int has = prev.Ball == BallAct.Hold ? prev.Holder : prev.Receiver;
                Assert.That(has, Is.EqualTo(shot.Holder), $"the ball reaches the shooter before the shot at {shot.StartDs}");
            }
        }

        [Test]
        public void TipIn_RattlesOnTheRim_AndGoesUpFromTheAir()
        {
            ReplayView view = NewView();
            IReadOnlyList<Beat> beats = view.Script.Beats;
            int tips = 0;
            for (int k = 0; k + 1 < beats.Count; k++)
            {
                if (!beats[k].Rattle) continue;
                tips++;
                Beat shot = beats[k + 1];
                Assert.That(shot.Ball, Is.EqualTo(BallAct.Shot));
                Assert.That(shot.Holder, Is.EqualTo(beats[k].Receiver));
                Assert.That(shot.StartDs, Is.EqualTo(beats[k].EndDs), "no pause between the catch and the tip");
                Assert.That(shot.JumpAt, Is.EqualTo(0f), "still in the air");
                Assert.That(beats[k].JumpAt, Is.EqualTo(1f), "catches at the top of the jump");
                Assert.That((shot.From - CourtLayout.Basket(shot.Dir)).magnitude, Is.LessThan(7f));
            }
            TestContext.WriteLine($"{tips} tip-ins");
            Assert.That(tips, Is.GreaterThan(0), "a full game has at least one tip-in");
        }

        [Test]
        public void DribbleSound_FallsWhenTheBallTouchesTheFloor()
        {
            // 공이 가장 작게 보이는 순간(|sin| = 1)이 바닥이다. 소리 박자가 바로 그때 바뀐다
            float floor = Mathf.PI / 2f;
            Assert.That(ReplaySound.BounceAt(floor + 0.01f), Is.EqualTo(ReplaySound.BounceAt(floor - 0.01f) + 1));
        }

        // 배속에서도 드리블 소리가 난다: 2배속까지는 튈 때마다, 4배속은 두 번에 한 번, 8배속은 네 번에 한 번 (한 번에 여러 번 튀어도 빠지지 않는다)
        [Test]
        public void DribbleSound_KeepsPlayingAtHighSpeed_ThinnedOut()
        {
            foreach ((float speed, int every) in new[] { (1f, 1), (2f, 1), (4f, 2), (8f, 4), (10f, 5) })
            {
                int sounds = 0;
                for (int b = 1; b <= 40; b++)
                {
                    if (ReplaySound.DribbleAudible(b - 1, b, speed)) sounds++;
                }
                Assert.That(sounds, Is.EqualTo(40 / every), $"{speed}x");
            }
            Assert.That(ReplaySound.DribbleAudible(5, 9, 8f), Is.True, "8배속에 한 번에 네 번 튀어도 소리 한 번");
        }

        [Test]
        public void OnlyTheFirstQuarter_StartsWithAJumpBall()
        {
            ReplayView view = NewView();
            Assert.That(view.Script.At(view.Timeline.PeriodStartDs(1) + 1).Ball, Is.EqualTo(BallAct.Dead), "tip-off");
            foreach (int quarter in new[] { 2, 3, 4 })
            {
                // 앞 쿼터 버저비터의 슛·리바운드가 경계에 걸릴 수 있어 그 뒤 첫 공격을 본다
                int start = view.Timeline.PeriodStartDs(quarter);
                Beat first = view.Script.Beats.First(x => x.StartDs >= start && x.Ball != BallAct.Shot && !(x.Ball == BallAct.Pass && x.Holder == 0));
                Assert.That(first.Inbound, Is.True, $"quarter {quarter} starts with an inbound pass, got {first.Ball} at {first.StartDs}");
            }
        }

        // 점프슛·3점슛: 공이 떠나는 순간 슈터는 멈춰 있고, 공이 날아가는 동안 움직이지 않는다
        // 차징·라인 밖으로 나간 블록 뒤에는 공이 죽은 자리 근처에서 인바운드한다 (코트 반대쪽으로 미끄러지지 않는다)
        [Test]
        public void DeadBalls_AreInboundedNearWhereTheBallDied()
        {
            const float nearX = 12f;
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            int charges = 0, blockedOut = 0;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                ReplayTimeline timeline = ReplayTimeline.Build(GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed, blockOutOfBounds: true)));
                PlayScript script = PlayScript.Build(timeline);
                foreach (ReplayFrame f in timeline.Frames)
                {
                    GameEvent e = f.Event;
                    Beat inbound = script.Beats.FirstOrDefault(b => b.Inbound && b.StartDs >= f.TimeDs);
                    if (inbound == null) continue;
                    if (e.Type == GameEventType.Foul && e.Style == PlayStyle.Charge)
                    {
                        Beat lost = script.Beats.LastOrDefault(b => b.Ball == BallAct.Hold && b.Holder == e.PlayerId && b.EndDs <= f.TimeDs);
                        bool quarterEnds = Enumerable.Range(1, timeline.Periods).Any(p => timeline.PeriodStartDs(p) == f.TimeDs);
                        if (lost == null || quarterEnds) continue;   // 쿼터 끝의 차징: 다음 쿼터는 새로 시작한다
                        charges++;
                        Assert.That(Mathf.Abs(inbound.From.x - lost.To.x), Is.LessThan(nearX), $"seed {seed} charge at {f.TimeDs}");
                    }
                    else if (e.Type == GameEventType.BlockedOut)
                    {
                        Beat shot = script.Beats.Last(b => b.Ball == BallAct.Shot && b.Blocker != 0 && b.StartDs <= f.TimeDs + 1);
                        blockedOut++;
                        Assert.That(Mathf.Abs(inbound.From.x - shot.BlockTo.x), Is.LessThan(nearX), $"seed {seed} blocked out at {f.TimeDs}");
                    }
                }
            }
            TestContext.WriteLine($"{charges} charges, {blockedOut} blocks out of bounds");
            Assert.That(charges, Is.GreaterThan(0));
            Assert.That(blockedOut, Is.GreaterThan(0));
        }

        [Test]
        public void PullUps_StopBeforeTheBallLeaves()
        {
            const float stoppedStep = 0.3f;   // 경기 시간 0.1초에 이만큼 이하면 멈춘 것 (약 3ft/s)
            ReplayView view = NewView();
            view.Seek(0f);
            int shots = 0, moving = 0;
            Beat seen = null;
            Vector2 last = Vector2.zero;
            int lastId = 0;
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt);
                Beat b = view.Script.At(view.TimeDs);
                if (b.Ball == BallAct.Shot && b.PullUp && view.BallInFlight && b != seen)
                {
                    seen = b;
                    shots++;
                    if (lastId == b.Holder && (view.Tokens.First(t => t.PlayerId == b.Holder).Position - last).magnitude > stoppedStep) moving++;
                }
                if (b.Holder != 0)
                {
                    lastId = b.Holder;
                    last = view.Tokens.First(t => t.PlayerId == b.Holder).Position;
                }
            }
            TestContext.WriteLine($"{shots} pull-ups, {moving} still moving at release");
            Assert.That(shots, Is.GreaterThan(0));
            Assert.That(moving, Is.LessThanOrEqualTo(shots / 20));
        }

        // 덩크를 넣은 선수는 공이 림을 지난 뒤에도 잠시 림에 매달려 있다
        [Test]
        public void Dunkers_HangOnTheRim()
        {
            ReplayView view = NewView();
            view.Seek(0f);
            int dunks = 0, hanging = 0;
            Beat checkedBeat = null;
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt);
                foreach (Beat d in view.Script.Beats.Where(x => x.Dunk && x != checkedBeat && view.TimeDs >= x.EndDs + 3f && view.TimeDs < x.EndDs + 4f).Take(1))
                {
                    checkedBeat = d;
                    dunks++;
                    PlayerToken t = view.Tokens.First(x => x.PlayerId == d.Holder);
                    if (t.Lift > 0f && (t.Position - CourtLayout.Basket(d.Dir)).magnitude < 3f) hanging++;
                }
            }
            TestContext.WriteLine($"{dunks} dunks, {hanging} hanging");
            Assert.That(dunks, Is.GreaterThan(0));
            Assert.That(hanging, Is.GreaterThanOrEqualTo(dunks * 8 / 10));
        }

        // 스틸: 뺏는 선수는 공이 도착할 때 그 자리에 있고, 뺏기는 선수는 멀리 뒤로 돌아가지 않는다
        [Test]
        public void Steals_AreCloseToTheThief_AndTheHandlerDoesNotRunBackwards()
        {
            ReplayView view = NewView();
            view.Seek(0f);
            var far = new List<float>();
            var back = new List<float>();
            Beat prev = null;
            var steals = new HashSet<(int, int)>(view.Timeline.Frames.Where(f => f.Event.Type == GameEventType.Steal).Select(f => (f.Event.OtherId, f.Event.PlayerId)));
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt);
                Beat b = view.Script.At(view.TimeDs);
                if (b != prev && b.Ball == BallAct.Pass && steals.Contains((b.Holder, b.Receiver)))
                {
                    PlayerToken thief = view.Tokens.First(t => t.PlayerId == b.Receiver);
                    far.Add((thief.Position - b.Spots[b.Receiver]).magnitude);
                    if (prev != null && prev.Ball == BallAct.Hold && prev.Holder == b.Holder)
                    {
                        Vector2 rim = CourtLayout.Basket(prev.Dir);
                        back.Add((prev.To - rim).magnitude - (prev.From - rim).magnitude);
                    }
                }
                prev = b;
            }
            far.Sort();
            back.Sort();
            TestContext.WriteLine($"{far.Count} steals, thief to the spot median {far[far.Count / 2]:0.0} p90 {far[far.Count * 9 / 10]:0.0} ft; {back.Count} drives, farthest backward {back[back.Count - 1]:0.0} ft");
            Assert.That(far[far.Count * 9 / 10], Is.LessThan(10f));
            Assert.That(back[back.Count * 9 / 10], Is.LessThanOrEqualTo(1f), "handlers go toward the basket before losing the ball");
        }

        [Test]
        public void Dribble_IsQuicker_WhenDriving_ThanStanding()
        {
            Assert.That(ReplayView.DribbleRateAt(0f), Is.EqualTo(ReplayView.StandDribbleRate));
            Assert.That(ReplayView.DribbleRateAt(24f), Is.EqualTo(ReplayView.DriveDribbleRate));
            Assert.That(Mathf.PI / ReplayView.StandDribbleRate, Is.LessThan(0.39f), "shorter than the old 0.39s");
        }

        [Test]
        public void WeakDribblers_DriveLess()
        {
            Assert.That(PlayScript.DriveWeightPct(40), Is.EqualTo(20));
            Assert.That(PlayScript.DriveWeightPct(90), Is.EqualTo(100));
            Assert.That(PlayScript.DriveWeightPct(58), Is.InRange(50, 70));
        }

        // 담당 수비가 아닌 선수의 스틸은 패스 길에서 일어난다: 둘이 공 가진 선수에게 몰리지 않는다
        [Test]
        public void Steals_ByAnotherDefender_HappenInThePassingLane()
        {
            ReplayView view = NewView();
            IReadOnlyList<ReplayFrame> frames = view.Timeline.Frames;
            int off = 0, lane = 0;
            foreach (ReplayFrame f in frames.Where(f => f.Event.Type == GameEventType.Steal))
            {
                GameEvent e = f.Event;
                if (f.OnCourt(1 - e.Team).ToList().IndexOf(e.OtherId) == f.OnCourt(e.Team).ToList().IndexOf(e.PlayerId)) continue;
                Beat b = view.Script.Beats.FirstOrDefault(x => x.Ball == BallAct.Pass && x.Holder == e.OtherId && x.Receiver == e.PlayerId && x.Side == e.Team);
                if (b == null) continue;
                off++;
                if ((b.Spots[e.PlayerId] - b.Spots[e.OtherId]).magnitude > 3f) lane++;
            }
            TestContext.WriteLine($"{off} off-man steals, {lane} in the lane");
            Assert.That(off, Is.GreaterThan(0));
            Assert.That(lane, Is.GreaterThanOrEqualTo(off * 8 / 10));
        }

        // 공 가진 선수가 프런트코트 슛 거리에서 8ft 이상 비어 있는 채로 오래 서 있지 않는다
        [Test]
        public void BallHandlers_AreNotLeftWideOpenForLong()
        {
            ReplayView view = NewView();
            view.Seek(0f);
            int frames = 0, open = 0, run = 0, longest = 0, runs1s = 0;
            while (view.TimeDs < view.Timeline.LengthDs - 1f)
            {
                view.Step(Dt);
                Beat b = view.Script.At(view.TimeDs);
                bool isOpen = false;
                if (b.Ball == BallAct.Hold && !b.Sprint && !b.Transition && b.Holder != 0)
                {
                    Vector2 me = view.Tokens.First(t => t.PlayerId == b.Holder).Position;
                    bool inRange = (me - CourtLayout.Basket(b.Dir)).magnitude <= 28f;
                    if (inRange)
                    {
                        frames++;
                        float near = view.Tokens.Where(t => t.Visible && view.Timeline.SideOf(t.PlayerId) != b.Side).Min(t => (t.Position - me).magnitude);
                        isOpen = near >= 8f;
                    }
                }
                if (isOpen) { open++; run++; longest = Mathf.Max(longest, run); }
                else { if (run >= 10) runs1s++; run = 0; }
            }
            TestContext.WriteLine($"open {100f * open / Mathf.Max(1, frames):0.0}% of {frames} frames, longest {longest * Dt:0.0}s, runs over 1s {runs1s}");
            Assert.That(runs1s, Is.EqualTo(0));
        }

        [Test]
        public void Defender_StaysCloseToTheBallHandler()
        {
            ReplayView view = NewView();
            view.Seek(view.Timeline.PeriodStartDs(1) + 300f);
            int samples = 0, close = 0;
            for (int i = 0; i < 3000 && !view.Finished; i++)
            {
                view.Step(Dt);
                if (view.BallHolder == 0 || i % 5 != 0) continue;
                PlayerToken holder = view.Tokens.First(t => t.PlayerId == view.BallHolder);
                int side = view.Timeline.SideOf(holder.PlayerId);
                float nearest = view.Tokens.Where(t => t.Visible && view.Timeline.SideOf(t.PlayerId) != side)
                    .Min(t => (t.Position - holder.Position).magnitude);
                samples++;
                if (nearest <= 7f) close++;
            }
            TestContext.WriteLine($"ball handler guarded within 7 ft: {close}/{samples}");
            Assert.That(close, Is.GreaterThanOrEqualTo(samples * 6 / 10));
        }

        [Test]
        public void Players_NeverExceedTopSpeed_AndTheBallNeverTeleports()
        {
            ReplayView view = NewView();
            float maxStep = ReplayView.MaxSpeedFtPerSec * ReplayView.MaxPace * Dt + 0.01f;
            float worstPlayer = 0f, worstBall = 0f;
            var last = new Dictionary<int, Vector2>();
            Vector2 lastBall = view.BallPosition;
            int period = view.Frame.Period;

            for (int i = 0; i < 4000 && !view.Finished; i++)   // 400초 = 1쿼터 남짓
            {
                view.Step(Dt);
                bool newPeriod = view.Frame.Period != period;
                period = view.Frame.Period;
                bool liningUp = view.LiningUp;   // 자유투 대형은 빠르기와 상관없이 1초 안에 선다 (사용자 요청)
                foreach (PlayerToken t in view.Tokens.Where(t => t.Visible))
                {
                    if (!newPeriod && !liningUp && last.TryGetValue(t.PlayerId, out Vector2 before)) worstPlayer = Mathf.Max(worstPlayer, (t.Position - before).magnitude);
                    last[t.PlayerId] = t.Position;
                }
                foreach (PlayerToken t in view.Tokens.Where(t => !t.Visible)) last.Remove(t.PlayerId);   // 벤치로 나가면 다음에 들어올 때 새로 잡는다
                if (!newPeriod) worstBall = Mathf.Max(worstBall, (view.BallPosition - lastBall).magnitude);
                lastBall = view.BallPosition;
            }
            TestContext.WriteLine($"largest step per {Dt}s: player {worstPlayer:0.00} ft, ball {worstBall:0.00} ft");
            Assert.That(worstPlayer, Is.LessThanOrEqualTo(maxStep));
            Assert.That(worstBall, Is.LessThan(15f), "passes, shots and rebounds fly; the ball does not jump across the court");
        }

        [Test]
        public void CourtTokens_WearHomeWhite_AndAwayTeamColor()
        {
            ReplayView view = NewView();
            TeamIdentity home = view.Timeline.Result.Home.Team.Identity, away = view.Timeline.Result.Away.Team.Identity;
            ColorUtility.TryParseHtmlString(home.PrimaryColor, out Color homePrimary);
            ColorUtility.TryParseHtmlString(away.PrimaryColor, out Color awayPrimary);
            var homeIds = new HashSet<int>(view.Timeline.Result.Home.Lines.Select(l => l.Player.Id));

            foreach (PlayerToken t in view.Tokens)
            {
                Color body = t.Root.transform.Find("Figure/Body").GetComponent<SpriteRenderer>().color;
                Color ring = t.Root.transform.Find("Figure/Outline").GetComponent<SpriteRenderer>().color;
                bool isHome = homeIds.Contains(t.PlayerId);
                Assert.That(body, Is.EqualTo(isHome ? Color.white : awayPrimary));
                if (isHome) Assert.That(ring, Is.EqualTo(homePrimary));
            }
        }

        [Test]
        public void Players_MoveAtTheirOwnSpeed()
        {
            ReplayView view = NewView();
            List<Player> players = view.Timeline.Result.Home.Lines.Concat(view.Timeline.Result.Away.Lines).Select(l => l.Player).ToList();
            Player fast = players.OrderByDescending(p => p.Ratings[RatingId.Speed]).First();
            Player slow = players.OrderBy(p => p.Ratings[RatingId.Speed]).First();
            TestContext.WriteLine($"speed {fast.Ratings[RatingId.Speed]} pace {ReplayView.PaceOf(fast):0.00}, speed {slow.Ratings[RatingId.Speed]} pace {ReplayView.PaceOf(slow):0.00}");

            Assert.That(ReplayView.PaceOf(fast), Is.GreaterThan(ReplayView.PaceOf(slow)));
            foreach (Player p in players) Assert.That(ReplayView.PaceOf(p), Is.InRange(ReplayView.MinPace, ReplayView.MaxPace));
        }

        [Test]
        public void Seeking_GivesTheSamePositions_AsPlayingThrough()
        {
            ReplayView view = NewView();
            float t = view.Timeline.PeriodStartDs(3) + 2000f;
            view.Seek(t);
            var a = view.Tokens.Where(x => x.Visible).ToDictionary(x => x.PlayerId, x => x.Position);
            view.Seek(0f);
            view.Seek(t);
            var b = view.Tokens.Where(x => x.Visible).ToDictionary(x => x.PlayerId, x => x.Position);

            Assert.That(b.Keys, Is.EquivalentTo(a.Keys));
            foreach (int id in a.Keys) Assert.That((a[id] - b[id]).magnitude, Is.LessThan(0.001f));
        }

        [Test]
        public void RecordedFastBreaks_RunAsTransition_WithoutAnInbound()
        {
            ReplayView view = NewView();
            var fastShots = view.Timeline.Frames.Select(f => f.Event).Where(e => e.Type == GameEventType.Shot && e.FastBreak).ToList();
            Assume.That(fastShots.Count, Is.GreaterThan(0), "the sample game has fast breaks");
            int ok = fastShots.Count(e => view.Script.At(e.TimeDs - 1).Transition);
            TestContext.WriteLine($"fast breaks shown as transition: {ok}/{fastShots.Count}");
            Assert.That(ok, Is.GreaterThanOrEqualTo(fastShots.Count * 8 / 10));
            Assert.That(view.Script.Beats.Count(b => b.Transition && b.Ball == BallAct.Pass && b.Holder == 0), Is.EqualTo(0), "no baseline inbound in transition");
        }

        [Test]
        public void FreeThrows_LineUpBothTeams_DefenseOnTheBlocks()
        {
            ReplayView view = NewView();
            var freeThrows = view.Script.Beats.Where(b => b.Ball == BallAct.Shot && b.DefSpots.Count == 5).ToList();
            Assert.That(freeThrows, Is.Not.Empty);
            foreach (Beat b in freeThrows.Take(20))
            {
                Vector2 basket = CourtLayout.Basket(b.Dir);
                float nearestDefense = b.DefSpots.Values.Min(p => Vector2.Distance(p, basket));
                float nearestOffense = b.Spots.Values.Min(p => Vector2.Distance(p, basket));
                Assert.That(nearestDefense, Is.LessThan(nearestOffense), "defenders take the spots next to the basket");
            }
        }

        [Test]
        public void DefensiveCards_ChangeTheScheme_AndClutchDenialOnlyComesLate()
        {
            ReplayView view = NewView();
            var cards = view.Timeline.Frames.Select(f => f.Event).Where(e => e.Type == GameEventType.TacticCard && e.Card.HasValue).Select(e => e.Card.Value).ToHashSet();
            TestContext.WriteLine($"cards in the sample game: {string.Join(", ", cards)}");
            if (cards.Contains(TacticCardId.ZoneDefense)) Assert.That(view.Script.Beats.Any(b => b.Scheme == DefenseScheme.Zone), Is.True);
            if (cards.Contains(TacticCardId.BoxAndOne)) Assert.That(view.Script.Beats.Any(b => b.Scheme == DefenseScheme.BoxAndOne && b.Ace != 0), Is.True);
            if (cards.Contains(TacticCardId.FullCourtPress)) Assert.That(view.Script.Beats.Any(b => b.Press), Is.True);
            foreach (Beat b in view.Script.Beats.Where(b => b.Deny))
            {
                Assert.That(view.Timeline.Frames[view.Timeline.IndexAt(b.StartDs)].Period, Is.GreaterThanOrEqualTo(4), "denial defense only in clutch time");
            }
            TestContext.WriteLine($"clutch beats: {view.Script.Beats.Count(b => b.Deny)}");
        }

        [Test]
        public void TacticCards_FromTheEventLog_DriveTheDefenseScheme()
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = new GameSetup(league.Teams[0], league.Teams[1], 7,
                TacticPlan.WholeGame(TacticCardId.ZoneDefense), TacticPlan.WholeGame(TacticCardId.FullCourtPress));
            var timeline = ReplayTimeline.Build(GameSimulator.Simulate(setup));
            PlayScript script = PlayScript.Build(timeline);

            var homeAttacks = script.Beats.Where(b => b.Side == GameResult.HomeSide && b.Ball == BallAct.Hold).ToList();
            var awayAttacks = script.Beats.Where(b => b.Side == GameResult.AwaySide && b.Ball == BallAct.Hold).ToList();
            Assert.That(awayAttacks.Count(b => b.Scheme == DefenseScheme.Zone), Is.GreaterThan(awayAttacks.Count / 2), "home plays zone all game");
            Assert.That(homeAttacks.Count(b => b.Press), Is.GreaterThan(homeAttacks.Count / 2), "away presses all game");
            Assert.That(homeAttacks.Any(b => b.Scheme == DefenseScheme.Zone), Is.False, "the away team plays man-to-man");
        }

        [Test]
        public void HalfCourtSets_ShowScreensAndHelpDefense()
        {
            ReplayView view = NewView();
            int defensiveReads = view.Script.Beats.Count(b => b.Ball == BallAct.Hold && b.DefSpots.Count > 0);
            TestContext.WriteLine($"beats with a defensive reaction: {defensiveReads}");
            Assert.That(defensiveReads, Is.GreaterThan(50), "screens, help and double teams appear through the game");
        }

        [Test]
        public void ThreePointShots_AreTakenBehindTheLine_JumpShotsInsideIt()
        {
            var zones = new[] { CourtZone.TopOfKey, CourtZone.LeftWing, CourtZone.RightWing, CourtZone.LeftCorner, CourtZone.RightCorner,
                CourtZone.LeftElbow, CourtZone.RightElbow, CourtZone.LeftBaseline, CourtZone.RightBaseline };
            var basket = new Vector2(CourtLayout.BasketX, 0f);
            foreach (CourtZone zone in zones)
            {
                for (float jx = -1.5f; jx <= 1.5f; jx += 1.5f)
                for (float jy = -1.5f; jy <= 1.5f; jy += 1.5f)
                {
                    Vector2 at = CourtLayout.ZoneAttack(zone) + new Vector2(jx, jy);
                    Vector2 three = CourtLayout.ShotAttack(at, true), two = CourtLayout.ShotAttack(at, false);
                    Assert.That(Beyond(three, basket), Is.GreaterThanOrEqualTo(CourtLayout.ThreeMargin - 0.01f), $"{zone} three at {three}");
                    Assert.That(Beyond(two, basket), Is.LessThanOrEqualTo(-CourtLayout.ThreeMargin + 0.01f), $"{zone} jumper at {two}");
                    Assert.That(Mathf.Abs(three.y), Is.LessThan(CourtLayout.HalfWidth), "still on the court");
                }
            }
        }

        // 3점 선에서 바깥쪽으로 떨어진 거리 (음수 = 안쪽)
        private static float Beyond(Vector2 at, Vector2 basket) =>
            at.x >= CourtLayout.CornerStartX ? Mathf.Abs(at.y) - CourtLayout.CornerThreeY : (at - basket).magnitude - CourtLayout.ThreeRadius;

        // 자유투 2개가 같은 시각에 기록돼도 점수판은 공이 림에 닿을 때 하나씩 올라간다
        [Test]
        public void ScoreboardPoints_WaitForTheBallToReachTheRim()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                PlayScript script = ScriptOf(seed, out ReplayTimeline timeline);
                var fts = script.Beats.Where(b => b.Points == 1).ToList();
                for (int i = 0; i + 1 < fts.Count; i++)
                {
                    Beat a = fts[i], b = fts[i + 1];
                    if (a.EventDs != b.EventDs || a.Side != b.Side || a.EndDs <= a.StartDs || b.EndDs <= b.StartDs) continue;
                    int Pending(float ds) => a.Side == 0 ? script.PendingPoints(ds).home : script.PendingPoints(ds).away;
                    Assert.That(Pending(a.StartDs), Is.EqualTo(2), "both made free throws are held while the first is in the air");
                    Assert.That(Pending(b.StartDs), Is.EqualTo(1), "the first counts once it lands");
                    Assert.That(Pending(b.EndDs), Is.EqualTo(0));
                    return;
                }
            }
            Assert.Inconclusive("no two made free throws in a row");
        }

        private static PlayScript ScriptOf(int seed, out ReplayTimeline timeline)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            timeline = ReplayTimeline.Build(GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], (ulong)seed)));
            return PlayScript.Build(timeline);
        }

        [Test]
        public void DeadBall_InboundsFromWherePlayStopped_NotTheOwnBaseline()
        {
            int checkedTurnovers = 0, sideline = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                PlayScript script = ScriptOf(seed, out ReplayTimeline tl);
                foreach (ReplayFrame f in tl.Frames.Where(f => f.Event.Type == GameEventType.Turnover))
                {
                    if (tl.Frames.Any(x => x.TimeDs == f.TimeDs && x.Event.Type == GameEventType.Steal)) continue;   // 스틸은 공이 살아 있다
                    if (tl.Frames.Any(x => x.TimeDs == f.TimeDs && x.Event.Type == GameEventType.PeriodEnd)) continue;   // 쿼터 끝: 다음 쿼터는 처음부터
                    Beat inbound = script.Beats.FirstOrDefault(b => b.StartDs >= f.TimeDs && b.Inbound && b.Side == 1 - f.Event.Team);
                    if (inbound == null) continue;
                    Vector2 from = CourtLayout.ToWorld(inbound.From, inbound.Dir);
                    checkedTurnovers++;
                    if (Mathf.Abs(from.y) > CourtLayout.HalfWidth || from.x > CourtLayout.HalfLength) sideline++;
                }
            }
            TestContext.WriteLine($"dead-ball turnovers {checkedTurnovers}, inbounded from the sideline/front baseline {sideline}");
            Assert.That(checkedTurnovers, Is.GreaterThan(0));
            Assert.That(sideline, Is.EqualTo(checkedTurnovers), "after the ball goes out the team inbounds there, not from its own baseline");
        }

        [Test]
        public void EveryInbound_HasAPasserOutOfBounds_AndAReceiver()
        {
            PlayScript script = ScriptOf(2, out ReplayTimeline tl);
            List<Beat> inbounds = script.Beats.Where(b => b.Inbound).ToList();
            Assert.That(inbounds.Count, Is.GreaterThan(20), "made baskets and dead balls start with an inbound");
            foreach (Beat b in inbounds)
            {
                Assert.That(b.Holder, Is.Not.Zero, "someone throws it in");
                Assert.That(b.Receiver, Is.Not.EqualTo(b.Holder));
                Assert.That(b.Spots[b.Holder], Is.EqualTo(b.From), "the passer stands where the ball comes in");
                Vector2 a = CourtLayout.ToWorld(b.From, b.Dir);
                Assert.That(Mathf.Abs(a.y) > CourtLayout.HalfWidth || Mathf.Abs(a.x) > CourtLayout.HalfLength - 2f, Is.True, $"out of bounds at {a}");
            }
        }

        [Test]
        public void MissedThrees_BounceLong_LayupMisses_StayNearTheRim()
        {
            var longReb = new List<float>();
            var shortReb = new List<float>();
            for (int seed = 1; seed <= 3; seed++)
            {
                PlayScript script = ScriptOf(seed, out ReplayTimeline tl);
                IReadOnlyList<ReplayFrame> frames = tl.Frames;
                for (int i = 0; i + 1 < frames.Count; i++)
                {
                    GameEvent e = frames[i].Event;
                    if (e.Type != GameEventType.Shot || e.Made) continue;
                    int k = i + 1;
                    while (k < frames.Count && frames[k].Event.Type == GameEventType.Block) k++;
                    if (k >= frames.Count || frames[k].Event.Type != GameEventType.Rebound) continue;
                    Beat reb = script.Beats.FirstOrDefault(b => b.Jumper == frames[k].Event.PlayerId && b.Ball == BallAct.Pass && b.StartDs >= frames[i].TimeDs);
                    if (reb == null || !reb.Spots.TryGetValue(frames[k].Event.PlayerId, out Vector2 at)) continue;
                    float d = Vector2.Distance(at, reb.From);   // From = 공이 맞고 튄 골대
                    if (e.Shot == ShotKind.Three) longReb.Add(d);
                    else if (e.Shot == ShotKind.Rim) shortReb.Add(d);
                }
            }
            TestContext.WriteLine($"three misses {longReb.Count} avg {longReb.Average():0.0}ft, rim misses {shortReb.Count} avg {shortReb.Average():0.0}ft");
            Assert.That(longReb.Average(), Is.GreaterThan(shortReb.Average() + 5f), "long rebounds off threes");
            Assert.That(shortReb.Max(), Is.LessThanOrEqualTo(9f));
        }

        [Test]
        public void Shooters_AndRebounders_Jump()
        {
            PlayScript script = ScriptOf(1, out ReplayTimeline tl);
            Assert.That(script.Beats.Count(b => b.Ball == BallAct.Shot && b.Jumper == b.Holder && b.Holder != 0), Is.GreaterThan(50));
            Assert.That(ReplayView.JumpCurve(0.5f, 0.5f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(ReplayView.JumpCurve(0.9f, 0.5f), Is.EqualTo(0f));

            var go = new GameObject("Token");
            Player p = tl.PlayerOf(tl.Frames[0].OnCourt(0)[0]);
            var token = new PlayerToken(go.transform, p, 7, new TeamUniform(Color.white, Color.blue, Color.blue));
            token.Lift = 1f;
            Transform figure = token.Root.transform.Find("Figure");
            Assert.That(figure.localScale.x, Is.GreaterThan(1.1f), "the jumper looks bigger in the air");
            Assert.That(figure.localPosition.y, Is.GreaterThan(0.5f));
            Assert.That(token.Root.transform.Find("Shadow").GetComponent<SpriteRenderer>().color.a, Is.GreaterThan(0.2f), "a shadow stays on the floor");
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Sound_PlaysForEventsAsTheGameRuns_StaysQuietWhenOffOrSkipping()
        {
            bool before = SoundSettings.On, crowdBefore = SoundSettings.Crowd;
            SoundSettings.Crowd = true;
            try
            {
                ReplayView view = NewView();
                ReplaySound sound = view.GetComponent<ReplaySound>();
                Assert.That(sound, Is.Not.Null, "every replay gets sound");

                SoundSettings.On = true;
                sound.Tick();
                for (int i = 0; i < 600; i++)
                {
                    view.Step(0.2f);
                    sound.Tick();
                }
                int played = sound.Played;
                TestContext.WriteLine($"sounds in two minutes of play: {played}");
                Assert.That(sound.AmbientOn, Is.True, "the crowd murmurs while the clock runs");
                foreach (string name in new[] { "impactSoft_heavy_000", "impactMetal_medium_000", "swish_near_000", "swish_far_000", "swish_dunk", "whistle", "buzzer", "applause", "crowd_loop" })
                {
                    Assert.That(Resources.Load<AudioClip>("Audio/" + name), Is.Not.Null, $"Resources/Audio/{name} imports as a sound");
                }
                Assert.That(played, Is.GreaterThan(10), "dribbles, rims, swishes and whistles");

                view.Seek(view.TimeDs + 3000f);   // 크게 건너뛰기
                sound.Tick();
                Assert.That(sound.Played, Is.EqualTo(played), "skipping ahead makes no burst of sounds");

                SoundSettings.On = false;
                for (int i = 0; i < 300; i++)
                {
                    view.Step(0.2f);
                    sound.Tick();
                }
                Assert.That(sound.Played, Is.EqualTo(played), "muted");
                Assert.That(sound.AmbientOn, Is.False, "no crowd when muted");
            }
            finally
            {
                SoundSettings.On = before;
                SoundSettings.Crowd = crowdBefore;
            }
        }

        // 블록된 공은 코트 안에 떨어지고, 리바운드는 그 자리에서 이어진다 (밖으로 나갔다가 림에서 다시 나타나지 않는다)
        [Test]
        public void BlockedBall_StaysOnCourt_AndTheReboundStartsWhereItLanded()
        {
            ReplayView view = NewView();
            IReadOnlyList<Beat> beats = view.Script.Beats;
            int blocked = 0;
            for (int i = 0; i < beats.Count; i++)
            {
                Beat b = beats[i];
                if (b.Ball != BallAct.Shot || b.Blocker == 0) continue;
                blocked++;
                Assert.That(Mathf.Abs(b.BlockTo.x), Is.LessThanOrEqualTo(CourtLayout.HalfLength));
                Assert.That(Mathf.Abs(b.BlockTo.y), Is.LessThanOrEqualTo(CourtLayout.HalfWidth));
                if (i + 1 < beats.Count && beats[i + 1].Ball == BallAct.Pass && beats[i + 1].Holder == 0 && !beats[i + 1].Inbound)
                {
                    Assert.That(beats[i + 1].From, Is.EqualTo(b.BlockTo));
                }
            }
            Assert.That(blocked, Is.GreaterThan(0));
        }

        // 공 가진 선수가 앞뒤로 움직여도 다른 수비수는 자기가 맡은 선수를 본다: 맡은 선수가 서 있으면 거의 움직이지 않는다
        [Test]
        public void OffBallDefenders_StayWithTheirMan_WhenOnlyTheBallMoves()
        {
            ReplayView view = NewView();
            const float dt = 0.1f;
            var last = new Dictionary<int, Vector2>();
            var still = new Dictionary<int, int>();
            float moved = 0f;
            int samples = 0, movers = 0;
            for (int step = 0; step < 6000 && !view.Finished; step++)
            {
                foreach (PlayerToken k in view.Tokens) last[k.PlayerId] = k.Position;
                int ballBefore = view.BallHolder;
                view.Step(dt);
                foreach (PlayerToken k in view.Tokens)
                {
                    bool same = last.TryGetValue(k.PlayerId, out Vector2 at) && Vector2.Distance(k.Position, at) <= 0.03f;
                    still[k.PlayerId] = same ? (still.TryGetValue(k.PlayerId, out int n) ? n + 1 : 1) : 0;
                }
                Beat b = view.Script.At(view.TimeDs);
                if (b.Side < 0 || b.Transition || b.Sprint || b.Inbound || b.Scheme != DefenseScheme.Man || b.Ball != BallAct.Hold || b.Deny || b.Press || view.BallHolder == 0 || view.BallHolder != ballBefore) continue;
                IReadOnlyList<int> attackers = view.Frame.OnCourt(b.Side), defenders = view.Frame.OnCourt(1 - b.Side);
                for (int slot = 0; slot < attackers.Count && slot < defenders.Count; slot++)
                {
                    int man = attackers[slot], guard = defenders[slot];
                    if (man == view.BallHolder || b.DefSpots.ContainsKey(guard) || !last.ContainsKey(man) || !last.ContainsKey(guard)) continue;
                    if (!still.TryGetValue(man, out int quiet) || quiet < StillFrames) continue;   // 맡은 선수가 1.5초 넘게 서 있을 때만 (따라가던 걸음은 뺀다)
                    PlayerToken guardToken = view.Tokens.First(k => k.PlayerId == guard);
                    float step1 = Vector2.Distance(guardToken.Position, last[guard]);
                    moved += step1;
                    if (step1 > 0.03f) movers++;
                    samples++;
                }
            }
            float speed = moved / samples / dt;
            TestContext.WriteLine($"off-ball defender speed while their man stands: {speed:0.00} ft/s, moving {100f * movers / samples:0}% of {samples} samples");
            Assert.That(samples, Is.GreaterThan(100));
            Assert.That(speed, Is.LessThan(MaxIdleGuardSpeed), $"{speed:0.00} ft/s over {samples} samples");
        }

        private const int StillFrames = 15;
        private const float MaxIdleGuardSpeed = 0.6f;

        [Test]
        public void Blocks_AreShown_TheBlockerContests_AndTheSceneSaysBlocked()
        {
            int blocks = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                PlayScript script = ScriptOf(seed, out ReplayTimeline tl);
                IReadOnlyList<ReplayFrame> frames = tl.Frames;
                for (int i = 1; i < frames.Count; i++)
                {
                    GameEvent e = frames[i].Event;
                    if (e.Type != GameEventType.Block) continue;
                    GameEvent shot = frames[i - 1].Event;
                    Beat b = script.Beats.FirstOrDefault(x => x.Ball == BallAct.Shot && x.Holder == shot.PlayerId && x.Blocker == e.PlayerId && x.StartDs >= shot.TimeDs);
                    Assert.That(b, Is.Not.Null, $"block by {e.PlayerId} at {e.TimeDs} is staged");
                    Assert.That(b.DefSpots.ContainsKey(e.PlayerId), Is.True, "the blocker steps up to the shooter");
                    Assert.That(Vector2.Distance(b.DefSpots[e.PlayerId], b.From), Is.LessThanOrEqualTo(5.01f), "the block happens just in front of the shooter");

                    IReadOnlyList<Basketball.Unity.PlayerMode.MyScene> scenes = Basketball.Unity.PlayerMode.MyScenes.Find(tl, shot.PlayerId);
                    int at = Basketball.Unity.PlayerMode.MyScenes.At(scenes, shot.TimeDs);
                    Assert.That(at, Is.GreaterThanOrEqualTo(0));
                    Assert.That(scenes.Any(sc => sc.Label.Contains("블록 당함")), Is.True, "being blocked is its own scene");
                    blocks++;
                }
            }
            TestContext.WriteLine($"blocks checked: {blocks}");
            Assert.That(blocks, Is.GreaterThan(0));
        }

        [Test]
        public void FreeThrows_PlayToTheEnd_InMyScenes_AndAndOnesAreNamed()
        {
            int checkedTrips = 0, andOnes = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                PlayScript script = ScriptOf(seed, out ReplayTimeline tl);
                IReadOnlyList<ReplayFrame> frames = tl.Frames;
                foreach (var trip in frames.Where(f => f.Event.Type == GameEventType.FreeThrow).GroupBy(f => (f.TimeDs, f.Event.PlayerId)))
                {
                    int at = trip.Key.TimeDs, shooter = trip.Key.PlayerId;
                    int next = frames.Where(f => f.TimeDs > at).Select(f => f.TimeDs).DefaultIfEmpty(tl.LengthDs).First();
                    List<Beat> shots = script.Beats.Where(b => b.Ball == BallAct.Shot && b.Holder == shooter && b.StartDs >= at && b.StartDs < next).ToList();
                    if (shots.Count == 0) continue;
                    int lastFt = shots.Max(b => b.EndDs);
                    IReadOnlyList<Basketball.Unity.PlayerMode.MyScene> scenes = Basketball.Unity.PlayerMode.MyScenes.Find(tl, shooter);
                    int idx = Basketball.Unity.PlayerMode.MyScenes.At(scenes, at);
                    Assert.That(idx, Is.GreaterThanOrEqualTo(0), "the trip to the line is one of the shooter's scenes");
                    Assert.That(scenes[idx].EndDs, Is.GreaterThanOrEqualTo(lastFt), $"the scene keeps playing until the last free throw ({at})");
                    Assert.That(scenes[idx].Label, Does.Contain("자유투").Or.Contain("앤드원").Or.Contain("파울"));
                    if (frames.Any(f => f.TimeDs == at && f.Event.Type == GameEventType.Shot && f.Event.Made && f.Event.PlayerId == shooter))
                    {
                        Assert.That(scenes[idx].Label, Does.Contain("앤드원"));
                        andOnes++;
                    }
                    checkedTrips++;
                }
            }
            TestContext.WriteLine($"free throw trips {checkedTrips}, and-ones {andOnes}");
            Assert.That(checkedTrips, Is.GreaterThan(10));
        }
    }
}
