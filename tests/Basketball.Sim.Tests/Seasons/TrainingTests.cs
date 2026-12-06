using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Seasons;

public sealed class TrainingTests
{
    private readonly ITestOutputHelper _output;

    public TrainingTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // 한 팀만 훈련 계획을 바꿔 정규 시즌을 돌리고, 그 팀 선수들의 능력치 변화를 본다
    private static (League league, Season season) RunSeason(TrainingPlan plan, ulong seed = 601)
    {
        League league = TestLeagues.Generate(seed, teamCount: 8);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 40, playoffTeamsPerConference: 4, aiCoaches: false), seed);
        s.SetTraining(0, plan);
        s.SimulateUntil(SeasonPhase.Playoffs);
        return (league, s);
    }

    private static double Avg(Team team, RatingId id) => team.Roster.Average(p => p.Ratings[id]);

    [Fact]
    public void ShootingFocus_RaisesShooting_AndSlightlyLowersOthers()
    {
        League before = TestLeagues.Generate(601, teamCount: 8);
        var (league, _) = RunSeason(new TrainingPlan(TrainingFocus.Shooting, TrainingIntensity.Normal));

        double threeGain = Avg(league.Teams[0], RatingId.Three) - Avg(before.Teams[0], RatingId.Three);
        double blockChange = Avg(league.Teams[0], RatingId.Block) - Avg(before.Teams[0], RatingId.Block);
        _output.WriteLine($"3PT {threeGain:+0.00}, BLK {blockChange:+0.00}");

        Assert.InRange(threeGain, 1.0, 5.0);
        Assert.InRange(blockChange, -2.0, 0.0);
    }

    [Fact]
    public void ShootingTraining_DependsOnPosition()
    {
        Assert.Equal(new[] { RatingId.Three, RatingId.MidRange, RatingId.FreeThrow }, TrainingPlan.RatingsFor(TrainingFocus.Shooting, Position.SG));
        Assert.Equal(new[] { RatingId.Inside, RatingId.MidRange, RatingId.FreeThrow }, TrainingPlan.RatingsFor(TrainingFocus.Shooting, Position.C));
        Assert.Contains(RatingId.Inside, TrainingPlan.RatingsFor(TrainingFocus.Shooting, Position.SF));
        Assert.Contains(RatingId.Three, TrainingPlan.RatingsFor(TrainingFocus.Shooting, Position.SF));
        Assert.Equal(TrainingPlan.RatingsFor(TrainingFocus.Defense), TrainingPlan.RatingsFor(TrainingFocus.Defense, Position.C));
    }

    [Fact]
    public void PlayerFocus_TrainsOnlyThatPlayer_WhenTheTeamDoesNotTrain()
    {
        const ulong seed = 601;
        League before = TestLeagues.Generate(seed, teamCount: 8);
        League league = TestLeagues.Generate(seed, teamCount: 8);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 40, playoffTeamsPerConference: 4, aiCoaches: false), seed);
        Player big = league.Teams[0].Roster.First(p => p.Primary == Position.C);
        Player other = league.Teams[0].Roster.First(p => p.Id != big.Id);
        s.SetPlayerTraining(big.Id, TrainingFocus.Shooting);
        s.SimulateUntil(SeasonPhase.Playoffs);

        Player bigAfter = league.FindPlayer(big.Id)!;
        Assert.True(bigAfter.Ratings[RatingId.Inside] > big.Ratings[RatingId.Inside], "a center's shooting training raises finishing");
        Assert.Equal(before.Teams[0].Roster.First(p => p.Id == other.Id).Ratings.ToArray(), league.FindPlayer(other.Id)!.Ratings.ToArray());
        Assert.Equal(TrainingFocus.Shooting, s.PlayerTrainingOf(big.Id));
    }

    [Fact]
    public void Training_NeverLowersClutchOrMental()
    {
        League before = TestLeagues.Generate(601, teamCount: 8);
        var (league, _) = RunSeason(new TrainingPlan(TrainingFocus.Shooting, TrainingIntensity.Hard));

        foreach (Player p in league.Teams[0].Roster)
        {
            Player old = before.Teams[0].Roster.First(x => x.Id == p.Id);
            Assert.Equal(old.Ratings[RatingId.Clutch], p.Ratings[RatingId.Clutch]);
            Assert.Equal(old.Ratings[RatingId.Mental], p.Ratings[RatingId.Mental]);
        }
    }

    [Fact]
    public void TeamStyle_SlowlyRaisesItsRatings_ForTheHumanTeamOnly()
    {
        const ulong seed = 601;
        League before = TestLeagues.Generate(seed, teamCount: 8);
        League league = TestLeagues.Generate(seed, teamCount: 8);
        // 0.05점씩 쌓여 1점이 되어야 반영되므로 82경기 시즌(약 24주)으로 본다
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 82, playoffTeamsPerConference: 4, aiCoaches: false, humanTeamId: 0), seed);
        s.HumanPlan = Basketball.Sim.Game.TacticPlan.WholeGame(Basketball.Sim.Game.TacticCardId.PostUpFocus);
        s.SimulateUntil(SeasonPhase.Playoffs);

        double inside = Avg(league.Teams[0], RatingId.Inside) - Avg(before.Teams[0], RatingId.Inside);
        double strength = Avg(league.Teams[0], RatingId.Strength) - Avg(before.Teams[0], RatingId.Strength);
        _output.WriteLine($"INS {inside:+0.00}, STR {strength:+0.00}");
        Assert.InRange(inside, 0.5, 2.0);
        Assert.InRange(strength, 0.5, 2.0);
        Assert.Equal(Avg(before.Teams[0], RatingId.Three), Avg(league.Teams[0], RatingId.Three));
        Assert.Equal(before.Teams[1].Roster.Select(p => p.Ratings.ToArray()), league.Teams[1].Roster.Select(p => p.Ratings.ToArray()));
    }

    [Fact]
    public void BalancedTraining_ChangesNothing()
    {
        League before = TestLeagues.Generate(601, teamCount: 8);
        var (league, _) = RunSeason(TrainingPlan.Default);

        Assert.Equal(before.Teams[0].Roster.Select(p => p.Ratings.ToArray()), league.Teams[0].Roster.Select(p => p.Ratings.ToArray()));
    }

    [Fact]
    public void HardTraining_GrowsFaster_ButWearsDownCondition()
    {
        var (normalLeague, normal) = RunSeason(new TrainingPlan(TrainingFocus.Defense, TrainingIntensity.Normal));
        var (hardLeague, hard) = RunSeason(new TrainingPlan(TrainingFocus.Defense, TrainingIntensity.Hard));

        Assert.True(Avg(hardLeague.Teams[0], RatingId.PerimeterD) > Avg(normalLeague.Teams[0], RatingId.PerimeterD));
        double normalCond = normalLeague.Teams[0].Roster.Average(p => normal.ConditionOf(p.Id));
        double hardCond = hardLeague.Teams[0].Roster.Average(p => hard.ConditionOf(p.Id));
        Assert.True(hardCond < normalCond, $"condition normal {normalCond:F0} vs hard {hardCond:F0}");
    }

    [Fact]
    public void YoungPlayers_GainMoreThanVeterans()
    {
        League before = TestLeagues.Generate(601, teamCount: 8);
        var (league, _) = RunSeason(new TrainingPlan(TrainingFocus.Playmaking, TrainingIntensity.Normal));

        double Gain(Func<Player, bool> who) => league.Teams[0].Roster.Where(who)
            .Average(p => p.Ratings[RatingId.Pass] - before.Teams[0].Roster.Single(b => b.Id == p.Id).Ratings[RatingId.Pass]);
        Assert.True(Gain(p => p.Age <= 23) > Gain(p => p.Age >= 28));
    }
}
