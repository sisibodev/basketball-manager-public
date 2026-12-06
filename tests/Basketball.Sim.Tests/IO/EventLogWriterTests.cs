using System.Text.Json;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;

namespace Basketball.Sim.Tests.IO;

public sealed class EventLogWriterTests
{
    private static readonly League League = TestLeagues.Generate(99, teamCount: 4);

    private static GameResult Play(ulong seed) =>
        GameSimulator.Simulate(new GameSetup(League.Teams[0], League.Teams[1], seed));

    [Fact]
    public void ToJson_ProducesValidDocumentWithEveryEvent()
    {
        GameResult r = Play(5);

        using JsonDocument doc = JsonDocument.Parse(EventLogWriter.ToJson(r));
        JsonElement root = doc.RootElement;

        Assert.Equal(5UL, root.GetProperty("seed").GetUInt64());
        Assert.Equal(r.HomeScore, root.GetProperty("score").GetProperty("home").GetInt32());
        Assert.Equal(2, root.GetProperty("teams").GetArrayLength());
        Assert.Equal(r.Home.Lines.Count + r.Away.Lines.Count, root.GetProperty("players").GetArrayLength());
        Assert.Equal(r.Events.Count, root.GetProperty("events").GetArrayLength());
        Assert.Equal("period_start", root.GetProperty("events")[0].GetProperty("type").GetString());
    }

    [Fact]
    public void PassAndShotEvents_CarryVisualizationFields()
    {
        using JsonDocument doc = JsonDocument.Parse(EventLogWriter.ToJson(Play(6)));
        var events = doc.RootElement.GetProperty("events").EnumerateArray().ToList();

        JsonElement pass = events.First(e => e.GetProperty("type").GetString() == "pass");
        Assert.StartsWith("p", pass.GetProperty("from").GetString());
        Assert.StartsWith("p", pass.GetProperty("to").GetString());
        Assert.False(string.IsNullOrEmpty(pass.GetProperty("zone_from").GetString()));
        Assert.True(pass.GetProperty("t").GetDouble() >= 0);

        JsonElement shot = events.First(e => e.GetProperty("type").GetString() == "shot");
        Assert.Contains(shot.GetProperty("kind").GetString(), new[] { "rim", "mid", "three" });
        Assert.True(shot.TryGetProperty("made", out _));
        Assert.True(shot.TryGetProperty("zone", out _));
    }

    [Fact]
    public void TacticCards_AreWrittenWithCardNameAndLiveFlag()
    {
        var plan = TacticPlan.ByHalf(new[] { TacticCardId.RunAndGun }, Array.Empty<TacticCardId>());
        var session = new GameSession(new GameSetup(League.Teams[0], League.Teams[1], 3, homePlan: plan));
        while (session.Period < 3) session.Step();
        session.PlayLiveCard(1, TacticCardId.ThreePointFocus);

        using JsonDocument doc = JsonDocument.Parse(EventLogWriter.ToJson(session.RunToEnd()));
        var cards = doc.RootElement.GetProperty("events").EnumerateArray()
            .Where(e => e.GetProperty("type").GetString() == "tactic_card").ToList();

        Assert.Contains(cards, e => e.GetProperty("card").GetString() == "run_and_gun" && !e.GetProperty("live").GetBoolean());
        Assert.Contains(cards, e => e.GetProperty("card").GetString() == "three_point_focus" && e.GetProperty("live").GetBoolean()
                                    && e.GetProperty("team").GetString() == "away");
    }

    [Fact]
    public void SameGame_SerializesIdentically()
    {
        Assert.Equal(EventLogWriter.ToJson(Play(8)), EventLogWriter.ToJson(Play(8)));
    }

    [Fact]
    public void BoxScoreFormatter_ListsEveryPlayerAndFinalScore()
    {
        GameResult r = Play(9);
        string text = BoxScoreFormatter.Format(r);

        Assert.Contains($"{r.AwayScore}", text);
        Assert.Contains($"{r.HomeScore}", text);
        foreach (PlayerLine line in r.Home.Lines.Concat(r.Away.Lines))
        {
            Assert.Contains(line.Player.Name, text);
        }
    }

    [Theory]
    [InlineData("TopOfKey", "top_of_key")]
    [InlineData("FreeThrow", "free_throw")]
    [InlineData("Rim", "rim")]
    public void SnakeCase_ConvertsEnumNames(string input, string expected)
    {
        Assert.Equal(expected, EventLogWriter.SnakeCase(input));
    }
}
