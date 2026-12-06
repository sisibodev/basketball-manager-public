using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.PlayerMode;

// 규칙 판 39 (2026-11-19 사용자): 요청 선수를 실제로 데려올 수단 — 내 연봉 양보 · 우승 도전 할인
public sealed class FaBoostTests
{
    private const int Games = 4;
    private readonly ITestOutputHelper _output;

    public FaBoostTests(ITestOutputHelper output) => _output = output;

    private static (Season season, int me) FinishedSeason(ulong seed, int rules)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Player me = league.Teams[0].Roster.Where(p => (league.Contracts.Of(p.Id)?.YearsRemaining ?? 0) > 2)
            .OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();
        Season season = Season.Create(league, new SeasonOptions(gamesPerTeam: Games, playoffTeamsPerConference: 2, myPlayerId: me.Id, rulesVersion: rules), seed);
        season.SimulateToEnd();
        return (season, me.Id);
    }

    [Fact]
    public void Rule39_IsInThePlayerModeRule()
    {
        Assert.Equal(39, SeasonRules.FaBoost);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.FaBoost);
        Assert.True(SeasonRules.Latest >= SeasonRules.FaBoost);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.FaBoost).UsesFaBoost);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.LineupFit).UsesFaBoost);
    }

    // 연봉 양보: 영입하면 다음 시즌 내 연봉이 깎인 채로, 못 하면 돌려받는다
    [Theory]
    [InlineData(91UL)]
    [InlineData(92UL)]
    [InlineData(93UL)]
    public void SalaryCut_StaysOnlyWhenTheRequestLands(ulong seed)
    {
        var (season, me) = FinishedSeason(seed, SeasonRules.FaBoost);
        int team = season.League.TeamOf(me)!.Id;
        long nextSalary = season.League.Contracts.Of(me)!.Salaries[1];
        Player target = FaRequests.ExpectedFreeAgents(season.League, team, me).First();
        var request = FaRequest.Pick(target.Id);
        request.SalaryCutPct = 30;
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, seed * 1000);
        off.MyFaRequest = request;
        off.RunToEnd(true);

        FaRequestOutcome o = off.FaRequestOutcome!;
        long now = off.League.Contracts.Of(me)!.Salaries[0];
        _output.WriteLine($"seed {seed}: {o.State} cut {o.SalaryCut} returned {o.CutReturned} salary {nextSalary} -> {now}");
        Assert.True(o.SalaryCut > 0);
        bool got = o.State == FaRequestState.Success || o.State == FaRequestState.Similar;
        Assert.Equal(!got, o.CutReturned);
        Assert.Equal(got ? nextSalary - o.SalaryCut : nextSalary, now);
    }

    // 판 38과 같은 리그 · 같은 요청에서 판 39(연봉 30% 양보)가 영입을 덜 놓치지 않는다 (여러 리그 합계)
    [Fact]
    public void Boost_LandsAtLeastAsManyRequests_AsRule38()
    {
        int landed38 = 0, landed39 = 0;
        for (ulong seed = 101; seed <= 106; seed++)
        {
            foreach (int rules in new[] { SeasonRules.LineupFit, SeasonRules.FaBoost })
            {
                var (season, me) = FinishedSeason(seed, rules);
                int team = season.League.TeamOf(me)!.Id;
                Player target = FaRequests.ExpectedFreeAgents(season.League, team, me).First();
                var request = FaRequest.Pick(target.Id);
                request.SalaryCutPct = 30;
                Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, seed * 1000);
                off.MyFaRequest = request;
                off.RunToEnd(true);
                FaRequestOutcome o = off.FaRequestOutcome!;
                bool got = o.State == FaRequestState.Success || o.State == FaRequestState.Similar;
                _output.WriteLine($"seed {seed} rules {rules}: {o.State} budget {o.Budget} ring {o.RingChase}");
                if (got && rules == SeasonRules.FaBoost) landed39++;
                if (got && rules == SeasonRules.LineupFit) landed38++;
            }
        }
        _output.WriteLine($"landed: rules 38 {landed38}, rules 39 {landed39}");
        Assert.True(landed39 >= landed38);
    }
}
