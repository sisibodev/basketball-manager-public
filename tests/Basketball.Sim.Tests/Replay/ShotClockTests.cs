using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;

namespace Basketball.Sim.Tests.Replay;

// 재생 화면의 24초 공격 시간
public sealed class ShotClockTests
{
    private static ReplayTimeline Timeline(ulong seed)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        return ReplayTimeline.Build(GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed)));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void EveryShot_IsTakenBeforeTheShotClockRunsOut(ulong seed)
    {
        ReplayTimeline t = Timeline(seed);
        ShotClock clock = ShotClock.Build(t);

        foreach (ReplayFrame f in t.Frames.Where(f => f.Event.Type == GameEventType.Shot))
        {
            Assert.InRange(clock.RemainingDs(f.TimeDs - 1), 1, ShotClock.FullDs);
        }
    }

    [Fact]
    public void Clock_NeverGoesUp_WithinAPossession()
    {
        ReplayTimeline t = Timeline(3);
        ShotClock clock = ShotClock.Build(t);
        var resets = new HashSet<int>(t.Frames.Select(f => f.TimeDs));

        for (int ds = 1; ds < t.LengthDs; ds++)
        {
            if (resets.Contains(ds)) continue;
            Assert.True(clock.RemainingDs(ds) <= clock.RemainingDs(ds - 1), $"clock went up at {ds}");
        }
    }

    [Fact]
    public void OffensiveRebound_ResetsTo14()
    {
        ReplayTimeline t = Timeline(4);
        ShotClock clock = ShotClock.Build(t);
        ReplayFrame rebound = t.Frames.Where((f, i) => f.Event.Type == GameEventType.Rebound && f.Event.Offensive && BlockBefore(t, i) < 0)
            .First(f => t.Frames.Last(x => x.TimeDs == f.TimeDs).Event.Type == GameEventType.Rebound);

        Assert.Equal(ShotClock.OffensiveReboundDs, clock.RemainingDs(rebound.TimeDs));
    }

    // 블록당한 슛을 공격 팀이 다시 잡으면 림에 안 닿았으니 14초로 돌리지 않고 남은 시간을 이어 간다 (최소 2초, 시뮬과 같다)
    [Fact]
    public void OffensiveRebound_AfterABlock_KeepsTheClock()
    {
        int checkedCount = 0, kept = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            ReplayTimeline t = SpatialTimeline(seed);
            ShotClock clock = ShotClock.Build(t);
            for (int i = 0; i < t.Frames.Count; i++)
            {
                GameEvent e = t.Frames[i].Event;
                if (e.Type != GameEventType.Rebound || !e.Offensive) continue;
                if (t.Frames.Last(x => x.TimeDs == e.TimeDs).Event.Type != GameEventType.Rebound) continue;   // 같은 순간 다른 이벤트가 시계를 정한다
                int block = BlockBefore(t, i);
                if (block < 0) continue;
                int expected = Math.Max(BlockMinDs, clock.RemainingDs(t.Frames[block].TimeDs));
                Assert.Equal(expected, clock.RemainingDs(e.TimeDs));
                checkedCount++;
                if (expected != ShotClock.OffensiveReboundDs) kept++;
            }
        }
        Assert.True(checkedCount > 0, "some blocked shots were recovered by the offense");
        Assert.True(kept > 0, "the kept clock differs from the 14 s reset");
    }

    private const int BlockMinDs = 20;

    // 이 공격 리바운드 바로 앞(그 슛 이후)에 블록이 있었으면 그 프레임 번호, 없으면 -1
    private static int BlockBefore(ReplayTimeline t, int index)
    {
        for (int k = index - 1; k >= 0; k--)
        {
            GameEventType type = t.Frames[k].Event.Type;
            if (type == GameEventType.Block) return k;
            if (type == GameEventType.Shot || type == GameEventType.Rebound || type == GameEventType.FreeThrow
                || type == GameEventType.Turnover || type == GameEventType.Steal || type == GameEventType.PeriodStart) return -1;
        }
        return -1;
    }

    private static ReplayTimeline SpatialTimeline(ulong seed)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true, heaveStats: true);
        return ReplayTimeline.Build(Basketball.Sim.SpatialSim.SpatialSimulator.Simulate(setup));
    }
}
