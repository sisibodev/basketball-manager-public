using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Offseasons;

// 규칙 판 20: 계약 중인 노장 은퇴를 오프시즌 시작(옵션·FA 전)에 정한다.
// 그래서 FA 시장에서 계약한 선수가 같은 오프시즌에 바로 은퇴하는 일이 없다
public sealed class RetireBeforeFreeAgencyTests
{
    private readonly ITestOutputHelper _output;

    public RetireBeforeFreeAgencyTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Rules20_IsTheNewestPlayerModeRules_AndManagerModeStays()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.EarlyRetirement);
        Assert.True(SeasonRules.Latest >= SeasonRules.EarlyRetirement);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.EarlyRetirement).RetiresBeforeFreeAgency);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TacticBalance).RetiresBeforeFreeAgency);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).RetiresBeforeFreeAgency);
    }

    // 상위 선수 8명을 age살로 만든 뒤 짧은 시즌을 치른다. expiring: 계약이 이번 시즌으로 끝나는 선수만 고른다
    private static (Season season, List<int> aged) SeasonWithOldStars(int rules, int age, bool expiring, ulong seed = 4242)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var aged = league.Teams.SelectMany(t => t.Roster)
            .Where(p => expiring ? league.Contracts.Of(p.Id)!.YearsRemaining == 1 : league.Contracts.Of(p.Id)!.YearsRemaining > 1)
            .OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(8).Select(p => p.Id).ToList();
        foreach (int id in aged)
        {
            Player p = league.FindPlayer(id)!;
            league.TeamOf(id)!.Replace(p.Developed(age, p.Ratings, p.Potential));
        }
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateToEnd();
        return (s, aged);
    }

    private static Offseason AdvanceToFreeAgency(Season season)
    {
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 9);
        while (off.Market == null) Assert.True(off.Advance(decideForHuman: true).Moved);
        return off;
    }

    [Fact]
    public void Rules20_ExpiringVeteransRetireBeforeTheMarketOpens()
    {
        // 38세 → 다음 시즌 39세라 반드시 은퇴: FA 명단에 나오지 않는다
        var (season, aged) = SeasonWithOldStars(SeasonRules.EarlyRetirement, age: 38, expiring: true);
        Offseason off = AdvanceToFreeAgency(season);

        var agents = off.Market!.Agents.Select(a => a.Player.Id).ToHashSet();
        Assert.All(aged, id => Assert.DoesNotContain(id, agents));
        Assert.All(aged, id => Assert.Null(season.League.FindPlayer(id)));
        Assert.All(aged, id => Assert.Contains(off.Retirements, r => r.PlayerId == id));
    }

    [Fact]
    public void Rules19_ExpiringVeteransStillReachTheMarket()
    {
        var (season, aged) = SeasonWithOldStars(SeasonRules.TacticBalance, age: 38, expiring: true);
        Offseason off = AdvanceToFreeAgency(season);

        var agents = off.Market!.Agents.Select(a => a.Player.Id).ToHashSet();
        Assert.All(aged, id => Assert.Contains(id, agents));
    }

    [Fact]
    public void Rules20_ContractedVeteransRetireAtTheStart_AndRostersStayValid()
    {
        var (season, aged) = SeasonWithOldStars(SeasonRules.EarlyRetirement, age: 38, expiring: false);
        League league = season.League;

        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 9);
        Assert.All(aged, id => Assert.Null(league.FindPlayer(id)));   // 시작하자마자 은퇴 (계약도 없다)
        Assert.All(aged, id => Assert.Null(league.Contracts.Of(id)));
        off.RunToEnd();

        OffseasonHelpers.AssertLeagueIsValid(league);
        int retiredLine = off.News.ToList().FindLastIndex(n => n.Contains(") retired"));
        int marketLine = off.News.ToList().FindIndex(n => n.StartsWith("Free agency opens"));
        Assert.True(retiredLine >= 0 && retiredLine < marketLine, "contracted veterans retire before free agency opens");
        Assert.Equal(aged.Count, off.News.Count(n => n.Contains("(age 38) retired")));   // 소식에는 은퇴 때의 나이
    }

    // 37세 FA(다음 시즌 38세, 80%)가 여럿 나온 오프시즌: 판 19는 계약하고 바로 은퇴하는 선수가 생기고, 판 20은 없다
    [Fact]
    public void Rules20_NoOneSignedInFreeAgencyRetiresTheSameOffseason()
    {
        int oldRules = 0, newRules = 0;
        foreach (ulong seed in new ulong[] { 4242, 77, 1203, 9001 })
        {
            oldRules += SignedThenRetired(SeasonRules.TacticBalance, seed);
            newRules += SignedThenRetired(SeasonRules.EarlyRetirement, seed);
        }
        _output.WriteLine($"signed in FA then retired the same offseason: rules 19 = {oldRules}, rules 20 = {newRules}");
        Assert.Equal(0, newRules);
        Assert.True(oldRules > 0, "the old order lets a just-signed veteran retire");
    }

    private static int SignedThenRetired(int rules, ulong seed)
    {
        var (season, _) = SeasonWithOldStars(rules, age: 37, expiring: true, seed: seed);
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
        off.RunToEnd();
        OffseasonHelpers.AssertLeagueIsValid(season.League);
        var signed = off.Moves.Where(m => m.Kind == NewsKind.Signing || m.Kind == NewsKind.ReSign)
            .SelectMany(m => m.ToTeam).Select(p => p.Id).ToHashSet();
        return off.Retirements.Count(r => signed.Contains(r.PlayerId));
    }
}
