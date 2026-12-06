using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 27: 공이 살아 있을 때(수비 리바운드·스틸 직후) 작전 타임은 공을 가진 팀만 부르고,
// 부르면 그 자리에서 이어 가지 않고 가까운 사이드라인에서 인바운드로 다시 시작한다
public sealed class SpatialTimeoutInboundTests
{
    // 라이브 볼 작전 타임은 드물다 (대부분 상대 득점 뒤 데드볼에 부른다)
    private static readonly ulong[] Seeds = Enumerable.Range(1, 48).Select(i => (ulong)i).ToArray();

    private static GameResult Game(ulong seed, bool rules27)
    {
        League league = TestLeagues.Generate(2727, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: rules27);
        return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
    }

    // 작전 타임 하나: 공이 살아 있었으면 그때 공을 가진 팀, 작전 타임 뒤 첫 프레임 (쿼터가 끝나 프레임이 없으면 빠진다)
    private readonly record struct TimeoutAt(int CalledBy, int? Holder, int Frame, SpatialTrace Trace);

    private static List<TimeoutAt> Timeouts(GameResult r)
    {
        var list = new List<TimeoutAt>();
        SpatialTrace t = r.Trace!;
        for (int i = 0; i < r.Events.Count; i++)
        {
            GameEvent e = r.Events[i];
            if (e.Type != GameEventType.Timeout) continue;
            int? holder = null;
            for (int j = i - 1; j >= 0; j--)
            {
                GameEvent before = r.Events[j];
                if (before.Type is GameEventType.Substitution or GameEventType.Timeout) continue;
                if ((before.Type == GameEventType.Rebound && !before.Offensive) || before.Type == GameEventType.Steal) holder = before.Team;
                break;
            }
            for (int f = 0; f < t.FrameCount; f++)
            {
                if (t.EventCount(f) <= i) continue;
                list.Add(new TimeoutAt(e.Team, holder, f, t));
                break;
            }
        }
        return list;
    }

    private static bool OnSideline(SpatialTrace t, int f) => System.Math.Abs(t.BallX(f)) == Court.SideX;
    private static bool Inbounding(SpatialTrace t, int f) => t.HandlerMove(f) == SpatialTrace.MoveInbound;

    [Fact]
    public void Rules27_LiveTimeout_IsCalledByTheTeamWithTheBall_AndRestartsFromTheSideline()
    {
        int live = 0;
        foreach (ulong seed in Seeds)
        {
            foreach (TimeoutAt x in Timeouts(Game(seed, rules27: true)))
            {
                if (x.Holder == null) continue;
                live++;
                Assert.Equal(x.Holder.Value, x.CalledBy);
                Assert.True(Inbounding(x.Trace, x.Frame), $"seed {seed}: frame {x.Frame} after the timeout is not an inbound");
                Assert.True(OnSideline(x.Trace, x.Frame), $"seed {seed}: ball x {x.Trace.BallX(x.Frame)} is not on the sideline");
            }
        }
        Assert.True(live >= 3, $"live-ball timeouts {live}");
    }

    // 판 26 이하: 공이 살아 있을 때 작전 타임 뒤에도 그 자리에서 이어 간다 (예전 경기 그대로)
    [Fact]
    public void Rules26_LiveTimeout_KeepsPlayingFromWherePlayStopped()
    {
        int live = 0, carriedOn = 0;
        foreach (ulong seed in Seeds)
        {
            foreach (TimeoutAt x in Timeouts(Game(seed, rules27: false)))
            {
                if (x.Holder == null) continue;
                live++;
                if (!Inbounding(x.Trace, x.Frame)) carriedOn++;
            }
        }
        Assert.True(live > 0, "live-ball timeouts under rules 26");
        Assert.True(carriedOn > 0, $"{carriedOn} of {live} carried on without an inbound");
    }

    [Fact]
    public void TimeoutInbounds_AreRules27PlayerMode()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.TimeoutInbounds);
        Assert.True(SeasonRules.Latest >= SeasonRules.TimeoutInbounds);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TimeoutInbounds).UsesTimeoutInbounds);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.GoldenGenerations).UsesTimeoutInbounds);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesTimeoutInbounds);
    }
}
