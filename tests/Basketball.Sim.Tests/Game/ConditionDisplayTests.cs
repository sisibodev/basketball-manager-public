using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Game;

// 박스스코어 줄에 남기는 경기 전·후 컨디션 (화면 전용: 스타팅 소개·경기 세부 정보)
public sealed class ConditionDisplayTests
{
    private const int Days = 6;

    private static Season NewSeason() =>
        Season.Create(TestLeagues.Generate(77, teamCount: 8), new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4), 5);

    // 며칠 치르면서 매일 경기 전 컨디션을 같이 남긴다
    private static List<(GameResult r, Dictionary<int, int> before)> PlayDays(Season s)
    {
        var games = new List<(GameResult, Dictionary<int, int>)>();
        for (int d = 0; d < Days; d++)
        {
            Dictionary<int, int> before = s.League.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id, p => s.ConditionOf(p.Id));
            foreach (GameResult r in s.SimulateDay()) games.Add((r, before));
        }
        return games;
    }

    private static IEnumerable<PlayerLine> Lines(GameResult r) => r.Home.Lines.Concat(r.Away.Lines);

    [Fact]
    public void SeasonGames_RecordPreAndPostGameCondition()
    {
        Season s = NewSeason();

        var games = PlayDays(s);

        Assert.NotEmpty(games);
        bool anyDrop = false;
        foreach (var (r, before) in games)
        {
            foreach (PlayerLine l in Lines(r))
            {
                Assert.True(l.HasCondition);
                Assert.Equal(before[l.Player.Id], l.ConditionBeforeBp);
                if (l.Played)
                {
                    Assert.True(l.ConditionAfterBp <= l.ConditionBeforeBp);
                    Assert.True(l.ConditionAfterBp >= Condition.Min);
                    anyDrop |= l.ConditionAfterBp < l.ConditionBeforeBp;
                }
                else
                {
                    Assert.Equal(l.ConditionBeforeBp, l.ConditionAfterBp);
                }
            }
        }
        Assert.True(anyDrop, "players who played lose condition");
    }

    [Fact]
    public void PostGameValue_IsPreMinusTheMinutesLoss_BeforeTheNextDaysRecovery()
    {
        Season s = NewSeason();

        var (r, _) = PlayDays(s).First();

        foreach (PlayerLine l in Lines(r).Where(l => l.Played))
        {
            int expected = Condition.Clamp(l.ConditionBeforeBp - ConditionTracker.Loss(l.TimeDs, l.Player.Ratings[RatingId.Stamina]));
            Assert.Equal(expected, l.ConditionAfterBp);
        }
    }

    [Fact]
    public void RecordingCondition_DoesNotChangeTheGames()
    {
        Season a = NewSeason(), b = NewSeason();

        List<ulong> first = PlayDays(a).Select(g => g.r.Hash).ToList();
        List<ulong> second = PlayDays(b).Select(g => g.r.Hash).ToList();

        Assert.Equal(first, second);
    }

    [Fact]
    public void GameOutsideASeason_HasNoCondition()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);

        GameResult r = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], 3));

        Assert.All(Lines(r), l => Assert.False(l.HasCondition));
    }

    [Fact]
    public void Archive_KeepsCondition()
    {
        GameResult original = PlayDays(NewSeason()).First().r;

        GameResult restored = GameArchive.Restore(GameArchive.Capture(original));

        Assert.Equal(original.Hash, restored.Hash);
        Assert.Equal(Lines(original).Select(l => (l.ConditionBeforeBp, l.ConditionAfterBp)), Lines(restored).Select(l => (l.ConditionBeforeBp, l.ConditionAfterBp)));
    }

    [Fact]
    public void OldArchive_WithoutCondition_StillLoads_AndShowsNone()
    {
        GameResult original = PlayDays(NewSeason()).First().r;
        ArchivedGame archive = GameArchive.Capture(original);
        archive.Home.ConditionBefore = Array.Empty<int>();
        archive.Home.ConditionAfter = Array.Empty<int>();
        archive.Away.ConditionBefore = null!;
        archive.Away.ConditionAfter = null!;

        GameResult restored = GameArchive.Restore(archive);

        Assert.Equal(original.Hash, restored.Hash);
        Assert.All(Lines(restored), l => Assert.False(l.HasCondition));
    }

    [Theory]
    [InlineData(10000, ConditionTier.Best)]
    [InlineData(9600, ConditionTier.Best)]
    [InlineData(9599, ConditionTier.Good)]
    [InlineData(8800, ConditionTier.Good)]
    [InlineData(8799, ConditionTier.Normal)]
    [InlineData(8000, ConditionTier.Normal)]
    [InlineData(7999, ConditionTier.Tired)]
    [InlineData(7000, ConditionTier.Tired)]
    [InlineData(6999, ConditionTier.Exhausted)]
    [InlineData(4000, ConditionTier.Exhausted)]
    public void Tiers_FollowTheShownPercent(int bp, ConditionTier tier)
    {
        Assert.Equal(tier, Condition.TierOf(bp));
        Assert.Equal(bp / 100, Condition.Percent(bp));
    }
}
