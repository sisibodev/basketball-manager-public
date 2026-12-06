using Basketball.Sim.Core;
using Basketball.Sim.Development;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Offseasons;

// 규칙 판 34: 나이 + 실력 은퇴 확률, 완만한 30대 하락, 나이 + 실력 FA 계약 기간, 내 선수 은퇴 상한 42세, 노화 관리 값 절반쯤
public sealed class AbilityRetirementTests
{
    private static Ratings Flat(int v) => new(Enumerable.Repeat(v, RatingIds.Count).ToArray());

    private static Player Someone() => TestLeagues.Generate(5).Teams[0].Roster.First();

    [Theory]
    [InlineData(32, 95, false, 0)]        // 33세 전에는 은퇴하지 않는다
    [InlineData(37, 92, false, 1080)]     // 36% × 스타 0.3
    [InlineData(37, 72, false, 5040)]     // 36% × 벤치급 1.4
    [InlineData(37, 72, true, 2520)]      // 계약이 남으면 절반
    [InlineData(35, 60, false, 3600)]     // 18% × 2.0
    [InlineData(43, 99, false, 10000)]    // 43세 이상은 실력과 상관없이 은퇴
    public void ChanceBp_IsAgeTimesAbility_HalvedUnderContract(int age, int displayOvr, bool underContract, int expected)
    {
        Assert.Equal(expected, RetirementOdds.ChanceBp(age, displayOvr, underContract));
    }

    [Fact]
    public void UnderContract_MeansMoreThanThisSeason_AndAFinalPlayerOptionYearDoesNotCount()
    {
        Assert.False(RetirementOdds.UnderContractNextSeason(null));
        Assert.False(RetirementOdds.UnderContractNextSeason(Contract.WithRaises(5_000_000, 1, 0, ContractKind.Standard)));
        Assert.False(RetirementOdds.UnderContractNextSeason(Contract.WithRaises(5_000_000, 2, 0, ContractKind.Standard, ContractOption.Player)));
        Assert.True(RetirementOdds.UnderContractNextSeason(Contract.WithRaises(5_000_000, 2, 0, ContractKind.Standard)));
    }

    [Fact]
    public void GentleAging_LosesLessAfter30_ButYouthGrowthIsUnchanged()
    {
        Player vet = Someone().Developed(34, Flat(80), 80);

        int steep = Progression.Develop(vet, new Rng(9)).Ovr;
        int gentle = Progression.Develop(vet, new Rng(9), gentleAging: true).Ovr;

        Assert.True(gentle > steep, $"gentle {gentle} vs steep {steep}");
        for (int age = 18; age <= 27; age++) Assert.Equal(Progression.BaseChangeTenths(age), Progression.GentleChangeTenths(age));
    }

    [Fact]
    public void AskingYears_ByAbility_GivesStarsLongerDeals_AndVeteransOneYear()
    {
        Player p = Someone();
        Player Star(int age) => p.Developed(age, Flat(95), 95);
        Player Role(int age) => p.Developed(age, Flat(55), 55);

        Assert.Equal(3, FreeAgentPricing.AskingYears(Star(31), byAbility: true));
        Assert.Equal(2, FreeAgentPricing.AskingYears(Role(31), byAbility: true));
        Assert.Equal(2, FreeAgentPricing.AskingYears(Star(34), byAbility: true));
        Assert.Equal(1, FreeAgentPricing.AskingYears(Star(35), byAbility: true));
        Assert.Equal(2, FreeAgentPricing.AskingYears(Star(31)));   // 옛 판은 나이만 본다
    }

    [Fact]
    public void MyPlayer_UnderRule34_PlaysUntil42_UnlessAbilityDrops()
    {
        Player p = Someone();
        Player good = p.Developed(40, Flat(90), 90);

        Assert.True(PlayerCareer.ShouldRetire(good), "old rules: 38 is the cap");
        Assert.False(PlayerCareer.ShouldRetire(good, gentleAging: true));
        Assert.True(PlayerCareer.ShouldRetire(p.Developed(PlayerCareer.GentleRetireAge, Flat(90), 90), gentleAging: true));
        Assert.True(PlayerCareer.ShouldRetire(p.Developed(36, Flat(40), 40), gentleAging: true), "a big decline still ends the career");
    }

    [Theory]
    [InlineData(0L, 3_000_000L, 8_000_000L)]
    [InlineData(50_000_000L, 15_000_000L, 25_000_000L)]   // 2026-11-17 사용자: 회복 관리 연봉 30% · 전담 의료진 50%
    public void AgingCare_CostsAShareOfTheSalary_UnderRule34(long salary, long recovery, long medical)
    {
        Assert.Equal(recovery, AgingCare.Price(AgingCareTier.Recovery, salary, gentleAging: true));
        Assert.Equal(medical, AgingCare.Price(AgingCareTier.MedicalStaff, salary, gentleAging: true));
    }

    [Fact]
    public void Rule34_IsThePlayerModeRule_ManagerModeKeepsItsRules()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.AbilityRetirement);   // 판 35부터 육성 모드는 판 35 (판 34를 포함한다)
        Assert.True(new SeasonOptions(rulesVersion: SeasonRules.PlayerModeCurrent).UsesAbilityRetirement);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesAbilityRetirement);
    }
}
