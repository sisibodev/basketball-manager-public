using Basketball.Sim.Game;
using Basketball.Sim.Generation;

namespace Basketball.Sim.Tests.Game;

public sealed class GameSummaryTests
{
    private static GameResult Game(ulong seed)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        return GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed));
    }

    // 더블더블 계열: 두 자릿수 기록이 2개면 더블더블, 3개 트리플더블, 4개 이상 쿼드러플더블
    [Fact]
    public void DoubleDigits_NameTheDoubleDouble_AndItsBiggerCousins()
    {
        Assert.Null(Basketball.Sim.PlayerMode.MultiDoubles.Name(1));
        Assert.Equal("더블더블", Basketball.Sim.PlayerMode.MultiDoubles.Name(2));
        Assert.Equal("트리플더블", Basketball.Sim.PlayerMode.MultiDoubles.Name(3));
        Assert.Equal("쿼드러플더블", Basketball.Sim.PlayerMode.MultiDoubles.Name(4));
        Assert.Equal("쿼드러플더블", Basketball.Sim.PlayerMode.MultiDoubles.Name(5));

        foreach (PlayerLine l in Enumerable.Range(1, 6).Select(s => Game((ulong)s)).SelectMany(r => r.Home.Lines.Concat(r.Away.Lines)))
        {
            int expected = new[] { l.Points, l.Reb, l.Ast, l.Stl, l.Blk }.Count(v => v >= 10);
            Assert.Equal(expected, l.DoubleDigits);
        }
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void Moments_RunLatestFirst_SoTheFlowReadsFromBottomToTop(ulong seed)
    {
        IReadOnlyList<KeyMoment> moments = GameSummary.Build(Game(seed)).Moments;

        Assert.NotEmpty(moments);
        Assert.Equal(moments.OrderByDescending(m => m.TimeDs).Select(m => m.TimeDs), moments.Select(m => m.TimeDs));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void Summary_PicksTheMvpFromTheWinners_AndReadsTheScoreFlow(ulong seed)
    {
        GameResult r = Game(seed);
        GameSummary s = GameSummary.Build(r);

        Assert.Equal(s.WinnerSide, s.MvpSide);
        Assert.Contains(s.Mvp, r.Box(s.WinnerSide).Lines);
        Assert.Equal(s.Mvp, s.TopPerformers(s.WinnerSide)[0]);
        Assert.All(new[] { 0, 1 }, side => Assert.Equal(GameSummary.TopPerformerCount, s.TopPerformers(side).Count));
        Assert.True(s.BiggestLead(s.WinnerSide) >= Math.Abs(r.HomeScore - r.AwayScore));

        KeyMoment win = s.Moments.Single(m => m.Kind == KeyMomentKind.WinningBasket);
        Assert.Equal(s.WinnerSide, win.Side);
        Assert.All(s.Moments, m => Assert.False(string.IsNullOrWhiteSpace(m.Text)));
        Assert.Null(s.MyLine);
    }

    [Fact]
    public void Summary_FindsMyPlayer_AndDetailLinesListStartersFirst()
    {
        GameResult r = Game(4);
        PlayerLine bench = r.Away.Lines.First(l => !l.Started);

        GameSummary s = GameSummary.Build(r, bench.Player.Id);

        Assert.Same(bench, s.MyLine);
        Assert.Equal(GameResult.AwaySide, s.MySide);
        var detail = GameSummary.DetailLines(r.Home);
        Assert.Equal(r.Home.Lines.Count, detail.Count);
        Assert.All(detail.Take(5), l => Assert.True(l.Started));
    }

    [Fact]
    public void GameScore_RewardsEfficientProduction()
    {
        // 벤치 끝 선수가 한 번도 안 나온 경기를 찾는다
        GameResult r = Enumerable.Range(5, 40).Select(seed => Game((ulong)seed)).First(g => g.Home.Lines.Any(l => !l.Played));
        PlayerLine top = r.Home.Lines.OrderByDescending(GameSummary.GameScoreTenths).First();
        PlayerLine idle = r.Home.Lines.First(l => !l.Played);

        Assert.True(GameSummary.GameScoreTenths(top) > 0);
        Assert.Equal(0, GameSummary.GameScoreTenths(idle));
    }
}
