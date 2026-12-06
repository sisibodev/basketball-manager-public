using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Basketball.Sim.Tests.Offseasons;

namespace Basketball.Sim.Tests.Seasons;

// 올루키 팀 (작업 목록 68): 신인상과 같은 신인 · 같은 점수로 위 10명 → 1군 5명, 2군 5명 (포지션은 따지지 않는다).
// 시상식에만 끼는 상이라 정규 시즌 다섯 상(Regular, 계약 보너스 · 슈퍼맥스 · 명예의 전당이 읽는다)은 그대로다
public sealed class AllRookieTests
{
    private static Season SecondSeason()
    {
        Season first = OffseasonHelpers.CompletedSeason(101);
        Offseason off = Offseason.Begin(first, TestLeagues.Fictional, humanTeamId: -1, seed: 5);
        off.RunToEnd();
        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20));
        next.SimulateUntil(SeasonPhase.Playoffs);
        return next;
    }

    [Fact]
    public void AllRookie_RanksRookiesLikeTheRookieAward_FirstTenMakeTheTeams()
    {
        Season s = SecondSeason();
        SeasonAward rookie = SeasonAwards.Regular(s).Single(a => a.Kind == AwardKind.Rookie);
        SeasonAward all = SeasonAwards.AllRookie(s);

        Assert.Equal(AwardKind.AllRookie, all.Kind);
        Assert.True(all.Top.Count >= SeasonAwards.AllRookieTeamSize * 2, $"only {all.Top.Count} rookies qualified");
        Assert.Equal(rookie.Top.Select(v => v.Player.Id), all.Top.Take(SeasonAwards.Ballot).Select(v => v.Player.Id));   // 신인상 1위 = 1군 첫 자리
        Assert.Equal(all.Top.OrderByDescending(v => v.Score).ThenBy(v => v.Player.Id).Select(v => v.Player.Id), all.Top.Select(v => v.Player.Id));
        Func<Player, bool> isRookie = SeasonAwards.RookieTest(s);
        Assert.All(all.Top, v => Assert.True(isRookie(v.Player)));
        Assert.All(all.Top, v => Assert.True(v.Line.Games * 100 >= s.Standings.Of(v.Line.TeamId).Games * 40));

        IReadOnlyList<AwardVote> first = SeasonAwards.AllRookieTeam(all, 1), second = SeasonAwards.AllRookieTeam(all, 2);
        Assert.Equal(all.Top.Take(5), first);
        Assert.Equal(all.Top.Skip(5).Take(5), second);
        Assert.Equal(1, SeasonAwards.AllRookieTeamOf(all, first[4].Player.Id));
        Assert.Equal(2, SeasonAwards.AllRookieTeamOf(all, second[0].Player.Id));
        if (all.Top.Count > 10) Assert.Equal(0, SeasonAwards.AllRookieTeamOf(all, all.Top[10].Player.Id));
        Assert.Equal(0, SeasonAwards.AllRookieTeamOf(all, -1));
    }

    [Fact]
    public void Ceremony_PutsAllRookieAfterTheRookieAward_RegularStaysFive()
    {
        Season s = SecondSeason();
        IReadOnlyList<SeasonAward> ceremony = SeasonAwards.Ceremony(s);

        Assert.Equal(SeasonAwards.CeremonyKinds, ceremony.Select(a => a.Kind));
        Assert.Equal(new[] { AwardKind.SixthMan, AwardKind.MostImproved, AwardKind.DefensivePlayer, AwardKind.Rookie, AwardKind.AllRookie, AwardKind.Mvp },
            SeasonAwards.CeremonyKinds);
        Assert.Equal(SeasonAwards.RegularKinds, SeasonAwards.Regular(s).Select(a => a.Kind));
        Assert.DoesNotContain(AwardKind.AllRookie, SeasonAwards.RegularKinds);
        Assert.Equal("올루키 팀", SeasonAwards.Name(AwardKind.AllRookie));
        Assert.Equal("올루키 1군", SeasonAwards.AllRookieLabel(1));
        Assert.Equal("올루키 2군", SeasonAwards.AllRookieLabel(2));
    }

    // 내 선수처럼 신인 여부를 부르는 쪽이 정하면 그대로 따른다 (신인상과 같은 함수)
    [Fact]
    public void AllRookie_UsesTheCallersRookieTest()
    {
        Season s = SecondSeason();
        SeasonAward baseline = SeasonAwards.AllRookie(s);
        int dropped = baseline.Top[0].Player.Id;
        Func<Player, bool> test = SeasonAwards.RookieTest(s);
        SeasonAward all = SeasonAwards.AllRookie(s, p => p.Id != dropped && test(p));

        Assert.DoesNotContain(all.Top, v => v.Player.Id == dropped);
        Assert.Equal(baseline.Top[1].Player.Id, all.Top[0].Player.Id);
        Assert.Equal(SeasonAwards.Regular(s, p => p.Id != dropped && test(p)).Single(a => a.Kind == AwardKind.Rookie).Winner!.Player.Id, all.Winner!.Player.Id);
    }
}
