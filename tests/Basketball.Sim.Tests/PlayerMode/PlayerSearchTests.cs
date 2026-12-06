using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;

namespace Basketball.Sim.Tests.PlayerMode;

// 선수 검색 (작업 목록 73, 2026-11-20): 한글 이름 일부 · 포지션 · 표시 종합으로 지금 리그 선수(팀 · FA)를 찾고,
// 이름을 적으면 은퇴 선수(명예의 전당 · 지난 은퇴 기록 · 이름 장부)도 찾는다
public sealed class PlayerSearchTests
{
    private static IEnumerable<Player> Everyone(League league) => league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents);

    [Fact]
    public void Blank_FindsNobody()
    {
        League league = TestLeagues.Generate(31);
        Assert.True(PlayerSearch.IsBlank("  ", null, 0));
        Assert.Empty(PlayerSearch.Active(league, "", null, 0));
        Assert.Empty(PlayerSearch.Active(league, null, null, 0));
        Assert.False(PlayerSearch.IsBlank("", Position.PG, 0));
        Assert.False(PlayerSearch.IsBlank("", null, 70));
    }

    [Fact]
    public void NamePart_FindsEveryPlayerWhoseKoreanNameContainsIt_HighestOverallFirst()
    {
        League league = TestLeagues.Generate(32);
        Player target = league.Teams[2].Roster.First();
        string part = target.KoreanName.Split(' ').Last().Substring(0, 1);

        IReadOnlyList<Player> found = PlayerSearch.Active(league, " " + part + " ", null, 0);

        Assert.Contains(found, p => p.Id == target.Id);
        Assert.Equal(Everyone(league).Count(p => p.KoreanName.Contains(part)), found.Count);
        Assert.All(found, p => Assert.Contains(part, p.KoreanName));
        Assert.Equal(found.OrderByDescending(p => p.DisplayOvr).Select(p => p.DisplayOvr), found.Select(p => p.DisplayOvr));
    }

    [Fact]
    public void FreeAgents_AreFoundToo()
    {
        League league = TestLeagues.Generate(33);
        Team team = league.Teams[4];
        Player fa = team.Roster.Last();
        team.Remove(fa.Id);
        league.AddFreeAgent(fa);
        Assert.Contains(PlayerSearch.Active(league, fa.KoreanName, null, 0), p => p.Id == fa.Id);
    }

    [Fact]
    public void ConditionsAlone_FilterByPrimaryPosition_AndShownOverall()
    {
        League league = TestLeagues.Generate(34);
        IReadOnlyList<Player> guards = PlayerSearch.Active(league, "", Position.PG, 70);

        Assert.Equal(Everyone(league).Count(p => p.Primary == Position.PG && p.DisplayOvr >= 70), guards.Count);
        Assert.All(guards, p => Assert.True(p.Primary == Position.PG && p.DisplayOvr >= 70));
        Assert.Equal(Everyone(league).Count(p => p.DisplayOvr >= 80), PlayerSearch.Active(league, "", null, 80).Count);
    }

    [Fact]
    public void NameAndConditions_MustBothMatch()
    {
        League league = TestLeagues.Generate(35);
        Player target = Everyone(league).First(p => p.Primary == Position.C);
        string part = target.KoreanName.Substring(0, 1);

        IReadOnlyList<Player> found = PlayerSearch.Active(league, part, Position.C, 0);

        Assert.Contains(found, p => p.Id == target.Id);
        Assert.All(found, p => Assert.True(p.Primary == Position.C && p.KoreanName.Contains(part)));
    }

    [Fact]
    public void Retired_HallOfFameFirst_ThenLastRetirements_ThenNamesOnly_NoDuplicates()
    {
        League league = TestLeagues.Generate(36);
        league.HallOfFame.Add(new HallEntry { PlayerId = 900_001, FirstName = "Zed", LastName = "Hallman", PeakOvr = 95, RetiredSeason = 3, LastTeam = "팀 A" });
        string hallName = league.HallOfFame[^1].KoreanName;
        var record = new RetiredPlayer { PlayerId = 900_002, Name = "Zed Recordman", PeakOvr = 74, LastTeam = "팀 B" };
        league.FormerNames[900_001] = "Zed Hallman";      // 명예의 전당 선수도 장부에 있다 (한 번만 나온다)
        league.FormerNames[900_002] = "Zed Recordman";
        league.FormerNames[900_003] = "Zed Nameonly";
        string part = KoreanNames.Of("Zed");

        IReadOnlyList<FoundRetired> found = PlayerSearch.Retired(league, new[] { record }, part);

        Assert.Equal(new[] { 900_001, 900_002, 900_003 }, found.Select(f => f.PlayerId));
        Assert.Equal(RetiredKind.HallOfFame, found[0].Kind);
        Assert.Equal(hallName, found[0].KoreanName);
        Assert.Equal(Ovr.ShownFromRules(95), found[0].PeakOvr);
        Assert.Equal(3, found[0].RetiredSeason);
        Assert.Equal(RetiredKind.Record, found[1].Kind);
        Assert.Equal(74, found[1].PeakOvr);
        Assert.Equal(league.SeasonNumber - 1, found[1].RetiredSeason);
        Assert.Equal("팀 B", found[1].LastTeam);
        Assert.Equal(RetiredKind.NameOnly, found[2].Kind);
        Assert.Empty(PlayerSearch.Retired(league, new[] { record }, ""));
    }

    [Fact]
    public void Retired_SkipsPlayersStillInTheLeague()
    {
        League league = TestLeagues.Generate(37);
        Player now = league.Teams[0].Roster.First();
        league.FormerNames[now.Id] = now.Name;   // 장부에 남아 있어도 지금 뛰면 은퇴 묶음에 넣지 않는다
        Assert.DoesNotContain(PlayerSearch.Retired(league, Array.Empty<RetiredPlayer>(), now.KoreanName), f => f.PlayerId == now.Id);
    }
}
