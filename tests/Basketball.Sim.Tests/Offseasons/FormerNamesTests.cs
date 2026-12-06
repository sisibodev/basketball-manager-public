using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;

namespace Basketball.Sim.Tests.Offseasons;

// 떠난 선수 이름 장부 (2026-11-20): 은퇴해 리그를 떠난 선수도 지난 시즌 기록에서 이름으로 보인다
public sealed class FormerNamesTests
{
    [Fact]
    public void RetiredPlayer_KeepsHisName_InTheLeague_AndThroughASave()
    {
        League league = TestLeagues.Generate(21);
        Team team = league.Teams[0];
        Player p = team.Roster.Last();
        team.Remove(p.Id);
        HallOfFame.Retire(league, p);

        Assert.Null(league.FindPlayer(p.Id));
        Assert.Equal(p.KoreanName, league.KoreanNameOf(p.Id));

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), null);
        Assert.Equal(p.KoreanName, restored.KoreanNameOf(p.Id));
    }

    [Fact]
    public void KoreanNameOf_FindsCurrentPlayers_AndHallOfFamers_AndNullForUnknown()
    {
        League league = TestLeagues.Generate(22);
        Player now = league.Teams[1].Roster.First();
        Assert.Equal(now.KoreanName, league.KoreanNameOf(now.Id));

        league.HallOfFame.Add(new HallEntry { PlayerId = 999_999, FirstName = "Old", LastName = "Legend" });   // 장부가 생기기 전 세이브의 명예의 전당 선수
        Assert.Equal(league.HallOfFame[^1].KoreanName, league.KoreanNameOf(999_999));
        Assert.Null(league.KoreanNameOf(888_888));
    }
}
