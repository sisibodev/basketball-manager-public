using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Tests.Offseasons;
using Basketball.Sim.Trades;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Coaching;

// 규칙 판 25: 시즌이 끝나면 감독을 평가한다. ① 윈나우 팀 플레이오프 탈락, ② 2시즌 연속 승률 .350 미만,
// ③ 5시즌 이상 맡고 플레이오프 2번 연속 탈락 중 하나면 50% 확률로 경질 → 새 감독이 그때 로스터에 맞는 (이전과 다른) 기조로 부임.
// 경질되지 않았는데 감독 기조 능력치가 리그 평균보다 3점 넘게 낮으면 감독이 로스터에 맞는 기조로 바꾼다
public sealed class CoachChangeTests
{
    private readonly ITestOutputHelper _output;

    public CoachChangeTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Rules25_UsesCoachChanges()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.CoachChanges);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.CoachChanges).UsesCoachChanges);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TeamFit).UsesCoachChanges);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
    }

    [Theory]
    [InlineData(TeamDirection.WinNow, false, 0, 1, 1, true)]     // 윈나우 팀 플레이오프 탈락
    [InlineData(TeamDirection.WinNow, true, 0, 1, 0, false)]
    [InlineData(TeamDirection.Balanced, false, 1, 3, 1, false)]  // 한 시즌 부진은 봐준다
    [InlineData(TeamDirection.Rebuild, false, 2, 2, 2, true)]    // 2시즌 연속 승률 .350 미만
    [InlineData(TeamDirection.Balanced, false, 0, 5, 2, true)]   // 5시즌째 플레이오프 2번 연속 탈락
    [InlineData(TeamDirection.Balanced, false, 0, 4, 2, false)]
    public void HotSeat_Conditions(TeamDirection direction, bool madePlayoffs, int lowSeasons, int tenure, int missedPlayoffs, bool expected)
    {
        Assert.Equal(expected, CoachChanges.OnHotSeat(direction, madePlayoffs, lowSeasons, tenure, missedPlayoffs));
    }

    [Fact]
    public void Adapt_SwitchesAMismatchedStyle_ToWhatTheRosterDoes()
    {
        League league = TestLeagues.Generate(61);
        CoachAssignment.Assign(league);
        Team team = league.Teams[0];
        foreach (Player p in team.Roster.ToList())   // 슛을 못 하는 팀
        {
            int[] v = p.Ratings.ToArray();
            v[(int)RatingId.Three] = 25;
            v[(int)RatingId.MidRange] = 25;
            team.Replace(p.Developed(p.Age, new Ratings(v), p.Potential));
        }
        var fits = CoachAssignment.FitsFor(league);
        const TacticCardId worst = TacticCardId.ThreePointFocus;
        Coach coach = league.CoachOf(team.Id)!;
        league.SetCoaches(league.Coaches.Select(c => c.TeamId == team.Id ? c.WithStyle(worst) : c).ToList());
        Assert.True(fits[team.Id][worst] < -CoachChanges.MismatchHundredths, "the test needs a clearly mismatched style");

        TacticCardId? adapted = CoachChanges.AdaptedStyle(league, team.Id);

        Assert.NotNull(adapted);
        Assert.NotEqual(worst, adapted);
        Assert.True(fits[team.Id][adapted!.Value] > fits[team.Id][worst]);
        Assert.Equal(coach.LastName, league.CoachOf(team.Id)!.LastName);   // 같은 감독이 기조만 바꾼다
    }

    [Fact]
    public void Adapt_LeavesAFittingStyleAlone()
    {
        League league = TestLeagues.Generate(62);
        CoachAssignment.Assign(league);   // 배정 직후 기조는 그 팀이 잘하는 쪽이다
        Assert.All(league.Teams, t => Assert.Null(CoachChanges.AdaptedStyle(league, t.Id)));
    }

    [Fact]
    public void CoachRecords_SurviveASave_AndOldSavesStartAtZero()
    {
        League league = TestLeagues.Generate(63);
        CoachAssignment.Assign(league);
        league.SetCoaches(league.Coaches.Select(c => c.WithRecord(tenure: 4, lowSeasons: 1, missedPlayoffs: 2)).ToList());

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), null);
        Assert.All(restored.Coaches, c => Assert.Equal((4, 1, 2), (c.Tenure, c.LowSeasons, c.MissedPlayoffs)));
        Assert.Equal(0, new CoachSave().Tenure);
    }

    // 모든 팀을 윈나우로 둔 짧은 시즌: 플레이오프에 못 간 팀 감독의 절반쯤이 바뀐다
    private static (League league, Offseason off, Dictionary<int, Coach> before, HashSet<int> playoff) WinNowSeason(int rules, ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateToEnd();
        if (league.Directions.Count == league.Teams.Count) league.SetDirections(league.Teams.Select(_ => TeamDirection.WinNow).ToList());
        var before = league.Coaches.ToDictionary(c => c.TeamId);
        var playoff = s.Playoffs!.Rounds[0].SelectMany(x => new[] { x.HighId, x.LowId }).ToHashSet();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
        off.RunToEnd();
        OffseasonHelpers.AssertLeagueIsValid(league);
        return (league, off, before, playoff);
    }

    [Fact]
    public void Rules25_FiresSomeCoachesOfWinNowTeamsThatMissedThePlayoffs()
    {
        var (league, off, before, playoff) = WinNowSeason(SeasonRules.CoachChanges, 64);
        var fired = league.Teams.Where(t => league.CoachOf(t.Id)!.Name != before[t.Id].Name).ToList();
        int missed = league.Teams.Count(t => !playoff.Contains(t.Id));
        _output.WriteLine($"missed the playoffs {missed}, coaches fired {fired.Count}: " + string.Join(", ", off.News.Where(n => n.Contains("hired"))));

        Assert.InRange(fired.Count, missed / 4, missed * 3 / 4);   // 50% 안팎
        Assert.All(fired, t => Assert.DoesNotContain(t.Id, playoff));
        Assert.All(fired, t => Assert.NotEqual(before[t.Id].Style, league.CoachOf(t.Id)!.Style));
        Assert.All(fired, t => Assert.Equal(0, league.CoachOf(t.Id)!.Tenure));
        Assert.All(league.Coaches.GroupBy(c => c.Style), g => Assert.True(g.Count() <= CoachAssignment.MaxTeamsPerStyle(league.Teams.Count)));
        Assert.Equal(league.Coaches.Count, league.Coaches.Select(c => c.Name).Distinct().Count());
        Assert.All(league.Teams.Where(t => !fired.Contains(t)), t => Assert.Equal(before[t.Id].Tenure + 1, league.CoachOf(t.Id)!.Tenure));
    }

    [Fact]
    public void OldRules_KeepEveryCoach()
    {
        var (league, _, before, _) = WinNowSeason(SeasonRules.TeamFit, 64);
        Assert.All(league.Teams, t => Assert.Equal(before[t.Id].Name, league.CoachOf(t.Id)!.Name));
    }
}
