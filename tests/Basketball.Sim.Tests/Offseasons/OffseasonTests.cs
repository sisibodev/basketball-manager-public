using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Offseasons;

internal static class OffseasonHelpers
{
    public static Season CompletedSeason(ulong seed, int games = 20)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: games), seed);
        s.SimulateToEnd();
        return s;
    }

    public static void AssertLeagueIsValid(League league)
    {
        LeagueRules r = league.Rules!;
        var ids = league.Teams.SelectMany(t => t.Roster).Select(p => p.Id).Concat(league.FreeAgents.Select(p => p.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (Team t in league.Teams)
        {
            Assert.InRange(t.Roster.Count, r.MinRoster, r.MaxRoster);
            Assert.All(t.Roster, p => Assert.NotNull(league.Contracts.Of(p.Id)));
        }
    }
}

public sealed class OffseasonTests
{
    private readonly ITestOutputHelper _output;

    public OffseasonTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void AutomaticOffseason_ProducesAValidLeagueForNextSeason()
    {
        Season season = OffseasonHelpers.CompletedSeason(101);
        League league = season.League;
        Player veteran = league.Teams[0].Roster.First(p => league.Contracts.Of(p.Id)!.YearsRemaining > 1);
        int ageBefore = veteran.Age;

        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 5);
        off.RunToEnd();

        Assert.Equal(OffseasonPhase.Complete, off.Phase);
        Assert.Equal(2, league.SeasonNumber);
        OffseasonHelpers.AssertLeagueIsValid(league);
        Assert.Equal(ageBefore + 1, league.FindPlayer(veteran.Id)!.Age);

        DraftBoard draft = off.Draft!;
        Assert.Equal(60, draft.Picks.Count);
        Assert.All(draft.Picks, p => Assert.NotNull(p.PlayerId));
        Assert.Contains(off.News, n => n.StartsWith("FA:"));

        double payroll = league.Teams.Average(t => CapMath.TeamSalary(league.Contracts, t)) / league.Rules!.SalaryCap;
        _output.WriteLine($"avg payroll after offseason: {payroll:P0} of cap; FA signings {off.News.Count(n => n.StartsWith("FA:"))}");
        Assert.InRange(payroll, 0.85, 1.35);

        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20));
        next.SimulateToEnd();
        Assert.NotNull(next.ChampionId);
    }

    [Fact]
    public void Lottery_OnlyNonPlayoffTeams_AndRookieScaleForFirstRound()
    {
        Season season = OffseasonHelpers.CompletedSeason(102);
        var playoffTeams = season.Playoffs!.Rounds[0].SelectMany(s => new[] { s.HighId, s.LowId }).ToHashSet();

        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, 6);
        off.RunToEnd();

        var picks = off.Draft!.Picks;
        Assert.All(picks.Take(14), p => Assert.DoesNotContain(p.TeamId, playoffTeams));
        Assert.All(picks.Skip(14).Take(16), p => Assert.Contains(p.TeamId, playoffTeams));
        Assert.Equal(30, picks.Take(30).Select(p => p.TeamId).Distinct().Count());

        // 드래프트 직후 루키 계약 (이후 FA·컷에서 방출된 선수는 제외)
        LeagueRules r = season.League.Rules!;
        foreach (DraftPick p in picks.Where(p => season.League.TeamOf(p.PlayerId!.Value) != null))
        {
            Contract c = season.League.Contracts.Of(p.PlayerId!.Value)!;
            if (p.Round == 1) Assert.Equal(ContractKind.Rookie, c.Kind);
            else Assert.Equal(ContractKind.Minimum, c.Kind);
        }
    }

    [Fact]
    public void LotteryOdds_FollowTheTable()
    {
        Season season = OffseasonHelpers.CompletedSeason(103);
        int worst = season.Standings.Ranked().Last().TeamId;
        int trials = 3000, worstFirst = 0;
        for (int i = 0; i < trials; i++)
        {
            var order = DraftEngine.BuildOrder(season, season.League.Rules!, new Rng((ulong)i), new List<string>());
            if (order[0].TeamId == worst) worstFirst++;
            Assert.True(order.FindIndex(p => p.TeamId == worst) <= 4); // 최하위는 최악이어도 5순위
        }
        Assert.InRange(worstFirst / (double)trials, 0.11, 0.17); // 14%
    }

    [Fact]
    public void SameSeed_SameOffseason()
    {
        string Run()
        {
            Season s = OffseasonHelpers.CompletedSeason(104);
            Offseason o = Offseason.Begin(s, TestLeagues.Fictional, -1, 9);
            o.RunToEnd();
            return string.Join("\n", o.News) + string.Join(",", s.League.Teams.SelectMany(t => t.Roster).Select(p => $"{p.Id}:{p.Ovr}"));
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void FiveSeasons_KeepTheLeagueHealthy_WithoutRatingInflation()
    {
        Season season = OffseasonHelpers.CompletedSeason(105);
        League league = season.League;
        var rotation = new List<double> { RotationOvr(league) };

        for (int year = 0; year < 5; year++)
        {
            Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, (ulong)(50 + year));
            off.RunToEnd();
            OffseasonHelpers.AssertLeagueIsValid(league);
            rotation.Add(RotationOvr(league));
            season = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20));
            season.SimulateToEnd();
        }

        double avgAge = league.Teams.SelectMany(t => t.Roster).Average(p => p.Age);
        _output.WriteLine($"rotation OVR by year: {string.Join(" -> ", rotation.Select(x => x.ToString("F1")))}; " +
                          $"avg age {avgAge:F1}, FA pool {league.FreeAgents.Count}");
        // 첫 오프시즌은 생성 직후 약한 벤치가 정리되며 오른다. 그 뒤로는 크게 오르내리지 않아야 한다
        Assert.InRange(rotation[5] - rotation[1], -1.5, 1.5);
        Assert.InRange(league.FreeAgents.Count, 0, 120);
        Assert.InRange(avgAge, 23, 30);
        Assert.Equal(6, league.SeasonNumber);
    }

    // 팀당 상위 8명(로테이션) 평균 OVR. 경기 지표에 영향을 주는 건 이 선수들이다
    private static double RotationOvr(League league) =>
        league.Teams.Average(t => t.Roster.OrderByDescending(p => p.Ovr).Take(8).Average(p => p.Ovr));
}

public sealed class HumanOffseasonTests
{
    [Fact]
    public void HumanTeam_MakesItsOwnDraftPick()
    {
        Season season = OffseasonHelpers.CompletedSeason(201);
        int human = season.Standings.Ranked().Last().TeamId; // 최하위 팀 = 로터리 상위
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, human, 3);

        off.Advance(decideForHuman: true); // 팀 옵션
        AdvanceResult r = off.Advance();
        Assert.False(r.Moved || !off.IsHumanOnTheClock);
        Assert.Contains("your pick", r.WaitingFor);

        Player choice = off.Draft!.Available.OrderBy(p => p.Ovr).First(); // 일부러 낮은 선수
        off.HumanPick(choice.Id);
        Assert.True(season.League.Teams[human].Has(choice.Id));
    }

    [Fact]
    public void HumanOffer_WithCapRoom_SignsThePlayer()
    {
        Season season = OffseasonHelpers.CompletedSeason(202);
        League league = season.League;
        // 가장 페이롤이 낮은 팀을 사람이 맡는다
        Team mine = league.Teams.OrderBy(t => CapMath.TeamSalary(league.Contracts, t)).First();
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, mine.Id, 4);
        off.Advance(decideForHuman: true);
        off.Advance(decideForHuman: true); // 드래프트

        // 우리 팀 로스터가 넘치면 정리
        while (mine.Roster.Count >= league.Rules!.OffseasonMaxRoster) off.Waive(mine.Roster.Last().Id);

        long space = CapMath.CapSpace(CapMath.TeamSalary(league.Contracts, mine), league.Rules!);
        FreeAgentInfo target = off.Market!.Agents.First(a => a.Asking <= space && a.Asking > CapMath.MinSalary(league.Rules!, a.Player.YearsPro));
        long generous = Math.Min(space, CapMath.MaxSalary(league.Rules!, target.Player.YearsPro));

        SigningCheck check = off.Offer(target.Player.Id, generous, 2);
        Assert.True(check.Ok, check.Error);
        Assert.Equal(SigningMethod.CapRoom, check.Method);

        off.Advance();
        Assert.True(mine.Has(target.Player.Id), string.Join("\n", off.News.TakeLast(10)));
    }

    [Fact]
    public void HumanOffer_WithoutRoomOrException_IsRejectedWithReason()
    {
        Season season = OffseasonHelpers.CompletedSeason(203);
        League league = season.League;
        Team mine = league.Teams.OrderByDescending(t => CapMath.TeamSalary(league.Contracts, t)).First();
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, mine.Id, 4);
        off.Advance(decideForHuman: true);
        off.Advance(decideForHuman: true);

        FreeAgentInfo target = off.Market!.Agents.First(a => a.BirdTeamId != mine.Id);
        SigningCheck check = off.Offer(target.Player.Id, 30_000_000, 3);

        Assert.False(check.Ok);
        Assert.Contains("cap space", check.Error);
    }

    [Fact]
    public void HumanTeam_MustFixRosterSize_OrLetAiDoIt()
    {
        Season season = OffseasonHelpers.CompletedSeason(204);
        int human = 0;
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, human, 8);
        while (off.Phase != OffseasonPhase.RosterCuts) off.Advance(decideForHuman: true);

        Team mine = season.League.Teams[human];
        while (mine.Roster.Count <= season.League.Rules!.MaxRoster)
        {
            var extra = season.League.FreeAgents.First();
            // 일부러 인원을 넘기기 위해 직접 추가 (테스트 전용)
            season.League.RemoveFreeAgent(extra.Id);
            mine.Add(extra);
            season.League.Contracts.Set(extra.Id, new Contract(new long[] { 1_272_870 }, ContractKind.Minimum), 0);
        }

        AdvanceResult wait = off.Advance();
        Assert.False(wait.Moved);
        Assert.Contains("waive", wait.WaitingFor);

        off.Advance(decideForHuman: true);
        Assert.Equal(OffseasonPhase.Complete, off.Phase);
        Assert.InRange(mine.Roster.Count, 13, 15);
    }

    [Fact]
    public void HumanTeam_ShortOfPlayers_CanSignMinimumsInRosterCuts()
    {
        Season season = OffseasonHelpers.CompletedSeason(205);
        int human = 1;
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, human, 8);
        while (off.Phase != OffseasonPhase.RosterCuts) off.Advance(decideForHuman: true);

        Team mine = season.League.Teams[human];
        while (mine.Roster.Count >= 13) off.Waive(mine.Roster.Last().Id);
        Assert.False(off.Advance().Moved);

        while (mine.Roster.Count < 13) off.SignMinimum(season.League.FreeAgents.OrderByDescending(p => p.Ovr).First().Id);
        Assert.True(off.Advance().Moved);
        Assert.Equal(OffseasonPhase.Complete, off.Phase);
    }

    [Fact]
    public void Offseason_CannotBeStartedTwiceForTheSameSeason()
    {
        Season season = OffseasonHelpers.CompletedSeason(206);
        Offseason.Begin(season, TestLeagues.Fictional, -1, 1);
        Assert.Throws<InvalidOperationException>(() => Offseason.Begin(season, TestLeagues.Fictional, -1, 2));
    }
}
