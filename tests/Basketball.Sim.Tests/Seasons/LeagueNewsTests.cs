using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Basketball.Sim.Tests.Offseasons;

namespace Basketball.Sim.Tests.Seasons;

// 리그 소식: 시즌 중 AI 트레이드와 오프시즌 FA 계약이 화면용 소식으로 남는다
public class LeagueNewsTests
{
    [Fact]
    public void AiTrades_LeaveTradeNews_WithBothSides_OnTheirDay()
    {
        League league = TestLeagues.GenerateWithContracts(504);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 82, humanTeamId: 0), 504);
        s.SimulateToEnd();

        Assert.NotEmpty(s.News);
        Assert.All(s.News, n =>
        {
            Assert.Equal(NewsKind.Trade, n.Kind);
            Assert.NotEqual(n.TeamId, n.OtherTeamId);
            Assert.NotEmpty(n.ToTeam);
            Assert.NotEmpty(n.ToOther);
            Assert.InRange(n.Day, 0, s.TradeDeadlineDay);
            Assert.All(n.ToTeam, p => Assert.Equal(n.OtherTeamId, p.FromTeamId));
            Assert.All(n.ToOther, p => Assert.Equal(n.TeamId, p.FromTeamId));
            // 종합이 더 높은 선수를 받은 팀이 앞
            Assert.True(n.ToTeam.Max(p => p.Ovr) >= n.ToOther.Max(p => p.Ovr));
        });
        Assert.Equal(s.Transactions.Count, s.News.Count);
    }

    [Fact]
    public void Offseason_LeavesSigningNews_ReSignsMarked_InRoundOrder()
    {
        Season season = OffseasonHelpers.CompletedSeason(101);
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 5);
        off.RunToEnd();

        Assert.NotEmpty(off.Moves);
        Assert.All(off.Moves, n =>
        {
            Assert.Single(n.ToTeam);
            Assert.True(n.Years >= 1);
            Assert.True(n.FirstYear > 0);
            Assert.Equal(n.ToTeam[0].FromTeamId == n.TeamId ? NewsKind.ReSign : NewsKind.Signing, n.Kind);
        });
        Assert.Equal(off.Moves.Select(n => n.Day).OrderBy(d => d), off.Moves.Select(n => n.Day));
        Assert.Contains(off.Moves, n => n.Big);
        Assert.All(off.Moves.Where(n => n.TopOvr >= LeagueNews.BigOvr), n => Assert.True(n.Big));
    }
}
