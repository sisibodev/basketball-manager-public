using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.Tests.Offseasons;

public sealed class SigningRulesTests
{
    private static LeagueRules R => TestLeagues.Rules;

    // 팀 페이롤을 원하는 값으로 맞춘다 (선수마다 같은 연봉)
    private static (League league, Team team) WithPayroll(long payroll)
    {
        League league = TestLeagues.GenerateWithContracts(301, teamCount: 4);
        Team team = league.Teams[0];
        foreach (Player p in team.Roster)
        {
            league.Contracts.Set(p.Id, new Contract(new[] { payroll / team.Roster.Count }, ContractKind.Standard), 0);
        }
        return (league, team);
    }

    private static FreeAgentInfo Agent(Player p, int birdTeam = -1) => new FreeAgentInfo(p, birdTeam, birdTeam, 10_000_000, 3, 3);

    private static Player SomeFreeAgent(League league) => league.Teams[1].Roster[5];

    [Fact]
    public void CapRoom_CoversOffersInsideTheCap()
    {
        var (league, team) = WithPayroll(120_000_000);
        var check = SigningRules.Check(league, team, Agent(SomeFreeAgent(league)), 30_000_000, 3, new TeamExceptionUse(), 21);
        Assert.Equal(SigningMethod.CapRoom, check.Method);
    }

    [Fact]
    public void BirdRights_AllowGoingOverTheCap()
    {
        var (league, team) = WithPayroll(190_000_000);
        var check = SigningRules.Check(league, team, Agent(SomeFreeAgent(league), birdTeam: team.Id), 35_000_000, 5, new TeamExceptionUse(), 21);
        Assert.Equal(SigningMethod.BirdRights, check.Method);
    }

    [Fact]
    public void NonTaxpayerMle_ThenTaxpayerMle_AreLimitedByAprons()
    {
        var (league, team) = WithPayroll(170_000_000);
        var used = new TeamExceptionUse();
        Player p = SomeFreeAgent(league);

        Assert.Equal(SigningMethod.NonTaxpayerMle, SigningRules.Check(league, team, Agent(p), R.NonTaxpayerMle, 4, used, 21).Method);
        Assert.False(SigningRules.Check(league, team, Agent(p), R.NonTaxpayerMle + 1_000, 4, used, 21).Ok);

        used.UsedMle = true; // 한 오프시즌에 MLE는 한 번
        Assert.False(SigningRules.Check(league, team, Agent(p), R.TaxpayerMle, 2, used, 21).Ok);
    }

    [Fact]
    public void TaxpayerMle_WorksBetweenFirstAndSecondApron()
    {
        var (league, team) = WithPayroll(R.FirstApron + 1_000_000);
        var check = SigningRules.Check(league, team, Agent(SomeFreeAgent(league)), R.TaxpayerMle, 2, new TeamExceptionUse(), 21);
        Assert.Equal(SigningMethod.TaxpayerMle, check.Method);
    }

    [Fact]
    public void Minimum_IsAlwaysAvailable_ButOnlyUpToTwoYears()
    {
        var (league, team) = WithPayroll(R.SecondApron + 30_000_000);
        Player p = SomeFreeAgent(league);
        long min = CapMath.MinSalary(R, p.YearsPro);

        Assert.Equal(SigningMethod.Minimum, SigningRules.Check(league, team, Agent(p), min, 2, new TeamExceptionUse(), 21).Method);
        Assert.False(SigningRules.Check(league, team, Agent(p), min, 3, new TeamExceptionUse(), 21).Ok);
    }

    [Fact]
    public void FullRoster_AndOutOfRangeSalary_AreRejected()
    {
        var (league, team) = WithPayroll(100_000_000);
        Player p = SomeFreeAgent(league);

        Assert.Contains("roster is full", SigningRules.Check(league, team, Agent(p), 5_000_000, 2, new TeamExceptionUse(), team.Roster.Count).Error);
        Assert.Contains("minimum", SigningRules.Check(league, team, Agent(p), 100_000, 2, new TeamExceptionUse(), 21).Error);
        Assert.Contains("maximum", SigningRules.Check(league, team, Agent(p), 90_000_000, 2, new TeamExceptionUse(), 21).Error);
    }
}
