using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 12: 위치 기반 시뮬 득점 밸런스. 한 선수에게 득점이 몰리지 않고, 판 11 이하 경기는 그대로다
public sealed class SpatialBalanceTests
{
    private static List<GameResult> Games(bool balance, int count = 24)
    {
        League league = TestLeagues.Generate(77, teamCount: 6);
        var games = new List<GameResult>();
        for (int i = 0; i < count; i++)
        {
            Team home = league.Teams[i % 6], away = league.Teams[(i + 1 + i / 6) % 6];
            if (home.Id == away.Id) away = league.Teams[(i + 2) % 6];
            games.Add(SpatialSimulator.Simulate(new GameSetup(home, away, (ulong)(500 + i), homeAiCoach: true, awayAiCoach: true,
                roleBasedPlay: true, quarterlyCoaching: true, inboundPasses: true, spatialBalance12: balance)));
        }
        return games;
    }

    private static double TopScorer(List<GameResult> games) =>
        games.Average(r => r.Home.Lines.Concat(r.Away.Lines).Max(l => l.Points));

    [Fact]
    public void Balance12_SpreadsTheScoring_AwayFromOneStar()
    {
        double before = TopScorer(Games(balance: false)), after = TopScorer(Games(balance: true));
        Assert.True(after < before - 5, $"top scorer {before:0.0} → {after:0.0}");
        Assert.InRange(after, 24, 38);
    }

    [Fact]
    public void Balance12_IsOnlyForRules12AndLater()
    {
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.InboundPass, myPlayerId: 1).UsesSpatialBalance);
        Assert.True(new SeasonOptions(rulesVersion: SeasonRules.SpatialBalance, myPlayerId: 1).UsesSpatialBalance);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.SpatialBalance, "player mode starts on a balanced rules version");
        Assert.NotEqual(Games(false, 1)[0].Hash, Games(true, 1)[0].Hash);
    }
}
