using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Data;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using Basketball.Unity.SpatialTrial;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 신규 시뮬 시험 화면: 기록 좌표가 그대로 코트 위치가 되고, 점수·시계가 경기 결과와 맞는다
    public sealed class SpatialTrialTests
    {
        private const float Tolerance = 0.01f;
        private const float RimTolerance = 0.05f;   // 프레임 번호가 커지면 float 커서의 소수 자리가 거칠어진다 (공은 빠르게 날아간다)
        private const ulong GameSeed = 12345;
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private static SpatialPlayback NewPlayback(ulong seed = GameSeed, bool inboundPasses = false)
        {
            DataPack pack = UnityPackLoader.Load(LeaguePacks.Parody);
            League league = LeagueGenerator.Generate(pack, new LeagueOptions(0), 1);
            Team home = league.Teams[0], away = league.Teams[1];
            SpatialRun run = SpatialSimulator.Run(new GameSetup(home, away, seed, inboundPasses: inboundPasses), new SpatialOptions { RecordTrace = true });
            return new SpatialPlayback(run.Result, home, away);
        }

        private SpatialTrialScreen NewScreen(ulong seed = GameSeed)
        {
            _root = new GameObject("SpatialTrial");
            var screen = _root.AddComponent<SpatialTrialScreen>();
            screen.Draw(seed);
            return screen;
        }

        // 2026-11-17 사용자: 연출 보기에 새 기술 장면을. 타이틀에서 연 화면은 판 36 경기로 뽑고, 장면 버튼은 아래 판 안에 네 줄
        [Test]
        public void TitleScenes_IncludeTheRules36Moves_AndFindEachOne()
        {
            SpatialTrialScreen screen = SpatialTrialScreen.OpenFromTitle();
            _root = screen.gameObject;
            Assert.That(screen.LatestRules, Is.True);
            screen.Draw(GameSeed);
            foreach (SceneKind kind in new[] { SceneKind.SideStep, SceneKind.EuroStep, SceneKind.Spin, SceneKind.DropStep, SceneKind.Handoff, SceneKind.Bank })
            {
                UnityEngine.UI.Button b = screen.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(x => x.name == SpatialTrialScreen.ScenePrefix + kind);
                Assert.That(b, Is.Not.Null, $"{kind} 버튼");
                var rt = (RectTransform)b.transform;
                Assert.That(-rt.anchoredPosition.y + rt.rect.height, Is.LessThanOrEqualTo(1074f), $"{kind} 버튼은 아래 판 안");
                Assert.That(screen.JumpTo(kind), Is.True, $"{kind} 장면을 찾는다");
            }
        }

        [Test]
        public void World_PutsTheAttackedHoopOnTheRightForHome_AndStaysContinuousAcrossPossessions()
        {
            Assert.That(Vector2.Distance(SpatialPlayback.World(GameResult.HomeSide, 0, 0), new Vector2(CourtLayout.BasketX, 0f)), Is.LessThan(Tolerance));
            Assert.That(Vector2.Distance(SpatialPlayback.World(GameResult.AwaySide, 0, 0), new Vector2(-CourtLayout.BasketX, 0f)), Is.LessThan(Tolerance));

            // 공격권이 바뀌면 시뮬은 (x, y)를 (-x, 835-y)로 뒤집는다: 코트 위 자리는 그대로여야 한다
            Vector2 before = SpatialPlayback.World(GameResult.HomeSide, 120, 300);
            Vector2 after = SpatialPlayback.World(GameResult.AwaySide, -120, 835 - 300);
            Assert.That(Vector2.Distance(before, after), Is.LessThan(Tolerance));
        }

        [Test]
        public void PlayersAt_AlwaysGivesTenPlayersOnTheFloor_AndMatchesTheRecordOnWholeFrames()
        {
            SpatialPlayback p = NewPlayback();
            var poses = new List<PlayerPose>();
            for (int f = 0; f < p.LastFrame; f += 37)
            {
                p.PlayersAt(f + 1, poses);
                // 앞 열 명이 다음 프레임 코트 위 열 명이다. 그 뒤로는 교체로 기록석에 걸어 나가는 선수가 붙는다 (교체가 없으면 없다)
                Assert.That(poses.Take(10).Select(x => x.Id).Distinct().Count(), Is.EqualTo(10));
                Assert.That(poses.Count, Is.LessThanOrEqualTo(20));
                Assert.That(poses.Select(x => x.Id).Distinct().Count(), Is.EqualTo(poses.Count));
                foreach (PlayerPose pose in poses.Where(x => Vector2.Distance(x.Position, SpatialPlayback.ScorersTable) > Tolerance))
                {
                    Assert.That(Mathf.Abs(pose.Position.x), Is.LessThanOrEqualTo(CourtLayout.HalfLength + Tolerance));
                    Assert.That(Mathf.Abs(pose.Position.y), Is.LessThanOrEqualTo(CourtLayout.HalfWidth + Tolerance));
                }
            }

            p.PlayersAt(p.LastFrame, poses);
            for (int i = 0; i < 10; i++)
            {
                Assert.That(Vector2.Distance(poses[i].Position, p.PlayerAt(p.LastFrame, i / 5, i % 5)), Is.LessThan(Tolerance));
            }
        }

        [Test]
        public void PlayersAt_InterpolatesInAStraightLine()
        {
            SpatialPlayback p = NewPlayback();
            var mid = new List<PlayerPose>();
            var start = new List<PlayerPose>();
            var end = new List<PlayerPose>();
            const int frame = 40;
            p.PlayersAt(frame + 0.5f, mid);
            p.PlayersAt(frame, start);
            p.PlayersAt(frame + 1, end);
            for (int i = 0; i < 10; i++)
            {
                if (start[i].Id != end[i].Id) continue;
                Vector2 expected = (start[i].Position + end[i].Position) / 2f;
                Assert.That(Vector2.Distance(mid[i].Position, expected), Is.LessThan(Tolerance));
            }
        }

        [Test]
        public void BallAt_PassesThroughTheRimOnAMadeShot()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace trace = p.Result.Trace;
            int checkedShots = 0;
            for (int f = 1; f < trace.FrameCount; f++)
            {
                if (trace.BallHolderId(f) == 0) continue;   // 앞 프레임이 공중이어도(공격 리바운드 뒤 바로 넣은 슛) 림을 거친다
                GameEvent[] between = p.Result.Events.Skip(trace.EventCount(f - 1)).Take(trace.EventCount(f) - trace.EventCount(f - 1)).ToArray();
                GameEvent[] attempts = between.Where(e => e.Type == GameEventType.Shot || e.Type == GameEventType.FreeThrow).ToArray();
                if (attempts.Length == 0) continue;
                GameEvent last = attempts[attempts.Length - 1];
                int direction = last.Team == GameResult.HomeSide ? 1 : -1;
                Vector2 atRim = p.BallAt(f - 1 + p.RimAt(f - 1));
                // 들어간 공은 림 가운데, 빗나갔는데 바로 잡힌 공은 잡는 쪽 림 가장자리
                float expected = last.Made ? 0f : CourtLayout.RimRadius;
                Assert.That(Vector2.Distance(atRim, CourtLayout.Basket(direction)), Is.EqualTo(expected).Within(RimTolerance), $"frame {f - 1} (성공 {last.Made})");
                checkedShots++;
            }
            Assert.That(checkedShots, Is.GreaterThan(10));
        }

        [Test]
        public void BallAt_BlockedShot_FliesToWhereItLands_WithoutTouchingTheRim()
        {
            int checkedBlocks = 0;
            for (ulong seed = GameSeed; seed < GameSeed + 5 && checkedBlocks == 0; seed++)
            {
                SpatialPlayback p = NewPlayback(seed);
                SpatialTrace trace = p.Result.Trace;
                for (int f = 1; f + 1 < trace.FrameCount; f++)
                {
                    bool blocked = p.Result.Events.Skip(trace.EventCount(f - 1)).Take(trace.EventCount(f) - trace.EventCount(f - 1)).Any(e => e.Type == GameEventType.Block);
                    if (!blocked || trace.BallHolderId(f) != 0 || trace.BallHolderId(f + 1) != 0) continue;
                    int direction = trace.OffenseSide(f) == GameResult.HomeSide ? 1 : -1;
                    Vector2 landing = SpatialPlayback.World(trace.OffenseSide(f), trace.BallX(f), trace.BallY(f));
                    Assert.That(Vector2.Distance(p.BallAt(f + 1), landing), Is.LessThan(Tolerance));
                    Assert.That(Vector2.Distance(p.BallAt(f - 1 + p.RimAt(f - 1)), CourtLayout.Basket(direction)), Is.GreaterThan(RimTolerance));
                    checkedBlocks++;
                }
            }
            Assert.That(checkedBlocks, Is.GreaterThan(0));
        }

        [Test]
        public void BallAt_IsContinuousAcrossFrames_AndSitsBesideTheDribbler()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            int held = 0;
            for (int f = 1; f < p.LastFrame; f++)
            {
                // 프레임 경계에서 공이 튀지 않는다 (림을 거치는 구간은 림에서 다음 손으로 떨어지므로 뺀다)
                Assert.That(Vector2.Distance(p.BallAt(f - 0.001f), p.BallAt(f)), Is.LessThan(0.5f), $"frame {f}");
                int holder = t.BallHolderId(f);
                if (holder == 0 || !p.HasBall(f + 0.5f)) continue;
                int off = t.OffenseSide(f);
                for (int slot = 0; slot < 5; slot++)
                {
                    if (t.PlayerId(f, off, slot) != holder) continue;
                    float gap = Vector2.Distance(p.BallAt(f), p.PlayerAt(f, off, slot));
                    Assert.That(gap, Is.InRange(0.9f, 1.8f), $"frame {f}");   // 앞 1.1ft·옆 0.7ft에서 튀는 폭만큼
                    held++;
                }
            }
            Assert.That(held, Is.GreaterThan(100));
        }

        [Test]
        public void FindScene_PointsJustBeforeTheEvent()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            foreach ((SceneKind kind, GameEventType type) in new[] { (SceneKind.FastBreak, GameEventType.Shot), (SceneKind.FreeThrow, GameEventType.FreeThrow), (SceneKind.ThreeSeconds, GameEventType.Turnover) })
            {
                int frame = p.FindScene(kind, -1);
                if (frame < 0 && kind == SceneKind.ThreeSeconds) continue;   // 경기당 1번 정도라 이 경기에 없을 수 있다
                Assert.That(frame, Is.GreaterThanOrEqualTo(0), kind.ToString());
                // 장면 앞 2.5초에서 시작하고, 그 뒤 곧 이벤트가 있다
                int end = Mathf.Min(frame + SpatialPlayback.SceneLeadFrames + 1, p.LastFrame);
                bool found = false;
                for (int e = t.EventCount(frame); e < t.EventCount(end) && !found; e++) found = p.Result.Events[e].Type == type;
                Assert.That(found, Is.True, kind.ToString());

                int next = p.FindScene(kind, frame);
                if (kind != SceneKind.ThreeSeconds) Assert.That(next, Is.GreaterThan(frame), "다음 장면은 그 뒤에서 찾는다");   // 3초는 한 경기에 한 번뿐일 수 있다
                else Assert.That(next, Is.EqualTo(-1).Or.GreaterThan(frame));
            }
            Assert.That(p.FindScene(SceneKind.FreeThrow, p.LastFrame), Is.EqualTo(-1));
        }

        [Test]
        public void FindScene_Crossover_IsWhereTheBallChangesHands()
        {
            SpatialPlayback p = NewPlayback();
            int frame = p.FindScene(SceneKind.Crossover, -1);
            Assert.That(frame, Is.GreaterThanOrEqualTo(0));
            // 장면은 페이크 돌파의 꺾는 틱이고, 그 2.5초 안 어느 프레임에서 공의 옆 위치가 반대쪽으로 간다 (0.7ft × 2). 경기 초반이면 앞당겨 시작하므로 범위로 본다
            bool cross = false;
            for (int f = frame; f <= frame + SpatialPlayback.SceneLeadFrames + 1 && f <= p.LastFrame && !cross; f++) cross = p.Result.Trace.HandlerMove(f) == SpatialTrace.MoveCross;
            Assert.That(cross, Is.True);
            float biggest = 0f;
            for (int at = frame; at <= frame + SpatialPlayback.SceneLeadFrames + 1 && at < p.LastFrame; at++)
            {
                if (!p.HasBall(at + 0.5f)) continue;
                Vector2 before = p.BallAt(at) - p.PlayersAtHolder(at), after = p.BallAt(at + 1f) - p.PlayersAtHolder(at + 1f);
                biggest = Mathf.Max(biggest, Vector2.Distance(before, after));   // 손이 바뀌면 공이 몸의 반대쪽으로 간다 (진행 방향에 따라 축이 다르다)
            }
            Assert.That(biggest, Is.GreaterThan(1f));
        }

        [Test]
        public void Dunk_HangsOnTheRim_AndShakesIt_AlleyOop_LobsThePass()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            int dunks = 0, lobs = 0;
            for (int f = 1; f < p.LastFrame && dunks < 10; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = p.Result.Events[e];
                    if (ev.Type != GameEventType.Shot || !ev.Dunk || !ev.Made) continue;
                    dunks++;
                    int dir = ev.Team == GameResult.HomeSide ? 1 : -1;
                    float at = f - 1 + (p.RimAt(f - 1) + SpatialPlayback.HangUntil) / 2f;
                    Assert.That(Vector2.Distance(p.BallAt(at), CourtLayout.Basket(dir)), Is.LessThan(RimTolerance), "매달린 동안 공은 림에");
                    Assert.That(p.LiftAt(ev.PlayerId, at), Is.EqualTo(SpatialPlayback.HangLift).Within(Tolerance));
                    Assert.That(p.RimShakeAt(at, out Vector2 basket, out float scale), Is.True);
                    Assert.That(Vector2.Distance(basket, CourtLayout.Basket(dir)), Is.LessThan(Tolerance));
                    Assert.That(scale, Is.GreaterThanOrEqualTo(1f));
                    Assert.That(p.FrameSeconds(f - 1), Is.EqualTo(SpatialPlayback.DunkFrameSeconds));
                    if (ev.Style != PlayStyle.AlleyOop || f < 2 || !p.IsLob(f - 2)) continue;   // 패스가 몇 틱 전이면 로브 없이 그냥 덩크
                    lobs++;
                    // 앞 프레임의 패스는 림 옆으로 띄워지고, 받는 선수는 받는 순간 뛰어오른다
                    Assert.That(Vector2.Distance(p.BallAt(f - 1), CourtLayout.Basket(dir)), Is.LessThan(SpatialPlayback.LobReach + Tolerance));
                    Assert.That(p.LiftAt(ev.PlayerId, f - 1), Is.InRange(0.5f, 0.95f), "받을 때 오르는 중이고 꽂을 때 꼭대기");
                    Assert.That(p.LiftAt(ev.PlayerId, f - 1 + p.RimAt(f - 1)), Is.EqualTo(1f).Within(Tolerance));
                    Assert.That(p.BallScaleAt(f - 1.5f), Is.GreaterThan(1.3f));
                }
            }
            Assert.That(dunks, Is.GreaterThan(0));
        }

        [Test]
        public void JumpTo_FindsADunk_AndAPutback()
        {
            SpatialTrialScreen screen = NewScreen();
            Assert.That(screen.JumpTo(SceneKind.Dunk), Is.True);
            Assert.That(screen.JumpTo(SceneKind.Putback), Is.True);
            Assert.That(screen.JumpTo(SceneKind.StepBack), Is.True);
            Assert.That(screen.JumpTo(SceneKind.Fadeaway), Is.True);
            Assert.That(screen.JumpTo(SceneKind.PaceChange), Is.True);
            Assert.That(screen.JumpTo(SceneKind.LeadPass), Is.True);
            Assert.That(screen.JumpTo(SceneKind.JumpBall), Is.True);
        }

        [Test]
        public void PlaySeconds_SumsTheFrameLengths()
        {
            SpatialPlayback p = NewPlayback();
            Assert.That(p.PlaySeconds(0f, 1f), Is.EqualTo(SpatialPlayback.TipFrameSeconds).Within(Tolerance));
            Assert.That(p.PlaySeconds(0.5f, 2.5f), Is.EqualTo(SpatialPlayback.TipFrameSeconds / 2f + p.FrameSeconds(1) + p.FrameSeconds(2) / 2f).Within(Tolerance));
            Assert.That(p.PlaySeconds(3f, 3f), Is.EqualTo(0f));
        }

        [Test]
        public void JumpBall_OpensTheGame_AtTheCentreCircle()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            Assert.That(p.IsTip(0), Is.True);
            Assert.That(p.FrameSeconds(0), Is.EqualTo(SpatialPlayback.TipFrameSeconds));
            var poses = new List<PlayerPose>();
            // 모인 뒤: 뛰는 두 선수는 중심 양쪽 1.5ft, 나머지는 제 진영 쪽. 공은 중심에서 올라간다
            float gathered = SpatialPlayback.TipGather + 0.05f;
            p.PlayersAt(gathered, poses);
            int homeJumper = p.TipJumper(1, GameResult.HomeSide), awayJumper = p.TipJumper(1, GameResult.AwaySide);
            Assert.That(homeJumper, Is.Not.EqualTo(awayJumper));
            foreach (PlayerPose pose in poses)
            {
                bool jumper = pose.Id == homeJumper || pose.Id == awayJumper;
                if (jumper) Assert.That(pose.Position.magnitude, Is.EqualTo(SpatialPlayback.TipJumperGap).Within(Tolerance));
                else Assert.That(pose.Position.magnitude, Is.EqualTo(SpatialPlayback.TipCircleRadius).Within(Tolerance));   // 서클 둘레
            }
            // 양 팀이 둘레에 번갈아 선다: 이웃한 두 자리는 다른 팀
            var ring = poses.Where(x => x.Id != homeJumper && x.Id != awayJumper).OrderBy(x => Mathf.Atan2(x.Position.y, x.Position.x)).ToList();
            Assert.That(ring.Count, Is.EqualTo(8));
            for (int i = 0; i < ring.Count; i++)
            {
                bool home = p.HomeTeam.Roster.Any(r => r.Id == ring[i].Id), nextHome = p.HomeTeam.Roster.Any(r => r.Id == ring[(i + 1) % ring.Count].Id);
                Assert.That(home, Is.Not.EqualTo(nextHome), "둘레에 양 팀이 번갈아 선다");
            }
            Assert.That(p.BallAt(gathered).magnitude, Is.LessThan(Tolerance));
            Assert.That(p.BallScaleAt(SpatialPlayback.TipToss + (1f - SpatialPlayback.TipToss) / 2f), Is.GreaterThan(1.3f));
            Assert.That(p.LiftAt(homeJumper, SpatialPlayback.TipJumpAt), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(p.LiftAt(awayJumper, SpatialPlayback.TipJumpAt), Is.EqualTo(1f).Within(Tolerance));
            // 끝나면 기록된 자리로, 공은 서클 옆에서 받는 선수에게 (멀리 날아가지 않는다)
            // 쳐낸 공은 첫 프레임의 공 가진 선수(서클 둘레 선수)에게 간다. 그가 바로 패스했어도 먼저 받는다
            int catcher = t.BallHolderId(0);
            bool passedAtOnce = p.Result.Events.Take(t.EventCount(0)).Any(e => e.Type == GameEventType.Pass);   // 첫 틱에 바로 돌렸으면 프레임 0의 공은 받은 선수에게 있다
            if (!passedAtOnce) Assert.That(catcher, Is.Not.EqualTo(homeJumper).And.Not.EqualTo(awayJumper), "뛴 선수는 못 받는다");
            p.PlayersAt(SpatialPlayback.TipPassAt, poses);
            Assert.That(Vector2.Distance(p.BallAt(SpatialPlayback.TipPassAt), poses.First(x => x.Id == catcher).Position), Is.LessThan(2f));
            Assert.That(p.BallAt(SpatialPlayback.TipPassAt).magnitude, Is.LessThan(20f));   // 받은 선수가 첫 틱에 몰고 나갈 수 있어 20ft까지 본다
            p.PlayersAt(1f, poses);
            for (int i = 0; i < 10; i++) Assert.That(Vector2.Distance(poses[i].Position, p.PlayerAt(1, i / 5, i % 5)), Is.LessThan(Tolerance));
            Assert.That(Vector2.Distance(p.BallAt(0.999f), p.BallAt(1f)), Is.LessThan(0.5f));
        }

        [Test]
        public void Dunker_RunsToTheRim_WithTheBall_AlleyOopReceiver_CatchesBesideTheRim()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            var poses = new List<PlayerPose>();
            int dunks = 0, lobs = 0;
            for (int f = 1; f < p.LastFrame && dunks < 12; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = p.Result.Events[e];
                    if (ev.Type != GameEventType.Shot || !ev.Dunk || !ev.Made) continue;
                    dunks++;
                    Vector2 rim = CourtLayout.Basket(ev.Team == GameResult.HomeSide ? 1 : -1);
                    float takeoff = f - 1 + p.RimAt(f - 1) - 0.001f;
                    p.PlayersAt(takeoff, poses);
                    if (poses.All(x => x.Id != ev.PlayerId)) continue;   // 같은 프레임에 교체돼 나간 덩커는 볼 수 없다
                    Vector2 dunker = PoseOf(p, ev.PlayerId, takeoff, poses);
                    Assert.That(Vector2.Distance(dunker, rim), Is.EqualTo(SpatialPlayback.DunkReach).Within(0.1f), "뛰는 자리는 림 앞 2.2ft");
                    Assert.That(Vector2.Distance(p.BallAt(takeoff), rim), Is.LessThan(0.1f), "그 순간 공은 림에");
                    float mid = f - 1 + p.RimAt(f - 1) / 2f;
                    Assert.That(Vector2.Distance(p.BallAt(mid), PoseOf(p, ev.PlayerId, mid, poses)), Is.LessThan(SpatialPlayback.DunkReach), "달려드는 동안 공은 손 근처에");
                    if (ev.Style != PlayStyle.AlleyOop || f < 2 || !p.IsLob(f - 2)) continue;
                    lobs++;
                    Vector2 catchAt = PoseOf(p, ev.PlayerId, f - 1, poses);
                    Assert.That(Vector2.Distance(catchAt, rim), Is.EqualTo(SpatialPlayback.LobReach).Within(0.1f), "받는 선수는 림 옆에서 공중에");
                    Assert.That(Vector2.Distance(p.BallAt(f - 1), catchAt), Is.LessThan(0.1f), "공을 거기서 잡는다");
                }
            }
            Assert.That(dunks, Is.GreaterThan(0));
        }

        [Test]
        public void LeadPass_BallAndReceiverArriveTogether()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            int leads = 0, runs = 0;
            var poses = new List<PlayerPose>();
            for (int f = 0; f < p.LastFrame && leads < 10; f++)
            {
                if (!p.IsLead(f)) continue;
                leads++;
                Assert.That(p.FrameSeconds(f), Is.InRange(SpatialPlayback.SecondsPerFrame, SpatialPlayback.LeadFrameSeconds), "달려 들어가는 빠르기 그대로 (느리게 늘리지 않는다)");
                int receiver = t.BallHolderId(f + 1);
                p.PlayersAt(f, poses);
                if (poses.All(x => x.Id != receiver)) continue;
                Vector2 start = poses.First(x => x.Id == receiver).Position;
                p.PlayersAt(f + 1f, poses);
                Vector2 caught = poses.First(x => x.Id == receiver).Position;
                if (Vector2.Distance(start, caught) < 1f) continue;   // 이미 그 자리에 있던 동료
                runs++;
                // 공이 닿기 전에는 동료가 아직 그 자리에 없고, 공도 그 자리에 먼저 가 있지 않다
                Vector2 spot = p.BallAt(f + 1f);
                p.PlayersAt(f + 0.6f, poses);
                Vector2 runner = poses.First(x => x.Id == receiver).Position;
                Assert.That(Vector2.Distance(runner, caught), Is.GreaterThan(0.1f), "동료는 아직 뛰는 중");
                Assert.That(Vector2.Distance(p.BallAt(f + 0.6f), spot), Is.GreaterThan(0.1f), "공도 아직 날아가는 중");
                p.PlayersAt(f + 0.999f, poses);
                Assert.That(Vector2.Distance(p.BallAt(f + 0.999f), poses.First(x => x.Id == receiver).Position), Is.LessThan(2.5f), "같은 순간에 닿는다");
            }
            Assert.That(leads, Is.GreaterThan(0));
            Assert.That(runs, Is.GreaterThan(0));
        }

        // 연출 보기: 새 장면(레이업·리바운드·교체)을 찾아 그 2.5초 전으로 간다
        [Test]
        public void Scenes_LayupReboundAndSubstitution_AreFound()
        {
            SpatialPlayback p = NewPlayback();
            foreach (SceneKind kind in new[] { SceneKind.Layup, SceneKind.Rebound, SceneKind.Substitution })
            {
                int start = p.FindScene(kind, -1);
                Assert.That(start, Is.GreaterThanOrEqualTo(0), $"{kind} is in the game");
                Assert.That(p.FindScene(kind, start), Is.Not.EqualTo(start), $"{kind}: the next one is later");
            }
        }

        // 레이업: 도약 자리로 달려가 뛰고(꼭대기에서 놓는다), 골대 앞으로 날아 내려선다. 공은 점프슛보다 높이 뜬다. 점프력이 높으면 더 멀리서 뛴다
        [Test]
        public void Layup_RunsToTakeOff_LeapsTowardTheRim_AndTheBallFloatsHigherThanAJumpShot()
        {
            SpatialPlayback p = NewPlayback();
            var poses = new List<PlayerPose>();
            int layups = 0;
            for (int leg = 0; leg < p.LastFrame; leg++)
            {
                if (!p.IsLayup(leg)) continue;
                int e = Enumerable.Range(0, p.EventCount).First(i => p.EventLeg(i) == leg && p.Result.Events[i].Type == GameEventType.Shot);
                GameEvent shot = p.Result.Events[e];
                Vector2 rim = CourtLayout.Basket(shot.Team == GameResult.HomeSide ? 1 : -1);
                Vector2 PoseAt(float tt)
                {
                    p.PlayersAt(leg + tt, poses);
                    return poses.First(x => x.Id == shot.PlayerId).Position;
                }
                float startDist = Vector2.Distance(PoseAt(0f), rim);
                float takeoff = p.LayupTakeoffDistance(shot.PlayerId, startDist);
                Vector2 takeoffAt = PoseAt(SpatialPlayback.LayupTakeoffAt), landAt = PoseAt(SpatialPlayback.LayupLandAt);
                Assert.That(Vector2.Distance(takeoffAt, rim), Is.EqualTo(takeoff).Within(0.05f), $"frame {leg}: takes off from its spot");
                Assert.That(takeoff, Is.LessThanOrEqualTo(startDist + 0.01f), "never steps back away from the rim before the leap");
                Assert.That(Vector2.Distance(takeoffAt, landAt), Is.GreaterThan(takeoff + 0.9f), "glides past the rim, not a jump in place");
                Assert.That(Vector2.Dot(landAt - takeoffAt, rim - takeoffAt), Is.GreaterThan(0f), "toward the rim");
                // 받은 순간부터 내려설 때까지 골대 쪽으로 멈추지 않고 간다 (뒤로 물러나거나 제자리에 서 있지 않는다)
                float last = startDist;
                Vector2 was = PoseAt(0f);
                for (float tt = 0.05f; tt <= SpatialPlayback.LayupTakeoffAt; tt += 0.05f)
                {
                    float d = Vector2.Distance(PoseAt(tt), rim);
                    Assert.That(d, Is.LessThanOrEqualTo(last + 0.01f), $"frame {leg}: no step back at {tt:0.00}");
                    last = d;
                }
                for (float tt = 0.05f; tt <= SpatialPlayback.LayupLandAt; tt += 0.05f)
                {
                    Vector2 now = PoseAt(tt);
                    Assert.That(Vector2.Distance(now, was), Is.GreaterThan(0.05f), $"frame {leg}: keeps moving at {tt:0.00}");
                    was = now;
                }
                Assert.That(p.LiftAt(shot.PlayerId, leg + SpatialPlayback.LayupReleaseAt), Is.EqualTo(1f).Within(0.01f), "lets go at the top");
                Assert.That(p.LiftAt(shot.PlayerId, leg + 0.1f), Is.EqualTo(0f), "still running before the take-off");
                float peakFlight = (SpatialPlayback.LayupReleaseAt + SpatialPlayback.ShotRimAt) / 2f;
                Assert.That(p.BallScaleAt(leg + peakFlight), Is.GreaterThan(1.7f + 0.01f), "the ball floats higher than a jump shot (1.7)");
                layups++;
            }
            TestContext.WriteLine($"{layups} layups");
            Assert.That(layups, Is.GreaterThan(5));

            // 점프력이 높을수록 도약 자리가 멀다
            Team home = p.HomeTeam;
            Player low = home.Roster.OrderBy(x => x.Ratings[RatingId.Jump]).First(), high = home.Roster.OrderBy(x => x.Ratings[RatingId.Jump]).Last();
            if (high.Ratings[RatingId.Jump] > low.Ratings[RatingId.Jump] + 5) Assert.That(p.LayupTakeoffFeet(high.Id), Is.GreaterThan(p.LayupTakeoffFeet(low.Id)));
        }

        [Test]
        public void MissedShot_HitsTheRimEdgeTowardTheRebound_AndTheReboundersJumpTogether()
        {
            SpatialPlayback p = NewPlayback();
            int edges = 0, contested = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                GameEvent ev = p.Result.Events[e];
                if (ev.Type != GameEventType.Shot || ev.Made || !p.IsReleaseLeg(p.EventLeg(e))) continue;
                if (e + 1 >= p.EventCount || p.Result.Events[e + 1].Type == GameEventType.Block) continue;
                int leg = p.EventLeg(e);
                Vector2 rim = CourtLayout.Basket(ev.Team == GameResult.HomeSide ? 1 : -1);
                Vector2 hit = p.BallAt(leg + p.RimAt(leg));
                Vector2 after = p.BallAt(leg + 1f);   // 그 프레임 끝: 림 밖으로 튀어 나간 공
                if (Vector2.Distance(after, rim) < 0.01f) continue;
                Assert.That(Vector2.Distance(hit, rim), Is.EqualTo(CourtLayout.RimRadius).Within(0.05f), $"frame {leg}: 림 가장자리");
                Assert.That(Vector2.Dot((hit - rim).normalized, (after - rim).normalized), Is.GreaterThan(0.99f), $"frame {leg}: 맞은 쪽으로 튄다");
                // 림에 맞은 뒤 떨어질 곳까지 끊기지 않고 이어 간다: 림 옆에 머물다 갑자기 날아가지 않는다
                float c0 = leg + p.RimAt(leg);
                Vector2 prev = p.BallAt(c0);
                // 바로 움직이기 시작한다 (첫 0.1프레임에 갈 길의 5% 넘게: 떨어질 곳이 림 바로 옆이면 조금만 간다)
                float travel = Vector2.Distance(hit, p.BallAt(leg + 2f));
                Assert.That(Vector2.Distance(p.BallAt(c0 + 0.1f), hit), Is.GreaterThan(travel * 0.05f), $"frame {leg}: starts moving off the rim right away");
                for (float c = c0 + 0.02f; c < leg + 2f; c += 0.02f)
                {
                    Vector2 b = p.BallAt(c);
                    Assert.That(Vector2.Distance(b, prev), Is.LessThan(1.5f), $"frame {leg} at {c:0.00}: no sudden jump");
                    prev = b;
                }
                edges++;
            }
            for (int e = 0; e < p.EventCount; e++)
            {
                GameEvent ev = p.Result.Events[e];
                if (ev.Type != GameEventType.Rebound) continue;
                float at = p.EventAt(e);
                Assert.That(p.LiftAt(ev.PlayerId, at), Is.EqualTo(1f).Within(0.01f), "잡는 선수는 잡는 순간 꼭대기");
                int leg = p.EventLeg(e);
                var poses = new List<PlayerPose>();
                p.PlayersAt(leg + 1f, poses);
                if (poses.Any(x => x.Id != ev.PlayerId && p.LiftAt(x.Id, at) > 0.3f)) contested++;
            }
            TestContext.WriteLine($"rim edges {edges}, contested rebounds {contested}");
            Assert.That(edges, Is.GreaterThan(5));
            Assert.That(contested, Is.GreaterThan(5), "떨어질 곳 가까운 선수도 함께 뛴다");
        }

        // 리바운드 자리 읽기: 잡을 선수는 공이 내려오기 전에 떨어질 곳에 가서 서 있다가 제자리에서 뛰어 잡는다 (멀리서 달려와 낚아채지 않는다)
        [Test]
        public void Rebounder_SettlesUnderTheBall_ThenJumpsInPlace()
        {
            SpatialPlayback p = NewPlayback();
            var poses = new List<PlayerPose>();
            Vector2 PoseOf(int id, float cursor)
            {
                p.PlayersAt(cursor, poses);
                return poses.First(x => x.Id == id).Position;
            }

            int checkedCount = 0;
            for (int e = 0; e < p.EventCount; e++)
            {
                GameEvent ev = p.Result.Events[e];
                if (ev.Type != GameEventType.Rebound) continue;
                float at = p.EventAt(e);
                int leg = p.EventLeg(e);
                if (at - leg < 0.85f) continue;   // 떠 있는 공을 잡는 리바운드만 (바로 잡은 공·뒤이은 일이 있는 프레임은 예전대로)
                Vector2 settled = PoseOf(ev.PlayerId, at - 0.3f), jumping = PoseOf(ev.PlayerId, at - 0.02f);
                Assert.That(Vector2.Distance(settled, jumping), Is.LessThan(0.05f), $"event {e}: stands still before the catch");
                Assert.That(Vector2.Distance(jumping, p.BallAt(at)), Is.LessThan(1.5f), $"event {e}: catches the ball where it comes down");
                checkedCount++;
            }
            TestContext.WriteLine($"rebounds checked {checkedCount}");
            Assert.That(checkedCount, Is.GreaterThan(5));
        }

        [Test]
        public void Shot_FlightTimeDependsOnDistanceOnly_MadeOrMissed()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            var poses = new List<PlayerPose>();
            int made = 0, missed = 0;
            for (int f = 1; f <= p.LastFrame; f++)
            {
                int leg = f - 1;
                if (!p.IsReleaseLeg(leg) || p.IsLayup(leg)) continue;   // 레이업은 달려가 뛰는 시간이 따로 있다 (Layup_* 테스트)
                GameEvent[] shots = p.Result.Events.Skip(t.EventCount(leg)).Take(t.EventCount(f) - t.EventCount(leg)).Where(x => x.Type == GameEventType.Shot).ToArray();
                if (shots.Length == 0) continue;
                GameEvent ev = shots[0];
                Vector2 rim = CourtLayout.Basket(ev.Team == GameResult.HomeSide ? 1 : -1);
                p.PlayersAt(leg, poses);
                if (poses.All(x => x.Id != ev.PlayerId)) continue;
                float feet = Vector2.Distance(poses.First(x => x.Id == ev.PlayerId).Position, rim);   // 슈터가 선 자리에서 (받자마자 쏜 슛은 공을 넣은 선수 자리가 아니다)
                Assert.That(p.RimAt(leg), Is.EqualTo(SpatialPlayback.ShotRimAt), "들어가든 안 들어가든 같은 시점");
                float flight = (p.RimAt(leg) - SpatialPlayback.ShotReleaseAt) * p.FrameSeconds(leg);
                Assert.That(flight, Is.EqualTo(Mathf.Max(SpatialPlayback.ShotFlightSeconds(feet),
                    SpatialPlayback.SecondsPerFrame * (SpatialPlayback.ShotRimAt - SpatialPlayback.ShotReleaseAt))).Within(0.03f), $"{feet:0.0}ft 슛 (성공 {ev.Made})");
                float atRim = Vector2.Distance(p.BallAt(leg + p.RimAt(leg)), rim);
                if (ev.Made)
                {
                    Assert.That(atRim, Is.LessThan(RimTolerance), $"frame {leg}: 들어간 공은 그 시점에 림 가운데에 있다");
                    made++;
                    continue;
                }
                // 빗나간 공은 림 가운데가 아니라 떨어질 곳 쪽 림 가장자리에 맞는다
                Assert.That(atRim, Is.LessThan(CourtLayout.RimRadius + RimTolerance), $"frame {leg}: 빗나간 공은 그 시점에 림에 닿는다");
                Assert.That(p.Cues.Any(c => c.Kind == PlayCueKind.Rim && Mathf.Abs(c.At - (leg + p.RimAt(leg))) < Tolerance), $"frame {leg}: 림 소리는 공이 닿을 때");
                missed++;
            }
            Assert.That(made, Is.GreaterThan(5));
            Assert.That(missed, Is.GreaterThan(5));
        }

        // 인바운드를 받자마자 쏜 슛 (같은 프레임 사이에 패스와 슛): 공이 라인 밖에서 바로 날아가지 않고 먼저 슈터 손에 갔다가 거기서 뜬다
        [Test]
        public void CatchAndShoot_InTheSameFrame_BallReachesTheShooterBeforeTheShot()
        {
            int checkedShots = 0;
            var poses = new List<PlayerPose>();
            for (ulong seed = GameSeed; seed < GameSeed + 6; seed++)
            {
                SpatialPlayback p = NewPlayback(seed, inboundPasses: true);
                SpatialTrace t = p.Result.Trace;
                for (int f = 1; f <= p.LastFrame; f++)
                {
                    int leg = f - 1;
                    if (!p.IsReleaseLeg(leg)) continue;
                    GameEvent[] between = p.Result.Events.Skip(t.EventCount(leg)).Take(t.EventCount(f) - t.EventCount(leg)).ToArray();
                    GameEvent[] shots = between.Where(x => x.Type == GameEventType.Shot).ToArray();
                    if (shots.Length == 0 || !between.Any(x => x.Type == GameEventType.Pass && x.OtherId == shots[0].PlayerId)) continue;
                    int holder = t.BallHolderId(leg), shooter = shots[0].PlayerId;
                    if (holder == 0 || holder == shooter) continue;
                    p.PlayersAt(leg + p.ReleaseAt(leg), poses);
                    if (poses.All(x => x.Id != shooter)) continue;
                    Vector2 hand = poses.First(x => x.Id == shooter).Position;
                    Assert.That(Vector2.Distance(p.BallAt(leg + p.ReleaseAt(leg)), hand), Is.LessThan(2.5f), $"frame {leg}: 놓는 순간 공은 슈터 손에");
                    p.PlayersAt(leg, poses);
                    Vector2 passer = poses.First(x => x.Id == holder).Position;
                    Assert.That(Vector2.Distance(p.BallAt(leg + 0.01f), passer), Is.LessThan(3f), $"frame {leg}: 처음에는 넣는 선수 손에");
                    checkedShots++;
                }
            }
            Assert.That(checkedShots, Is.GreaterThan(0));
        }

        [Test]
        public void Fadeaway_ShooterDriftsAwayFromTheRim_AndReleasesLate()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            var poses = new List<PlayerPose>();
            int fades = 0;
            for (int f = 1; f < p.LastFrame && fades < 10; f++)
            {
                if (!p.IsFade(f - 1)) continue;
                var inFrame = p.Result.Events.Skip(t.EventCount(f - 1)).Take(t.EventCount(f) - t.EventCount(f - 1)).Where(x => x.Type == GameEventType.Shot && x.Style == PlayStyle.Fadeaway).ToList();
                if (inFrame.Count == 0) continue;   // 경기 첫 프레임의 슛은 프레임 0에 묶인다
                GameEvent ev = inFrame[0];
                p.PlayersAt(f - 1, poses);
                if (poses.All(x => x.Id != ev.PlayerId)) continue;   // 같은 프레임에 교체돼 나간 슈터
                fades++;
                Vector2 rim = CourtLayout.Basket(ev.Team == GameResult.HomeSide ? 1 : -1);
                float release = f - 1 + SpatialPlayback.FadeReleaseAt;
                float before = Vector2.Distance(PoseOf(p, ev.PlayerId, f - 1, poses), rim), at = Vector2.Distance(PoseOf(p, ev.PlayerId, release, poses), rim);
                Assert.That(at - before, Is.EqualTo(SpatialPlayback.FadeDrift).Within(0.1f), "놓을 때까지 2ft 뒤로");
                Assert.That(p.LiftAt(ev.PlayerId, release), Is.EqualTo(1f).Within(Tolerance));
                float half = f - 1 + SpatialPlayback.FadeReleaseAt / 2f;
                Assert.That(Vector2.Distance(p.BallAt(half), PoseOf(p, ev.PlayerId, half, poses)), Is.LessThan(2f), "놓기 전에는 손에");
                Assert.That(p.RimAt(f - 1), Is.EqualTo(SpatialPlayback.FadeRimAt));
                float flight = (SpatialPlayback.FadeRimAt - SpatialPlayback.FadeReleaseAt) * p.FrameSeconds(f - 1);
                Assert.That(flight, Is.EqualTo(SpatialPlayback.ShotFlightSeconds(Vector2.Distance(p.BallAt(f - 1), rim))).Within(0.03f), "비행 시간은 거리로 정한다");
                Assert.That(Vector2.Distance(p.BallAt(f - 1 + p.RimAt(f - 1)), rim), Is.LessThan(RimTolerance), "빗나가도 같은 시점에 림에 닿는다");
            }
            Assert.That(fades, Is.GreaterThan(0));
        }

        [Test]
        public void StepBack_KeepsTheBallInFront_WhileBackingUp()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            int steps = 0;
            for (int f = 1; f <= p.LastFrame && steps < 10; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveStepBack) continue;
                steps++;
                int dir = t.OffenseSide(f - 1) == GameResult.HomeSide ? 1 : -1;
                Assert.That(Vector2.Dot(p.ForwardAt(f - 1), new Vector2(dir, 0f)), Is.GreaterThan(0.99f), $"frame {f - 1}: 뒤로 빠지며 골대를 본다");
            }
            Assert.That(steps, Is.GreaterThan(0));
        }

        [Test]
        public void Dribble_LeadsTheMovement_NotAlwaysTheHoop()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            int moving = 0, sideways = 0;
            for (int f = 1; f < p.LastFrame; f++)
            {
                int holder = t.BallHolderId(f);
                if (holder == 0 || !p.HasBall(f + 0.5f) || p.IsTip(f)) continue;
                int off = t.OffenseSide(f);
                int slot = -1;
                for (int s = 0; s < 5; s++) if (t.PlayerId(f, off, s) == holder) slot = s;
                if (slot < 0) continue;
                Vector2 forward = p.ForwardAt(f);
                Vector2 offset = p.BallAt(f) - p.PlayerAt(f, off, slot);
                Assert.That(Vector2.Dot(offset.normalized, forward), Is.GreaterThan(0.6f), $"frame {f}: 공은 가는 쪽 앞에");
                moving++;
                if (Mathf.Abs(forward.y) > 0.7f) sideways++;   // 옆으로 가는 동안은 공도 옆에
            }
            Assert.That(moving, Is.GreaterThan(100));
            Assert.That(sideways, Is.GreaterThan(0));
        }

        private static Vector2 PoseOf(SpatialPlayback p, int id, float cursor, List<PlayerPose> poses)
        {
            p.PlayersAt(cursor, poses);
            return poses.First(x => x.Id == id).Position;
        }

        [Test]
        public void JumpTo_FindsAChaseBlock_RedrawingIfNeeded()
        {
            SpatialTrialScreen screen = NewScreen();
            Assert.That(screen.JumpTo(SceneKind.ChaseBlock), Is.True);
            int frame = Mathf.FloorToInt(screen.Cursor);
            SpatialPlayback p = screen.Playback;
            int end = Mathf.Min(frame + SpatialPlayback.SceneLeadFrames + 1, p.LastFrame);
            bool found = false;
            for (int e = p.Result.Trace.EventCount(frame); e < p.Result.Trace.EventCount(end) && !found; e++) found = p.Result.Events[e].Style == PlayStyle.ChaseBlock;
            Assert.That(found, Is.True);
            Assert.That(screen.Playing, Is.True);
        }

        [Test]
        public void Screen_DrawsTheBakedCourtLines_WithTheNoChargeArc()
        {
            SpatialTrialScreen screen = NewScreen();
            int quarters = screen.GetComponentsInChildren<SpriteRenderer>(true).Count(s => s.sprite == CourtLines.Sprite);
            Assert.That(quarters, Is.EqualTo(4), "the baked court lines");
            int accent = screen.GetComponentsInChildren<SpriteRenderer>(true).Count(s => s.sprite == CourtLines.AccentSprite);
            Assert.That(accent, Is.EqualTo(4), "the no-charge arc is baked into the accent (home secondary color) lines");
        }

        [Test]
        public void Score_EndsOnTheResult_AndNeverDrops()
        {
            SpatialPlayback p = NewPlayback();
            for (int f = 1; f < p.FrameCount; f++)
            {
                Assert.That(p.HomeScore(f), Is.GreaterThanOrEqualTo(p.HomeScore(f - 1)));
                Assert.That(p.AwayScore(f), Is.GreaterThanOrEqualTo(p.AwayScore(f - 1)));
            }
            Assert.That(p.HomeScore(p.LastFrame), Is.EqualTo(p.Result.HomeScore));
            Assert.That(p.AwayScore(p.LastFrame), Is.EqualTo(p.Result.AwayScore));
        }

        [Test]
        public void Clock_RunsDownInsideEachQuarter()
        {
            SpatialPlayback p = NewPlayback();
            Assert.That(p.Period(0), Is.EqualTo(1));
            Assert.That(p.ClockDs(0), Is.InRange(7100, 7200));
            for (int f = 1; f < p.FrameCount; f++)
            {
                Assert.That(p.Period(f), Is.GreaterThanOrEqualTo(p.Period(f - 1)));
                if (p.Period(f) == p.Period(f - 1)) Assert.That(p.ClockDs(f), Is.LessThanOrEqualTo(p.ClockDs(f - 1)));
            }
            Assert.That(p.Period(p.LastFrame), Is.EqualTo(p.Result.Periods));
        }

        [Test]
        public void FeedAt_LeavesOutPasses_AndReadsInKorean()
        {
            SpatialPlayback p = NewPlayback();
            string[] lines = p.FeedAt(p.LastFrame, 5000).ToArray();

            Assert.That(lines.Count(l => l.Contains("리바운드")), Is.EqualTo(p.Result.Events.Count(e => e.Type == GameEventType.Rebound)));
            Assert.That(lines.Any(l => l.Contains("패스")), Is.False);
            Assert.That(p.FeedAt(p.LastFrame, 4).Count(), Is.EqualTo(4));
        }

        [Test]
        public void Cues_GiveEachShotOneLandingSound_InTimeOrder()
        {
            SpatialPlayback p = NewPlayback();
            int shots = p.Result.Events.Count(e => e.Type == GameEventType.Shot);
            int landings = p.Cues.Count(c => c.Kind is PlayCueKind.SwishNear or PlayCueKind.SwishFar or PlayCueKind.Rim or PlayCueKind.Dunk or PlayCueKind.Block);

            Assert.That(shots, Is.GreaterThan(0));
            Assert.That(landings, Is.EqualTo(shots));
            Assert.That(p.Cues.Count(c => c.Kind == PlayCueKind.Buzzer), Is.EqualTo(p.Result.Events.Count(e => e.Type == GameEventType.PeriodEnd)));
            Assert.That(p.Cues.Count(c => c.Kind is PlayCueKind.FreeThrowMade or PlayCueKind.FreeThrowMissed), Is.EqualTo(p.Result.Events.Count(e => e.Type == GameEventType.FreeThrow)));
            for (int i = 1; i < p.Cues.Count; i++) Assert.That(p.Cues[i].At, Is.GreaterThanOrEqualTo(p.Cues[i - 1].At));
        }

        [Test]
        public void Shooter_JumpsWhenReleasing_AndTheBallGrowsInFlight_MoreThanOnAPass()
        {
            SpatialPlayback p = NewPlayback();
            SpatialTrace t = p.Result.Trace;
            int checkedShots = 0, checkedPasses = 0;
            for (int f = 1; f < p.LastFrame && (checkedShots < 20 || checkedPasses < 20); f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = p.Result.Events[e];
                    if (ev.Type != GameEventType.Shot) continue;
                    bool dunk = ev.Dunk && ev.Made;   // 덩크는 림에 꽂는 시점이 점프의 꼭대기고, 그 순간부터는 매달린 높이로 바뀐다
                    // 페이더어웨이는 뒤로 뜬 뒤에, 보통 슛은 공을 잡고 모았다가(ShotReleaseAt) 놓는다
                    bool gathers = p.IsReleaseLeg(f - 1);
                    float release = dunk ? f - 1 + p.RimAt(f - 1) - 0.001f : p.IsFade(f - 1) ? f - 1 + SpatialPlayback.FadeReleaseAt
                        : gathers ? f - 1 + p.ReleaseAt(f - 1) : f - 1;
                    Assert.That(p.LiftAt(ev.PlayerId, release), Is.EqualTo(1f).Within(Tolerance));
                    float midFlight = gathers ? (p.ReleaseAt(f - 1) + p.RimAt(f - 1)) / 2f : p.RimAt(f - 1) / 2f;
                    if (!dunk) Assert.That(p.BallScaleAt(f - 1 + midFlight), Is.GreaterThan(1.3f));
                    checkedShots++;
                }
                bool onlyPass = t.EventCount(f) - t.EventCount(f - 1) == 1 && p.Result.Events[t.EventCount(f - 1)].Type == GameEventType.Pass;
                if (!onlyPass || p.IsLob(f - 1) || p.IsLead(f - 1)) continue;   // 앨리웁 로브는 슛처럼 높이 뜨고, 리드 패스도 조금 더 뜬다
                float scale = p.BallScaleAt(f - 1 + 0.5f);
                Assert.That(scale, Is.GreaterThan(1.1f));
                Assert.That(scale, Is.LessThan(1.31f));
                checkedPasses++;
            }
            Assert.That(checkedShots, Is.GreaterThan(0));
            Assert.That(checkedPasses, Is.GreaterThan(0));
        }

        [Test]
        public void Lift_IsZero_ForAPlayerWhoNeverJumps()
        {
            SpatialPlayback p = NewPlayback();
            Assert.That(p.LiftAt(-1, 10f), Is.EqualTo(0f));
        }

        [Test]
        public void Sound_PlaysAsTheCursorPasses_AndStaysQuietWhenSkipping()
        {
            bool wasOn = SoundSettings.On;
            SoundSettings.On = true;
            try
            {
                SpatialTrialScreen screen = NewScreen();
                float firstCue = screen.Playback.Cues[0].At;
                while (screen.Cursor <= firstCue + 1f) screen.Step(0.05f);
                Assert.That(screen.Sound.Played, Is.GreaterThan(0));

                int played = screen.Sound.Played;
                screen.SeekToEnd();
                Assert.That(screen.Sound.Played, Is.EqualTo(played));
            }
            finally
            {
                SoundSettings.On = wasOn;
            }
        }

        [Test]
        public void SoundButton_MutesTheGameSounds()
        {
            bool wasOn = SoundSettings.On;
            SoundSettings.On = true;
            try
            {
                SpatialTrialScreen screen = NewScreen();
                screen.ToggleSound();
                for (int i = 0; i < 400; i++) screen.Step(0.05f);
                Assert.That(SoundSettings.On, Is.False);
                Assert.That(screen.Sound.Played, Is.EqualTo(0));
            }
            finally
            {
                SoundSettings.On = wasOn;
            }
        }

        [Test]
        public void Draw_PicksTwoDifferentTeams_FromTheSeed()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                SpatialTrialScreen screen = NewScreen(seed);
                Assert.That(screen.Playback.HomeTeam, Is.Not.SameAs(screen.Playback.AwayTeam));
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void Draw_SameSeed_GivesTheSameGame()
        {
            SpatialTrialScreen screen = NewScreen();
            string first = screen.Playback.Result.Hash.ToString();
            string teams = screen.Playback.HomeTeam.Identity.Abbr + screen.Playback.AwayTeam.Identity.Abbr;

            screen.Draw(GameSeed);

            Assert.That(screen.Playback.Result.Hash.ToString(), Is.EqualTo(first));
            Assert.That(screen.Playback.HomeTeam.Identity.Abbr + screen.Playback.AwayTeam.Identity.Abbr, Is.EqualTo(teams));
        }

        [Test]
        public void Step_MovesTokensToTheRecordedPositions_AtTheChosenSpeed()
        {
            SpatialTrialScreen screen = NewScreen();
            screen.SetSpeed(2f);

            // 첫 프레임은 점프볼이라 2.2초가 걸린다: 2배속 1.1초로 그 프레임을 지나고, 다시 1초 = 재생 2초만큼 (프레임마다 제 길이로)
            screen.Step(1.1f);
            Assert.That(screen.Cursor, Is.EqualTo(1f).Within(Tolerance));
            screen.Step(1f);

            Assert.That(screen.Playback.PlaySeconds(1f, screen.Cursor), Is.EqualTo(2f).Within(Tolerance));
            var poses = new List<PlayerPose>();
            screen.Playback.PlayersAt(screen.Cursor, poses);
            foreach (PlayerPose pose in poses)
            {
                PlayerToken token = screen.Tokens[pose.Id];
                Assert.That(token.Visible, Is.True);
                Assert.That(Vector2.Distance(token.Position, pose.Position), Is.LessThan(Tolerance));
            }
            Assert.That(screen.Tokens.Values.Count(t => t.Visible), Is.EqualTo(10));
        }

        [Test]
        public void Pause_StopsTheCursor_AndTheEndStaysOnTheLastFrame()
        {
            SpatialTrialScreen screen = NewScreen();
            screen.TogglePlay();
            screen.Step(5f);
            Assert.That(screen.Cursor, Is.EqualTo(0f));

            screen.TogglePlay();
            screen.Step(1000000f);
            Assert.That(screen.Cursor, Is.EqualTo(screen.Playback.LastFrame));
        }

        [Test]
        public void Redraw_MakesAnotherGame()
        {
            SpatialTrialScreen screen = NewScreen();
            ulong seed = screen.Seed;
            SpatialPlayback first = screen.Playback;

            screen.Redraw();

            Assert.That(screen.Seed, Is.Not.EqualTo(seed));
            Assert.That(screen.Playback, Is.Not.SameAs(first));
            Assert.That(screen.Cursor, Is.EqualTo(0f));
        }
    }
}
