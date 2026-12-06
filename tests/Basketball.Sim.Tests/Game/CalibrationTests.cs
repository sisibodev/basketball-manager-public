using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Game;

// 브리프 5.2 튜닝 목표 (리그 평균, 팀당 경기당). 상수는 SimTuning에서 조정한다
public sealed class CalibrationTests
{
    private const int GameCount = 1000;
    private readonly ITestOutputHelper _output;

    public CalibrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    internal static StatsSummary RunLeague(ulong seed, int games, Func<int, GameSetup>? setupFor = null)
    {
        // 게임이 쓰는 패러디 리그로 맞춘다 (가상 리그는 배포용으로만 남겨 둔다)
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), seed);
        var summary = new StatsSummary();
        for (int i = 0; i < games; i++)
        {
            GameSetup setup = setupFor?.Invoke(i) ?? RandomMatchup(league, seed, i);
            summary.Add(GameSimulator.Simulate(setup));
        }
        return summary;
    }

    internal static GameSetup RandomMatchup(League league, ulong seed, int i)
    {
        int n = league.Teams.Count;
        int home = i % n;
        int away = (home + 1 + (i / n) % (n - 1)) % n;
        return new GameSetup(league.Teams[home], league.Teams[away], seed * 100_003 + (ulong)i);
    }

    [Fact]
    public void ThousandGames_HitBriefTargets()
    {
        StatsSummary s = RunLeague(7, GameCount);
        _output.WriteLine(Describe(s));

        Assert.InRange(s.Points, 106, 114);
        Assert.InRange(s.Possessions, 98, 102);
        Assert.InRange(s.FgPct, 46, 47);
        Assert.InRange(s.ThreePct, 35, 37);
        Assert.InRange(s.FtPct, 77, 79);
        Assert.InRange(s.Turnovers, 13, 15);
        Assert.InRange(s.ThreeRate, 35, 40);
    }

    [Fact]
    public void ThousandGames_HaveRealisticSecondaryStats()
    {
        StatsSummary s = RunLeague(11, GameCount);
        _output.WriteLine(Describe(s));

        Assert.InRange(s.Assists, 22, 30);
        Assert.InRange(s.OffRebounds, 8, 13);
        // NBA 기록은 팀 리바운드(약 4~6개)를 선수 기록에서 빼지만 이 시뮬은 모든 리바운드를 선수에게 준다
        Assert.InRange(s.DefRebounds, 33, 42);
        Assert.InRange(s.Steals, 6, 9.5);
        Assert.InRange(s.Blocks, 3.5, 6.5);
        Assert.InRange(s.Fta, 18, 26);
        Assert.InRange(s.HomeWinPct, 50, 64);
    }

    internal static string Describe(StatsSummary s) =>
        $"games {s.Games} | pts {s.Points:F1} poss {s.Possessions:F1} | FG {s.FgPct:F1}% 3P {s.ThreePct:F1}% FT {s.FtPct:F1}% " +
        $"| 3PA rate {s.ThreeRate:F1}% FGA {s.Fga:F1} 3PA {s.Tpa:F1} FTA {s.Fta:F1} | TOV {s.Turnovers:F1} " +
        $"| ORB {s.OffRebounds:F1} DRB {s.DefRebounds:F1} AST {s.Assists:F1} STL {s.Steals:F1} BLK {s.Blocks:F1} PF {s.Fouls:F1} " +
        $"| home win {s.HomeWinPct:F1}% OT {s.OvertimeGames}";
}
