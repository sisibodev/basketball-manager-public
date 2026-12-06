using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

public sealed class StandingsTests
{
    private static readonly League League = TestLeagues.Generate(5, teamCount: 8);

    private static int IdOf(Conference conf, int nth) =>
        League.Teams.Where(t => t.Identity.Conference == conf).ElementAt(nth).Id;

    [Fact]
    public void Record_UpdatesBothTeams()
    {
        var s = new Standings(League);
        int a = IdOf(Conference.East, 0);
        int b = IdOf(Conference.West, 0);

        s.Record(a, b, 110, 100);

        Assert.Equal(1, s.Of(a).Wins);
        Assert.Equal(1, s.Of(a).HomeWins);
        Assert.Equal(1, s.Of(b).Losses);
        Assert.Equal(0, s.Of(b).ConfLosses); // 다른 컨퍼런스
        Assert.Equal(10, s.Of(a).PointDiff);
        Assert.Equal(1, s.HeadToHeadWins(a, b));
        Assert.Equal(1, s.Of(a).Streak);
        Assert.Equal(-1, s.Of(b).Streak);
    }

    [Fact]
    public void Ranked_OrdersByWinPct_ThenHeadToHeadForTwoWayTie()
    {
        var s = new Standings(League);
        int a = IdOf(Conference.East, 0);
        int b = IdOf(Conference.East, 1);
        int c = IdOf(Conference.East, 2);

        s.Record(a, c, 100, 90);  // a 1-0
        s.Record(b, a, 100, 99);  // b beats a → a 1-1, b 1-0
        s.Record(c, b, 101, 100); // b 1-1, c 1-1 ...
        s.Record(a, c, 120, 80);  // a 2-1, c 1-2

        var east = s.Ranked(Conference.East);
        Assert.Equal(a, east[0].TeamId);

        // 0-0 팀은 위 셋 아래
        Assert.Equal(new[] { a, b, c }, east.Take(3).Select(r => r.TeamId));
    }

    [Fact]
    public void TwoWayTie_IsBrokenByHeadToHead_EvenWithWorsePointDiff()
    {
        var s = new Standings(League);
        int a = IdOf(Conference.West, 0);
        int b = IdOf(Conference.West, 1);
        int x = IdOf(Conference.East, 0);

        s.Record(a, x, 150, 80);  // a 큰 득실차
        s.Record(b, a, 91, 90);   // b가 상대 전적 승
        s.Record(x, b, 100, 99);  // a 1-1, b 1-1

        var west = s.Ranked(Conference.West);
        Assert.Equal(b, west[0].TeamId);
        Assert.Equal(a, west[1].TeamId);
    }

    [Fact]
    public void HalfGamesBehind_CountsHalfGames()
    {
        var s = new Standings(League);
        int a = IdOf(Conference.East, 0);
        int b = IdOf(Conference.East, 1);
        int x = IdOf(Conference.West, 0);

        s.Record(a, x, 100, 90);
        s.Record(a, x, 100, 90);
        s.Record(b, x, 100, 90);

        Assert.Equal(1, Standings.HalfGamesBehind(s.Of(a), s.Of(b))); // 0.5경기 차
    }
}
