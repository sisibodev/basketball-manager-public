using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 스텝백: 수비가 붙어 있을 때 한 걸음 뒤로 빠져 공간을 만들고 바로 점퍼를 쏜다
public sealed class SpatialStepBackTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(19000 + i));
            runs.Add(SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }));
        }
        return runs;
    });

    [Fact]
    public void StepBack_MovesAwayFromTheDefender_AndIsFollowedByAJumper()
    {
        int steps = 0, away = 0, shots = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveStepBack) continue;
                steps++;
                int holder = t.BallHolderId(f);
                int off = t.OffenseSide(f), def = 1 - off;
                if (Nearest(t, f, def, t.BallX(f), t.BallY(f)) > Nearest(t, f - 1, def, t.BallX(f - 1), t.BallY(f - 1))) away++;
                // 두 프레임 안에 같은 선수의 스텝백 슛
                int end = Math.Min(t.FrameCount - 1, f + 2);
                for (int e = t.EventCount(f); e < t.EventCount(end); e++)
                {
                    GameEvent ev = r.Events[e];
                    if (ev.Type == GameEventType.Shot && ev.PlayerId == holder && ev.Style == PlayStyle.StepBack)
                    {
                        shots++;
                        Assert.NotEqual(ShotKind.Rim, ev.Shot);
                        break;
                    }
                }
            }
        }
        Assert.True(steps > Games, $"steps {steps}");
        Assert.True(steps <= Games * 15, $"steps {steps}");
        Assert.True(away * 100 >= steps * 70, $"수비에서 멀어진 스텝 {away}/{steps}");
        Assert.True(shots * 100 >= steps * 60, $"스텝백 뒤 슛 {shots}/{steps}");
    }

    // 스텝백 뒤 슛 가산은 그 슛 한 번뿐이다: 스텝백으로 찍힌 슛은 바로 앞 틱이 스텝백 걸음이어야 하고(리바운드 뒤 다음 슛으로 안 넘어간다), 속공 중에는 빠지지 않는다
    [Fact]
    public void StepBackShot_FollowsTheStepImmediately_AndNeverOnAFastBreak()
    {
        int stepBackShots = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++)
                {
                    GameEvent ev = r.Events[e];
                    if (ev.Type != GameEventType.Shot || ev.Style != PlayStyle.StepBack) continue;
                    stepBackShots++;
                    Assert.False(ev.FastBreak, $"속공 중 스텝백 슛 (이벤트 {e})");
                    Assert.Equal(SpatialTrace.MoveStepBack, t.HandlerMove(f - 1));
                }
            }
        }
        Assert.True(stepBackShots > 0);
    }

    private static int Nearest(SpatialTrace t, int f, int side, int x, int y)
    {
        int best = int.MaxValue;
        for (int s = 0; s < 5; s++) best = Math.Min(best, Court.Dist(x, y, t.X(f, side, s), t.Y(f, side, s)));
        return best;
    }
}
