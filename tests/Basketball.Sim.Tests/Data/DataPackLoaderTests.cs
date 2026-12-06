using Basketball.Sim.Data;
using Basketball.Sim.IO;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Data;

public sealed class DataPackLoaderTests
{
    private static string Names(int n, string prefix) =>
        string.Join(",", Enumerable.Range(0, n).Select(i => $"\"{prefix}{i}\""));

    private static string PackJson(string teams, string players = "[]") => $$"""
        {
          "id": "test",
          "firstNames": [{{Names(20, "F")}}],
          "lastNames": [{{Names(20, "L")}}],
          "teams": {{teams}},
          "players": {{players}}
        }
        """;

    private const string TwoTeams = """
        [
          { "abbr": "AAA", "city": "Alpha", "nickname": "Ants", "conference": "East" },
          { "abbr": "BBB", "city": "Beta", "nickname": "Bees", "conference": "West" }
        ]
        """;

    [Fact]
    public void Parse_ReadsTeamsNamesAndFeaturedPlayers()
    {
        string players = """
            [{ "name": "Sample Guy", "team": "AAA", "positions": ["SF", "PF"], "tier": "star",
               "age": 27, "heightCm": 203, "strengths": ["three", "iq"], "weaknesses": ["block"] }]
            """;

        DataPack pack = DataPackLoader.Parse(PackJson(TwoTeams, players), "inline");

        Assert.Equal("test", pack.Id);
        Assert.Equal(20, pack.FirstNames.Count);
        Assert.Equal("Alpha Ants", pack.Teams[0].FullName);
        Assert.Equal(Conference.West, pack.Teams[1].Conference);

        FeaturedPlayer p = Assert.Single(pack.FeaturedPlayers);
        Assert.Equal(Position.SF, p.Primary);
        Assert.Equal(Position.PF, p.Secondary);
        Assert.Equal(PlayerTier.Star, p.Tier);
        Assert.Equal(new[] { RatingId.Three, RatingId.IQ }, p.Strengths);
        Assert.Equal(new[] { RatingId.Block }, p.Weaknesses);
    }

    [Fact]
    public void Parse_RejectsDuplicateTeamAbbr()
    {
        string teams = """
            [
              { "abbr": "AAA", "city": "Alpha", "nickname": "Ants", "conference": "East" },
              { "abbr": "AAA", "city": "Beta", "nickname": "Bees", "conference": "West" }
            ]
            """;

        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(PackJson(teams), "inline"));
        Assert.Contains("duplicate team abbr", ex.Message);
    }

    [Fact]
    public void Parse_RejectsPlayerOnUnknownTeam()
    {
        string players = """[{ "name": "Lost Guy", "team": "ZZZ", "positions": ["PG"], "tier": "role" }]""";

        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(PackJson(TwoTeams, players), "inline"));
        Assert.Contains("unknown team 'ZZZ'", ex.Message);
    }

    [Theory]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": ["QB"], "tier": "role" }]""", "position")]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": [], "tier": "role" }]""", "position")]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": ["PG"], "tier": "legend" }]""", "tier")]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": ["PG"], "tier": "role", "strengths": ["dunk"] }]""", "rating")]
    public void Parse_RejectsInvalidPlayerFields(string players, string expectedWord)
    {
        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(PackJson(TwoTeams, players), "inline"));
        Assert.Contains(expectedWord, ex.Message);
    }

    [Theory]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": ["PG"], "tier": "role", "heightCm": 120 }]""", "heightCm")]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": ["PG"], "tier": "role", "age": 9 }]""", "age")]
    [InlineData("""[null]""", "players[0] is null")]
    [InlineData("""[{ "name": "X Y", "team": "AAA", "positions": ["PG"], "tier": "role", "strenghts": ["three"] }]""", "strenghts")]
    public void Parse_RejectsOutOfRangeNullOrMisspelledPlayerData(string players, string expected)
    {
        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(PackJson(TwoTeams, players), "inline"));
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Parse_RejectsBlankNameEntries()
    {
        string json = PackJson(TwoTeams).Replace("\"L3\"", "\"  \"");

        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(json, "inline"));
        Assert.Contains("last name #3 is blank", ex.Message);
    }

    [Fact]
    public void Parse_RejectsMalformedJson_WithSourceName()
    {
        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse("{ not json", "broken.json"));
        Assert.Contains("broken.json", ex.Message);
    }

    [Fact]
    public void Parse_RejectsUnknownConference()
    {
        string teams = """
            [
              { "abbr": "AAA", "city": "Alpha", "nickname": "Ants", "conference": "North" },
              { "abbr": "BBB", "city": "Beta", "nickname": "Bees", "conference": "West" }
            ]
            """;

        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(PackJson(teams), "inline"));
        Assert.Contains("conference", ex.Message);
    }

    [Theory]
    [InlineData("#0B5E78", "teal")]
    [InlineData("0B5E78", "#7CC5B7")]
    [InlineData("#0B5E78", null)]
    public void TeamColors_MustBeTwoHexColors(string primary, string? secondary)
    {
        string second = secondary == null ? "" : $$""", "secondary": "{{secondary}}" """;
        string teams = $$"""
            [
              { "abbr": "AAA", "city": "Alpha", "nickname": "Ants", "conference": "East", "primary": "{{primary}}"{{second}} },
              { "abbr": "BBB", "city": "Beta", "nickname": "Bees", "conference": "West" }
            ]
            """;

        var ex = Assert.Throws<DataPackException>(() => DataPackLoader.Parse(PackJson(teams), "inline"));
        Assert.Contains("#RRGGBB", ex.Message);
    }

    [Theory]
    [InlineData("fictional")]
    [InlineData("parody")]
    public void ShippedPacks_GiveEveryTeamUniformColors(string packId)
    {
        DataPack pack = DataPackLoader.LoadFile(TestPaths.Pack(packId));

        Assert.All(pack.Teams, t =>
        {
            Assert.True(t.HasColors, $"{t.Abbr} has no colors");
            Assert.True(TeamIdentity.IsHexColor(t.PrimaryColor) && TeamIdentity.IsHexColor(t.SecondaryColor), t.Abbr);
            Assert.NotEqual(t.PrimaryColor, t.SecondaryColor);
        });
    }

    [Fact]
    public void TeamWithoutColors_StillLoads()
    {
        DataPack pack = DataPackLoader.Parse(PackJson(TwoTeams), "inline");

        Assert.All(pack.Teams, t => Assert.False(t.HasColors));
    }

    [Theory]
    [InlineData("fictional")]
    [InlineData("parody")]
    public void ShippedPacks_LoadWithThirtyTeams(string packId)
    {
        DataPack pack = DataPackLoader.LoadFile(TestPaths.Pack(packId));

        Assert.Equal(packId, pack.Id);
        Assert.Equal(30, pack.Teams.Count);
        Assert.Equal(15, pack.Teams.Count(t => t.Conference == Conference.East));
    }
}
