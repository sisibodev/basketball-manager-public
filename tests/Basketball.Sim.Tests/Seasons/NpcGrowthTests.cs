using Basketball.Sim.Core;
using Basketball.Sim.Development;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 규칙 판 43 (2026-11-22): NPC만 24~25세 +0.6 → +0.8, 26~27세 −0.2 → +0.1, 잠재력 근처 최소 배율 30 → 40%
public sealed class NpcGrowthTests
{
    private static Player At(int age, int value, int potential) =>
        TestLeagues.Generate(5).Teams[0].Roster.First().Developed(age, new Ratings(Enumerable.Repeat(value, RatingIds.Count).ToArray()), potential);

    [Theory]
    [InlineData(21, 30)]
    [InlineData(23, 17)]
    [InlineData(24, 8)]
    [InlineData(25, 8)]
    [InlineData(26, 1)]
    [InlineData(27, 1)]
    [InlineData(28, -10)]
    public void NpcPrimeTenths_ChangesOnly24To27(int age, int expected)
    {
        Assert.Equal(expected, Progression.NpcPrimeTenths(age, Progression.BaseChangeTenths(age)));
    }

    [Fact]
    public void A24YearOldNpc_GrowsMore_ButMyPlayerIsUnchanged()
    {
        Player npc = At(23, 70, 72);
        int before = Progression.Develop(npc, new Rng(3), gentleAging: true).Ratings.ToArray().Sum();
        int after = Progression.Develop(npc, new Rng(3), gentleAging: true, npcGrowth: true).Ratings.ToArray().Sum();
        Assert.True(after > before, $"{after} vs {before}");

        int mineBefore = Progression.Develop(npc, new Rng(3), ageGrowth: false, gentleAging: true).Ratings.ToArray().Sum();
        int mineAfter = Progression.Develop(npc, new Rng(3), ageGrowth: false, gentleAging: true, npcGrowth: true).Ratings.ToArray().Sum();
        Assert.Equal(mineBefore, mineAfter);
    }

    [Fact]
    public void Rules43_TurnsOnNpcGrowth()
    {
        Assert.Equal(43, SeasonRules.NpcGrowth);
        Assert.True(new SeasonOptions(rulesVersion: SeasonRules.NpcGrowth).UsesNpcGrowth);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.SteeperOldAge).UsesNpcGrowth);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.NpcGrowth);
        Assert.True(SeasonRules.Latest >= SeasonRules.NpcGrowth);
    }
}
