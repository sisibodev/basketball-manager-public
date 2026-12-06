using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

public sealed class OwnerTests
{
    private static Season Completed(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20), seed);
        s.SimulateToEnd();
        return s;
    }

    private static int StrengthRank(League league, int teamId)
    {
        int Strength(Team t) => (int)t.Roster.OrderByDescending(p => p.Ovr).Take(8).Average(p => p.Ovr);
        return league.Teams.Count(t => Strength(t) > Strength(league.Teams[teamId])) + 1;
    }

    [Fact]
    public void Goal_FollowsTeamStrength()
    {
        League league = TestLeagues.GenerateWithContracts(701);
        var strongest = league.Teams.OrderBy(t => StrengthRank(league, t.Id)).First();
        var weakest = league.Teams.OrderByDescending(t => StrengthRank(league, t.Id)).First();

        Assert.Equal(OwnerGoal.Contend, new OwnerReview(strongest.Id).SetGoal(league));
        Assert.Equal(OwnerGoal.Rebuild, new OwnerReview(weakest.Id).SetGoal(league));
    }

    [Fact]
    public void Champion_GainsTrust_MissingPlayoffsAsContenderCostsALot()
    {
        Season s = Completed(702);
        var champ = new OwnerReview(s.ChampionId!.Value);
        champ.SetGoal(s.League);
        OwnerVerdict v = champ.Evaluate(s);
        Assert.True(v.Met);
        Assert.Equal(OwnerReview.StartingSecurity + 35, v.Security);

        var playoffTeams = s.Playoffs!.Rounds[0].SelectMany(x => new[] { x.HighId, x.LowId }).ToHashSet();
        int loser = s.League.Teams.First(t => !playoffTeams.Contains(t.Id)).Id;
        var review = new OwnerReview(loser);
        review.SetGoal(s.League);
        OwnerVerdict lv = review.Evaluate(s);
        Assert.False(lv.Met && review.Goal != OwnerGoal.Rebuild);
        Assert.True(lv.Change < 0 || review.Goal == OwnerGoal.Rebuild);
    }

    [Fact]
    public void RepeatedFailure_GetsTheCoachFired()
    {
        // 리그 최약체에게 매 시즌 목표를 매기면 Rebuild. 그래도 이기지 못하면 신뢰가 바닥난다
        Season s = Completed(704);
        int worst = s.League.Teams.OrderBy(t => s.Standings.Of(t.Id).WinPctPermille).ThenBy(t => t.Id).First().Id;
        Assert.True(s.Standings.Of(worst).WinPctPermille < 300);

        var review = new OwnerReview(worst);
        int seasons = 0;
        while (!review.Fired)
        {
            review.SetGoal(s.League);
            review.Evaluate(s);
            seasons++;
        }
        Assert.InRange(seasons, 2, 5); // 목표에 따라 실패 감점이 −12~−30
        Assert.True(review.Security < OwnerReview.FireBelow);
        Assert.Throws<InvalidOperationException>(() => review.Evaluate(s));
    }

    [Theory]
    [InlineData(OwnerGoal.Rebuild, 0, false, 350, 0L, true, 10)]
    [InlineData(OwnerGoal.Rebuild, 0, false, 250, 0L, false, -12)]
    [InlineData(OwnerGoal.Rebuild, 0, false, 400, 1L, false, -12)]             // 리빌딩 중 사치세
    [InlineData(OwnerGoal.Rebuild, 1, true, 500, 0L, true, 20)]               // 기대 이상: 진출
    [InlineData(OwnerGoal.Playoffs, 0, true, 500, 40_000_000L, true, 2)]       // 진출했지만 큰 사치세 −10
    [InlineData(OwnerGoal.Playoffs, 0, false, 450, 0L, false, -20)]
    [InlineData(OwnerGoal.Contend, 2, true, 700, 40_000_000L, true, 25)]       // 경쟁 팀은 사치세 감점 없음
    [InlineData(OwnerGoal.Contend, 0, true, 600, 0L, false, -12)]
    [InlineData(OwnerGoal.Contend, 0, false, 450, 0L, false, -30)]
    [InlineData(OwnerGoal.Rebuild, 4, true, 600, 90_000_000L, true, 35)]       // 우승은 무조건 +35
    public void Judge_ScoresEachGoal(OwnerGoal goal, int seriesWon, bool playoffs, int winPermille, long tax, bool met, int change)
    {
        bool champion = seriesWon == 4;
        var (m, c, _) = OwnerReview.Judge(goal, seriesWon, playoffs, champion, winPermille, tax);
        Assert.Equal(met, m);
        Assert.Equal(change, c);
    }

    [Fact]
    public void Evaluate_RequiresACompletedSeason()
    {
        League league = TestLeagues.GenerateWithContracts(703);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10), 1);
        Assert.Throws<InvalidOperationException>(() => new OwnerReview(0).Evaluate(s));
    }
}
