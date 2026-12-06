using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Records;

namespace Basketball.Sim.Tests.Records;

// 등번호 명성: OVR이 아니라 업적으로 선호 번호를 지킨다
public sealed class PrestigeTests
{
    private static (League league, Player star, Player strong) TwoOnOneTeam()
    {
        League league = TestLeagues.Generate(41);
        List<Player> roster = league.Teams[0].Roster.OrderByDescending(p => p.Ovr).ToList();
        Player strong = roster[0];                 // 팀에서 OVR이 가장 높다
        Player star = roster[roster.Count - 1];    // OVR은 가장 낮지만 업적이 많다
        league.Careers[strong.Id] = new CareerPeak { PlayerId = strong.Id, Jersey = 7 };
        league.Careers[star.Id] = new CareerPeak { PlayerId = star.Id, Jersey = 7, Mvps = 2, Titles = 4 };
        return (league, star, strong);
    }

    [Fact]
    public void Assign_GivesTheSharedNumberToTheMoreDecoratedPlayer_EvenWithLowerOvr()
    {
        (League league, Player star, Player strong) = TwoOnOneTeam();
        Assert.True(star.Ovr < strong.Ovr);

        Dictionary<int, int> numbers = Prestige.Assign(league, league.Teams[0].Roster);

        Assert.Equal(7, numbers[star.Id]);
        Assert.NotEqual(7, numbers[strong.Id]);
        Assert.Equal(numbers.Count, numbers.Values.Distinct().Count());
    }

    [Fact]
    public void Of_CountsAchievementsNotOvr()
    {
        (League league, Player star, Player strong) = TwoOnOneTeam();
        int expected = star.YearsPro * Prestige.SeasonPoints + 2 * Prestige.MvpPoints + 4 * Prestige.TitlePoints;

        Assert.Equal(expected, Prestige.Of(league, star));
        Assert.True(Prestige.Of(league, star) > Prestige.Of(league, strong));
    }

    [Fact]
    public void PreferredJersey_FallsBackToTheIdNumber_WithoutARecord()
    {
        League league = TestLeagues.Generate(41);
        Player p = league.Teams[1].Roster[0];

        Assert.Equal(Prestige.HashJersey(p.Id), Prestige.PreferredJersey(league, p));
        Assert.Equal(Prestige.HashJersey(p.Id), Prestige.PreferredJersey(null, p));
    }

    [Fact]
    public void Pins_AreGivenFirst()
    {
        (League league, Player star, _) = TwoOnOneTeam();
        Player rookie = league.Teams[0].Roster.First(p => p.Id != star.Id);

        Dictionary<int, int> numbers = Prestige.Assign(league, league.Teams[0].Roster, new Dictionary<int, int> { [rookie.Id] = 7 });

        Assert.Equal(7, numbers[rookie.Id]);
        Assert.NotEqual(7, numbers[star.Id]);
    }

    private static string Names(string prefix) => string.Join(",", Enumerable.Range(0, 20).Select(i => $"\"{prefix}{i}\""));

    [Fact]
    public void PackHonors_BecomeTheStartingCareerRecord()
    {
        string json = $$"""
            {
              "id": "test",
              "firstNames": [{{Names("F")}}],
              "lastNames": [{{Names("L")}}],
              "teams": [
                { "abbr": "AAA", "city": "Alpha", "nickname": "Ants", "conference": "East" },
                { "abbr": "BBB", "city": "Beta", "nickname": "Bees", "conference": "West" }
              ],
              "players": [{ "name": "Star Guy", "team": "AAA", "positions": ["PG"], "tier": "superstar", "age": 30,
                            "jersey": 30, "mvps": 2, "titles": 4, "finalsMvps": 1, "allStars": 11 }]
            }
            """;
        DataPack pack = DataPackLoader.Parse(json, "inline");

        League league = LeagueGenerator.Generate(pack, new LeagueOptions(0), 5);

        Player star = league.Teams[0].Roster.Single(p => p.Name == "Star Guy");
        CareerPeak c = league.Careers[star.Id];
        Assert.Equal((30, 2, 4, 1, 11), (c.Jersey!.Value, c.Mvps, c.Titles, c.FinalsMvps, c.AllStars));
        Assert.Equal(30, Prestige.PreferredJersey(league, star));
    }

    [Fact]
    public void PackHonors_RejectsAnOutOfRangeJersey()
    {
        Assert.Throws<DataPackException>(() => new PlayerHonors("x", 100, 0, 0, 0, 0));
    }
}
