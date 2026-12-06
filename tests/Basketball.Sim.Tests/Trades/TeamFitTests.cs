using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;
using Basketball.Sim.Tests.Offseasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Trades;

// 규칙 판 24: FA·드래프트·AI 트레이드에서 선수 가치에 팀 적합도를 곱한다 (가치 × (100 + 적합도) / 100).
// 포지션 필요 (상위 10명 중 0명 +25%, 1명 +12%) + 감독 기조 적합 (±1%/점, -10~+15%) + 스타 보완 (1%/점, 0~+15%), 합계 -10~+40%
public sealed class TeamFitTests
{
    private readonly ITestOutputHelper _output;

    public TeamFitTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Rules24_IsTheNewestPlayerModeRules_AndManagerModeStays()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.TeamFit);
        Assert.True(SeasonRules.Latest >= SeasonRules.TeamFit);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TeamFit).UsesTeamFit);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FranchiseStars).UsesTeamFit);
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(1, 12)]
    [InlineData(2, 0)]
    [InlineData(4, 0)]
    public void PositionNeed_ByPlayersAtThatPositionInTheTopTen(int count, int expected)
    {
        Assert.Equal(expected, TeamFit.PositionNeedPct(count));
    }

    [Theory]
    [InlineData(1000, 10)]     // 기조 능력치가 리그 평균보다 10점 높다 (0.01점 단위)
    [InlineData(3000, 15)]     // 위는 +15%까지
    [InlineData(-450, -4)]
    [InlineData(-2000, -10)]   // 아래는 -10%까지
    public void StyleFit_IsOnePercentPerPoint_Clamped(int diffHundredths, int expected)
    {
        Assert.Equal(expected, TeamFit.StyleFitPct(diffHundredths));
    }

    [Theory]
    [InlineData(800, 8)]
    [InlineData(2500, 15)]
    [InlineData(-900, 0)]      // 보완이 안 되는 선수라고 깎지는 않는다
    public void StarComplement_IsOnePercentPerPoint_NeverNegative(int diffHundredths, int expected)
    {
        Assert.Equal(expected, TeamFit.ComplementPct(diffHundredths));
    }

    private static Player With(Player p, Position primary, params (RatingId id, int value)[] ratings)
    {
        int[] v = p.Ratings.ToArray();
        foreach (var (id, value) in ratings) v[(int)id] = value;
        return new Player(p.Id, p.FirstName, p.LastName, p.Age, p.HeightCm, p.WeightKg, primary, null, new Ratings(v), p.Potential);
    }

    private static void NoCenters(Team team)
    {
        foreach (Player p in team.Roster.Where(p => p.Primary == Position.C || p.Secondary == Position.C).ToList()) team.Replace(With(p, Position.PF));
    }

    [Fact]
    public void ThreePointTeamWithoutACenter_PrefersTheCenterWhoShoots()
    {
        League league = TestLeagues.GenerateWithContracts(51);
        CoachAssignment.Assign(league);
        Team team = league.Teams[0];
        NoCenters(team);
        league.SetCoaches(league.Coaches.Select(c => c.TeamId == team.Id ? new Coach(c.TeamId, c.FirstName, c.LastName, TacticCardId.ThreePointFocus) : c).ToList());

        Player template = league.Teams[1].Roster[0];
        Player shootingCenter = With(template, Position.C, (RatingId.Three, 80), (RatingId.MidRange, 80));
        Player plainCenter = With(template, Position.C, (RatingId.Three, 30), (RatingId.MidRange, 30));
        Player shootingWing = With(template, Position.SF, (RatingId.Three, 80), (RatingId.MidRange, 80));

        TeamFitContext fit = TeamFit.For(league);
        int c1 = fit.Percent(team, shootingCenter), c2 = fit.Percent(team, plainCenter), w = fit.Percent(team, shootingWing);
        _output.WriteLine($"shooting C {c1}%, plain C {c2}%, shooting SF {w}%");
        Assert.True(c1 > c2 && c1 > w, "a center who shoots fits a three-point team with no center best");
        Assert.InRange(c1, -10, 40);
        Assert.InRange(c2, -10, 40);
    }

    [Fact]
    public void Draft_TakesTheNeededPosition_WhenTalentIsClose()
    {
        League league = TestLeagues.GenerateWithContracts(52);
        CoachAssignment.Assign(league);
        Team needy = league.Teams[0];
        NoCenters(needy);
        foreach (Player p in needy.Roster.OrderByDescending(p => p.Ovr).Take(2).ToList()) needy.Replace(With(p, Position.PG));   // 가드는 넉넉하다
        Team stocked = league.Teams[2];
        foreach (Player p in stocked.Roster.OrderByDescending(p => p.Ovr).Take(3).ToList()) stocked.Replace(With(p, Position.C));

        Player template = league.Teams[1].Roster[0];
        var guard = new Player(9001, "A", "Guard", 20, 190, 85, Position.PG, null, template.Ratings, template.Potential);
        long Expect(Player p) => TradeValue.Talent((p.Ovr + 2 * p.Potential) / 3);
        // 센터 기대치를 가드보다 조금만 낮게 (종합은 포지션 가중치로 정해지므로 잠재력으로 맞춘다)
        Player center = Enumerable.Range(1, 99).Reverse()
            .Select(pot => new Player(9002, "B", "Center", 20, 211, 110, Position.C, null, template.Ratings, pot))
            .First(c => Expect(c) < Expect(guard));
        Assert.True(Expect(center) * 125 / 100 > Expect(guard), "talent is close enough for a +25% need to matter");
        DraftBoard Board(Team t) => new DraftBoard(new[] { new DraftPick(1, 1, t.Id) }, new List<Player> { guard, center });
        TeamFitContext fit = TeamFit.For(league);

        Assert.Equal(center.Id, DraftEngine.AiChoice(needy, Board(needy), fit));     // 센터가 없는 팀은 센터 +25%
        Assert.Equal(guard.Id, DraftEngine.AiChoice(stocked, Board(stocked), fit));   // 센터가 셋인 팀은 기대치가 조금 높은 가드
        Assert.True(fit.Percent(needy, center) > fit.Percent(stocked, center), "the team without a center wants him more");
    }

    // 한 번의 오프시즌: 판 24는 판 23보다 FA 영입이 모자란 포지션을 더 많이 채운다
    private static (int filled, int total) NeedFilled(int rules, ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var options = new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: rules);
        Season s = Season.Create(league, options, seed);
        s.SimulateToEnd();
        var need = league.Teams.ToDictionary(t => t.Id,
            t => Enum.GetValues<Position>().Where(pos => t.Roster.OrderByDescending(p => p.Ovr).Take(10).Count(p => p.Primary == pos) < 2).ToHashSet());
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
        off.RunToEnd();
        OffseasonHelpers.AssertLeagueIsValid(league);
        var signings = off.Moves.Where(m => m.Kind == NewsKind.Signing).ToList();
        return (signings.Count(m => need[m.TeamId].Contains(m.ToTeam[0].Position)), signings.Count);
    }

    [Fact]
    public void Rules24_FreeAgencyFillsMorePositionNeeds()
    {
        var (f24, t24) = NeedFilled(SeasonRules.TeamFit, 53);
        var (f23, t23) = NeedFilled(SeasonRules.FranchiseStars, 53);
        _output.WriteLine($"FA signings that filled a position need: rules 23 {f23}/{t23}, rules 24 {f24}/{t24}");
        Assert.True(f24 * t23 > f23 * t24, "team fit makes free agency fill holes more often");
    }
}
