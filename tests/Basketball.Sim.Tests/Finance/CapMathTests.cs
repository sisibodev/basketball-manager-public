using Basketball.Sim.Finance;

namespace Basketball.Sim.Tests.Finance;

public sealed class CapMathTests
{
    private static LeagueRules R => TestLeagues.Rules;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4_000_000, 6_000_000)]                 // 400만 × 1.5
    [InlineData(12_000_000, 21_250_000)]               // 5×1.5 + 5×1.75 + 2×2.5
    [InlineData(25_000_000, 63_750_000)]               // 7.5 + 8.75 + 12.5 + 16.25 + 5×3.75
    public void LuxuryTax_IsProgressiveByFiveMillionBrackets(long excess, long expectedTax)
    {
        Assert.Equal(expectedTax, CapMath.LuxuryTax(R.TaxLine + excess, R));
    }

    [Fact]
    public void RepeaterTax_IsHigher()
    {
        long salary = R.TaxLine + 12_000_000;
        Assert.True(CapMath.LuxuryTax(salary, R, repeater: true) > CapMath.LuxuryTax(salary, R));
    }

    [Theory]
    [InlineData(0, 2500)]
    [InlineData(6, 2500)]
    [InlineData(7, 3000)]
    [InlineData(12, 3500)]
    public void MaxSalary_DependsOnYearsOfService(int years, int pctBp)
    {
        long expected = (R.SalaryCap * pctBp / 10000 + 500) / 1000 * 1000;
        Assert.Equal(expected, CapMath.MaxSalary(R, years));
    }

    [Fact]
    public void MinSalary_UsesLastValueBeyondTable()
    {
        Assert.Equal(R.MinimumSalaries[0], CapMath.MinSalary(R, 0));
        Assert.Equal(R.MinimumSalaries[^1], CapMath.MinSalary(R, 18));
    }

    [Theory]
    [InlineData(5_000_000, 10_250_000)]   // 200% + 25만
    [InlineData(20_000_000, 27_500_000)]  // + 750만
    [InlineData(40_000_000, 50_250_000)]  // 125% + 25만
    public void TradeMatching_FollowsCbaBands(long outgoing, long maxIncoming)
    {
        Assert.Equal(maxIncoming, CapMath.MaxIncomingOverCap(outgoing, R));
    }

    [Fact]
    public void Status_FollowsThresholds()
    {
        Assert.Equal(CapStatus.UnderCap, CapMath.StatusOf(R.SalaryCap, R));
        Assert.Equal(CapStatus.OverCap, CapMath.StatusOf(R.SalaryCap + 1, R));
        Assert.Equal(CapStatus.OverTax, CapMath.StatusOf(R.TaxLine + 1, R));
        Assert.Equal(CapStatus.OverFirstApron, CapMath.StatusOf(R.FirstApron + 1, R));
        Assert.Equal(CapStatus.OverSecondApron, CapMath.StatusOf(R.SecondApron + 1, R));
    }

    [Fact]
    public void Contract_WithRaises_AndAdvance()
    {
        Contract c = Contract.WithRaises(10_000_000, 3, 500, ContractKind.Standard, ContractOption.Player);

        Assert.Equal(new long[] { 10_000_000, 10_500_000, 11_000_000 }, c.Salaries);
        Assert.Equal(31_500_000, c.TotalRemaining);

        Contract? next = c.Advance();
        Assert.NotNull(next);
        Assert.Equal(10_500_000, next!.CurrentSalary);
        Assert.Equal(ContractOption.Player, next.FinalYearOption);
        Assert.Null(next.Advance()!.Advance());
    }

    [Fact]
    public void Contract_RejectsEmptyOrNonPositive()
    {
        Assert.Throws<ArgumentException>(() => new Contract(Array.Empty<long>(), ContractKind.Standard));
        Assert.Throws<ArgumentException>(() => new Contract(new long[] { 0 }, ContractKind.Standard));
    }
}
