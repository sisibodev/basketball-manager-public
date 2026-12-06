using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Offseasons;

// 규칙 판 23: 팀 방향(윈나우/균형/리빌딩)을 오프시즌 시작에 정해 저장하고, 계약이 끝난 프랜차이즈 스타에게
// 원소속 팀이 FA 전에 먼저 재계약을 제안한다 (사기 35 미만 거절, 리빌딩 팀 30세 이상 60% 거절, 그 밖 10% 거절).
// 리빌딩 팀은 팀 종합 1위 선수(중심 선수)도 같은 조건으로 먼저 붙잡는다
public sealed class FranchiseStarTests
{
    private readonly ITestOutputHelper _output;

    public FranchiseStarTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Rules23_IsTheNewestPlayerModeRules_AndManagerModeStays()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.FranchiseStars);
        Assert.True(SeasonRules.Latest >= SeasonRules.FranchiseStars);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FranchiseStars).UsesFranchiseStars);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.Coaches).UsesFranchiseStars);
    }

    [Theory]
    [InlineData(20, TeamDirection.Balanced, 10000)]   // 사기가 낮으면 반드시 떠난다
    [InlineData(34, TeamDirection.WinNow, 10000)]
    [InlineData(35, TeamDirection.Rebuild, 1000)]      // 리빌딩이어도 30세 미만이면 기본 10%
    [InlineData(50, TeamDirection.WinNow, 1000)]
    [InlineData(50, TeamDirection.Balanced, 1000)]
    public void LeaveChance_ByMoraleAndDirection(int morale, TeamDirection direction, int expectedBp)
    {
        Assert.Equal(expectedBp, FranchiseStars.LeaveChanceBp(morale, direction, age: 27));
    }

    [Fact]
    public void LeaveChance_RebuildingVeteransWantToWin()
    {
        Assert.Equal(6000, FranchiseStars.LeaveChanceBp(50, TeamDirection.Rebuild, age: 30));
        Assert.Equal(1000, FranchiseStars.LeaveChanceBp(50, TeamDirection.Balanced, age: 33));
    }

    [Fact]
    public void Directions_SplitTheLeagueIntoThirds()
    {
        League league = TestLeagues.GenerateWithContracts(31);
        IReadOnlyList<TeamDirection> d = TeamDirections.Decide(league);

        int Strength(Team t) => (int)t.Roster.OrderByDescending(p => p.Ovr).Take(8).Average(p => p.Ovr * 100);
        Team best = league.Teams.OrderByDescending(Strength).First();
        Team worst = league.Teams.OrderBy(Strength).First();
        _output.WriteLine(string.Join(", ", d.GroupBy(x => x).Select(g => $"{g.Key} {g.Count()}")));
        Assert.Equal(TeamDirection.WinNow, d[best.Id]);
        Assert.Equal(TeamDirection.Rebuild, d[worst.Id]);
        Assert.Equal(league.Teams.Count / 3, d.Count(x => x == TeamDirection.Rebuild));
        Assert.True(d.Count(x => x == TeamDirection.WinNow) >= league.Teams.Count / 3);
    }

    [Fact]
    public void Directions_BalancedTeamWithAnAgingStar_GoesForIt()
    {
        League league = TestLeagues.GenerateWithContracts(32);
        IReadOnlyList<TeamDirection> before = TeamDirections.Decide(league);
        Team middle = league.Teams.First(t => before[t.Id] == TeamDirection.Balanced && TeamDirections.FranchiseStar(league, t) != null);
        Player star = TeamDirections.FranchiseStar(league, middle)!;
        middle.Replace(star.Developed(31, star.Ratings, star.Potential));

        Assert.Equal(TeamDirection.WinNow, TeamDirections.Decide(league)[middle.Id]);
    }

    [Fact]
    public void FranchiseStar_NeedsTwoSeasonsWithTheTeam_OrARookieDeal()
    {
        League league = TestLeagues.GenerateWithContracts(33);
        Team team = league.Teams[0];
        Player top = team.Roster.OrderByDescending(p => TradeValue.PlayerValue(p, league.Contracts.Of(p.Id)!, league.Rules!, TeamOutlook.Contending)).First();

        league.Contracts.Set(top.Id, new Contract(new[] { 20_000_000L, 21_000_000L }, ContractKind.Standard), 1);
        Assert.NotEqual(top.Id, TeamDirections.FranchiseStar(league, team)?.Id);
        league.Contracts.Set(top.Id, new Contract(new[] { 20_000_000L, 21_000_000L }, ContractKind.Standard), 2);
        Assert.Equal(top.Id, TeamDirections.FranchiseStar(league, team)?.Id);
        league.Contracts.Set(top.Id, new Contract(new[] { 9_000_000L, 9_500_000L }, ContractKind.Rookie), 0);
        Assert.Equal(top.Id, TeamDirections.FranchiseStar(league, team)?.Id);
        Assert.NotEqual(top.Id, TeamDirections.FranchiseStar(league, team, excludedPlayerId: top.Id)?.Id);   // 육성 모드 내 선수는 스타로 보지 않는다
    }

    [Fact]
    public void Outlook_FollowsTheSavedDirection()
    {
        League league = TestLeagues.GenerateWithContracts(34);
        TeamOutlook[] old = league.Teams.Select(t => TradeValue.OutlookOf(league, t)).ToArray();
        Assert.Contains(TeamOutlook.Contending, old);   // 방향이 없으면 예전처럼 상위 절반

        TeamDirections.Refresh(league);
        foreach (Team t in league.Teams)
        {
            TeamOutlook expected = league.DirectionOf(t.Id) == TeamDirection.Rebuild ? TeamOutlook.Rebuilding : TeamOutlook.Contending;
            Assert.Equal(expected, TradeValue.OutlookOf(league, t));
        }
    }

    [Fact]
    public void Directions_SurviveASave_AndOldSavesHaveNone()
    {
        League league = TestLeagues.GenerateWithContracts(35);
        TeamDirections.Refresh(league);

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), league.Rules);
        Assert.Equal(league.Directions, restored.Directions);
        Assert.Empty(new LeagueSave().Directions);
        Assert.Null(LeagueSnapshot.Restore(LeagueSnapshot.Capture(TestLeagues.GenerateWithContracts(35)), league.Rules).DirectionOf(0));
    }

    // 모든 팀의 프랜차이즈 스타 계약을 이번 시즌으로 끝나게 만든 뒤 시즌·오프시즌을 치른다
    private static (Season season, Dictionary<int, int> stars) SeasonWithExpiringStars(int rules, ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var stars = new Dictionary<int, int>();
        foreach (Team t in league.Teams)
        {
            Player? star = TeamDirections.FranchiseStar(league, t);
            if (star == null) continue;
            Contract c = league.Contracts.Of(star.Id)!;
            league.Contracts.Set(star.Id, new Contract(new[] { c.Salaries[0] }, ContractKind.Standard), Math.Max(2, league.Contracts.SeasonsWithTeam(star.Id)));
            stars[t.Id] = star.Id;
        }
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateToEnd();
        return (s, stars);
    }

    private static int Kept(int rules, ulong seed, out int total, out Offseason off)
    {
        var (season, stars) = SeasonWithExpiringStars(rules, seed);
        off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
        off.RunToEnd();
        OffseasonHelpers.AssertLeagueIsValid(season.League);
        League league = season.League;
        total = stars.Count(kv => league.FindPlayer(kv.Value) != null);   // 은퇴한 스타는 빼고 센다
        return stars.Count(kv => league.TeamOf(kv.Value)?.Id == kv.Key);
    }

    [Fact]
    public void Rules23_KeepsMostFranchiseStars_MoreThanBefore()
    {
        int keptNew = 0, keptOld = 0, totalNew = 0, totalOld = 0;
        foreach (ulong seed in new ulong[] { 41, 42 })
        {
            keptNew += Kept(SeasonRules.FranchiseStars, seed, out int tn, out _);
            keptOld += Kept(SeasonRules.Coaches, seed, out int to, out _);
            totalNew += tn;
            totalOld += to;
        }
        _output.WriteLine($"franchise stars kept: rules 22 {keptOld}/{totalOld}, rules 23 {keptNew}/{totalNew}");
        Assert.True(keptNew > keptOld, "the priority re-signing keeps more stars");
        Assert.InRange(keptNew * 100 / totalNew, 65, 95);
        Assert.True(keptNew < totalNew, "some stars still leave");
    }

    [Fact]
    public void Rules23_KeptStars_AreReSignedBeforeTheMarketOpens()
    {
        Kept(SeasonRules.FranchiseStars, 43, out _, out Offseason off);

        var early = off.Moves.Where(m => m.Day == 0 && m.Kind == NewsKind.ReSign).ToList();
        Assert.NotEmpty(early);
        Assert.Contains(off.News, n => n.Contains("franchise star"));
    }

    // 리빌딩 팀은 팀 종합 1위 선수(중심 선수)도 연차와 관계없이 FA 전에 먼저 붙잡는다. 윈나우·균형 팀은 프랜차이즈 스타만
    [Fact]
    public void Rules23_RebuildingTeams_AlsoKeepTheirCorePlayer()
    {
        int rebuildKept = 0, rebuildTotal = 0, otherKept = 0, otherTotal = 0, happyKept = 0, happyTotal = 0;
        bool coreNews = false;
        foreach (ulong seed in new ulong[] { 44, 45 })
        {
            League league = TestLeagues.GenerateWithContracts(seed);
            var cores = new Dictionary<int, int>();
            foreach (Team t in league.Teams)
            {
                Player core = TeamDirections.CorePlayer(league, t)!;
                Contract c = league.Contracts.Of(core.Id)!;
                league.Contracts.Set(core.Id, new Contract(new[] { c.Salaries[0] }, ContractKind.Standard), 0);   // 막 데려온 선수: 스타 조건에 들지 않는다
                cores[t.Id] = core.Id;
            }
            Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.FranchiseStars), seed);
            s.SimulateToEnd();
            var morale = cores.Values.ToDictionary(id => id, id => Morale.Of(s, id));
            Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
            var rebuilding = league.Teams.Where(t => league.DirectionOf(t.Id) == TeamDirection.Rebuild).Select(t => t.Id).ToHashSet();
            off.RunToEnd();
            OffseasonHelpers.AssertLeagueIsValid(league);
            coreNews |= off.News.Any(n => n.Contains("core player"));
            foreach (var (team, id) in cores)
            {
                if (league.FindPlayer(id) == null) continue;   // 은퇴
                bool kept = league.TeamOf(id)?.Id == team;
                if (rebuilding.Contains(team)) { rebuildTotal++; if (kept) rebuildKept++; }
                if (rebuilding.Contains(team) && morale[id] >= FranchiseStars.LowMorale) { happyTotal++; if (kept) happyKept++; }
                else { otherTotal++; if (kept) otherKept++; }
            }
        }
        _output.WriteLine($"core players kept: rebuilding {rebuildKept}/{rebuildTotal} (morale 35+: {happyKept}/{happyTotal}), others {otherKept}/{otherTotal}");
        Assert.True(coreNews, "rebuilding teams re-sign core players before the market");
        Assert.True(rebuildKept * otherTotal > otherKept * rebuildTotal, "rebuilding teams keep their core player more often");
        Assert.True(happyKept * 100 >= happyTotal * 75, "a core player with normal morale mostly stays (2-game seasons make losing teams' morale low)");
    }

    [Fact]
    public void CorePlayer_IsTheTopOverall_ExceptMyPlayer()
    {
        League league = TestLeagues.GenerateWithContracts(46);
        Team team = league.Teams[0];
        Player top = team.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();

        Assert.Equal(top.Id, TeamDirections.CorePlayer(league, team)!.Id);
        Assert.NotEqual(top.Id, TeamDirections.CorePlayer(league, team, excludedPlayerId: top.Id)!.Id);
    }

    [Fact]
    public void Rules23_Season_SetsDirectionsAtTheStart()
    {
        League league = TestLeagues.GenerateWithContracts(36, teamCount: 6);
        Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.FranchiseStars), 36);
        Assert.Equal(league.Teams.Count, league.Directions.Count);

        League old = TestLeagues.GenerateWithContracts(36, teamCount: 6);
        Season.Create(old, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.Coaches), 36);
        Assert.Empty(old.Directions);
    }
}
