using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Tests.Trades;

public sealed class TradeEngineTests
{
    private static League NewLeague() => TestLeagues.GenerateWithContracts(61, teamCount: 4);

    // 두 팀 모두 같은 연봉 구조로 맞춰 샐러리 매칭 문제가 없게 한다
    private static void EvenPayroll(League l)
    {
        foreach (Team t in l.Teams)
        {
            foreach (Player p in t.Roster)
            {
                l.Contracts.Set(p.Id, new Contract(new long[] { 11_000_000, 11_000_000 }, ContractKind.Standard), 0);
            }
        }
    }

    private static Player Best(Team t) => t.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();
    private static Player Worst(Team t) => t.Roster.OrderBy(p => p.Ovr).ThenBy(p => p.Id).First();

    [Fact]
    public void Ai_RejectsLopsidedOffer_AndAcceptsGenerousOne()
    {
        League l = NewLeague();
        EvenPayroll(l);
        Team a = l.Teams[0];
        Team b = l.Teams[1];

        // A가 최하위 선수로 B의 에이스를 달라고 한다
        var greedy = new TradeProposal(a.Id, new[] { Worst(a).Id }, b.Id, new[] { Best(b).Id });
        TradeEvaluation e1 = TradeEngine.Evaluate(l, greedy);
        Assert.True(e1.IsLegal, string.Join("; ", e1.Violations));
        Assert.False(e1.AiAccepts(b.Id));

        // 반대로 A의 에이스를 B의 최하위 선수와 바꾸자고 하면 B는 받는다
        var generous = new TradeProposal(a.Id, new[] { Best(a).Id }, b.Id, new[] { Worst(b).Id });
        TradeEvaluation e2 = TradeEngine.Evaluate(l, generous);
        Assert.True(e2.AiAccepts(b.Id));
        Assert.True(e2.SideB!.Net > 0);
        Assert.True(e2.SideA!.Net < 0);
    }

    [Fact]
    public void IllegalTrade_IsNeverAccepted_AndCannotExecute()
    {
        League l = NewLeague();
        EvenPayroll(l);
        Team a = l.Teams[0];
        Team b = l.Teams[1];
        var p = new TradeProposal(a.Id, new[] { Best(a).Id }, b.Id, new[] { Worst(b).Id });

        TradeEvaluation e = TradeEngine.Evaluate(l, p, pastDeadline: true);

        Assert.False(e.IsLegal);
        Assert.False(e.AiAccepts(b.Id));
        Assert.Throws<InvalidOperationException>(() => TradeEngine.Execute(l, p, pastDeadline: true));
    }

    [Fact]
    public void Execute_MovesPlayers_AndContractsFollow()
    {
        League l = NewLeague();
        EvenPayroll(l);
        Team a = l.Teams[0];
        Team b = l.Teams[1];
        Player pa = a.Roster[3];
        Player pb = b.Roster[4];
        Contract ca = l.Contracts.Of(pa.Id)!;

        TradeEngine.Execute(l, new TradeProposal(a.Id, new[] { pa.Id }, b.Id, new[] { pb.Id }));

        Assert.True(b.Has(pa.Id));
        Assert.True(a.Has(pb.Id));
        Assert.False(a.Has(pa.Id));
        Assert.Same(ca, l.Contracts.Of(pa.Id));
        Assert.Equal(b, l.TeamOf(pa.Id));
    }

    [Fact]
    public void TradedTeams_KeepPlayingGames()
    {
        League l = NewLeague();
        EvenPayroll(l);
        Team a = l.Teams[0];
        Team b = l.Teams[1];
        TradeEngine.Execute(l, new TradeProposal(a.Id, new[] { Best(a).Id }, b.Id, new[] { Best(b).Id }));

        var r = Basketball.Sim.Game.GameSimulator.Simulate(new Basketball.Sim.Game.GameSetup(a, b, 1));
        Assert.Equal(5 * r.GameLengthDs, r.Home.Lines.Sum(x => x.TimeDs));
    }

    [Fact]
    public void YoungHighPotential_IsWorthMoreToRebuildingTeams()
    {
        LeagueRules rules = TestLeagues.Rules;
        var ratings = new Ratings(Enumerable.Repeat(60, RatingIds.Count).ToArray());
        var young = new Player(1, "A", "Young", 20, 200, 95, Position.SF, null, ratings, 75);
        var vet = new Player(2, "B", "Vet", 33, 200, 95, Position.SF, null, ratings, young.Ovr);
        var contract = new Contract(new long[] { 5_000_000, 5_000_000 }, ContractKind.Standard);

        long youngRebuild = TradeValue.PlayerValue(young, contract, rules, TeamOutlook.Rebuilding);
        long youngContend = TradeValue.PlayerValue(young, contract, rules, TeamOutlook.Contending);
        long vetRebuild = TradeValue.PlayerValue(vet, contract, rules, TeamOutlook.Rebuilding);
        long vetContend = TradeValue.PlayerValue(vet, contract, rules, TeamOutlook.Contending);

        Assert.True(youngRebuild > youngContend);
        Assert.True(youngContend > vetContend);
        Assert.True(vetContend > vetRebuild);
    }

    [Fact]
    public void BadContract_LowersValue()
    {
        LeagueRules rules = TestLeagues.Rules;
        var ratings = new Ratings(Enumerable.Repeat(58, RatingIds.Count).ToArray());
        var p = new Player(1, "A", "B", 28, 200, 95, Position.SF, null, ratings, 0);
        var cheap = new Contract(new long[] { 3_000_000, 3_000_000, 3_000_000 }, ContractKind.Standard);
        var pricey = new Contract(new long[] { 40_000_000, 40_000_000, 40_000_000 }, ContractKind.Standard);

        Assert.True(TradeValue.PlayerValue(p, cheap, rules, TeamOutlook.Contending)
                    > TradeValue.PlayerValue(p, pricey, rules, TeamOutlook.Contending));
    }

    [Fact]
    public void Season_ClosesTradesAfterDeadline_AndReopensAfterSeason()
    {
        League l = TestLeagues.GenerateWithContracts(71, teamCount: 8);
        Season s = Season.Create(l, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4), 1);

        Assert.True(s.TradesAllowed);
        while (s.Day <= s.TradeDeadlineDay) s.SimulateDay();
        Assert.False(s.TradesAllowed);

        var p = new TradeProposal(0, new[] { l.Teams[0].Roster[^1].Id }, 1, new[] { l.Teams[1].Roster[^1].Id });   // AI 트레이드로 인원이 바뀔 수 있어 마지막 선수
        Assert.Contains(s.EvaluateTrade(p).Violations, v => v.Contains("deadline"));

        s.SimulateToEnd();
        Assert.True(s.TradesAllowed);
    }

    [Fact]
    public void Proposal_RejectsSameTeamOrDuplicates()
    {
        Assert.Throws<ArgumentException>(() => new TradeProposal(1, new[] { 5 }, 1, new[] { 6 }));
        Assert.Throws<ArgumentException>(() => new TradeProposal(1, new[] { 5 }, 2, new[] { 5 }));
        Assert.Throws<ArgumentException>(() => new TradeProposal(1, Array.Empty<int>(), 2, Array.Empty<int>()));
    }
}
