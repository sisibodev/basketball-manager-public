using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Coaching;

// 규칙 판 22: 팀마다 감독(이름·기조)을 둔다. 기조는 기조 능력치 2개의 (팀 주전 8명 평균 - 리그 평균)이 가장 큰 카드,
// 한 기조는 리그 팀 수의 약 13%(30팀이면 4팀)까지. 감독이 있는 한 기조는 바뀌지 않고, 경기 중 쿼터 판단에서 기조 카드에 +30
public sealed class CoachTests
{
    private readonly ITestOutputHelper _output;

    public CoachTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Rules22_IsTheNewestPlayerModeRules_AndManagerModeStays()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.Coaches);
        Assert.True(SeasonRules.Latest >= SeasonRules.Coaches);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.Coaches).UsesCoaches);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.StyleGrowth).UsesCoaches);
    }

    [Theory]
    [InlineData(30, 4)]
    [InlineData(8, 1)]
    [InlineData(15, 2)]
    [InlineData(4, 1)]
    [InlineData(2, 1)]
    public void MaxTeamsPerStyle_IsAbout13PercentOfTheLeague(int teams, int expected)
    {
        Assert.Equal(expected, CoachAssignment.MaxTeamsPerStyle(teams));
    }

    [Theory]
    [InlineData(7UL)]
    [InlineData(8UL)]
    public void Assign_GivesEveryTeamACoach_WithSpreadStyles(ulong seed)
    {
        League league = TestLeagues.Generate(seed);
        CoachAssignment.Assign(league);

        Assert.Equal(league.Teams.Count, league.Coaches.Count);
        Assert.All(league.Teams, t => Assert.Equal(t.Id, league.CoachOf(t.Id)!.TeamId));
        Assert.All(league.Coaches, c => Assert.False(string.IsNullOrWhiteSpace(c.LastName)));
        Assert.All(league.Coaches, c => Assert.NotEqual(TacticCardId.RotationExpansion, c.Style));
        var groups = league.Coaches.GroupBy(c => c.Style).ToList();
        _output.WriteLine($"seed {seed}: " + string.Join(", ", groups.OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
        Assert.True(groups.Count >= 8, "styles spread over at least 8 cards");
        Assert.All(groups, g => Assert.True(g.Count() <= CoachAssignment.MaxTeamsPerStyle(league.Teams.Count)));
    }

    [Fact]
    public void Assign_IsDeterministic()
    {
        League a = TestLeagues.Generate(9);
        League b = TestLeagues.Generate(9);
        CoachAssignment.Assign(a);
        CoachAssignment.Assign(b);

        Assert.Equal(a.Coaches.Select(c => (c.TeamId, c.FirstName, c.LastName, c.Style)), b.Coaches.Select(c => (c.TeamId, c.FirstName, c.LastName, c.Style)));
    }

    [Fact]
    public void Assign_PicksWhatTheTeamDoesBetterThanTheLeague()
    {
        League league = TestLeagues.Generate(10);
        Team shooters = league.Teams[0];
        foreach (Player p in shooters.Roster.ToList())
        {
            int[] v = p.Ratings.ToArray();
            v[(int)RatingId.Three] = 95;
            v[(int)RatingId.MidRange] = 95;
            shooters.Replace(p.Developed(p.Age, new Ratings(v), p.Potential));
        }
        CoachAssignment.Assign(league);

        Assert.Equal(TacticCardId.ThreePointFocus, league.CoachOf(shooters.Id)!.Style);
    }

    [Fact]
    public void Coaches_SurviveASave_AndOldSavesHaveNone()
    {
        League league = TestLeagues.Generate(11);
        CoachAssignment.Assign(league);

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), null);
        Assert.Equal(league.Coaches.Select(c => (c.TeamId, c.FirstName, c.LastName, c.Style)), restored.Coaches.Select(c => (c.TeamId, c.FirstName, c.LastName, c.Style)));
        Assert.Empty(LeagueSnapshot.Restore(LeagueSnapshot.Capture(TestLeagues.Generate(11)), null).Coaches);
        Assert.Empty(new LeagueSave().Coaches);   // 필드가 없는 옛 파일
    }

    [Fact]
    public void Rules22_Season_UsesTheCoachStyle_AndKeepsItIntoTheNextSeason()
    {
        League league = TestLeagues.GenerateWithContracts(12);
        var options = new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.Coaches);
        Season s = Season.Create(league, options, 12);

        Assert.Equal(league.Teams.Count, league.Coaches.Count);
        Assert.All(league.Teams, t => Assert.Equal(league.CoachOf(t.Id)!.Style, s.TeamStyle(t.Id)));
        var before = league.Coaches.Select(c => (c.TeamId, c.LastName, c.Style)).ToList();

        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 12);
        off.RunToEnd();
        Season next = off.StartNextSeason(options);

        Assert.Equal(before, league.Coaches.Select(c => (c.TeamId, c.LastName, c.Style)).ToList());
        Assert.All(league.Teams, t => Assert.Equal(league.CoachOf(t.Id)!.Style, next.TeamStyle(t.Id)));
    }

    [Fact]
    public void OldRules_Season_HasNoCoaches()
    {
        League league = TestLeagues.Generate(13, teamCount: 4);
        Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.StyleGrowth), 13);

        Assert.Empty(league.Coaches);
    }

    // 쿼터 판단: 기조 카드가 1등 카드보다 70 낮으면 보통은 바꾸지만(교체 기준 60), 기조 가산 30이 있으면 기조를 지킨다
    [Fact]
    public void QuarterCard_StyleBonus_KeepsTheCoachCardALittleLonger()
    {
        var me = new TeamProfile(three: 60, speed: 74, aceGap: 8, rimOffense: 62, handling: 66, avgCondition: 10000);
        var them = new TeamProfile(three: 60, speed: 64, aceGap: 8, rimOffense: 62, handling: 70, avgCondition: 10000);
        var none = Array.Empty<TacticCardId>();

        TacticCardId? plain = AiCoach.QuarterCard(me, them, TacticCardId.ThreePointFocus, none, 0, counter: false, secondHalf: false);
        TacticCardId? coached = AiCoach.QuarterCard(me, them, TacticCardId.ThreePointFocus, none, 0, counter: false, secondHalf: false,
            style: TacticCardId.ThreePointFocus);

        Assert.Equal(TacticCardId.RunAndGun, plain);
        Assert.Equal(TacticCardId.ThreePointFocus, coached);
        Assert.Equal(30, AiCoach.StyleCardBonus);
    }
}
