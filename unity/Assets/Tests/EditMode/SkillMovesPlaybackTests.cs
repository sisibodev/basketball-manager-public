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
    // 규칙 판 36 기술 동작 연출: 새 글자(사이드스텝·리드 패스·핸드오프·백도어·스위치)가 뜨고,
    // 드롭스텝·뱅크샷은 글자 없이, 유로스텝·스핀은 글자와 함께 경로가 바뀌며 사람이 낼 수 있는 빠르기 안에서 움직인다
    public sealed class SkillMovesPlaybackTests
    {
        private const float MaxRunFeetPerSecond = 32f;   // 전력 질주(약 25ft/s)에 연출 여유

        private static readonly List<SpatialPlayback> Games = new List<SpatialPlayback>();

        private static List<SpatialPlayback> Playbacks()
        {
            if (Games.Count > 0) return Games;
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true,
                    quarterlyCoaching: true, foulManagement: true, slumpRelief: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true,
                    quarterSpread: true, catchFirst: true, nbaSubs: true, passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true,
                    bodySpacing: true, inertia: true, matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
                    coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true,
                    heaveStats: true, freeThrowLane: true, skillMoves: true);
                GameResult r = SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
                Games.Add(new SpatialPlayback(r, r.Home.Team, r.Away.Team));
            }
            return Games;
        }

        private static Vector2 PoseOf(SpatialPlayback p, float cursor, int id, List<PlayerPose> poses)
        {
            p.PlayersAt(cursor, poses);
            return poses.First(x => x.Id == id).Position;
        }

        // 프레임 사이 leg 동안 선수 id의 가장 빠른 순간 (ft/s, 재생 시간 기준)
        private static float TopSpeed(SpatialPlayback p, int leg, int id, List<PlayerPose> poses, float until = 1f)
        {
            const int Steps = 40;
            float top = 0f, dt = until / Steps;
            Vector2 was = PoseOf(p, leg + 0.0001f, id, poses);
            for (int i = 1; i <= Steps; i++)
            {
                Vector2 now = PoseOf(p, leg + Mathf.Min(i * dt, 0.99f), id, poses);
                top = Mathf.Max(top, (now - was).magnitude / (dt * p.FrameSeconds(leg)));
                was = now;
            }
            return top;
        }

        [Test]
        public void NewWords_AppearForEveryone_AndFollowTheFilter()
        {
            var seen = new HashSet<PlayWord>();
            foreach (SpatialPlayback p in Playbacks())
            {
                List<PlayFxCue> all = PlayFxCues.Build(p, p.Result.Events, _ => true);
                foreach (PlayFxCue c in all) seen.Add(c.Word);
                int leads = p.Result.Events.Count(e => e.Type == GameEventType.Pass && e.Style == PlayStyle.LeadPass);
                Assert.That(all.Count(c => c.Word == PlayWord.LeadPass), Is.EqualTo(leads), "리드 패스마다 패스한 선수에게");
                Assert.That(PlayFxCues.Build(p, p.Result.Events, _ => false), Is.Empty, "아무도 안 보기");

                // 내 팀만: 스위치는 수비 쪽 선수에게 뜨므로 그 팀 선수만
                var home = new HashSet<int>(p.Result.Home.Lines.Select(l => l.Player.Id));
                Assert.That(PlayFxCues.Build(p, p.Result.Events, home.Contains).All(c => home.Contains(c.PlayerId)), Is.True);
            }
            PlayWord[] fresh = { PlayWord.SideStep, PlayWord.LeadPass, PlayWord.Handoff, PlayWord.Backdoor, PlayWord.Switch, PlayWord.EuroStep, PlayWord.Spin, PlayWord.Turnaround };
            foreach (PlayWord w in fresh) Assert.That(seen, Does.Contain(w), $"{w} 글자");
            foreach (PlayWord w in fresh) Assert.That(PlayFxCues.Label(w), Is.Not.EqualTo("페이스 체인지"), $"{w} 이름표");
        }

        [Test]
        // 2026-11-17 사용자: 유로스텝 · 스핀 무브는 글자를 띄운다 (드롭스텝은 그대로 골밑슛). 스핀은 돌기 시작할 때 한 번만
        public void EuroStepAndSpin_ShowTheirWord_DropStepStaysCloseShot()
        {
            foreach (SpatialPlayback p in Playbacks())
            {
                IReadOnlyList<GameEvent> events = p.Result.Events;
                for (int i = 0; i < events.Count; i++)
                {
                    if (events[i].Style == PlayStyle.EuroStep) Assert.That(PlayFxCues.ShotWord(events, i), Is.EqualTo(PlayWord.EuroStep));
                    if (events[i].Style == PlayStyle.DropStep) Assert.That(PlayFxCues.ShotWord(events, i), Is.EqualTo(PlayWord.CloseShot));
                }
                List<PlayFxCue> cues = PlayFxCues.Build(p, events, _ => true);
                foreach (PlayFxCue c in cues.Where(c => c.Word == PlayWord.Spin))
                {
                    int f = Mathf.FloorToInt(c.At) + 1;
                    Assert.That(p.HandlerMoveAt(f) == SpatialTrace.MoveSpin, Is.True, "the spin word sits on a spin frame");
                    Assert.That(p.HandlerMoveAt(f - 1) == SpatialTrace.MoveSpin && p.HolderIdAt(f - 1) == c.PlayerId, Is.False, "once per spin");
                }
                // 돌파 글자는 돌파가 이어지는 동안 다시 띄우지 않는다
                foreach (PlayFxCue c in cues.Where(c => c.Word == PlayWord.Drive))
                {
                    int f = Mathf.FloorToInt(c.At) + 1;
                    int before = p.HandlerMoveAt(f - 1);
                    Assert.That((before == SpatialTrace.MoveDrive || before == SpatialTrace.MoveSpin) && p.HolderIdAt(f - 1) == c.PlayerId, Is.False);
                }
            }
        }

        // 2026-11-17 사용자: 유로스텝은 골밑에서 혼자 스텝하는 게 아니라 크로스오버처럼 돌파해 들어가며 쏴야 한다.
        // 앞 돌파 틱(10ft 밖, 앞에 수비)부터: 첫 걸음은 한쪽으로, 둘째 걸음은 반대쪽으로 건너며 매 순간 골대에 가까워지고, 사람이 낼 수 있는 빠르기
        [Test]
        public void EuroStep_IsADriveFromOutside_ZigThenZag_AlwaysMovingForward()
        {
            var poses = new List<PlayerPose>();
            int euros = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 1; leg < p.LastFrame; leg++)
                {
                    if (!p.IsEuroStep(leg) || !p.IsEuroLead(leg - 1)) continue;
                    int shooter = p.Result.Trace.BallHolderId(leg);
                    if (shooter == 0) continue;
                    int lead = leg - 1, off = p.OffenseSide(lead);
                    Vector2 rim = CourtLayout.Basket(off == GameResult.HomeSide ? 1 : -1);
                    Vector2 a = PoseOf(p, lead + 0.0001f, shooter, poses), release = PoseOf(p, leg + SpatialPlayback.LayupReleaseAt, shooter, poses);
                    Assert.That(Vector2.Distance(a, rim), Is.GreaterThanOrEqualTo(10f), $"frame {leg}: 10ft 밖에서 시작");
                    // 2026-11-17 사용자 2차: 뚫을 수비가 있을 때만 (속공·앞이 빈 레이업에는 쓰지 않는다). 시작 자리 앞 7.5ft 안, 골대로 가는 선 ±32도 안
                    Vector2 lane = (rim - a).normalized;
                    bool ahead = Enumerable.Range(0, 5).Any(s =>
                    {
                        Vector2 d = p.PlayerAt(leg, 1 - off, s) - a;
                        return d.magnitude <= 7.5f && Vector2.Dot(d.normalized, lane) >= 0.85f;
                    });
                    Assert.That(ahead, Is.True, $"frame {leg}: 길목에 뚫을 수비");
                    Vector2 dir = (rim - a).normalized, side = new Vector2(-dir.y, dir.x);   // 골대로 곧장 가는 선에서 잰 옆 걸음
                    float was = Vector2.Distance(a, rim), first = 0f, second = 0f;
                    for (int i = 1; i <= 30; i++)
                    {
                        float c = i <= 15 ? lead + i / 15f * 0.999f : leg + SpatialPlayback.LayupReleaseAt * (i - 15) / 15f;
                        Vector2 at = PoseOf(p, c, shooter, poses);
                        float d = Vector2.Distance(at, rim);
                        Assert.That(d, Is.LessThanOrEqualTo(was + 0.1f), $"frame {leg}: 매 순간 골대 쪽으로 ({i})");   // 림 옆으로 건너는 동안의 0.1ft 이내 흔들림은 허용
                        was = d;
                        float s = Vector2.Dot(at - a, side);
                        if (i <= 15) first = Mathf.Abs(s) > Mathf.Abs(first) ? s : first;
                        else if (Mathf.Abs(s) > Mathf.Abs(second) && Mathf.Sign(s) != Mathf.Sign(first)) second = s;
                    }
                    Assert.That(Mathf.Abs(first) > 1f && Mathf.Abs(second) > 1f && Mathf.Sign(first) != Mathf.Sign(second), Is.True,
                        $"frame {leg}: 한쪽으로, 다시 반대쪽으로 ({first:F2}, {second:F2})");
                    Assert.That(TopSpeed(p, lead, shooter, poses), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg} 첫 걸음");
                    Assert.That(TopSpeed(p, leg, shooter, poses, SpatialPlayback.LayupReleaseAt), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg} 둘째 걸음");
                    euros++;
                }
            }
            Assert.That(euros, Is.GreaterThan(0));
        }

        // 2026-11-17 사용자: 스핀이 수비와 상관없이 돌고 방향도 어색하다. 바로 앞(4ft 안)의 수비 반대쪽(빈 쪽)으로 휘어 지나가고, 공도 그쪽으로 돈다
        [Test]
        public void Spin_TurnsAwayFromTheDefenderInFront_AndCirclesTheBall()
        {
            var poses = new List<PlayerPose>();
            int spins = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsSpin(leg) || (leg > 0 && p.IsSpin(leg - 1))) continue;
                    int holder = p.HolderIdAt(leg), off = p.OffenseSide(leg);
                    Vector2 a = p.PlayerAt(leg, off, SlotIn(p, leg, holder)), b = p.PlayerAt(leg + 1, off, SlotIn(p, leg + 1, holder));
                    Vector2 move = b - a;
                    // 앞에 붙은 수비 (몸 밀림 여유 4.5ft)
                    Vector2 def = Vector2.zero;
                    float best = 4.6f;
                    for (int s = 0; s < 5; s++)
                    {
                        Vector2 d = p.PlayerAt(leg, 1 - off, s) - a;
                        if (Vector2.Dot(d, CourtLayout.Basket(off == GameResult.HomeSide ? 1 : -1) - a) <= 0f || d.magnitude >= best) continue;
                        best = d.magnitude;
                        def = d;
                    }
                    Assert.That(best, Is.LessThan(4.6f), $"frame {leg}: 바로 앞에 수비");
                    float sign = p.SpinSign(leg);
                    float defSide = move.x * def.y - move.y * def.x;
                    if (Vector2.Dot(def, move) > 0f) Assert.That(Mathf.Sign(defSide), Is.EqualTo(-sign), $"frame {leg}: 수비 반대쪽으로 돈다");
                    // 경로가 그쪽으로 휜다
                    Vector2 mid = PoseOf(p, leg + 0.5f, holder, poses) - (a + b) / 2f;
                    Assert.That(Mathf.Sign(move.x * mid.y - move.y * mid.x), Is.EqualTo(sign), $"frame {leg}: 빈 쪽으로 휜다");
                    Assert.That(mid.magnitude, Is.GreaterThan(1f), $"frame {leg}: 경로가 휜다");
                    // 공이 몸 둘레를 그 방향으로 한 바퀴 가까이 돈다
                    float turned = 0f;
                    Vector2 was = p.BallAt(leg + 0.0001f) - PoseOf(p, leg + 0.0001f, holder, poses);
                    for (int i = 1; i <= 20; i++)
                    {
                        float c = leg + Mathf.Min(i / 20f, 0.99f);
                        Vector2 now = p.BallAt(c) - PoseOf(p, c, holder, poses);
                        turned += Vector2.SignedAngle(was, now);
                        Assert.That(now.magnitude, Is.LessThan(2.5f), $"frame {leg}: 공은 손 가까이");
                        was = now;
                    }
                    // 2026-11-17 사용자 3차(그림): 휘는 쪽(빈 쪽)과 회전 방향이 반대 — 수비에 등을 대며 돈다
                    Assert.That(-turned * sign, Is.GreaterThan(240f), $"frame {leg}: 공이 휘는 쪽과 반대 방향으로 몸 둘레를 돈다 ({turned:F0})");
                    Assert.That(TopSpeed(p, leg, holder, poses), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg}");
                    // 2026-11-17 사용자 2차: 골대 쪽으로 가다가 돈다 (옆·뒤로 가다가 돌지 않는다)
                    Vector2 toRim = CourtLayout.Basket(off == GameResult.HomeSide ? 1 : -1) - a;
                    Assert.That(Vector2.Dot(move.normalized, toRim.normalized), Is.GreaterThan(0.64f), $"frame {leg}: 도는 걸음이 골대 쪽");
                    spins++;
                }
            }
            Assert.That(spins, Is.GreaterThan(0));
        }

        // 2026-11-17 사용자: 사이드스텝이 스텝백처럼 동작으로 안 보이고 글자가 안 뜰 때가 있다.
        // 옆으로 뛴 걸음은 수비를 잇는 선에 수직으로 3ft 넘게, 뛸 때마다 "사이드스텝" 글자가 뜬다 (슛이 이어지면 슛 글자, 끊기면 뛴 걸음에)
        [Test]
        public void SideStep_HopsSideways_AndAlwaysShowsItsWord()
        {
            var poses = new List<PlayerPose>();
            int hops = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                List<PlayFxCue> cues = PlayFxCues.Build(p, p.Result.Events, _ => true);
                for (int leg = 1; leg < p.LastFrame; leg++)
                {
                    if (!p.IsSideHop(leg)) continue;
                    hops++;
                    int holder = p.HolderIdAt(leg), off = p.OffenseSide(leg);
                    Vector2 inStep = PoseOf(p, leg + 0.0001f, holder, poses), landed = PoseOf(p, leg + 0.999f, holder, poses);
                    // 2026-11-17 사용자 2차: 옆은 공 가진 선수가 보는 쪽(골대 쪽, 공이 있는 쪽)의 옆이다
                    Vector2 rimAt = CourtLayout.Basket(off == GameResult.HomeSide ? 1 : -1);
                    Vector2 line = (rimAt - inStep).normalized, hop = landed - inStep;
                    Vector2 ballSide = p.BallAt(leg + 0.5f) - PoseOf(p, leg + 0.5f, holder, poses);
                    Assert.That(Vector2.Dot(ballSide.normalized, line), Is.GreaterThan(0.2f), $"frame {leg}: 공은 앞(골대 쪽)에 둔다 (드리블 손 쪽으로 비켜 있다)");
                    float across = Mathf.Abs(hop.x * line.y - hop.y * line.x), along = Mathf.Abs(Vector2.Dot(hop, line));
                    Assert.That(across, Is.GreaterThanOrEqualTo(2.9f), $"frame {leg}: 옆으로 3ft 넘게 ({across:F2})");
                    Assert.That(across, Is.GreaterThan(along * 1.5f), $"frame {leg}: 뒤가 아니라 옆으로 ({across:F2} / {along:F2})");
                    Assert.That(p.LiftAt(holder, leg + (SpatialPlayback.SideHopGather + SpatialPlayback.SideHopLand) / 2f), Is.GreaterThan(0.2f), $"frame {leg}: 살짝 뛴다");
                    bool word = cues.Any(c => c.PlayerId == holder && c.Word == PlayWord.SideStep && c.At >= leg && c.At <= leg + 2.5f);
                    Assert.That(word, Is.True, $"frame {leg}: 사이드스텝 글자");
                    Assert.That(TopSpeed(p, leg, holder, poses), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg}");
                }
                IReadOnlyList<GameEvent> events = p.Result.Events;
                for (int i = 0; i < events.Count; i++)
                    if (events[i].Style == PlayStyle.SideStep) Assert.That(PlayFxCues.ShotWord(events, i), Is.EqualTo(PlayWord.SideStep));
            }
            Assert.That(hops, Is.GreaterThan(0));
        }

        // 2026-11-17 사용자 2차: 사이드스텝으로 만든 모았다 짧게 뛰기(살짝 뜬다)를 스텝백에 쓴다
        [Test]
        public void StepBack_UsesTheGatherAndHop()
        {
            var poses = new List<PlayerPose>();
            int hops = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsStepBackHop(leg)) continue;
                    hops++;
                    int holder = p.HolderIdAt(leg);
                    Vector2 a = PoseOf(p, leg + 0.0001f, holder, poses), gathered = PoseOf(p, leg + SpatialPlayback.SideHopGather, holder, poses), b = PoseOf(p, leg + 0.999f, holder, poses);
                    if ((b - a).magnitude < 1f) continue;
                    Assert.That((gathered - a).magnitude, Is.LessThan((b - a).magnitude * 0.15f), $"frame {leg}: 먼저 모은다");
                    Assert.That(p.LiftAt(holder, leg + (SpatialPlayback.SideHopGather + SpatialPlayback.SideHopLand) / 2f), Is.GreaterThan(0.2f), $"frame {leg}: 살짝 뛴다");
                    Assert.That(TopSpeed(p, leg, holder, poses), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg}");
                }
            }
            Assert.That(hops, Is.GreaterThan(0));
        }

        // 2026-11-17 사용자: 리드 패스가 보통 패스와 다르게 안 느껴진다. 공은 받는 동료가 선 자리보다 6ft 넘게 앞 빈 공간으로 가고, 동료는 달리는 빠르기로 그리 들어가 받는다
        [Test]
        public void LeadPass_GoesIntoSpaceAhead_AndTheMateRunsOntoIt()
        {
            var poses = new List<PlayerPose>();
            int leads = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsLead(leg)) continue;
                    int receiver = p.HolderIdAt(leg + 1);
                    p.PlayersAt(leg + 0.0001f, poses);
                    if (receiver == 0 || poses.All(x => x.Id != receiver) || p.OffenseSide(leg) != p.OffenseSide(leg + 1)) continue;
                    leads++;
                    Vector2 start = poses.First(x => x.Id == receiver).Position;
                    Vector2 target = p.BallAt(leg + 0.999f);
                    Assert.That(Vector2.Distance(start, target), Is.GreaterThanOrEqualTo(5.5f), $"frame {leg}: 공은 6ft 안팎 앞 빈 공간으로 (몸 밀림 여유 0.5ft)");
                    float run = Vector2.Distance(start, PoseOf(p, leg + 0.999f, receiver, poses)) / p.FrameSeconds(leg);
                    int off = p.OffenseSide(leg);
                    float traced = Vector2.Distance(p.PlayerAt(leg, off, SlotIn(p, leg, receiver)), p.PlayerAt(leg + 1, off, SlotIn(p, leg + 1, receiver)));
                    Assert.That(run, Is.InRange(11f, MaxRunFeetPerSecond), $"frame {leg}: 달려 들어가 받는다 ({run:F1}ft/s, 기록 {traced:F1}ft, 프레임 {p.FrameSeconds(leg):F2}초, 공 {Vector2.Distance(start, target):F1}ft)");
                    Assert.That(Vector2.Distance(target, PoseOf(p, leg + 0.999f, receiver, poses)), Is.LessThan(2.5f), $"frame {leg}: 그 자리에서 받는다");
                }
            }
            Assert.That(leads, Is.GreaterThan(0));
        }

        // 턴어라운드 (연출을 보고 남길지 정한다): 등진 채 공은 골대 반대쪽에 있다가, 놓기 전에 몸 둘레로 돌아 골대 쪽으로. "턴어라운드" 글자
        [Test]
        public void Turnaround_SwingsTheBallAroundTheBody_BeforeTheRelease()
        {
            var poses = new List<PlayerPose>();
            int turns = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                IReadOnlyList<GameEvent> events = p.Result.Events;
                for (int i = 0; i < events.Count; i++)
                    if (events[i].Style == PlayStyle.Turnaround) Assert.That(PlayFxCues.ShotWord(events, i), Is.EqualTo(PlayWord.Turnaround));
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsTurnaround(leg)) continue;
                    turns++;
                    int shooter = p.HolderIdAt(leg);
                    Assert.That(p.ReleaseAt(leg), Is.EqualTo(SpatialPlayback.TurnReleaseAt));
                    Vector2 rim = p.BallAt(leg + p.RimAt(leg));
                    float Facing(float t)
                    {
                        Vector2 body = PoseOf(p, leg + t, shooter, poses);
                        return Vector2.Dot(p.BallAt(leg + t) - body, (rim - body).normalized);
                    }
                    Assert.That(Facing(SpatialPlayback.TurnBackIn), Is.LessThan(-0.8f), $"frame {leg}: 받은 공을 감싸 쥐면 골대 반대쪽 (등지고 있다)");
                    Assert.That(Facing(SpatialPlayback.TurnReleaseAt - 0.01f), Is.GreaterThan(0.8f), $"frame {leg}: 돌아서 골대 쪽에서 놓는다");
                    // 도는 중의 공은 붙은 수비 반대쪽 (수비 쪽으로 돌리면 뺏긴다)
                    float midT = (SpatialPlayback.TurnBackIn + SpatialPlayback.TurnReleaseAt) / 2f;
                    Vector2 body = PoseOf(p, leg + midT, shooter, poses), toRim = (rim - body).normalized, ball = p.BallAt(leg + midT) - body;
                    int off = p.OffenseSide(leg);
                    Vector2 near = Enumerable.Range(0, 5).Select(s => p.PlayerAt(leg, 1 - off, s)).OrderBy(d => (d - p.PlayerAt(leg, off, SlotIn(p, leg, shooter))).sqrMagnitude).First() - body;
                    float ballSide = toRim.x * ball.y - toRim.y * ball.x, defSide = toRim.x * near.y - toRim.y * near.x;
                    if (Mathf.Abs(defSide) > 0.3f) Assert.That(Mathf.Sign(ballSide), Is.EqualTo(-Mathf.Sign(defSide)), $"frame {leg}: 수비 반대쪽으로 돌린다");
                    Assert.That(p.LiftAt(shooter, leg + SpatialPlayback.TurnReleaseAt), Is.GreaterThan(0.9f), $"frame {leg}: 뛰어 쏜다");
                    // 2026-11-17 사용자 2차: 받은 공이 턴어라운드로 순간이동하지 않는다 (앞 프레임 사이 끝 공 자리 = 이 프레임 사이 처음 공 자리)
                    Assert.That(Vector2.Distance(p.BallAt(leg - 0.0005f), p.BallAt(leg + 0.0005f)), Is.LessThan(0.3f), $"frame {leg}: 공이 이어진다");
                    for (int i = 1; i <= 20; i++)
                    {
                        float a = leg + SpatialPlayback.TurnReleaseAt * (i - 1) / 20f, b = leg + SpatialPlayback.TurnReleaseAt * i / 20f;
                        float jump = Vector2.Distance(p.BallAt(a) - PoseOf(p, a, shooter, poses), p.BallAt(b) - PoseOf(p, b, shooter, poses));
                        Assert.That(jump / (p.FrameSeconds(leg) * SpatialPlayback.TurnReleaseAt / 20f), Is.LessThan(30f), $"frame {leg}: 공을 손에 쥔 채 돌린다");
                    }
                    // 등으로 미는 건 수비가 등 뒤 3ft 안에 붙었을 때만이고, 그 수비가 같이 밀려난다. 아니면 받은 자리에서 바로 돈다
                    Vector2 s0 = PoseOf(p, leg + 0.0001f, shooter, poses), s1 = PoseOf(p, leg + SpatialPlayback.TurnBackIn, shooter, poses);
                    if (p.TurnBacksDown(leg))
                    {
                        int pushed = p.TurnPushedId(leg);
                        Vector2 d0 = PoseOf(p, leg + 0.0001f, pushed, poses), d1 = PoseOf(p, leg + SpatialPlayback.TurnBackIn, pushed, poses);
                        Assert.That(Vector2.Distance(s0, d0), Is.LessThanOrEqualTo(SpatialPlayback.TurnContactFeet + 0.05f), $"frame {leg}: 등에 붙은 수비");
                        Assert.That(Vector2.Distance(s1 - s0, d1 - d0), Is.LessThan(0.5f), $"frame {leg}: 미는 만큼 수비가 밀려난다");
                    }
                    else Assert.That(Vector2.Distance(s0, s1), Is.LessThan(0.05f), $"frame {leg}: 붙은 수비가 없으면 밀지 않는다");
                    Assert.That(TopSpeed(p, leg, shooter, poses, SpatialPlayback.TurnReleaseAt), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg}");
                }
            }
            Assert.That(turns, Is.GreaterThan(0));
        }

        // 2026-11-17 사용자: 뱅크샷에 백보드 맞는 소리. 보드 소리가 공이 보드에 닿을 때, 그물 소리보다 먼저
        [Test]
        public void BankShot_PlaysTheBoardSound_BeforeTheNet()
        {
            int banks = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsBank(leg)) continue;
                    banks++;
                    List<PlayCue> inLeg = p.Cues.Where(c => c.At >= leg && c.At < leg + 1f).ToList();
                    PlayCue board = inLeg.First(c => c.Kind == PlayCueKind.Board);
                    PlayCue net = inLeg.First(c => c.Kind == PlayCueKind.SwishFar || c.Kind == PlayCueKind.Rim);
                    Assert.That(board.At, Is.LessThan(net.At), $"frame {leg}: 보드 다음 그물");
                    Assert.That(board.At, Is.GreaterThan(leg + p.ReleaseAt(leg)), $"frame {leg}: 놓은 뒤");
                }
                int boards = p.Cues.Count(c => c.Kind == PlayCueKind.Board);
                Assert.That(boards, Is.EqualTo(Enumerable.Range(0, p.LastFrame).Count(p.IsBank)), "뱅크샷에만");
            }
            Assert.That(banks, Is.GreaterThan(0));
            Assert.That(ReplaySound.BoardClips.Length, Is.EqualTo(3), "보드 소리 세 가지");
        }

        private static int SlotIn(SpatialPlayback p, int frame, int id)
        {
            for (int s = 0; s < 5; s++) if (p.PlayerId(frame, p.OffenseSide(frame), s) == id) return s;
            return 0;
        }

        [Test]
        public void DropStep_TurnsTowardTheRim_InAHalfCircle()
        {
            var poses = new List<PlayerPose>();
            int drops = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsDropStep(leg)) continue;
                    int shooter = p.Result.Trace.BallHolderId(leg);
                    if (shooter == 0) continue;
                    Assert.That(p.ReleaseAt(leg), Is.EqualTo(SpatialPlayback.DropReleaseAt));
                    Vector2 rim = p.BallAt(leg + p.RimAt(leg));
                    Vector2 start = PoseOf(p, leg + 0.0001f, shooter, poses), mid = PoseOf(p, leg + SpatialPlayback.DropReleaseAt / 2f, shooter, poses);
                    Vector2 release = PoseOf(p, leg + SpatialPlayback.DropReleaseAt, shooter, poses);
                    Assert.That((release - rim).magnitude, Is.LessThan((start - rim).magnitude - 0.3f), $"frame {leg}: 골대 쪽으로 돌아 들어간다");
                    Vector2 dir = (release - start).normalized;
                    float off = Mathf.Abs(Vector2.Dot(mid - start, new Vector2(-dir.y, dir.x)));
                    Assert.That(off, Is.GreaterThan(0.5f), $"frame {leg}: 곧장이 아니라 수비 옆으로 반원");
                    Assert.That(TopSpeed(p, leg, shooter, poses, SpatialPlayback.DropReleaseAt), Is.LessThan(MaxRunFeetPerSecond), $"frame {leg}");
                    drops++;
                }
            }
            if (drops == 0) Assert.Inconclusive("이 경기들에 드롭스텝이 없다");
        }

        [Test]
        public void BankShot_HitsTheBoardBehindTheRim_ThenDropsIn()
        {
            int banks = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsBank(leg)) continue;
                    Vector2 rim = p.BallAt(leg + p.RimAt(leg));
                    float behind = 0f;
                    for (int i = 1; i < 40; i++)
                    {
                        Vector2 b = p.BallAt(leg + p.ReleaseAt(leg) + (p.RimAt(leg) - p.ReleaseAt(leg)) * i / 40f);
                        behind = Mathf.Max(behind, Mathf.Abs(b.x) - Mathf.Abs(rim.x));
                    }
                    Assert.That(behind, Is.GreaterThan(0.8f), $"frame {leg}: 림 뒤 보드까지 간다");
                    banks++;
                }
            }
            Assert.That(banks, Is.GreaterThan(0));
        }

        [Test]
        public void Handoff_BallStaysInHands_WithNoFlight()
        {
            var poses = new List<PlayerPose>();
            int handoffs = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsHandoff(leg)) continue;
                    int giver = p.HolderIdAt(leg), taker = p.HolderIdAt(leg + 1);
                    for (int i = 0; i <= 20; i++)
                    {
                        float c = leg + Mathf.Min(i / 20f, 0.99f);
                        Vector2 ball = p.BallAt(c);
                        float near = Mathf.Min(Vector2.Distance(ball, PoseOf(p, c, giver, poses)), Vector2.Distance(ball, PoseOf(p, c, taker, poses)));
                        Assert.That(near, Is.LessThan(3f), $"frame {leg}: 공은 두 선수 손 사이에");
                        Assert.That(p.BallScaleAt(c), Is.EqualTo(1f), $"frame {leg}: 공이 뜨지 않는다");
                    }
                    handoffs++;
                }
            }
            Assert.That(handoffs, Is.GreaterThan(0));
        }

        // 2026-11-17 사용자: 테크니컬 자유투가 빗나가자 3점 선 밖 선수들이 달려들어 리바운드 잡고 속공하는 것처럼 보였다.
        // NBA: 레인 없는 자유투(테크니컬·플래그런트·수비 3초)는 죽은 공 — 공은 골대 밑에 떨어져 있다가 인바운드할 선수에게 건네지고, 선수들은 걸어간다
        [Test]
        public void NoLaneFreeThrow_IsADeadBall_NoReboundNoSprint()
        {
            var poses = new List<PlayerPose>();
            int dead = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                for (int leg = 0; leg < p.LastFrame; leg++)
                {
                    if (!p.IsDeadBallAfterFreeThrow(leg)) continue;
                    dead++;
                    Assert.That(p.TailFrom(leg), Is.LessThan(1f), $"frame {leg}: 걸어가는 동안 프레임 뒷부분을 늘린다");
                    // 림에 닿는 시점(RimAt) + 떨어지는 동안 뒤부터 건네기 직전까지
                    Vector2 rest = p.BallAt(leg + 0.75f);
                    for (int i = 15; i <= 18; i++)
                    {
                        Vector2 ball = p.BallAt(leg + i / 20f);
                        Assert.That(Vector2.Distance(ball, rest), Is.LessThan(0.5f), $"frame {leg}: 공은 골대 밑에 그대로 (아무도 잡으러 달려들지 않는다)");
                    }
                    float basketX = Mathf.Abs(rest.x);
                    Assert.That(basketX, Is.GreaterThan(CourtLayout.HalfLength - 9f), $"frame {leg}: 공은 골대 근처 바닥");
                    // 걷는 빠르기: 뒷부분을 늘린 재생 시간(TailFrom · TailSeconds)으로 잰다
                    float a = p.TailFrom(leg), head = p.FrameSeconds(leg), tailRate = a < 1f ? p.TailSeconds(leg) / (1f - a) : head;
                    float Seconds(float t0, float t1) => Mathf.Max(0f, Mathf.Min(t1, a) - t0) * head + Mathf.Max(0f, t1 - Mathf.Max(t0, a)) * tailRate;
                    p.PlayersAt(leg + 0.5f, poses);
                    foreach (int id in poses.Select(x => x.Id).ToList())
                    {
                        float top = 0f;
                        for (int i = 0; i < 40; i++)
                        {
                            float t0 = 0.0001f + i * 0.0245f, t1 = t0 + 0.0245f;
                            float d = Vector2.Distance(PoseOf(p, leg + t0, id, poses), PoseOf(p, leg + t1, id, poses));
                            top = Mathf.Max(top, d / Seconds(t0, t1));
                        }
                        Assert.That(top, Is.LessThan(26f), $"frame {leg}: 선수 {id}가 공으로 전력 질주하지 않는다 (코트에 있었나 {Enumerable.Range(0, 10).Any(k => p.PlayerId(leg, k / 5, k % 5) == id)})");
                    }
                }
            }
            Assume.That(dead, Is.GreaterThan(0), "no no-lane free throw in these games");
        }

        // 2026-11-18 사용자: 판 36 슈팅 파울 자유투인데 테크니컬처럼 모두 3점 선 밖에 섰다.
        // 레인이 있는 자유투에서는 레인 다섯(수비 셋 · 공격 둘)이 제자리에 남고, 화면이 옮기는 선수는 나머지 넷뿐이다
        [Test]
        public void LaneFreeThrows_KeepTheFiveLanePlayers_InTheNbaLineUp()
        {
            int checkedFts = 0;
            foreach (SpatialPlayback p in Playbacks())
            {
                List<int> ids = p.Result.Home.Lines.Concat(p.Result.Away.Lines).Select(l => l.Player.Id).ToList();
                for (int f = 0; f < p.FrameCount; f++)
                {
                    int moved = ids.Count(id => p.StandSpot(f, id, out _));
                    if (moved == 0 || p.IsNoLaneFreeThrow(f)) continue;
                    Assert.That(moved, Is.LessThanOrEqualTo(4), $"free throw leg {f}: {moved} players moved off their spots (lane players too)");
                    checkedFts++;
                }
            }
            Assert.That(checkedFts, Is.GreaterThan(0), "some shooting-foul free throws");
        }
    }
}
