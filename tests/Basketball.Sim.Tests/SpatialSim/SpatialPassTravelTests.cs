using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 16: 리드 패스를 받는 선수는 찔러 넣은 공간으로 순간 이동하지 않고 그 틱 동안 뛰어 들어가 받는다
public sealed class SpatialPassTravelTests
{
    private const int Games = 30;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    // 가장 빠른 선수(스피드 99)가 0.5초에 가는 거리 (SpatialWorld.SpeedUnits와 같은 식) + 반올림 여유
    private const int MaxStep = 50 + 99 * 2 / 3 + 2;

    private static SpatialRun Run(int i, bool passTravel, bool reactiveDefense = false, bool reboundCarom = false, bool bodySpacing = false, bool inertia = false) =>
        SpatialSimulator.Run(new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(31000 + i), passTravel: passTravel, reactiveDefense: reactiveDefense,
            reboundCarom: reboundCarom, bodySpacing: bodySpacing, inertia: inertia),
            new SpatialOptions { RecordTrace = true });

    // 리드 패스 이벤트가 끼어 있는 프레임 사이에서 받는 선수가 움직인 거리들
    private static List<int> LeadRuns(SpatialRun run)
    {
        var runs = new List<int>();
        SpatialTrace t = run.Result.Trace!;
        for (int f = 1; f < t.FrameCount; f++)
        {
            for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
            {
                GameEvent ev = run.Result.Events[e];
                if (ev.Type != GameEventType.Pass || ev.Style != PlayStyle.LeadPass) continue;
                int side = ev.Team, before = SlotOf(t, f - 1, side, ev.OtherId), after = SlotOf(t, f, side, ev.OtherId);
                if (before < 0 || after < 0 || t.OffenseSide(f - 1) != side || t.OffenseSide(f) != side) continue;
                int dx = t.X(f, side, after) - t.X(f - 1, side, before), dy = t.Y(f, side, after) - t.Y(f - 1, side, before);
                runs.Add((int)Math.Sqrt((double)dx * dx + (double)dy * dy));
            }
        }
        return runs;
    }

    private static int SlotOf(SpatialTrace t, int frame, int side, int id)
    {
        for (int s = 0; s < 5; s++)
        {
            if (t.PlayerId(frame, side, s) == id) return s;
        }
        return -1;
    }

    [Fact]
    public void LeadPass_ReceiverRunsOntoTheBall_NoFasterThanASprint_FromRules16()
    {
        int leads = 0, teleportsBefore = 0;
        for (int i = 0; i < Games; i++)
        {
            foreach (int run in LeadRuns(Run(i, passTravel: true)))
            {
                leads++;
                Assert.True(run <= MaxStep, $"lead pass receiver moved {run} in one tick");
            }
            foreach (int run in LeadRuns(Run(i, passTravel: false)))
            {
                if (run > MaxStep) teleportsBefore++;
            }
        }
        Assert.True(leads > Games, $"leads {leads}");
        Assert.True(teleportsBefore > 0, "before rules 16 the receiver jumped to the lead spot");
    }

    [Fact]
    public void LeadPass_ReceiverHoldsTheBallAtTheEndOfTheTick()
    {
        int checkedCatches = 0;
        for (int i = 0; i < Games; i++)
        {
            SpatialRun run = Run(i, passTravel: true);
            SpatialTrace t = run.Result.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = run.Result.Events[e];
                    if (ev.Type != GameEventType.Pass || ev.Style != PlayStyle.LeadPass || e != t.EventCount(f) - 1) continue;   // 그 틱에 다른 일이 없던 패스만
                    Assert.Equal(ev.OtherId, t.BallHolderId(f));
                    checkedCatches++;
                }
            }
        }
        Assert.True(checkedCatches > 0);
    }

    // 패스를 고를 때만 길이를 위험으로 본다: 15ft까지는 그대로, 그 뒤 1ft마다 살피는 폭 +0.1ft(최대 2.5ft)와 점수 -1
    [Fact]
    public void PassRisk_GrowsWithLengthPast15Feet_ForTheChoiceOnly()
    {
        Assert.Equal(0, SpatialPassRisk.ExtraRadius(150));
        Assert.Equal(0, SpatialPassRisk.ChoiceCost(150));
        Assert.Equal(15, SpatialPassRisk.ExtraRadius(300));
        Assert.Equal(15, SpatialPassRisk.ChoiceCost(300));
        Assert.Equal(SpatialTuning.PassRiskRadiusMax, SpatialPassRisk.ExtraRadius(600));
    }

    // 긴 패스를 위험하게 보니 하프코트에서 30ft 넘는 패스를 덜 한다
    [Fact]
    public void LongPasses_AreRarer_FromRules16()
    {
        int before = 0, after = 0;
        for (int i = 0; i < Games; i++)
        {
            before += LongPasses(Run(i, passTravel: false));
            after += LongPasses(Run(i, passTravel: true));
        }
        Assert.True(after * 100 < before * 70, $"30ft+ passes {before} -> {after}");
    }

    // 프레임 사이에 패스가 하나뿐이고, 던진 자리와 받은 자리가 모두 프런트코트인 30ft 넘는 패스
    private static int LongPasses(SpatialRun run)
    {
        SpatialTrace t = run.Result.Trace!;
        int count = 0;
        for (int f = 1; f < t.FrameCount; f++)
        {
            int passes = 0;
            for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
            {
                if (run.Result.Events[e].Type == GameEventType.Pass) passes++;
            }
            if (passes != 1 || t.BallHolderId(f - 1) == 0 || t.BallHolderId(f) == 0 || t.OffenseSide(f - 1) != t.OffenseSide(f)) continue;
            if (t.BallY(f - 1) > HalfY || t.BallY(f) > HalfY) continue;
            long dx = t.BallX(f) - t.BallX(f - 1), dy = t.BallY(f) - t.BallY(f - 1);
            if (dx * dx + dy * dy > 300L * 300L) count++;
        }
        return count;
    }

    private const int HalfY = Court.HalfY;

    // 반응형 수비: 공 가진 선수가 방향을 확 바꾼 틱에, 공을 막는 수비는 속마음을 읽지 못하고 직전 방향으로 한 박자 더 간다
    [Fact]
    public void ReactiveDefense_IsLateOnADirectionChange_FromRules16()
    {
        (int along, int total) before = (0, 0), after = (0, 0);
        for (int i = 0; i < Games; i++)
        {
            Add(ref before, Run(i, passTravel: true, reactiveDefense: false));
            Add(ref after, Run(i, passTravel: true, reactiveDefense: true));
        }
        Assert.True(before.total > 50 && after.total > 50, $"reversals {before.total}/{after.total}");
        double was = before.along / (double)before.total, now = after.along / (double)after.total;
        Assert.True(now > was + 0.1, $"defender keeps going the old way {was:P0} -> {now:P0}");
    }

    private static void Add(ref (int along, int total) tally, SpatialRun run)
    {
        SpatialTrace t = run.Result.Trace!;
        for (int f = 1; f + 1 < t.FrameCount; f++)
        {
            int holder = t.BallHolderId(f), off = t.OffenseSide(f);
            if (holder == 0 || t.BallHolderId(f - 1) != holder || t.BallHolderId(f + 1) != holder) continue;
            if (t.OffenseSide(f - 1) != off || t.OffenseSide(f + 1) != off || t.EventCount(f + 1) != t.EventCount(f - 1)) continue;
            if (t.BallY(f) > Court.HalfY) continue;
            int slot = SlotOf(t, f, off, holder);
            if (slot < 0 || SlotOf(t, f - 1, off, holder) != slot || SlotOf(t, f + 1, off, holder) != slot) continue;
            long px = t.X(f, off, slot) - t.X(f - 1, off, slot), py = t.Y(f, off, slot) - t.Y(f - 1, off, slot);
            long nx = t.X(f + 1, off, slot) - t.X(f, off, slot), ny = t.Y(f + 1, off, slot) - t.Y(f, off, slot);
            if (px * px + py * py < 20 * 20 || nx * nx + ny * ny < 20 * 20 || px * nx + py * ny >= 0) continue;   // 2ft 넘게 움직이다 반대쪽으로 꺾은 틱만
            int def = 1 - off;
            long dx = t.X(f + 1, def, slot) - t.X(f, def, slot), dy = t.Y(f + 1, def, slot) - t.Y(f, def, slot);
            tally.total++;
            if (dx * px + dy * py > 0) tally.along++;
        }
    }

    // 빗나간 슛은 쏜 자리의 반대편으로 가장 많이 튄다 (규칙 판 16 전에는 양쪽이 같았다)
    [Fact]
    public void MissedShots_CaromMostlyToTheWeakSide_FromRules16()
    {
        (int weak, int total) before = (0, 0), after = (0, 0);
        for (int i = 0; i < Games; i++)
        {
            Caroms(ref before, Run(i, passTravel: true));
            Caroms(ref after, Run(i, passTravel: true, reboundCarom: true));
        }
        Assert.True(before.total > 200 && after.total > 200, $"misses {before.total}/{after.total}");
        double was = before.weak / (double)before.total, now = after.weak / (double)after.total;
        Assert.InRange(was, 0.35, 0.56);   // 가운데로 떨어진 공도 x 부호로 갈리니 양쪽 반반 언저리
        Assert.True(now > was + 0.1, $"weak side {was:P0} -> {now:P0}");
        Assert.InRange(now, 0.6, 0.85);
    }

    // 옆(6ft 바깥)에서 쏜 빗나간 슛(블록·자유투 제외)이 떨어진 곳: 공이 뜬 첫 프레임의 공 자리
    private static void Caroms(ref (int weak, int total) tally, SpatialRun run)
    {
        SpatialTrace t = run.Result.Trace!;
        for (int f = 1; f < t.FrameCount; f++)
        {
            if (t.BallHolderId(f - 1) == 0 || t.BallHolderId(f) != 0 || t.OffenseSide(f - 1) != t.OffenseSide(f)) continue;
            bool miss = false, other = false;
            for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
            {
                GameEvent ev = run.Result.Events[e];
                if (ev.Type == GameEventType.Shot && !ev.Made) miss = true;
                else if (ev.Type is GameEventType.Block or GameEventType.FreeThrow or GameEventType.Foul or GameEventType.Shot) other = true;
            }
            int sx = t.BallX(f - 1), lx = t.BallX(f);
            if (!miss || other || Math.Abs(sx) <= 60 || lx == 0) continue;
            tally.total++;
            if ((long)sx * lx < 0) tally.weak++;
        }
    }

    // 선수끼리 몸이 겹치지 않는다: 공이 살아 있는 프레임에서 두 선수가 1ft 안에 겹치는 일이 거의 없다 (규칙 판 16 전에는 프레임마다 흔했다)
    [Fact]
    public void Players_DoNotOverlap_FromRules16()
    {
        (long pairs, long frames) before = (0, 0), after = (0, 0);
        for (int i = 0; i < 10; i++)
        {
            Overlaps(ref before, Run(i, passTravel: true));
            Overlaps(ref after, Run(i, passTravel: true, bodySpacing: true));
        }
        double was = before.pairs / (double)before.frames, now = after.pairs / (double)after.frames;
        Assert.True(was > 0.1, $"before {was:F3} per frame");
        Assert.True(now < 0.01, $"after {now:F3} per frame");
    }

    // 공을 누가 쥐고 있고 이벤트가 없는 프레임 (리바운드 착지·자유투처럼 자리를 바로 정하는 순간은 뺀다)
    private static void Overlaps(ref (long pairs, long frames) tally, SpatialRun run)
    {
        SpatialTrace t = run.Result.Trace!;
        for (int f = 1; f < t.FrameCount; f++)
        {
            if (t.BallHolderId(f) == 0 || t.EventCount(f) != t.EventCount(f - 1)) continue;
            tally.frames++;
            for (int a = 0; a < 10; a++)
            {
                for (int b = a + 1; b < 10; b++)
                {
                    long dx = t.X(f, b / 5, b % 5) - t.X(f, a / 5, a % 5), dy = t.Y(f, b / 5, b % 5) - t.Y(f, a / 5, a % 5);
                    if (dx * dx + dy * dy < 100) tally.pairs++;
                }
            }
        }
    }

    // 관성: 서 있던 선수는 첫 0.5초에 6ft(가속)까지만 간다 (몸 간격으로 밀린 만큼은 더해질 수 있다). 규칙 판 16 전에는 바로 전력 질주했다
    [Fact]
    public void StandingPlayers_StartSlow_FromRules16()
    {
        int before = 0, after = 0, starts = 0;
        for (int i = 0; i < 10; i++)
        {
            before += FastStarts(Run(i, passTravel: true), out _);
            after += FastStarts(Run(i, passTravel: true, inertia: true), out int n);
            starts += n;
        }
        Assert.True(starts > 100, $"starts {starts}");
        Assert.True(before > 50, $"before {before}");
        Assert.Equal(0, after);
    }

    // 직전 틱에 거의 서 있던(0.5ft 미만) 선수가 다음 틱에 6ft + 몸 간격(1.8ft)보다 멀리 간 횟수. 그사이 이벤트가 없는 프레임만
    private static int FastStarts(SpatialRun run, out int starts)
    {
        SpatialTrace t = run.Result.Trace!;
        int fast = 0;
        starts = 0;
        for (int f = 1; f + 1 < t.FrameCount; f++)
        {
            if (t.EventCount(f + 1) != t.EventCount(f - 1) || t.OffenseSide(f - 1) != t.OffenseSide(f + 1)) continue;
            for (int side = 0; side < 2; side++)
            {
                for (int s = 0; s < 5; s++)
                {
                    int id = t.PlayerId(f, side, s);
                    if (t.PlayerId(f - 1, side, s) != id || t.PlayerId(f + 1, side, s) != id) continue;
                    long ax = t.X(f, side, s) - t.X(f - 1, side, s), ay = t.Y(f, side, s) - t.Y(f - 1, side, s);
                    if (ax * ax + ay * ay >= 25) continue;
                    starts++;
                    long bx = t.X(f + 1, side, s) - t.X(f, side, s), by = t.Y(f + 1, side, s) - t.Y(f, side, s);
                    int limit = SpatialTuning.AccelUnits + SpatialTuning.BodyGap + 2;
                    if (bx * bx + by * by > (long)limit * limit) fast++;
                }
            }
        }
        return fast;
    }

    // 매치업: 스크린에 바꿔 막고 속공 뒤 가까운 선수를 잡는다. 바뀐 매치업은 그 공격까지만이라 교체는 그대로 포지션 슬롯을 지키고, 코트에는 늘 5명이다
    [Fact]
    public void Matchups_SwitchOnScreens_AndPickUpInTransition_FromRules16()
    {
        long switches = 0, crosses = 0, before = 0;
        for (int i = 0; i < 10; i++)
        {
            SpatialRun off = SpatialSimulator.Run(new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(31000 + i)));
            before += off.Diagnostics.Switches + off.Diagnostics.CrossMatches;
            SpatialRun on = SpatialSimulator.Run(new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(31000 + i), matchups: true));
            switches += on.Diagnostics.Switches;
            crosses += on.Diagnostics.CrossMatches;
            foreach (var box in new[] { on.Result.Home, on.Result.Away })
            {
                Assert.Equal(5 * on.Result.GameLengthDs, box.Lines.Sum(l => l.TimeDs));
            }
        }
        Assert.Equal(0, before);
        Assert.True(switches > 50, $"switches {switches}");
        Assert.True(crosses > 30, $"cross matches {crosses}");
    }

    // 슛 판단: 경기 결과가 바뀌고(IQ가 판단에 들어간다), 같은 시드면 같은 경기가 나온다
    [Fact]
    public void ShotSense_ChangesTheGame_AndStaysDeterministic_FromRules16()
    {
        GameResult Play(bool sense) => SpatialSimulator.Simulate(new GameSetup(League.Teams[0], League.Teams[3], 31000, shotSense: sense));
        GameResult a = Play(true), b = Play(true), off = Play(false);
        Assert.Equal(a.Events.Count, b.Events.Count);
        Assert.Equal(a.Home.Lines.Sum(l => l.Fgm), b.Home.Lines.Sum(l => l.Fgm));
        Assert.NotEqual(a.Events.Count, off.Events.Count);
    }

    [Fact]
    public void Rules16_TurnsOnPassTravel_AndStaysOnInLaterRules()
    {
        Assert.True(SeasonRules.PlayerModeCurrent > SeasonRules.PassTravel);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PassTravel).UsesPassTravel);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.VeteranCare).UsesPassTravel);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.CatchFirst).UsesPassTravel);
    }
}
