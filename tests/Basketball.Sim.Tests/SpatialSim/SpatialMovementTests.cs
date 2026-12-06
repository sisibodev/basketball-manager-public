using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 선수가 제자리에 서 있지 않고 상황을 보고 움직이는가
public sealed class SpatialMovementTests
{
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);
    private const int Games = 24;

    private static (SpatialMovement movement, SpatialDiagnostics diagnostics) Play()
    {
        var movement = new SpatialMovement();
        var diagnostics = new SpatialDiagnostics();
        var options = new SpatialOptions { RecordTrace = true };
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(1000 + i));
            SpatialRun run = SpatialSimulator.Run(setup, options);
            movement.Add(run.Result.Trace!);
            diagnostics.Add(run.Diagnostics);
        }
        return (movement, diagnostics);
    }

    private static readonly Lazy<(SpatialMovement movement, SpatialDiagnostics diagnostics)> Sample = new(Play);

    // 공격 팀이 0번이고 공 가진 선수가 1번인 하프코트 프레임. 3번 선수만 (x3, 100)에 있다
    private static void AddFrame(SpatialTrace trace, int time, int x3)
    {
        trace.Begin(time, 0, 1, 0, 0, 100);
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                int id = side * 5 + slot + 1;
                trace.AddPlayer(id, id == 3 ? x3 : 0, 100);
            }
        }
    }

    [Fact]
    public void Measure_CountsStandingStretches_AndMovingBreaksThem()
    {
        var trace = new SpatialTrace();
        for (int f = 0; f < 5; f++) AddFrame(trace, f * 5, 50);   // 4프레임 서 있다
        AddFrame(trace, 25, 100);                                 // 5ft 움직인다
        for (int f = 0; f < 2; f++) AddFrame(trace, 30 + f * 5, 100); // 다시 2프레임

        var m = new SpatialMovement();
        m.Add(trace);

        Assert.Equal(1, m.Games);
        Assert.Equal(3.5, m.AverageLongestOffBallSeconds); // 다른 공 없는 선수 3명은 내내 서 있다 (7프레임)
        Assert.Equal(m.HandlerFrames, m.HandlerStanding);  // 공 가진 선수도 내내 서 있었다
        Assert.Equal(7, m.HandlerFrames);
        Assert.Equal(28, m.OffBallFrames);
        Assert.Equal(27, m.OffBallStanding);               // 움직인 건 3번 선수의 한 프레임뿐이다
    }

    [Fact]
    public void OffBallPlayers_KeepMoving()
    {
        SpatialMovement m = Sample.Value.movement;

        double standing = 100.0 * m.OffBallStanding / m.OffBallFrames;
        Assert.InRange(standing, 5.0, 35.0);
        Assert.True(100.0 * m.OffBallLongStanding / m.OffBallFrames < 5.0);
        Assert.True(m.AverageLongestOffBallSeconds < 10.0, $"longest stand {m.AverageLongestOffBallSeconds}s");
    }

    [Fact]
    public void Handler_ProbesInsteadOfStanding_AndDecidesInTime()
    {
        SpatialMovement m = Sample.Value.movement;

        Assert.True(100.0 * m.HandlerStanding / m.HandlerFrames < 15.0);
        Assert.InRange(m.MeanTouchSeconds, 1.0, 4.0);
        Assert.True(m.TouchSeconds(90) <= 8.0, $"top 10% touch {m.TouchSeconds(90)}s");
    }

    [Fact]
    public void Players_UseEveryKindOfMove()
    {
        SpatialDiagnostics d = Sample.Value.diagnostics;

        Assert.True(d.VCuts > Games, "V cuts");
        Assert.True(d.Backdoors > Games, "backdoors");
        Assert.True(d.Relocates > Games, "relocations");
        Assert.True(d.OffBallScreens > Games, "off-ball screens");
        Assert.True(d.Probes > Games, "dribble probes");
        Assert.True(d.Jabs > Games, "jabs");
    }

    [Fact]
    public void OnBallDefender_StaysClose_WhileTheHandlerProbes()
    {
        SpatialDiagnostics d = Sample.Value.diagnostics;

        // 드리블 탐색을 따라붙으므로 3점은 2~4ft 수비를 받고 쏘는 경우가 가장 많다
        Assert.True(d.Attempts(ShotKind.Three, 1) > d.Attempts(ShotKind.Three, 2));
        Assert.True(d.Attempts(ShotKind.Three, 1) > d.Attempts(ShotKind.Three, 3));
    }
}
