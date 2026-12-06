using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

public sealed class MoraleTests
{
    [Fact]
    public void BeforeAnyGames_EveryoneIsNeutral()
    {
        League league = TestLeagues.Generate(951, teamCount: 8);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, playoffTeamsPerConference: 4), 951);

        Assert.All(league.Teams[0].Roster, p => Assert.Equal(Morale.Neutral, Morale.Of(s, p.Id)));
    }

    [Fact]
    public void WinningStarters_AreHappierThanLosingBenchPlayers()
    {
        League league = TestLeagues.Generate(952, teamCount: 8);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 30, playoffTeamsPerConference: 4), 952);
        s.SimulateUntil(SeasonPhase.Playoffs);

        int best = league.Teams.OrderByDescending(t => s.Standings.Of(t.Id).WinPctPermille).First().Id;
        int worst = league.Teams.OrderBy(t => s.Standings.Of(t.Id).WinPctPermille).First().Id;

        // 이기는 팀이 더 행복하다: 팀 평균 사기로 비교
        double Avg(int teamId) => league.Teams[teamId].Roster.Average(p => Morale.Of(s, p.Id));
        Assert.True(Avg(best) > Morale.Neutral, $"best team {Avg(best):F1}");
        Assert.True(Avg(worst) < Avg(best), $"worst {Avg(worst):F1} vs best {Avg(best):F1}");

        // 같은 팀 안에서는 순위 기대보다 많이 뛴 선수가 적게 뛴 선수보다 행복하다
        Team team = league.Teams[best];
        int Diff(Player p)
        {
            var line = s.RegularSeasonStats.Find(p.Id)!;
            int rank = team.Roster.Count(o => o.Ovr > p.Ovr || (o.Ovr == p.Ovr && o.Id < p.Id));
            return line.TimeDs / line.Games - Morale.ExpectedDsPerGame(s, rank);
        }
        var played = team.Roster.Where(p => s.RegularSeasonStats.Find(p.Id)?.Games > 0).ToList();
        Player over = played.OrderByDescending(Diff).First();
        Player under = played.OrderBy(Diff).First();
        Assert.True(Morale.Of(s, over.Id) > Morale.Of(s, under.Id), $"over {Morale.Of(s, over.Id)} under {Morale.Of(s, under.Id)}");
        Assert.All(league.Teams.SelectMany(t => t.Roster), p => Assert.InRange(Morale.Of(s, p.Id), 0, 100));
    }

    [Fact]
    public void LowMorale_MakesAPlayerLeaveForASmallerOffer()
    {
        Player p = TestLeagues.Generate(953, teamCount: 4).Teams[0].Roster[0];
        var home = new ContractOffer(0, p.Id, 10_000_000, 2);
        var away = new ContractOffer(1, p.Id, 10_300_000, 2);

        var happy = new FreeAgentInfo(p, 0, 0, 10_000_000, 2, 3, morale: 90);
        var unhappy = new FreeAgentInfo(p, 0, 0, 10_000_000, 2, 3, morale: 10);

        Assert.True(FreeAgencyMarket.Score(happy, home, false) > FreeAgencyMarket.Score(happy, away, false));
        Assert.True(FreeAgencyMarket.Score(unhappy, home, false) < FreeAgencyMarket.Score(unhappy, away, false));
        Assert.True(Morale.LoyaltyBonusBp(10) < 0);
    }

    [Fact]
    public void Rollover_ComputesMoraleBeforeAnyoneLeavesTheRoster()
    {
        League league = TestLeagues.GenerateWithContracts(956, teamCount: 4);
        Team team = league.Teams[0];
        int fullRoster = team.Roster.Count;
        // 팀 0의 모든 계약을 올해 만료로 만든다
        foreach (Player p in team.Roster) league.Contracts.Set(p.Id, new Basketball.Sim.Finance.Contract(new[] { 2_000_000L }, Basketball.Sim.Finance.ContractKind.Standard), 1);

        var rosterSizes = new List<int>();
        List<FreeAgentInfo> expired = ContractRollover.Apply(league, new List<OptionDecision>(), new List<string>(),
            id => { if (league.TeamOf(id)?.Id == 0) rosterSizes.Add(league.Teams[0].Roster.Count); return 77; });

        Assert.All(rosterSizes, n => Assert.Equal(fullRoster, n));
        Assert.All(expired.Where(a => a.PreviousTeamId == 0), a => Assert.Equal(77, a.Morale));
    }

    [Fact]
    public void HardTraining_RaisesInjuryRisk()
    {
        Player p = TestLeagues.Generate(954, teamCount: 4).Teams[0].Roster[0];
        var state = new PlayerState(p, 0, Condition.Full);
        int normal = Injuries.RiskPpm(state, TrainingTracker.InjuryRiskBp(TrainingPlan.Default));
        int hard = Injuries.RiskPpm(state, TrainingTracker.InjuryRiskBp(new TrainingPlan(TrainingFocus.Conditioning, TrainingIntensity.Hard)));

        Assert.Equal(Injuries.RiskPpm(state), normal);
        Assert.Equal(normal * 5 / 4, hard);
    }

    [Fact]
    public void AiCoach_IgnoresInjuredPlayersWhenSizingUpATeam()
    {
        Team team = TestLeagues.Generate(955, teamCount: 4).Teams[0];
        int ace = team.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First().Id;

        TeamProfile healthy = AiCoach.Profile(team);
        TeamProfile withoutAce = AiCoach.Profile(team, isAvailable: id => id != ace);

        Assert.True(withoutAce.AceGap <= healthy.AceGap || withoutAce.Three != healthy.Three);
        Assert.Equal(healthy.Three, AiCoach.Profile(team, isAvailable: _ => true).Three);
    }
}
