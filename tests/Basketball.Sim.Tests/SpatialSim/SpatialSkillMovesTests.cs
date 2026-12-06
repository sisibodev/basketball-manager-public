using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 36 기술 동작: 사이드스텝·핸드오프·유로스텝·드롭스텝·스핀 무브와 연출 표시(백도어·스위치).
// 판 35 이하가 그대로인 것은 골든·해시 테스트가 지키고, 여기서는 판 35 경기에 새 표시가 하나도 없는 것을 본다
public sealed class SpatialSkillMovesTests
{
    private const int Games = 40;
    private static readonly League League = TestLeagues.Generate(3737, teamCount: 6);

    private readonly ITestOutputHelper _out;

    public SpatialSkillMovesTests(ITestOutputHelper output) => _out = output;

    private static GameSetup Setup(ulong seed, bool rules36) =>
        new GameSetup(League.Teams[(int)(seed % 6)], League.Teams[(int)((seed + 1) % 6)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true,
            heaveStats: true, freeThrowLane: rules36, skillMoves: rules36);

    private static List<SpatialRun> PlayAll(bool rules36)
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++) runs.Add(SpatialSimulator.Run(Setup((ulong)(36000 + i), rules36), new SpatialOptions { RecordTrace = true }));
        return runs;
    }

    private static readonly Lazy<List<SpatialRun>> Runs36 = new(() => PlayAll(rules36: true));
    private static readonly Lazy<List<SpatialRun>> Runs35 = new(() => PlayAll(rules36: false));

    private static double PerGame(Func<SpatialDiagnostics, long> count) => Runs36.Value.Sum(r => count(r.Diagnostics)) / (double)Games;

    private static IEnumerable<(GameResult Result, int Index, GameEvent Event)> Events(IEnumerable<SpatialRun> runs) =>
        runs.SelectMany(r => r.Result.Events.Select((e, i) => (r.Result, i, e)));

    [Fact]
    public void SkillMoves_AreRules36SpatialOnly()
    {
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FreeThrowLane).UsesSkillMoves);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.HomeAwayForm).UsesSkillMoves);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesSkillMoves);   // 감독 모드(기존 시뮬)는 해당 없음
    }

    [Fact]
    public void Frequencies_StayInBands()
    {
        double side = PerGame(d => d.SideStepShots), step = PerGame(d => d.StepBackShots), handoffs = PerGame(d => d.Handoffs), calls = PerGame(d => d.HandoffCalls);
        double euro = PerGame(d => d.EuroSteps), drop = PerGame(d => d.DropSteps), spin = PerGame(d => d.Spins), backdoor = PerGame(d => d.BackdoorShots);
        double turn = PerGame(d => d.Turnarounds), leads = Events(Runs36.Value).Count(x => x.Event.Type == GameEventType.Pass && x.Event.Style == PlayStyle.LeadPass) / (double)Games;
        double switches = Runs36.Value.Sum(r => Enumerable.Range(0, r.Result.Trace!.FrameCount).Count(f => r.Result.Trace.SwitchId(f) != 0)) / (double)Games;
        _out.WriteLine($"경기당 (양 팀): 사이드스텝 슛 {side:F1} (스텝백 슛 {step:F1}), 핸드오프 {handoffs:F1} (부름 {calls:F1}), 유로스텝 {euro:F1}, 드롭스텝 {drop:F1}, 스핀 {spin:F1}, 백도어 슛 {backdoor:F1}, 스위치 {switches:F1}, 턴어라운드 {turn:F1}, 리드 패스 {leads:F1}");
        Assert.InRange(side, 0.5, 6);
        Assert.True(side < step + 1, "사이드스텝은 스텝백보다 적은 몫");
        Assert.InRange(handoffs, 2, 14);
        Assert.InRange(euro, 1, 12);
        Assert.InRange(drop, 0.3, 8);
        Assert.InRange(spin, 0.4, 12);   // 판 36 2차: 골대 쪽으로 몰다 앞에 붙은 수비를 만날 때만
        Assert.InRange(backdoor, 0.2, 8);
        Assert.InRange(switches, 3, 25);
        Assert.InRange(turn, 0.5, 8);
        Assert.InRange(leads, 3, 30);
    }

    [Fact]
    public void Rules35_HasNoNewStylesOrMarks()
    {
        PlayStyle[] fresh = { PlayStyle.SideStep, PlayStyle.EuroStep, PlayStyle.DropStep, PlayStyle.Handoff, PlayStyle.Turnaround };
        Assert.DoesNotContain(Events(Runs35.Value), x => fresh.Contains(x.Event.Style));
        foreach (SpatialRun run in Runs35.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            for (int f = 0; f < t.FrameCount; f++)
            {
                Assert.Equal(0, t.SwitchId(f));
                Assert.Equal(0, t.BackdoorId(f));
                Assert.NotEqual(SpatialTrace.MoveSideStep, t.HandlerMove(f));
                Assert.NotEqual(SpatialTrace.MoveSpin, t.HandlerMove(f));
            }
            SpatialDiagnostics d = run.Diagnostics;
            Assert.Equal(0, d.Handoffs + d.SideSteps + d.EuroSteps + d.DropSteps + d.Spins + d.BackdoorShots + d.Turnarounds);
        }
    }

    private static void NearestDefender(SpatialTrace t, int f, int side, int x, int y, out int bx, out int by)
    {
        long best = long.MaxValue;
        bx = by = 0;
        for (int s = 0; s < 5; s++)
        {
            long dx = t.X(f, side, s) - x, dy = t.Y(f, side, s) - y;
            if (dx * dx + dy * dy >= best) continue;
            best = dx * dx + dy * dy;
            bx = t.X(f, side, s);
            by = t.Y(f, side, s);
        }
    }

    // 핸드오프: 건네는 순간 두 선수가 손 닿는 거리(3ft)에 있고(날아가는 패스 없음), 건넨 빅맨이 받은 가드의 수비에 스크린을 건다
    // (가드가 바로 쏘거나 패스하면 스크린 글자가 남지 않는다)
    [Fact]
    public void Handoff_GivesTheBallHandToHand_FromABigToAGuard()
    {
        int handoffs = 0, screened = 0;
        foreach (SpatialRun run in Runs36.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            var players = r.Home.Lines.Concat(r.Away.Lines).GroupBy(l => l.Player.Id).ToDictionary(g => g.Key, g => g.First().Player);
            for (int f = 1; f < t.FrameCount; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = r.Events[e];
                    if (ev.Type != GameEventType.Pass || ev.Style != PlayStyle.Handoff) continue;
                    handoffs++;
                    Assert.True(players[ev.PlayerId].Primary is Model.Position.PF or Model.Position.C, "건네는 선수는 빅맨");
                    Assert.True(players[ev.OtherId].Primary is Model.Position.PG or Model.Position.SG, "받는 선수는 가드");
                    int off = t.OffenseSide(f - 1);
                    Assert.Equal(ev.PlayerId, t.BallHolderId(f - 1));
                    Assert.True(Dist(t, f - 1, off, ev.PlayerId, ev.OtherId) <= SkillMoveTuning.HandoffReach + 1, "손 닿는 거리에서 건넨다 (날아가는 패스 없음)");
                    int last = t.FrameCount - 1;
                    if (Enumerable.Range(f, 4).Any(k => t.ScreenerId(Math.Min(k, last)) == ev.PlayerId)) screened++;   // 2초 안에 그 빅맨의 스크린
                }
            }
        }
        _out.WriteLine($"핸드오프 {handoffs}, 바로 스크린 {screened}");
        Assert.True(handoffs > 0);
        Assert.True(screened * 100 >= handoffs * 30, $"건넨 뒤 스크린 {screened}/{handoffs}");
    }

    private static int Dist(SpatialTrace t, int f, int side, int a, int b)
    {
        int ax = 0, ay = 0, bx = 0, by = 0;
        for (int s = 0; s < 5; s++)
        {
            if (t.PlayerId(f, side, s) == a) { ax = t.X(f, side, s); ay = t.Y(f, side, s); }
            if (t.PlayerId(f, side, s) == b) { bx = t.X(f, side, s); by = t.Y(f, side, s); }
        }
        return (int)Math.Sqrt((double)(ax - bx) * (ax - bx) + (double)(ay - by) * (ay - by));
    }

    // 핸드오프 뒤 넣은 슛은 건넨 선수의 어시스트 (패스로 센다)
    [Fact]
    public void Handoff_CountsAsAPassForAssists()
    {
        int assisted = 0;
        foreach (var (result, i, e) in Events(Runs36.Value))
        {
            if (e.Type != GameEventType.Pass || e.Style != PlayStyle.Handoff) continue;
            for (int k = i + 1; k < result.Events.Count && result.Events[k].TimeDs - e.TimeDs <= 80; k++)
            {
                GameEvent next = result.Events[k];
                if (next.Type == GameEventType.Pass) break;
                if (next.Type != GameEventType.Shot) continue;
                if (next.Made && next.PlayerId == e.OtherId && next.OtherId == e.PlayerId) assisted++;
                break;
            }
        }
        Assert.True(assisted > 0, "핸드오프 뒤 넣은 슛의 어시스트");
    }

    // 유로스텝은 레이업, 드롭스텝은 골밑슛으로 센다 (중계·연출의 마무리 종류). 덩크에는 붙이지 않는다
    [Fact]
    public void EuroAndDropStep_AreRimFinishes()
    {
        foreach (var (result, i, e) in Events(Runs36.Value))
        {
            if (e.Style == PlayStyle.EuroStep)
            {
                Assert.Equal(ShotKind.Rim, e.Shot);
                Assert.False(e.Dunk);
                Assert.Equal(RimFinish.Layup, RimFinishes.Of(result.Events, i));
            }
            if (e.Style == PlayStyle.DropStep)
            {
                Assert.Equal(ShotKind.Rim, e.Shot);
                Assert.False(e.Dunk);
                Assert.Equal(RimFinish.CloseShot, RimFinishes.Of(result.Events, i));
            }
        }
        var timeline = ReplayTimeline.Build(Runs36.Value.First(r => r.Result.Events.Any(e => e.Style == PlayStyle.EuroStep)).Result);
        Assert.Contains(timeline.Frames, f => f.Text != null && f.Text.Contains("유로스텝 레이업"));
    }

    // 백도어·스위치 표시: 백도어는 그 선수가 막 쏜 슛의 프레임에, 스위치는 수비 팀 선수에
    [Fact]
    public void BackdoorAndSwitchMarks_PointAtTheRightPlayers()
    {
        int backdoors = 0, switches = 0;
        foreach (SpatialRun run in Runs36.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                int cutter = t.BackdoorId(f);
                if (cutter != 0)
                {
                    backdoors++;
                    bool shot = false;
                    for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++) shot |= r.Events[e].Type == GameEventType.Shot && r.Events[e].PlayerId == cutter;
                    Assert.True(shot, "백도어 표시는 그 선수가 쏜 슛의 프레임");
                }
                int switcher = t.SwitchId(f);
                if (switcher == 0) continue;
                switches++;
                int def = 1 - t.OffenseSide(f);
                Assert.Contains(switcher, Enumerable.Range(0, 5).Select(s => t.PlayerId(f, def, s)));
            }
        }
        Assert.True(backdoors > 0 && switches > 0, $"백도어 {backdoors}, 스위치 {switches}");
    }

    // 2026-11-17 사용자: 사이드스텝이 보통 점퍼와 다르게 안 보이고 글자가 안 뜰 때가 있다.
    // 옆으로 뛴 걸음(치고 들어간 자리 → 옆 자리)은 수비를 잇는 선에 수직으로 3ft 넘게, 그리고 뛰면 바로 사이드스텝 슛이 나온다
    [Fact]
    public void SideStep_HopsAtLeast3FeetSideways_AndAlwaysEndsInASideStepShot()
    {
        int steps = 0, lateral = 0, shots = 0;
        foreach (SpatialRun run in Runs36.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 2; f < t.FrameCount - 1; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveSideStep) continue;
                steps++;
                int def = 1 - t.OffenseSide(f);
                // 2026-11-17 사용자 2차: 옆은 공 가진 선수가 보는 쪽(골대 쪽)의 옆이다. 뛰기 직전 자리에서 골대로 가는 선에 수직으로 3ft 넘게, 앞뒤로는 그 반보다 적게
                double ax = -t.BallX(f - 1), ay = -t.BallY(f - 1), len = Math.Sqrt(ax * ax + ay * ay) + 1e-9;
                double mx = t.BallX(f) - t.BallX(f - 1), my = t.BallY(f) - t.BallY(f - 1);
                double across = Math.Abs(mx * -ay + my * ax) / len, along = Math.Abs(mx * ax + my * ay) / len;
                if (across >= 30 && across >= along * 2) lateral++;
                bool ended = false;
                for (int e = t.EventCount(f); e < t.EventCount(f + 1); e++)
                {
                    GameEvent ev = r.Events[e];
                    ended |= ev.Type == GameEventType.Shot && ev.PlayerId == t.BallHolderId(f) && ev.Style is PlayStyle.SideStep or PlayStyle.BuzzerBeater;
                    ended |= ev.Type == GameEventType.Foul;   // 뛰는 사이 파울로 끊긴 것 (재생은 뛴 걸음에 글자를 띄운다)
                }
                if (ended) shots++;
            }
        }
        _out.WriteLine($"사이드스텝 {steps}, 옆으로 3ft+ {lateral}, 바로 사이드스텝 슛(또는 파울) {shots}");
        Assert.True(steps > 0);
        Assert.True(lateral * 100 >= steps * 85, $"옆으로 뛴 걸음 {lateral}/{steps}");
        Assert.Equal(steps, shots);
    }

    // 2026-11-17 사용자: 유로스텝이 골밑에서 혼자 스텝하는 것 같다. 밖(11ft+)에서 몰고 들어온 돌파의 끝이고, 그 자리 앞 길목에 수비가 있다
    [Fact]
    public void EuroStep_StartsFromADriveOutsideThePaint_WithADefenderAhead()
    {
        int euros = 0;
        foreach (SpatialRun run in Runs36.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 2; f < t.FrameCount; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = r.Events[e];
                    if (ev.Type != GameEventType.Shot || ev.Style != PlayStyle.EuroStep) continue;
                    euros++;
                    Assert.False(ev.FastBreak, "속공에는 쓰지 않는다");
                    int from = f - 1, start = f - 2;
                    Assert.Equal(ev.PlayerId, t.BallHolderId(start));
                    double startRim = Math.Sqrt((double)t.BallX(start) * t.BallX(start) + (double)t.BallY(start) * t.BallY(start));
                    double shotRim = Math.Sqrt((double)t.BallX(from) * t.BallX(from) + (double)t.BallY(from) * t.BallY(from));
                    Assert.True(startRim >= 100, $"밖에서 시작 ({startRim / 10:F1}ft)");
                    Assert.True(startRim - shotRim >= 25, "골대 쪽으로 몰고 들어간다");
                    int def = 1 - t.OffenseSide(start);
                    NearestDefender(t, start, def, t.BallX(start), t.BallY(start), out int dx, out int dy);
                    double near = Math.Sqrt(Math.Pow(dx - t.BallX(start), 2) + Math.Pow(dy - t.BallY(start), 2));
                    Assert.True(near <= 110, $"앞에 수비 ({near / 10:F1}ft)");
                }
            }
        }
        _out.WriteLine($"유로스텝 {euros}");
        Assert.True(euros > 0);
    }

    // 2026-11-17 사용자: 스핀이 수비와 상관없이 돈다. 바로 앞(골대 쪽)에 4ft 안으로 붙은 수비가 있을 때만
    [Fact]
    public void Spin_OnlyWithADefenderCloseInFront()
    {
        int spins = 0;
        foreach (SpatialRun run in Runs36.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveSpin || t.HandlerMove(f - 1) == SpatialTrace.MoveSpin) continue;
                spins++;
                int def = 1 - t.OffenseSide(f - 1), x = t.BallX(f - 1), y = t.BallY(f - 1);
                bool close = Enumerable.Range(0, 5).Any(s =>
                {
                    double dx = t.X(f - 1, def, s) - x, dy = t.Y(f - 1, def, s) - y, d = Math.Sqrt(dx * dx + dy * dy);
                    return d <= 45 && (dx * -x + dy * -y) > 0;   // 4ft(몸 밀림 여유) 안, 골대 쪽
                });
                Assert.True(close, $"frame {f}: 앞에 붙은 수비");
                // 골대 쪽으로 몰고 가다가 돈다: 도는 걸음이 골대 쪽 ±50도 안 (몸 밀림 여유), 직전 걸음이 2ft 넘으면 그것도
                double rx = -x, ry = -y, rl = Math.Sqrt(rx * rx + ry * ry) + 1e-9;
                double sx = t.BallX(f) - x, sy = t.BallY(f) - y, sl = Math.Sqrt(sx * sx + sy * sy) + 1e-9;
                Assert.True((sx * rx + sy * ry) / (sl * rl) >= 0.64, $"frame {f}: 도는 걸음이 골대 쪽");
                double px = x - t.BallX(f - 2), py = y - t.BallY(f - 2), pl = Math.Sqrt(px * px + py * py);
                if (pl >= 25 && t.BallHolderId(f - 2) == t.BallHolderId(f - 1)) Assert.True((px * rx + py * ry) / (pl * rl) >= 0.64, $"frame {f}: 골대 쪽으로 몰고 오다가");
            }
        }
        _out.WriteLine($"스핀 {spins}");
        Assert.True(spins > 0);
    }

    // 2026-11-17 사용자: 리드 패스가 보통 패스와 다르게 안 느껴진다. 달리는 동료(직전 0.5초에 5ft+)에게, 그 자리보다 6ft 넘게 앞 빈 공간으로
    [Fact]
    public void LeadPass_GoesToARunningMate_AtLeast6FeetAhead()
    {
        int leads = 0, ahead = 0;
        foreach (SpatialRun run in Runs36.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 2; f < t.FrameCount; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = r.Events[e];
                    if (ev.Type != GameEventType.Pass || ev.Style != PlayStyle.LeadPass) continue;
                    int off = t.OffenseSide(f - 1);
                    if (t.OffenseSide(f - 2) != off || t.OffenseSide(f) != off) continue;
                    leads++;
                    Pos(t, f - 2, off, ev.OtherId, out int ax, out int ay);
                    Pos(t, f - 1, off, ev.OtherId, out int bx, out int by);
                    Pos(t, f, off, ev.OtherId, out int cx, out int cy);
                    double ran = Math.Sqrt(Math.Pow(bx - ax, 2) + Math.Pow(by - ay, 2)), lead = Math.Sqrt(Math.Pow(cx - bx, 2) + Math.Pow(cy - by, 2));
                    Assert.True(ran >= SkillMoveTuning.LeadMinRun - 1, $"달리는 동료에게 ({ran / 10:F1}ft/0.5초)");
                    if (lead >= 60) ahead++;
                }
            }
        }
        _out.WriteLine($"리드 패스 {leads}, 6ft+ 앞 {ahead}");
        Assert.True(leads > 0);
        Assert.True(ahead * 100 >= leads * 90, $"6ft 넘게 앞 {ahead}/{leads}");
    }

    private static void Pos(SpatialTrace t, int f, int side, int id, out int x, out int y)
    {
        x = y = 0;
        for (int s = 0; s < 5; s++)
        {
            if (t.PlayerId(f, side, s) != id) continue;
            x = t.X(f, side, s);
            y = t.Y(f, side, s);
        }
    }

    // 턴어라운드 (연출 표시): 중거리 점퍼이고, 중계는 "턴어라운드 점프슛"
    [Fact]
    public void Turnaround_IsAMidRangeJumper_AndNamedInThePlayByPlay()
    {
        var shots = Events(Runs36.Value).Where(x => x.Event.Style == PlayStyle.Turnaround).ToList();
        Assert.NotEmpty(shots);
        foreach (var x in shots) Assert.Equal(ShotKind.Mid, x.Event.Shot);
        var timeline = ReplayTimeline.Build(shots[0].Result);
        Assert.Contains(timeline.Frames, f => f.Text != null && f.Text.Contains("턴어라운드 점프슛"));
    }
}
