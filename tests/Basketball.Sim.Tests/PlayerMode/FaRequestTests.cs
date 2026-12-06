using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.PlayerMode;

// 규칙 판 37: 육성 모드 FA 영입 요청 (감독 면담, 2026-11-17 사용자 설계)
public sealed class FaRequestTests
{
    private const int Games = 4;
    private readonly ITestOutputHelper _output;

    public FaRequestTests(ITestOutputHelper output) => _output = output;

    private static SeasonOptions Options(int me, int rules) =>
        new SeasonOptions(gamesPerTeam: Games, playoffTeamsPerConference: 2, myPlayerId: me, rulesVersion: rules);

    private static (Season season, int me) FinishedSeason(ulong seed, int rules)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        // 내 선수는 계약이 남은 선수 (면담은 팀에 남을 때만 열린다. 계약이 끝나면 화면에서 재계약을 고른 뒤라 테스트는 계약 중인 선수로)
        Player me = league.Teams[0].Roster.Where(p => (league.Contracts.Of(p.Id)?.YearsRemaining ?? 0) > 1)
            .OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();
        Season season = Season.Create(league, Options(me.Id, rules), seed);
        season.SimulateToEnd();
        return (season, me.Id);
    }

    private static Offseason Run(Season season, ulong seed, FaRequest? request)
    {
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, seed);
        if (request != null) off.MyFaRequest = request;
        off.RunToEnd(true);
        return off;
    }

    [Fact]
    public void Rule37_IsThePlayerModeRule()
    {
        Assert.Equal(37, SeasonRules.FaRequest);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.FaRequest);   // 판 38부터 육성 모드는 판 38 (판 37을 포함한다)
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FaRequest).UsesFaRequest);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FreeThrowLane).UsesFaRequest);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesFaRequest);   // 감독 모드는 해당 없음
    }

    // 사용자: 윈나우는 함께한 시즌마다 +1.5 (최대 +6), 균형 +1 (최대 +4), 리빌딩은 종합만
    [Theory]
    [InlineData(TeamDirection.WinNow, 15, 60)]
    [InlineData(TeamDirection.Balanced, 10, 40)]
    [InlineData(TeamDirection.Rebuild, 0, 0)]
    public void TenureWeight_FollowsTheCoachsDirection(TeamDirection direction, int perSeason, int cap)
    {
        Assert.Equal((perSeason, cap), FaRequests.TenureWeight(direction));
    }

    [Fact]
    public void CoreScore_IsOvrPlusCappedTenure_AndTheRankingPutsTheTopScoreFirst()
    {
        League league = TestLeagues.GenerateWithContracts(31);
        Team team = league.Teams[0];
        foreach (Player p in team.Roster)
        {
            int bonus = FaRequests.TenureBonusTenths(league, team.Id, p);
            Assert.InRange(bonus, 0, FaRequests.WinNowCapTenths);
            Assert.Equal(p.DisplayOvr * 10 + bonus, FaRequests.CoreScoreTenths(league, team.Id, p));
        }
        var ranking = FaRequests.CoreRanking(league, team);
        Assert.Equal(team.Roster.Count, ranking.Count);
        Assert.True(ranking.Zip(ranking.Skip(1)).All(x => x.First.scoreTenths >= x.Second.scoreTenths));
        Assert.True(FaRequests.IsCore(league, ranking[0].player.Id));
        Assert.False(FaRequests.IsCore(league, ranking[^1].player.Id));
    }

    [Fact]
    public void Matching_ByType_AndByRating_RespectThePosition()
    {
        League league = TestLeagues.GenerateWithContracts(32);
        List<Player> pool = league.Teams.SelectMany(t => t.Roster).ToList();
        List<Player> shooters = FaRequests.Matching(pool, FaRequest.ByType(Position.SG, 0));
        Assert.All(shooters, p => Assert.Equal(Position.SG, p.Primary));
        Assert.All(shooters, p => Assert.Equal(0, FaRequests.ArchetypeOf(p)));

        List<Player> passers = FaRequests.Matching(pool, FaRequest.ByRating(null, RatingId.Pass));
        Assert.Equal(FaRequests.RatingCandidates, passers.Count);
        Assert.Equal(pool.Max(p => p.Ratings[RatingId.Pass]), passers[0].Ratings[RatingId.Pass]);

        Player target = pool.OrderByDescending(p => p.Ovr).First();
        List<Player> similar = FaRequests.Similar(pool, target);
        Assert.All(similar, p => Assert.Equal(target.Primary, p.Primary));
        Assert.DoesNotContain(similar, p => p.Id == target.Id);
    }

    // 요청하지 않으면 판 37 오프시즌은 판 36과 똑같다 (같은 경기 · 같은 오프시즌 기록)
    [Fact]
    public void WithoutARequest_Rule37OffseasonMatchesRule36()
    {
        const ulong seed = 61;
        var (s36, _) = FinishedSeason(seed, SeasonRules.FreeThrowLane);
        var (s37, _) = FinishedSeason(seed, SeasonRules.FaRequest);
        Offseason a = Run(s36, seed * 1000, null), b = Run(s37, seed * 1000, null);
        Assert.Equal(a.News, b.News);
        Assert.Null(b.FaRequestOutcome);
    }

    // 지명 요청: 결과가 나오고, 성공이면 그 선수가 · 비슷한 선수면 같은 포지션 선수가 내 팀에 있다
    [Theory]
    [InlineData(71UL)]
    [InlineData(72UL)]
    [InlineData(73UL)]
    public void PickRequest_HasAnOutcome_ThatMatchesTheRosters(ulong seed)
    {
        var (season, me) = FinishedSeason(seed, SeasonRules.FaRequest);
        int myTeam = season.League.TeamOf(me)!.Id;
        Player target = FaRequests.ExpectedFreeAgents(season.League, myTeam, me).First();
        Offseason off = Run(season, seed * 1000, FaRequest.Pick(target.Id));

        FaRequestOutcome? o = off.FaRequestOutcome;
        Assert.NotNull(o);
        _output.WriteLine($"seed {seed}: {o!.State} target {target.Name} ({target.Primary}) signed {o.SignedId} rival {o.RivalTeamId} budget {o.Budget}");
        Assert.Equal(target.Id, o.TargetId);
        Team mine = off.League.Teams[myTeam];
        switch (o.State)
        {
            case FaRequestState.Success:
                Assert.Equal(target.Id, o.SignedId);
                Assert.Contains(mine.Roster, p => p.Id == target.Id);
                break;
            case FaRequestState.Similar:
                Assert.Contains(mine.Roster, p => p.Id == o.SignedId);
                Assert.Equal(target.Primary, off.League.FindPlayer(o.SignedId)!.Primary);
                break;
            default:
                Assert.Equal(-1, o.SignedId);
                break;
        }
    }

    // 요청은 FA 시장이 열린 뒤에는 바꿀 수 없다
    [Fact]
    public void Request_CannotBeSetAfterFreeAgencyOpens()
    {
        var (season, _) = FinishedSeason(81, SeasonRules.FaRequest);
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, 81);
        while (off.Phase != OffseasonPhase.FreeAgency) off.Advance(true);
        Assert.Throws<InvalidOperationException>(() => off.MyFaRequest = FaRequest.ByType(null, 0));
    }
}
