using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Tests.Trades;

public sealed class TradeRulesTests
{
    private static LeagueRules R => TestLeagues.Rules;

    // 팀 페이롤을 targetPayroll로 맞추고, 특정 선수 연봉을 고정한다 (나머지는 같은 금액으로 균등 분배)
    private static void SetPayroll(League league, Team team, long targetPayroll, params (int index, long salary)[] fixedSalaries)
    {
        var fixedIds = fixedSalaries.ToDictionary(f => team.Roster[f.index].Id, f => f.salary);
        long rest = targetPayroll - fixedIds.Values.Sum();
        int others = team.Roster.Count - fixedIds.Count;
        foreach (Player p in team.Roster)
        {
            long salary = fixedIds.TryGetValue(p.Id, out long s) ? s : rest / others;
            league.Contracts.Set(p.Id, new Contract(new[] { salary, salary }, ContractKind.Standard), 0);
        }
    }

    private static League NewLeague() => TestLeagues.GenerateWithContracts(51, teamCount: 4);

    private static TradeProposal OneForOne(League l, int aIndex, int bIndex) =>
        new(0, new[] { l.Teams[0].Roster[aIndex].Id }, 1, new[] { l.Teams[1].Roster[bIndex].Id });

    [Fact]
    public void LeagueWithoutRules_CannotTrade()
    {
        League plain = TestLeagues.Generate(51, teamCount: 4);
        var p = new TradeProposal(0, new[] { plain.Teams[0].Roster[0].Id }, 1, new[] { plain.Teams[1].Roster[0].Id });

        Assert.Contains(TradeRules.Violations(plain, p, false), v => v.Contains("rules"));
    }

    [Fact]
    public void PlayersMustBelongToTheSendingTeam()
    {
        League l = NewLeague();
        var p = new TradeProposal(0, new[] { l.Teams[1].Roster[0].Id }, 1, new[] { l.Teams[1].Roster[1].Id });

        Assert.Contains(TradeRules.Violations(l, p, false), v => v.Contains("is not on"));
    }

    [Fact]
    public void TradeDeadline_BlocksTrades()
    {
        League l = NewLeague();
        Assert.Contains(TradeRules.Violations(l, OneForOne(l, 5, 5), pastDeadline: true), v => v.Contains("deadline"));
    }

    [Fact]
    public void RosterMinimum_IsEnforced()
    {
        League l = NewLeague();
        SetPayroll(l, l.Teams[0], 140_000_000);
        SetPayroll(l, l.Teams[1], 140_000_000);
        // 14명 팀이 2명을 주고 0명을 받으면 12명
        var p = new TradeProposal(0, new[] { l.Teams[0].Roster[10].Id, l.Teams[0].Roster[11].Id }, 1, Array.Empty<int>());

        var v = TradeRules.Violations(l, p, false);
        Assert.Contains(v, x => x.Contains("minimum"));
        Assert.Contains(v, x => x.Contains("maximum")); // 상대는 16명
    }

    [Theory]
    [InlineData(10_000_000, 17_500_000, true)]   // 보낸 1000만 + 750만까지
    [InlineData(10_000_000, 17_600_000, false)]
    [InlineData(5_000_000, 10_250_000, true)]    // 200% + 25만
    [InlineData(40_000_000, 50_250_000, true)]   // 125% + 25만
    [InlineData(40_000_000, 50_300_000, false)]
    public void OverCapTeams_MustMatchSalaries(long outgoing, long incoming, bool legal)
    {
        // 캡 위·1차 에이프런 아래 팀 (1억 6천만 + 차액이 에이프런을 넘지 않는다)
        var flow = new TradeSalaryFlow(160_000_000, outgoing, incoming, 1, outgoing, incoming);
        Assert.True(flow.After <= R.FirstApron);
        Assert.Equal(legal, TradeRules.SalaryViolation(flow, R) == null);
    }

    [Fact]
    public void UnderCapTeam_CanAbsorbIntoRoom()
    {
        var flow = new TradeSalaryFlow(100_000_000, 0, 50_000_000, 0, 0, 50_000_000);
        Assert.Null(TradeRules.SalaryViolation(flow, R));
    }

    [Fact]
    public void FirstApronTeam_CannotTakeBackMore()
    {
        var flow = new TradeSalaryFlow(R.FirstApron - 1_000_000, 10_000_000, 12_000_000, 1, 10_000_000, 12_000_000);
        Assert.Contains("first apron", TradeRules.SalaryViolation(flow, R));
    }

    [Fact]
    public void SecondApronTeam_CannotAggregateSalaries()
    {
        // 두 명(1000만 + 1000만)을 묶어 1500만짜리 한 명을 받는다: 총액은 줄지만 2차 에이프런 팀은 불가
        var flow = new TradeSalaryFlow(R.SecondApron + 20_000_000, 20_000_000, 15_000_000, 2, 10_000_000, 15_000_000);
        Assert.Contains("combine", TradeRules.SalaryViolation(flow, R));

        var single = new TradeSalaryFlow(R.SecondApron + 20_000_000, 20_000_000, 15_000_000, 1, 20_000_000, 15_000_000);
        Assert.Null(TradeRules.SalaryViolation(single, R));
    }

    [Fact]
    public void SecondApronTeam_CanDoTwoForTwoWithoutAggregating()
    {
        // 1000만 + 900만을 주고 900만 + 800만을 받는다: 받는 어느 계약도 보내는 가장 큰 계약보다 작다
        var flow = new TradeSalaryFlow(R.SecondApron + 20_000_000, 19_000_000, 17_000_000, 2, 10_000_000, 9_000_000);
        Assert.Null(TradeRules.SalaryViolation(flow, R));
    }

    [Fact]
    public void RealisticEvenSwap_IsLegal()
    {
        League l = NewLeague();
        SetPayroll(l, l.Teams[0], 170_000_000, (5, 20_000_000));
        SetPayroll(l, l.Teams[1], 170_000_000, (5, 22_000_000));

        Assert.Empty(TradeRules.Violations(l, OneForOne(l, 5, 5), false));
    }
}
