using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;

namespace Basketball.Sim.Tests.Game;

public sealed class GameArchiveTests
{
    private static GameResult Game(ulong seed)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        return GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    public void Restore_GivesBackTheSameGame(ulong seed)
    {
        GameResult original = Game(seed);

        GameResult restored = GameArchive.Restore(GameArchive.Capture(original));

        Assert.Equal(original.Hash, restored.Hash);
        Assert.Equal(original.HomeScore, restored.HomeScore);
        Assert.Equal(original.Events.Count(e => e.Dunk), restored.Events.Count(e => e.Dunk));
        Assert.Equal(original.Home.PeriodPoints, restored.Home.PeriodPoints);
        Assert.Equal(original.Away.StartingSlots, restored.Away.StartingSlots);
        Assert.Equal(original.Home.Team.Identity.KoreanName, restored.Home.Team.Identity.KoreanName);
    }

    [Fact]
    public void RestoredGame_CanBeReplayedFrameByFrame()
    {
        GameResult original = Game(3);

        ReplayTimeline before = ReplayTimeline.Build(original);
        ReplayTimeline after = ReplayTimeline.Build(GameArchive.Restore(GameArchive.Capture(original)));

        Assert.Equal(before.Frames.Count, after.Frames.Count);
        Assert.Equal(before.LengthDs, after.LengthDs);
    }

    [Fact]
    public void Archive_StaysSmall()
    {
        ArchivedGame archive = GameArchive.Capture(Game(4));

        Assert.True(archive.Events.Length < 40_000, $"{archive.Events.Length} numbers");
    }
}
