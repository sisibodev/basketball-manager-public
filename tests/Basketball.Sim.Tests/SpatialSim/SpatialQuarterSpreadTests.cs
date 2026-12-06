using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 14: 2~4쿼터 시작에 열 명이 센터라인에 일렬로 서지 않고 인바운드 대형으로 벌려 선다
public sealed class SpatialQuarterSpreadTests
{
    private static GameResult Game(bool spread, int i)
    {
        League league = TestLeagues.Generate(91, teamCount: 4);
        return SpatialSimulator.Run(new GameSetup(league.Teams[i % 4], league.Teams[(i + 1) % 4], (ulong)(300 + i), homeAiCoach: true, awayAiCoach: true,
            roleBasedPlay: true, quarterlyCoaching: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: spread),
            new SpatialOptions { RecordTrace = true }).Result;
    }

    // 2~4쿼터 첫 기록 프레임에서 프런트코트(하프라인보다 공격 골대 쪽)에 선 공격 선수 수
    private static List<int> FrontcourtAtQuarterStarts(GameResult r)
    {
        SpatialTrace t = r.Trace!;
        var counts = new List<int>();
        for (int period = 2; period <= 4; period++)
        {
            int startDs = r.Events.First(e => e.Type == GameEventType.PeriodStart && e.Period == period).TimeDs;
            int f = Enumerable.Range(0, t.FrameCount).First(k => t.TimeDs(k) > startDs);
            int side = t.OffenseSide(f);
            counts.Add(Enumerable.Range(0, 5).Count(s => t.Y(f, side, s) < Court.HalfY));
        }
        return counts;
    }

    [Fact]
    public void QuarterStarts_SpreadIntoAnInboundSet_FromRules14()
    {
        for (int i = 0; i < 4; i++)
        {
            Assert.All(FrontcourtAtQuarterStarts(Game(spread: true, i)), n => Assert.True(n >= 2, $"frontcourt players at a quarter start: {n}"));
            Assert.All(FrontcourtAtQuarterStarts(Game(spread: false, i)), n => Assert.Equal(0, n));
        }
    }

    [Fact]
    public void PlayerMode_UsesRules14()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.QuarterSpread);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.QuarterSpread).UsesQuarterSpread);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.LastShots).UsesQuarterSpread);
    }
}
