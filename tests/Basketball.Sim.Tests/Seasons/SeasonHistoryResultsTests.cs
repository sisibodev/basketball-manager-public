using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 끝난 시즌에 플레이인과 플레이오프 결과가 남는다
public sealed class SeasonHistoryResultsTests
{
    private static SeasonSummary Finished(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Season season = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 8), seed);
        season.SimulateToEnd();
        return SeasonHistoryBook.Summarize(league, season, 1);
    }

    [Fact]
    public void Playoffs_AreKept_RoundByRound_AndEndWithTheChampion()
    {
        SeasonSummary s = Finished(71);

        Assert.Equal(15, s.Series.Length);
        Assert.Equal(8, s.Series.Count(x => x.Round == 1));
        Assert.All(s.Series, x => Assert.True(x.HighWins == 4 || x.LowWins == 4));
        SeasonSeriesLine finals = s.Series.Single(x => x.Round == 4);
        Assert.Equal(s.ChampionId, finals.HighWins == 4 ? finals.HighId : finals.LowId);
    }

    [Fact]
    public void PlayIn_IsKept_WithEveryGamesWinner()
    {
        SeasonSummary s = Finished(72);

        Assert.Equal(6, s.PlayIn.Length);
        Assert.All(s.PlayIn, g => Assert.Contains(g.WinnerId, new[] { g.HomeId, g.AwayId }));
    }

    [Fact]
    public void PlayInLosers_FinishAsPlayInOut_TeamsBelowTheTopTen_AsPlayoffOut()
    {
        SeasonSummary s = Finished(73);

        Assert.Equal(4, s.Teams.Count(t => t.Finish == "플레이인 탈락"));
        Assert.All(s.Teams.Where(t => t.Rank <= 6), t => Assert.NotEqual("플레이인 탈락", t.Finish));
        Assert.All(s.Teams.Where(t => t.Rank > 10), t => Assert.Equal("플레이오프 탈락", t.Finish));
    }
}
