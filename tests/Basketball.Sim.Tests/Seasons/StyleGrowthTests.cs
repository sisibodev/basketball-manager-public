using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Seasons;

// 규칙 판 21: 모든 팀이 팀 기조 능력치 2개를 나이별로 주마다 키우고(23세 이하 0.12, 27세 이하 0.08, 그 위 0.04),
// 나머지 능력치 15개는 그 1/8씩 내린다. 정규 시즌이 끝나면 1점이 안 된 누적치를 확률로 반영한다
public sealed class StyleGrowthTests
{
    private readonly ITestOutputHelper _output;

    public StyleGrowthTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private const int SeasonWeeks = 24;

    [Fact]
    public void Rules21_IsTheNewestPlayerModeRules_AndManagerModeStays()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.StyleGrowth);
        Assert.True(SeasonRules.Latest >= SeasonRules.StyleGrowth);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.StyleGrowth).UsesStyleGrowth);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.EarlyRetirement).UsesStyleGrowth);
    }

    [Theory]
    [InlineData(20, SeasonRules.StyleGrowth, 12)]
    [InlineData(23, SeasonRules.StyleGrowth, 12)]
    [InlineData(24, SeasonRules.StyleGrowth, 8)]
    [InlineData(27, SeasonRules.StyleGrowth, 8)]
    [InlineData(28, SeasonRules.StyleGrowth, 4)]
    [InlineData(36, SeasonRules.StyleGrowth, 4)]
    [InlineData(22, SeasonRules.EarlyRetirement, 5)]
    [InlineData(33, SeasonRules.EarlyRetirement, 5)]
    public void StyleGain_ByAge_FromRules21(int age, int rules, int expectedHundredths)
    {
        Assert.Equal(expectedHundredths, TrainingTracker.StyleGainFor(age, rules));
    }

    [Fact]
    public void Rules21_RaisesTheStyleRatings_AndSpillsTheRestOntoOtherRatings()
    {
        League before = TestLeagues.Generate(611, teamCount: 2);
        League league = TestLeagues.Generate(611, teamCount: 2);
        Team team = league.Teams[0];
        var tracker = new TrainingTracker();
        for (int w = 0; w < SeasonWeeks; w++) tracker.Week(league, team, TrainingPlan.Default, style: TacticCardId.ThreePointFocus, rules: SeasonRules.StyleGrowth);
        tracker.Settle(league, new Rng(5));

        var start = before.Teams[0].Roster.ToDictionary(p => p.Id);
        double three = team.Roster.Average(p => p.Ratings[RatingId.Three] - start[p.Id].Ratings[RatingId.Three]);
        double sum = team.Roster.Average(p => p.Ratings.ToArray().Sum() - start[p.Id].Ratings.ToArray().Sum());
        _output.WriteLine($"one season of 3PT focus: 3PT {three:+0.00}, rating sum {sum:+0.00} per player");

        Assert.InRange(three, 1.0, 3.0);         // 나이별 +1.0 ~ +2.9의 평균
        Assert.InRange(sum, -1.0, 2.0);          // 능력치 합은 거의 그대로 (공짜 성장 아님)
        foreach (Player p in team.Roster)
        {
            Player old = start[p.Id];
            Assert.True(p.Ratings[RatingId.Three] >= old.Ratings[RatingId.Three]);
            Assert.True(p.Ratings[RatingId.Block] <= old.Ratings[RatingId.Block]);
            Assert.Equal(old.Ratings[RatingId.Clutch], p.Ratings[RatingId.Clutch]);
            Assert.Equal(old.Ratings[RatingId.Mental], p.Ratings[RatingId.Mental]);
        }
        Assert.Empty(tracker.Capture());   // 시즌 끝 정리 뒤 남은 누적치가 없다
    }

    [Fact]
    public void Rules21_YoungPlayersGrowFasterThanVeterans()
    {
        League league = TestLeagues.Generate(612, teamCount: 2);
        Team team = league.Teams[0];
        var room = team.Roster.Where(p => p.Ratings[RatingId.Inside] <= 90).ToList();   // 99에 막히지 않게
        Player young = room[0];
        Player veteran = room[1];
        team.Replace(young.Developed(21, young.Ratings, young.Potential));
        team.Replace(veteran.Developed(31, veteran.Ratings, veteran.Potential));
        var tracker = new TrainingTracker();
        for (int w = 0; w < SeasonWeeks; w++) tracker.Week(league, team, TrainingPlan.Default, style: TacticCardId.PostUpFocus, rules: SeasonRules.StyleGrowth);

        int Gain(Player p) => league.FindPlayer(p.Id)!.Ratings[RatingId.Inside] - p.Ratings[RatingId.Inside];
        Assert.Equal(2, Gain(young));     // 0.12 × 24주 = 2.88 (정리 전에는 2)
        Assert.Equal(0, Gain(veteran));   // 0.04 × 24주 = 0.96 (정리 전에는 0)
    }

    [Fact]
    public void OldRules_KeepTheFlatBonus_AndNeverLowerOtherRatings()
    {
        League before = TestLeagues.Generate(613, teamCount: 2);
        League league = TestLeagues.Generate(613, teamCount: 2);
        Team team = league.Teams[0];
        var tracker = new TrainingTracker();
        for (int w = 0; w < SeasonWeeks; w++) tracker.Week(league, team, TrainingPlan.Default, style: TacticCardId.ThreePointFocus, rules: SeasonRules.EarlyRetirement);

        var start = before.Teams[0].Roster.ToDictionary(p => p.Id);
        foreach (Player p in team.Roster)
        {
            Assert.Equal(Math.Min(RatingIds.Max, start[p.Id].Ratings[RatingId.Three] + 1), p.Ratings[RatingId.Three]);   // 0.05 × 24 = 1.2
            Assert.Equal(start[p.Id].Ratings[RatingId.Block], p.Ratings[RatingId.Block]);
        }
    }

    [Fact]
    public void ExcludedPlayer_GetsNoStyleGrowth()
    {
        League before = TestLeagues.Generate(614, teamCount: 2);
        League league = TestLeagues.Generate(614, teamCount: 2);
        Team team = league.Teams[0];
        int me = team.Roster[0].Id;
        var tracker = new TrainingTracker();
        for (int w = 0; w < SeasonWeeks; w++) tracker.Week(league, team, TrainingPlan.Default, style: TacticCardId.ThreePointFocus, rules: SeasonRules.StyleGrowth, excludedPlayerId: me);
        tracker.Settle(league, new Rng(5));

        Assert.Equal(before.FindPlayer(me)!.Ratings.ToArray(), league.FindPlayer(me)!.Ratings.ToArray());
    }

    // 시즌 연결: 판 21은 AI 팀도 자기 기조로 크고, 판 20은 AI 팀 능력치가 시즌 중에 그대로다
    private static (League before, Season season) RegularSeason(int rules, ulong seed = 615)
    {
        League before = TestLeagues.Generate(seed, teamCount: 4);
        League league = TestLeagues.Generate(seed, teamCount: 4);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 30, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateUntil(SeasonPhase.Playoffs);
        return (before, s);
    }

    [Fact]
    public void Rules21_Season_GrowsEveryAiTeamTowardItsStyle()
    {
        var (before, season) = RegularSeason(SeasonRules.StyleGrowth);
        foreach (Team team in season.League.Teams)
        {
            IReadOnlyList<RatingId> style = TrainingPlan.StyleRatingsFor(season.TeamStyle(team.Id), SeasonRules.StyleGrowth);
            var start = before.Teams[team.Id].Roster.ToDictionary(p => p.Id);
            double gain = team.Roster.Where(p => start.ContainsKey(p.Id)).Average(p => style.Average(id => p.Ratings[id] - start[p.Id].Ratings[id]));
            _output.WriteLine($"{team.Identity.Abbr} {season.TeamStyle(team.Id)}: style ratings {gain:+0.00}");
            Assert.True(gain > 0, $"{team.Identity.Abbr} grows toward {season.TeamStyle(team.Id)}");
        }
    }

    [Fact]
    public void OldRules_Season_LeavesAiRatingsAlone()
    {
        var (before, season) = RegularSeason(SeasonRules.EarlyRetirement);
        foreach (Team team in season.League.Teams)
        {
            foreach (Player p in team.Roster)
            {
                Player? old = before.FindPlayer(p.Id);
                if (old != null) Assert.Equal(old.Ratings.ToArray(), p.Ratings.ToArray());
            }
        }
    }
}
