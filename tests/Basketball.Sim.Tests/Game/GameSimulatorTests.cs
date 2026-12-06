using Basketball.Sim.Game;
using Basketball.Sim.Generation;

namespace Basketball.Sim.Tests.Game;

public sealed class GameSimulatorTests
{
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static GameResult Play(ulong seed, int home = 0, int away = 1) =>
        GameSimulator.Simulate(new GameSetup(League.Teams[home], League.Teams[away], seed));

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 30).Select(i => new object[] { (ulong)i });

    [Fact]
    public void SameSeed_ProducesIdenticalGame()
    {
        GameResult a = Play(424242);
        GameResult b = Play(424242);

        Assert.Equal(a.Hash, b.Hash);
        Assert.Equal(a.Events.Count, b.Events.Count);
        Assert.Equal(a.HomeScore, b.HomeScore);
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentGames()
    {
        var hashes = Enumerable.Range(1, 20).Select(i => Play((ulong)i).Hash).ToHashSet();
        Assert.Equal(20, hashes.Count);
    }

    [Fact]
    public void ParallelSimulation_IsStillDeterministic()
    {
        var expected = Enumerable.Range(1, 40).Select(i => Play((ulong)i).Hash).ToArray();
        var actual = new ulong[40];

        Parallel.For(0, 40, i => actual[i] = Play((ulong)(i + 1)).Hash);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void BoxScore_IsInternallyConsistent(ulong seed)
    {
        GameResult r = Play(seed);

        foreach (TeamBox box in new[] { r.Home, r.Away })
        {
            Assert.Equal(box.Fgm * 2 + box.Tpm + box.Ftm, box.Points);
            Assert.Equal(box.Points, box.PeriodPoints.Sum());
            Assert.Equal(r.Periods, box.PeriodPoints.Count);
            Assert.Equal(5 * r.GameLengthDs, box.Lines.Sum(l => l.TimeDs));
            Assert.Equal(5, box.Lines.Count(l => l.Started));

            foreach (PlayerLine l in box.Lines)
            {
                Assert.InRange(l.Fgm, 0, l.Fga);
                Assert.InRange(l.Tpm, 0, l.Tpa);
                Assert.InRange(l.Tpa, 0, l.Fga);
                Assert.InRange(l.Ftm, 0, l.Fta);
                Assert.InRange(l.TimeDs, 0, r.GameLengthDs);
                Assert.InRange(l.Pf, 0, 6);
            }
        }

        int margin = r.HomeScore - r.AwayScore;
        Assert.Equal(5 * margin, r.Home.Lines.Sum(l => l.PlusMinus));
        Assert.Equal(-5 * margin, r.Away.Lines.Sum(l => l.PlusMinus));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Events_AreChronological_AndReproduceTheScore(ulong seed)
    {
        GameResult r = Play(seed);

        int[] points = new int[2];
        int lastTime = 0;
        foreach (GameEvent e in r.Events)
        {
            Assert.True(e.TimeDs >= lastTime, $"event time went backwards at {e.Type}");
            lastTime = e.TimeDs;
            if (e.Type == GameEventType.Shot && e.Made) points[e.Team] += e.Shot == ShotKind.Three ? 3 : 2;
            if (e.Type == GameEventType.FreeThrow && e.Made) points[e.Team] += 1;
        }

        Assert.Equal(r.HomeScore, points[0]);
        Assert.Equal(r.AwayScore, points[1]);
        Assert.Equal(r.GameLengthDs, lastTime);
    }

    [Fact]
    public void Games_NeverEndTied_AndOvertimeHappensSometimes()
    {
        var results = Enumerable.Range(1, 300).Select(i => Play((ulong)i, i % 8, (i + 3) % 8)).ToList();

        Assert.All(results, r => Assert.NotEqual(r.HomeScore, r.AwayScore));
        Assert.All(results, r => Assert.True(r.Periods >= 4));
        Assert.Contains(results, r => r.Periods > 4);
    }

    [Fact]
    public void Starters_PlayMoreThanDeepBench()
    {
        var results = Enumerable.Range(1, 50).Select(i => Play((ulong)i)).ToList();

        double starterMin = results.SelectMany(r => r.Home.Lines).Where(l => l.Started).Average(l => l.TimeDs) / 600.0;
        double benchMin = results.SelectMany(r => r.Home.Lines).Where(l => !l.Started).Average(l => l.TimeDs) / 600.0;

        Assert.InRange(starterMin, 26, 38);
        Assert.True(benchMin < starterMin - 10, $"starters {starterMin:F1} vs bench {benchMin:F1}");
    }

    [Fact]
    public void Substitutions_ComeInRealisticStints()
    {
        var results = Enumerable.Range(1, 50).Select(i => Play((ulong)i)).ToList();

        var subs = results.SelectMany(r => r.Events).Where(e => e.Type == GameEventType.Substitution).ToList();
        double perTeamGame = subs.Count / (results.Count * 2.0);
        double firstSubMinutes = results
            .Select(r => r.Events.First(e => e.Type == GameEventType.Substitution).TimeDs / 600.0)
            .Average();

        Assert.InRange(perTeamGame, 8, 30);
        // 부상·파울 트러블로 인한 이른 교체가 섞여 평균을 조금 끌어내린다
        Assert.True(firstSubMinutes >= 3.5, $"first substitution at {firstSubMinutes:F1} min on average");
    }

    [Fact]
    public void Setup_RejectsSameTeamOnBothSides()
    {
        Assert.Throws<ArgumentException>(() => new GameSetup(League.Teams[0], League.Teams[0], 1));
    }
}
