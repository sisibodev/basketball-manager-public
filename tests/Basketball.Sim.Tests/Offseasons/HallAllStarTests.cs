using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;

namespace Basketball.Sim.Tests.Offseasons;

// 명예의 전당 올스타 횟수 (2026-11-16 시안 P60Marks ④): 은퇴할 때 커리어 기록의 올스타 횟수를 줄로 옮기고, 저장 · 불러오기에도 남는다.
// 이 칸이 생기기 전 세이브(값 없음)는 0으로 읽는다
public sealed class HallAllStarTests
{
    [Fact]
    public void Retiring_CopiesTheAllStarCount_ToTheHallEntry()
    {
        League league = TestLeagues.Generate(77, teamCount: 2);
        Player star = league.Teams[0].Roster[0];
        league.Careers[star.Id] = new CareerPeak { PlayerId = star.Id, PeakOvr = 99, FirstSeason = 1, AllStars = 7 };
        league.Teams[0].Remove(star.Id);

        HallOfFame.Retire(league, star);

        HallEntry entry = Assert.Single(league.HallOfFame, e => e.PlayerId == star.Id);
        Assert.Equal(7, entry.AllStars);
    }

    [Fact]
    public void SaveAndLoad_KeepsTheAllStarCount()
    {
        League league = TestLeagues.Generate(77, teamCount: 2);
        league.HallOfFame.Add(new HallEntry { PlayerId = 500000, FirstName = "Old", LastName = "Star", PeakOvr = 95, AllStars = 4 });

        League back = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), league.Rules);

        Assert.Equal(4, Assert.Single(back.HallOfFame, e => e.PlayerId == 500000).AllStars);
    }

    [Fact]
    public void OldEntry_WithoutTheField_ReadsAsZero()
    {
        var entry = new HallEntry { PlayerId = 1 };

        Assert.Equal(0, entry.AllStars);
    }
}
