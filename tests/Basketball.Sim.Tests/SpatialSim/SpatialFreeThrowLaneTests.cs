using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 36: NBA 자유투 대형 (규칙 9)과 리바운드 순간 이동 없음. 판 35 이하가 그대로인 것은 골든·해시 테스트가 지킨다
public sealed class SpatialFreeThrowLaneTests
{
    private const int Games = 40;
    private static readonly League League = TestLeagues.Generate(3636, teamCount: 4);

    // 그 선수가 전력으로 0.5초에 가는 거리 (SpatialWorld.SpeedUnits, 컨디션 100%) + 몸 겹침을 떼어 놓는 거리 + 반올림 여유
    private static readonly Dictionary<int, int> MaxStep = League.Teams.SelectMany(t => t.Roster)
        .ToDictionary(p => p.Id, p => 50 + p.Ratings[RatingId.Speed] * 2 / 3 + SpatialTuning.BodyGap + 2);

    private readonly ITestOutputHelper _out;

    public SpatialFreeThrowLaneTests(ITestOutputHelper output) => _out = output;

    private static GameSetup Setup(ulong seed, bool rules36) =>
        new GameSetup(League.Teams[(int)(seed % 4)], League.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true,
            heaveStats: true, freeThrowLane: rules36);

    private static GameResult Play(ulong seed, bool rules36) =>
        SpatialSimulator.Run(Setup(seed, rules36), new SpatialOptions { RecordTrace = true }).Result;

    [Fact]
    public void FreeThrowLane_IsRules36PlayerMode()
    {
        Assert.Equal(36, SeasonRules.FreeThrowLane);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.FreeThrowLane);   // 판 37(FA 영입 요청)부터 육성 모드는 판 37 (판 36을 포함한다)
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PlayerModeCurrent).UsesFreeThrowLane);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FreeThrowLane).UsesFreeThrowLane);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.HomeAwayForm).UsesFreeThrowLane);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesFreeThrowLane);   // 감독 모드(기존 시뮬)는 해당 없음
    }

    // ── 대형: 누가 어느 칸에 서나 ──

    private static SpatialWorld World(ulong seed)
    {
        var setup = new GameSetup(League.Teams[0], League.Teams[1], seed, freeThrowLane: true);
        var g = new GameState(setup);
        for (int side = 0; side < 2; side++) Rotation.SetStarters(g, g.Teams[side], setup.StartersOf(side), false);
        var w = new SpatialWorld(g, new SpatialDiagnostics(), null) { FreeThrowLane = true };
        w.SetupFormation(0);
        return w;
    }

    private static bool At(SpatialWorld w, int side, int slot, int x, int y) => w.X[side][slot] == x && w.Y[side][slot] == y;

    // 리바운드 가중치 순서 (같으면 앞 슬롯)
    private static List<int> Ranked(PlayerState[] court, bool offensive, int skip) =>
        Enumerable.Range(0, 5).Where(i => i != skip)
            .OrderByDescending(i => ShotModel.ReboundWeight(court[i], offensive)).ThenBy(i => i).ToList();

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void LineUp_FollowsNbaRule9_ByReboundingNotBySlot(int shooterSlot)
    {
        SpatialWorld w = World(7);
        int o = w.OffSide, d = w.DefSide;
        FreeThrowLane.LineUp(w, w.Off.Court[shooterSlot]);

        List<int> def = Ranked(w.Def.Court, offensive: false, skip: -1);
        List<int> off = Ranked(w.Off.Court, offensive: true, skip: shooterSlot);
        int lx = SpatialTuning.LaneSpaceX;
        // 골대에 가장 가까운 칸 양쪽은 수비 리바운드가 가장 좋은 둘, 셋째 칸은 그다음 수비
        Assert.True(At(w, d, def[0], -lx, SpatialTuning.LaneLowY));
        Assert.True(At(w, d, def[1], lx, SpatialTuning.LaneLowY));
        Assert.True(At(w, d, def[2], -lx, SpatialTuning.LaneThirdY));
        // 그다음 칸 양쪽은 슈터를 뺀 공격 리바운드가 가장 좋은 둘 (슈터가 4·5번 슬롯이어도 칸이 비지 않는다)
        Assert.True(At(w, o, off[0], -lx, SpatialTuning.LaneSecondY));
        Assert.True(At(w, o, off[1], lx, SpatialTuning.LaneSecondY));
        // 나머지는 3점선 밖 (슈터 제외)
        foreach (int i in new[] { def[3], def[4] }) Assert.True(Court.ToRim(w.X[d][i], w.Y[d][i]) >= Court.ThreeArc, $"def {i}");
        foreach (int i in new[] { off[2], off[3] }) Assert.True(Court.ToRim(w.X[o][i], w.Y[o][i]) >= Court.ThreeArc, $"off {i}");
        // 레인 표시: 수비 셋, 공격 둘
        Assert.Equal(3, w.FtLane[d].Count(b => b));
        Assert.Equal(2, w.FtLane[o].Count(b => b));
        Assert.False(w.FtLane[o][shooterSlot]);
        Assert.Equal(shooterSlot, w.FtShooterSlot);
        // 칸은 레인(폭 16ft) 바로 바깥
        Assert.InRange(lx, Court.PaintHalfWidth + 1, Court.PaintHalfWidth + 20);
    }

    [Fact]
    public void LineUp_TopReboundingCenterInAGuardSlot_StandsInTheLane_NotAtTheArc()
    {
        SpatialWorld w = World(11);
        int o = w.OffSide, d = w.DefSide;
        // 양 팀 모두 리바운드가 가장 좋은 선수를 0번 슬롯(가드 자리)으로 옮긴다
        foreach (int side in new[] { o, d })
        {
            PlayerState[] court = w.G.Teams[side].Court;
            int best = Ranked(court, offensive: side == o, skip: -1)[0];
            (court[0], court[best]) = (court[best], court[0]);
            court[0].Slot = 0;
            court[best].Slot = best;
        }
        int shooter = Ranked(w.Off.Court, offensive: true, skip: 0)[3];   // 공격 리바운드가 약한 선수가 쏜다
        FreeThrowLane.LineUp(w, w.Off.Court[shooter]);
        Assert.True(w.FtLane[d][0] && w.Y[d][0] == SpatialTuning.LaneLowY, "best defensive rebounder on the low block");
        Assert.True(w.FtLane[o][0] && w.Y[o][0] == SpatialTuning.LaneSecondY, "best offensive rebounder in the second space");
    }

    // ── 경기: 빗나간 자유투 리바운드와 잡는 선수의 움직임 ──

    private sealed class Stats
    {
        public int FtRebounds, FtDefense, FtOutside, FtShooter, FtMaxStep;
        public int Rebounds, MaxStepSeen, Over;
        public double DefShare => (double)FtDefense / Math.Max(1, FtRebounds);
        public double OutsideShare => (double)FtOutside / Math.Max(1, FtRebounds);
    }

    // 프레임 f에서 id 선수의 좌표를 프레임 toFrame의 공격 기준 좌표로
    private static (int X, int Y) Pos(SpatialTrace t, int f, int id, int toFrame)
    {
        for (int s = 0; s < 2; s++)
        {
            for (int i = 0; i < 5; i++)
            {
                if (t.PlayerId(f, s, i) != id) continue;
                int x = t.X(f, s, i), y = t.Y(f, s, i);
                return t.OffenseSide(f) == t.OffenseSide(toFrame) ? (x, y) : (-x, Court.HoopGap - y);
            }
        }
        return (int.MinValue, 0);
    }

    private static int FrameOf(SpatialTrace t, int eventIndex)
    {
        for (int f = 0; f < t.FrameCount; f++)
        {
            if (t.EventCount(f) > eventIndex) return f;
        }
        return -1;
    }

    // 리바운드를 잡은 선수가 공이 뜬 프레임부터 리바운드를 잡은 프레임까지 한 프레임에 움직인 가장 먼 거리.
    // 리바운드와 그 프레임 사이에 다른 일(쿼터 끝·작전 타임 등)이 끼면 마지막 칸은 데드볼 자리 이동이라 빼고 본다
    private static int MaxRebounderStep(SpatialTrace t, int from, int rebFrame, int rebEvent, int id)
    {
        int max = 0;
        int last = t.EventCount(rebFrame) == rebEvent + 1 ? rebFrame : rebFrame - 1;
        for (int f = from + 1; f <= last; f++)
        {
            var a = Pos(t, f - 1, id, f);
            var b = Pos(t, f, id, f);
            if (a.X == int.MinValue || b.X == int.MinValue) continue;
            int dx = b.X - a.X, dy = b.Y - a.Y;
            max = Math.Max(max, (int)Math.Sqrt((double)dx * dx + (double)dy * dy));
        }
        return max;
    }

    private static Stats Measure(bool rules36)
    {
        var m = new Stats();
        for (ulong seed = 1; seed <= Games; seed++)
        {
            GameResult r = Play(seed, rules36);
            SpatialTrace t = r.Trace!;
            for (int e = 1; e < r.Events.Count; e++)
            {
                GameEvent reb = r.Events[e];
                if (reb.Type != GameEventType.Rebound) continue;
                int rf = FrameOf(t, e);
                if (rf < 1) continue;
                // 공이 손을 떠나기 직전 프레임 (공을 쥔 마지막 프레임)
                int from = rf - 1;
                while (from > 0 && t.BallHolderId(from) == 0) from--;
                m.Rebounds++;
                int step = MaxRebounderStep(t, from, rf, e, reb.PlayerId);
                m.MaxStepSeen = Math.Max(m.MaxStepSeen, step);
                if (step > MaxStep[reb.PlayerId]) m.Over++;

                GameEvent prev = r.Events[e - 1];
                if (prev.Type != GameEventType.FreeThrow || prev.Made) continue;
                m.FtRebounds++;
                if (reb.Team != prev.Team) m.FtDefense++;
                // 마지막 자유투를 던질 때 잡은 선수가 선 자리: 슈터이거나 레인 칸 밖(림 20ft 밖)
                var start = Pos(t, from, reb.PlayerId, from);
                if (reb.PlayerId == prev.PlayerId) m.FtShooter++;
                if (reb.PlayerId == prev.PlayerId || Court.ToRim(start.X, start.Y) >= 200) m.FtOutside++;
                m.FtMaxStep = Math.Max(m.FtMaxStep, step);
            }
        }
        return m;
    }

    private static readonly Lazy<Stats> Old = new(() => Measure(rules36: false));
    private static readonly Lazy<Stats> New = new(() => Measure(rules36: true));

    private void Report()
    {
        foreach ((string name, Stats m) in new[] { ("rules 35", Old.Value), ("rules 36", New.Value) })
        {
            _out.WriteLine($"{name}: FT rebounds {m.FtRebounds}, defense {m.DefShare:P1}, shooter/outside the lane {m.OutsideShare:P1} (shooter {m.FtShooter}), FT max step {m.FtMaxStep}; "
                + $"all rebounds {m.Rebounds}, max step {m.MaxStepSeen}, faster than own sprint: {m.Over}");
        }
    }

    [Fact]
    public void MissedFreeThrows_AreReboundedByLanePlayers_MostlyDefense()
    {
        Report();
        Stats m = New.Value;
        Assert.True(m.FtRebounds >= 60, $"FT rebounds {m.FtRebounds}");
        // NBA: 빗나간 자유투 리바운드의 약 85~90%를 수비가 잡는다
        Assert.InRange(m.DefShare, 0.78, 0.95);
        // 3점선 밖에서 기다리던 선수는 거의 못 잡고, 림에 닿은 뒤 따라 들어오는 슈터도 드물다
        double perimeter = (double)(m.FtOutside - m.FtShooter) / m.FtRebounds, shooter = (double)m.FtShooter / m.FtRebounds;
        Assert.True(perimeter <= 0.01, $"perimeter {perimeter:P1}");
        Assert.True(shooter <= 0.05, $"shooter {shooter:P1}");
        Assert.True(Old.Value.OutsideShare >= 0.15, $"before rules 36 {Old.Value.OutsideShare:P1}");
    }

    [Fact]
    public void Rebounder_NeverMovesFasterThanASprint_FromRules36()
    {
        Report();
        Assert.Equal(0, New.Value.Over);
        Assert.True(Old.Value.Over > 0, "before rules 36 the rebounder jumped to the ball");
    }
}
