using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 수비 자리: 슛이 뜨면 맡은 선수와 공 사이에 서서 박스아웃하고, 더블팀 뒤에는 비운 선수 쪽으로 한 명이 옮겨 간다
public sealed class SpatialDefenseTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(13000 + i));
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

    [Fact]
    public void BoxOut_PutsTheDefenderBetweenHisManAndTheBall_AndSpreadsTheDefenders()
    {
        int pairs = 0, inside = 0, shots = 0, stacked = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            for (int f = 2; f < t.FrameCount; f++)
            {
                // 공이 떠 있는 마지막 프레임 (다음 프레임에서 누가 잡는다): 공 좌표는 떨어질 곳이다
                if (t.BallHolderId(f) != 0 || t.BallHolderId(f - 1) != 0 || (f + 1 < t.FrameCount && t.BallHolderId(f + 1) == 0)) continue;
                int off = t.OffenseSide(f), def = 1 - off, lx = t.BallX(f), ly = t.BallY(f);
                shots++;
                for (int i = 0; i < 5; i++)
                {
                    int man = Court.Dist(t.X(f, off, i), t.Y(f, off, i), lx, ly);
                    if (man > SpatialTuning.BoxOutRange) continue;
                    pairs++;
                    if (Court.Dist(t.X(f, def, i), t.Y(f, def, i), lx, ly) < man) inside++;
                }
                bool anyStacked = false;
                for (int a = 0; a < 5 && !anyStacked; a++)
                {
                    for (int b = a + 1; b < 5; b++)
                    {
                        if (Court.Dist(t.X(f, def, a), t.Y(f, def, a), t.X(f, def, b), t.Y(f, def, b)) < 8) anyStacked = true;   // 같은 점(0.8ft 안)
                    }
                }
                if (anyStacked) stacked++;
            }
        }
        Assert.True(shots > Games * 50, $"shots {shots}");
        // 절반 가까이는 수비가 멀리서 출발해 공에 먼저 못 닿는다 (박스아웃 전에는 9%였다)
        Assert.True(inside * 100 >= pairs * 45, $"안쪽 자리 {inside}/{pairs}");
        Assert.True(stacked * 100 <= shots * 30, $"수비가 한 점에 겹친 슛 {stacked}/{shots}");
    }

    [Fact]
    public void TrapRotation_SendsOneDefenderTowardTheOpenMan()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.Traps > 0);
        Assert.True(d.TrapRotations * 100 >= d.Traps * 50, $"rotations {d.TrapRotations} of traps {d.Traps}");
    }
}
