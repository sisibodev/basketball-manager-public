using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 더블팀: 수비가 포스트·사이드라인·에이스에게 트랩을 가고, 공 가진 선수는 둘에게 둘러싸이면 패스로 빠져나온다
public sealed class SpatialTrapTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(9000 + i));
            runs.Add(SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }));
        }
        return runs;
    });

    private static SpatialDiagnostics Total()
    {
        var d = new SpatialDiagnostics();
        foreach (SpatialRun run in Runs.Value) d.Add(run.Diagnostics);
        return d;
    }

    // 공격 팀 0번, 공 가진 선수 0번이 (100, 100)에 있고 나머지는 모두 멀리 있는 코트
    private static SpatialWorld World()
    {
        var setup = new GameSetup(League.Teams[0], League.Teams[1], 1);
        var g = new GameState(setup);
        var w = new SpatialWorld(g, new SpatialDiagnostics(), null);
        w.SetupFormation(0);
        for (int i = 0; i < 5; i++)
        {
            w.X[0][i] = w.X[1][i] = -200;
            w.Y[0][i] = w.Y[1][i] = 300;
        }
        w.Handler = 0;
        w.X[0][0] = 100;
        w.Y[0][0] = 100;
        return w;
    }

    [Fact]
    public void IsDoubled_NeedsTwoDefendersWithinReach()
    {
        SpatialWorld w = World();
        Assert.False(TrapAi.IsDoubled(w));

        w.X[1][0] = 100 + SpatialTuning.DoubleRange;   // 맡은 수비 하나
        w.Y[1][0] = 100;
        Assert.False(TrapAi.IsDoubled(w));

        w.X[1][1] = 100;                               // 둘째 수비가 반경 안으로
        w.Y[1][1] = 100 - SpatialTuning.DoubleRange;
        Assert.True(TrapAi.IsDoubled(w));

        w.Y[1][1] = 100 - SpatialTuning.DoubleRange - 1;
        Assert.False(TrapAi.IsDoubled(w));
    }

    [Fact]
    public void Traps_Happen_ButNotEveryPossession()
    {
        SpatialDiagnostics d = Total();
        double perGame = (double)d.Traps / Games;
        Assert.InRange(perGame, 4, 30);
    }

    [Fact]
    public void Trap_EndsWithinItsTicks()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.Traps > 0);
        Assert.True(d.TrapTicksTotal <= d.Traps * SpatialTuning.TrapTicks, $"ticks {d.TrapTicksTotal}, traps {d.Traps}");
    }

    [Fact]
    public void Doubled_Handler_PassesMoreOften()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.DoubledTicks > Games, $"doubled ticks {d.DoubledTicks}");
        double doubled = (double)d.DoubledPasses / d.DoubledTicks;
        double overall = (double)d.Passes / d.HandlerTicks;
        Assert.True(doubled >= overall * 1.5, $"doubled {doubled:P1}, overall {overall:P1}");
    }

    [Fact]
    public void EveryGame_ShowsTwoDefendersOnTheBall()
    {
        int gamesWithDouble = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            bool found = false;
            for (int f = 0; f < t.FrameCount && !found; f++)
            {
                if (t.BallHolderId(f) == 0) continue;
                int def = 1 - t.OffenseSide(f);
                int bx = t.BallX(f), by = t.BallY(f), near = 0;
                for (int s = 0; s < 5; s++)
                {
                    if (Court.Dist(bx, by, t.X(f, def, s), t.Y(f, def, s)) <= SpatialTuning.DoubleRange) near++;
                }
                found = near >= 2;
            }
            if (found) gamesWithDouble++;
        }
        Assert.Equal(Games, gamesWithDouble);
    }
}
