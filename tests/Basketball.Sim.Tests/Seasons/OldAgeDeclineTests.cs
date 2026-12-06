using Basketball.Sim.Core;
using Basketball.Sim.Development;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 규칙 판 42 (2026-11-21): 노화 하락 37세 −2.4 → −2.8, 38세 −2.8 → −3.2, 39세 이상 −2.8 → −3.6 (36세까지는 그대로)
public sealed class OldAgeDeclineTests
{
    [Theory]
    [InlineData(30, -6, -6)]
    [InlineData(34, -18, -18)]
    [InlineData(36, -18, -18)]   // 36세까지는 그대로
    [InlineData(37, -24, -28)]
    [InlineData(38, -28, -32)]
    [InlineData(39, -28, -36)]
    [InlineData(42, -28, -36)]
    public void OldAgeDecline_Rules42Values(int age, int rules40, int rules42)
    {
        Assert.Equal(rules40, Progression.GentleChangeTenths(age, steepOldAge: true));
        Assert.Equal(rules42, Progression.GentleChangeTenths(age, steepOldAge: true, steeperOldAge: true));
    }

    [Fact]
    public void Develop_A38YearOld_LosesMoreWithSteeperOldAge()
    {
        Player vet = TestLeagues.Generate(5).Teams[0].Roster.First().Developed(38, new Ratings(Enumerable.Repeat(80, RatingIds.Count).ToArray()), 80);

        int steep = Progression.Develop(vet, new Rng(9), gentleAging: true, steepOldAge: true).Ratings.ToArray().Sum();
        int steeper = Progression.Develop(vet, new Rng(9), gentleAging: true, steepOldAge: true, steeperOldAge: true).Ratings.ToArray().Sum();

        Assert.True(steeper < steep, $"steeper {steeper} vs steep {steep}");
    }

    [Fact]
    public void Rules42_TurnsOnSteeperOldAge()
    {
        Assert.Equal(42, SeasonRules.SteeperOldAge);
        Assert.True(new SeasonOptions(rulesVersion: SeasonRules.SteeperOldAge).UsesSteeperOldAge);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.FreeThrowTouch).UsesSteeperOldAge);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.SteeperOldAge);
        Assert.True(SeasonRules.Latest >= SeasonRules.SteeperOldAge);
    }
}
