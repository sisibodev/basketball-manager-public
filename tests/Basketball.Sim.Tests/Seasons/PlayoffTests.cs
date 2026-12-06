using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

public sealed class PlayoffTests
{
    [Theory]
    [InlineData(2, new[] { 1, 2 })]
    [InlineData(4, new[] { 1, 4, 2, 3 })]
    [InlineData(8, new[] { 1, 8, 4, 5, 2, 7, 3, 6 })]
    public void SeedOrder_FollowsStandardBracket(int teams, int[] expected)
    {
        Assert.Equal(expected, PlayoffBracket.SeedOrder(teams));
    }

    [Fact]
    public void Series_EndsAtFourWins_WithTwoTwoOneOneOneHomeCourt()
    {
        var s = new PlayoffSeries(1, 0, highId: 10, highSeed: 1, lowId: 20, lowSeed: 8);
        var homes = new List<int>();

        int[] winners = { 10, 20, 20, 10, 20, 10, 10 };
        foreach (int w in winners)
        {
            homes.Add(s.NextHomeId);
            s.RecordWin(w);
        }

        Assert.Equal(new[] { 10, 10, 20, 20, 10, 20, 10 }, homes);
        Assert.True(s.IsOver);
        Assert.Equal(10, s.WinnerId);
        Assert.Throws<InvalidOperationException>(() => s.RecordWin(10));
    }

    [Fact]
    public void Bracket_SeedsEightPerConference_AndCrownsOneChampion()
    {
        League league = TestLeagues.Generate(8);
        var standings = new Standings(league);
        // 팀 Id가 작을수록 많이 이기는 가상 시즌
        foreach (Team a in league.Teams)
            foreach (Team b in league.Teams)
                if (a.Id < b.Id) standings.Record(a.Id, b.Id, 101, 100);

        PlayoffBracket bracket = PlayoffBracket.Create(standings, league, 8);
        Assert.Equal(8, bracket.CurrentRound.Count);
        Assert.All(bracket.CurrentRound, s => Assert.Equal(9, s.HighSeed + s.LowSeed));

        int finalsPools = 0;
        while (!bracket.IsComplete)
        {
            foreach (PlayoffSeries s in bracket.CurrentRound)
            {
                while (!s.IsOver) s.RecordWin(s.HighId); // 상위 시드가 항상 이김
            }
            bracket.AdvanceIfRoundComplete();
            if (!bracket.IsComplete && bracket.CurrentRound.Count == 1) finalsPools = bracket.CurrentRound[0].Pool;
        }

        Assert.Equal(4, bracket.Rounds.Count);
        Assert.Equal(-1, finalsPools);
        Assert.Equal(standings.Ranked()[0].TeamId, bracket.ChampionId);
    }

    [Fact]
    public void SmallLeague_ShrinksBracketToConferenceSize()
    {
        League league = TestLeagues.Generate(8, teamCount: 8); // 동·서 4팀씩
        var standings = new Standings(league);

        PlayoffBracket bracket = PlayoffBracket.Create(standings, league, 8);

        Assert.Equal(4, bracket.CurrentRound.Count); // 4팀 풀 × 2 → 1라운드 4시리즈
    }
}
