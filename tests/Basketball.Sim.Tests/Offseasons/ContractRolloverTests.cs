using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.Tests.Offseasons;

public sealed class ContractRolloverTests
{
    [Fact]
    public void ExpiringContracts_BecomeFreeAgents_WithBirdRightsAfterThreeSeasons()
    {
        League league = TestLeagues.GenerateWithContracts(401, teamCount: 4);
        Team team = league.Teams[0];
        Player loyal = team.Roster[0];
        Player newcomer = team.Roster[1];
        Player signed = team.Roster[2];
        league.Contracts.Set(loyal.Id, new Contract(new long[] { 20_000_000 }, ContractKind.Standard), 2);
        league.Contracts.Set(newcomer.Id, new Contract(new long[] { 5_000_000 }, ContractKind.Standard), 0);
        league.Contracts.Set(signed.Id, new Contract(new long[] { 9_000_000, 9_500_000 }, ContractKind.Standard), 1);

        var news = new List<string>();
        var fa = ContractRollover.Apply(league, new List<OptionDecision>(), news);

        FreeAgentInfo l = fa.Single(a => a.Player.Id == loyal.Id);
        FreeAgentInfo n = fa.Single(a => a.Player.Id == newcomer.Id);
        Assert.Equal(team.Id, l.BirdTeamId);   // 2시즌 + 방금 시즌 = 3
        Assert.Equal(-1, n.BirdTeamId);
        Assert.Equal(team.Id, n.PreviousTeamId);
        Assert.False(team.Has(loyal.Id));
        Assert.Contains(league.FreeAgents, p => p.Id == loyal.Id);
        Assert.Null(league.Contracts.Of(loyal.Id));

        Assert.Equal(9_500_000, league.Contracts.Of(signed.Id)!.CurrentSalary);
        Assert.Equal(2, league.Contracts.SeasonsWithTeam(signed.Id));
    }

    [Fact]
    public void DeclinedOption_EndsTheContractNow()
    {
        League league = TestLeagues.GenerateWithContracts(402, teamCount: 4);
        Team team = league.Teams[0];
        Player p = team.Roster[3];
        league.Contracts.Set(p.Id, new Contract(new long[] { 10_000_000, 10_500_000 }, ContractKind.Rookie, ContractOption.Team), 1);

        var options = ContractRollover.PendingOptions(league).Where(o => o.Player.Id == p.Id).ToList();
        Assert.Single(options);
        options[0].Exercised = false;

        var fa = ContractRollover.Apply(league, options, new List<string>());

        Assert.Contains(fa, a => a.Player.Id == p.Id);
        Assert.False(team.Has(p.Id));
    }

    [Fact]
    public void DeadMoney_CountsAgainstTheCap_AndShrinksEachYear()
    {
        League league = TestLeagues.GenerateWithContracts(403, teamCount: 4);
        Team team = league.Teams[0];
        Player p = team.Roster[4];
        league.Contracts.Set(p.Id, new Contract(new long[] { 8_000_000, 8_000_000 }, ContractKind.Standard), 0);
        long before = CapMath.TeamSalary(league.Contracts, team);

        RosterCuts.Waive(league, team, p.Id, new List<string>());

        Assert.Equal(before, CapMath.TeamSalary(league.Contracts, team)); // 웨이브해도 연봉은 그대로 남는다
        Assert.Equal(8_000_000, league.Contracts.DeadMoney(team.Id));

        ContractRollover.Apply(league, new List<OptionDecision>(), new List<string>());
        Assert.Equal(8_000_000, league.Contracts.DeadMoney(team.Id));
        ContractRollover.Apply(league, new List<OptionDecision>(), new List<string>());
        Assert.Equal(0, league.Contracts.DeadMoney(team.Id));
    }
}
