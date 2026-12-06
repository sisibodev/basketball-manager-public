using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Game;

// 규칙 판 38 (2026-11-18 사용자): 선발 다섯의 자리를 한꺼번에 나눈다 — 어긋남 최소, 같으면 키 큰 선수가 큰 자리, 그다음 종합
public sealed class LineupFitTests
{
    private static Player P(int id, Position pos, int height, int ovr) =>
        new Player(id, "", $"P{id}", 27, height, 100, pos, null, new Ratings(Enumerable.Repeat(ovr, RatingIds.Count).ToArray()), ovr);

    // 덴버: PG · SG · PF(나) · C(하킴, 더 크고 좋다) · C(자말) — 예전에는 PG부터 채워 하킴이 PF, 자말이 C였다
    private static List<Player> Denver() => new List<Player>
    {
        P(1, Position.PG, 193, 85), P(2, Position.SG, 196, 75), P(3, Position.PF, 206, 95), P(4, Position.C, 213, 92), P(5, Position.C, 211, 80),
        P(6, Position.SF, 201, 40), P(7, Position.SG, 193, 45),
    };

    [Fact]
    public void OldRule_FillsSlotsInOrder_SoTheBetterCenterPlaysPowerForward()
    {
        int[] lineup = StartingLineup.Pick(Denver(), _ => true);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, lineup);   // SF 나 · PF 하킴 · C 자말
    }

    [Fact]
    public void Fit_KeepsTheSameFive_ButTheTallerCenterTakesCenter()
    {
        int[] lineup = StartingLineup.Pick(Denver(), _ => true, fit: true);
        Assert.Equal(new[] { 1, 2, 3, 5, 4 }, lineup);   // SF 나 · PF 자말 · C 하킴
    }

    [Fact]
    public void Fit_LeavesTheCoachsChoiceAlone()
    {
        int[] chosen = { 1, 2, 3, 4, 5 };
        Assert.Equal(chosen, StartingLineup.Pick(Denver(), _ => true, chosen, fit: true));
    }

    // 실제 리그 팀마다: 같은 다섯, 두 칸 넘게 어긋난 선수가 늘지 않고, 한 칸 어긋남은 늘지 않는다
    [Fact]
    public void Fit_KeepsTheFive_AndNeverAddsOffPositionPlayers()
    {
        League league = TestLeagues.Generate(7);
        foreach (Team t in league.Teams)
        {
            int[] greedy = StartingLineup.Pick(t.Roster, _ => true);
            int[] fit = StartingLineup.Pick(t.Roster, _ => true, fit: true);
            Assert.Equal(greedy.OrderBy(x => x), fit.OrderBy(x => x));
            int[] Dists(int[] l) => l.Select((id, slot) => StartingLineup.Distance(t.Roster.First(p => p.Id == id), slot)).ToArray();
            Assert.True(Dists(fit).Count(d => d > 1) <= Dists(greedy).Count(d => d > 1), t.Identity.Abbr);
            if (Dists(greedy).All(d => d <= 1)) Assert.True(Dists(fit).Sum() <= Dists(greedy).Sum(), t.Identity.Abbr);
        }
    }

    [Fact]
    public void Rule38_IsThePlayerModeRule_AndManagerModeKeepsItsRules()
    {
        Assert.Equal(38, SeasonRules.LineupFit);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.LineupFit);   // 판 39부터 육성 모드는 판 39 (판 38을 포함한다)
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.LineupFit).UsesLineupFit);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.LineupFit).UsesFaRequestExceptions);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FaRequest).UsesLineupFit);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesLineupFit);
    }

    // 예산 한도를 넘은 팀도 요청 선수에게는 예외 조항까지: 캡 아래면 캡 여유, 1차 에이프런 아래면 비납세 MLE, 2차 에이프런 아래면 납세 MLE
    [Fact]
    public void OfferRoom_UsesTheExceptionTheRulesAllow()
    {
        League league = TestLeagues.GenerateWithContracts(11);
        var r = league.Rules!;
        foreach (Team t in league.Teams)
        {
            long payroll = Basketball.Sim.Finance.CapMath.TeamSalary(league.Contracts, t);
            (long amount, string how) = FaRequests.OfferRoom(league, t);
            if (payroll + r.NonTaxpayerMle <= r.FirstApron) Assert.True(amount >= r.NonTaxpayerMle, t.Identity.Abbr);
            else if (payroll + r.TaxpayerMle <= r.SecondApron) Assert.Equal((r.TaxpayerMle, "납세 MLE · 2년까지"), (amount, how));
            else if (payroll >= r.SalaryCap) Assert.Equal((0L, "최저 연봉만"), (amount, how));
        }
    }
}
