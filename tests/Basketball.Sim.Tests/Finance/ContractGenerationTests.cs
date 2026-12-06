using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Finance;

public sealed class ContractGenerationTests
{
    private readonly ITestOutputHelper _output;

    public ContractGenerationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [InlineData("fictional")]
    [InlineData("parody")]
    public void EveryPlayer_HasAContractWithinMinMax(string packId)
    {
        League league = TestLeagues.GenerateWithContracts(17, pack: packId == "parody" ? TestLeagues.Parody : null);
        LeagueRules r = league.Rules!;

        foreach (Player p in league.Teams.SelectMany(t => t.Roster))
        {
            Contract c = league.Contracts.Of(p.Id)!;
            Assert.NotNull(c);
            Assert.InRange(c.YearsRemaining, 1, r.MaxYearsBird);
            if (c.Kind != ContractKind.Rookie)
            {
                Assert.InRange(c.CurrentSalary, CapMath.MinSalary(r, p.YearsPro), CapMath.MaxSalary(r, p.YearsPro));
            }
        }
    }

    [Theory]
    [InlineData("fictional")]
    [InlineData("parody")]
    public void Payrolls_LookLikeARealLeague(string packId)
    {
        League league = TestLeagues.GenerateWithContracts(23, pack: packId == "parody" ? TestLeagues.Parody : null);
        LeagueRules r = league.Rules!;
        var payrolls = league.Teams.Select(t => CapMath.TeamSalary(league.Contracts, t)).ToList();
        double avgShare = payrolls.Average() / r.SalaryCap;
        int overTax = payrolls.Count(s => s > r.TaxLine);
        int underCap = payrolls.Count(s => s <= r.SalaryCap);
        _output.WriteLine($"{packId}: avg payroll {payrolls.Average() / 1e6:F1}M ({avgShare:P0} of cap), " +
                          $"min {payrolls.Min() / 1e6:F1}M max {payrolls.Max() / 1e6:F1}M, over tax {overTax}, under cap {underCap}");

        Assert.InRange(avgShare, 0.95, 1.25);
        Assert.InRange(overTax, 1, 15);
        Assert.InRange(underCap, 1, 20);
    }

    [Fact]
    public void ContractMix_HasRookiesMinimumsAndBigDeals()
    {
        League league = TestLeagues.GenerateWithContracts(29);
        var contracts = league.Teams.SelectMany(t => t.Roster).Select(p => league.Contracts.Of(p.Id)!).ToList();

        Assert.Contains(contracts, c => c.Kind == ContractKind.Rookie);
        Assert.Contains(contracts, c => c.Kind == ContractKind.Minimum);
        Assert.Contains(contracts, c => c.CurrentSalary >= 40_000_000);
    }

    [Fact]
    public void ContractsUseOwnRngStream_SoRostersMatchLeagueWithoutRules()
    {
        League plain = TestLeagues.Generate(31);
        League withContracts = TestLeagues.GenerateWithContracts(31);

        Assert.Equal(
            plain.Teams.SelectMany(t => t.Roster).Select(p => (p.Id, p.Name, p.Ovr)),
            withContracts.Teams.SelectMany(t => t.Roster).Select(p => (p.Id, p.Name, p.Ovr)));
        Assert.Equal(0, plain.Contracts.Count);
        Assert.Null(plain.Rules);
    }

    [Fact]
    public void Raises_AreMeasuredFromFirstYear_AndStayWithinLimits()
    {
        League league = TestLeagues.GenerateWithContracts(43);
        LeagueRules r = league.Rules!;

        foreach (Player p in league.Teams.SelectMany(t => t.Roster))
        {
            Contract c = league.Contracts.Of(p.Id)!;
            for (int i = 1; i < c.YearsRemaining; i++)
            {
                long step = c.Salaries[i] - c.Salaries[i - 1];
                long limit = c.Salaries[0] * Math.Max(r.MaxRaiseOtherBp, r.RookieRaiseBp) / 10000 + 1000;
                Assert.InRange(step, 0, limit);
            }
            if (c.Kind == ContractKind.Rookie)
            {
                // 루키는 지명 팀에서 계약 기간만큼 뛰었다
                Assert.Equal(r.RookieYears - c.YearsRemaining, league.Contracts.SeasonsWithTeam(p.Id));
            }
        }
    }

    [Fact]
    public void SameSeed_SameContracts()
    {
        League a = TestLeagues.GenerateWithContracts(41);
        League b = TestLeagues.GenerateWithContracts(41);

        Assert.All(a.Teams.SelectMany(t => t.Roster), p =>
            Assert.Equal(a.Contracts.Of(p.Id)!.Salaries, b.Contracts.Of(p.Id)!.Salaries));
    }
}
