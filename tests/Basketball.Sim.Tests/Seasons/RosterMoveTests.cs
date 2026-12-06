using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 시즌 중 사람 팀 방출·FA 최저 연봉 영입
public sealed class RosterMoveTests
{
    private const int Human = 0;

    private static Season NewSeason(ulong seed, int games = 20)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        return Season.Create(league, new SeasonOptions(gamesPerTeam: games, humanTeamId: Human), seed);
    }

    private static Team Ours(Season s) => s.League.Teams[Human];

    private static Player Cheapest(Season s) =>
        Ours(s).Roster.OrderBy(p => s.League.Contracts.Of(p.Id)!.CurrentSalary).ThenBy(p => p.Id).First();

    [Fact]
    public void NewLeagueWithRules_HasAStartingFreeAgentPool_WithoutChangingRosters()
    {
        League withRules = TestLeagues.GenerateWithContracts(41);
        League without = TestLeagues.Generate(41);

        Assert.Equal(LeagueGenerator.StartingFreeAgents, withRules.FreeAgents.Count);
        Assert.Empty(without.FreeAgents);
        Assert.Equal(without.Teams.SelectMany(t => t.Roster).Select(p => p.Name), withRules.Teams.SelectMany(t => t.Roster).Select(p => p.Name));
        Assert.All(withRules.FreeAgents, p => Assert.Null(withRules.Contracts.Of(p.Id)));
    }

    [Fact]
    public void Waive_MovesThePlayerToFreeAgency_AndKeepsHisSalaryAsDeadMoney()
    {
        Season s = NewSeason(42);
        Player cut = Cheapest(s);
        long payroll = CapMath.TeamSalary(s.League.Contracts, Ours(s));
        int size = Ours(s).Roster.Count;

        Assert.Equal(RosterMoveBlock.None, s.CheckWaive(cut.Id));
        s.WaivePlayer(cut.Id);

        Assert.Equal(size - 1, Ours(s).Roster.Count);
        Assert.Contains(s.League.FreeAgents, p => p.Id == cut.Id);
        Assert.Equal(payroll, CapMath.TeamSalary(s.League.Contracts, Ours(s)));
        Assert.Contains(s.Transactions, t => t.Contains("waived"));
    }

    [Fact]
    public void SignFreeAgent_AddsAOneYearMinimumContract()
    {
        Season s = NewSeason(43);
        s.WaivePlayer(Cheapest(s).Id);
        Player fa = s.League.FreeAgents.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();

        Assert.Equal(RosterMoveBlock.None, s.CheckSign(fa.Id));
        s.SignFreeAgent(fa.Id);

        Assert.Contains(Ours(s).Roster, p => p.Id == fa.Id);
        Contract c = s.League.Contracts.Of(fa.Id)!;
        Assert.Equal(ContractKind.Minimum, c.Kind);
        Assert.Equal(1, c.YearsRemaining);
        Assert.Equal(CapMath.MinSalary(s.League.Rules!, fa.YearsPro), c.CurrentSalary);
    }

    [Fact]
    public void RosterLimits_AreEnforced()
    {
        Season s = NewSeason(44);
        LeagueRules r = s.League.Rules!;
        while (Ours(s).Roster.Count > r.MinRoster) s.WaivePlayer(Cheapest(s).Id);

        Assert.Equal(RosterMoveBlock.RosterAtMinimum, s.CheckWaive(Cheapest(s).Id));
        Assert.Throws<InvalidOperationException>(() => s.WaivePlayer(Cheapest(s).Id));

        while (Ours(s).Roster.Count < r.MaxRoster) s.SignFreeAgent(s.League.FreeAgents[0].Id);
        Assert.Equal(RosterMoveBlock.RosterFull, s.CheckSign(s.League.FreeAgents[0].Id));
        Assert.Equal(RosterMoveBlock.NotOnTeam, s.CheckWaive(s.League.Teams[1].Roster[0].Id));
        Assert.Equal(RosterMoveBlock.NotAFreeAgent, s.CheckSign(s.League.Teams[1].Roster[0].Id));
    }

    [Fact]
    public void RosterMoves_AreClosedInThePlayoffs()
    {
        Season s = NewSeason(45, games: 6);
        s.SimulateUntil(SeasonPhase.Playoffs);

        Assert.Equal(RosterMoveBlock.NotNow, s.CheckWaive(Cheapest(s).Id));
        Assert.Equal(RosterMoveBlock.NotNow, s.CheckSign(s.League.FreeAgents[0].Id));
    }

    [Fact]
    public void Save_ReplaysWaivesAndSignings()
    {
        Season original = NewSeason(46);
        original.Start();
        for (int i = 0; i < 5; i++) original.SimulateDay();
        original.WaivePlayer(Cheapest(original).Id);
        int signed = original.League.FreeAgents.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First().Id;
        original.SignFreeAgent(signed);
        original.SimulateDay();

        string json = SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = original.CreateSave() });
        Season restored = Season.Restore(SaveGameFile.FromJson(json).Season, original.League.Rules);

        Assert.Equal(Ours(original).Roster.Select(p => p.Id), Ours(restored).Roster.Select(p => p.Id));
        Assert.Contains(Ours(restored).Roster, p => p.Id == signed);
        original.SimulateToEnd();
        restored.SimulateToEnd();
        Assert.Equal(original.RegularSeasonScores, restored.RegularSeasonScores);
    }
}
