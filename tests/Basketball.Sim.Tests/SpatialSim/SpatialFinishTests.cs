using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 골밑 마무리: 뒤에 남은 수비는 슛을 막지 못하고(빈 골밑은 그냥 쏜다), 대신 따라와서 쳐낼 수 있다 (체이스 블록)
public sealed class SpatialFinishTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(11000 + i));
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
    public void FreeThrows_GetTheirOwnFrames_WithTheShooterAtTheLine()
    {
        int frames = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Type != GameEventType.FreeThrow) continue;
                int f = FrameBefore(t, e);
                Assert.Equal(ev.PlayerId, t.BallHolderId(f));
                Assert.True(Find(t, f, ev.PlayerId, out int x, out int y));
                Assert.Equal(0, x);
                // 테크니컬은 상대 팀이 던질 수 있어 그 팀 골대 앞 라인이다 (공격 팀 좌표로 뒤집혀 보인다)
                Assert.True(y == Court.PaintTopY || y == Court.HoopGap - Court.PaintTopY, $"y {y}");
                frames++;
            }
        }
        Assert.True(frames > Games * 10, $"free-throw frames {frames}");
    }

    [Fact]
    public void OpenRim_IsShot_NotPassedOut()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.OpenRimChances > Games, $"chances {d.OpenRimChances}");
        double passOut = (double)d.OpenRimPassOuts / d.OpenRimChances;
        Assert.True(passOut <= 0.15, $"빈 골밑 {d.OpenRimChances}번 중 {d.OpenRimPassOuts}번 밖으로 패스 ({passOut:P0})");
    }

    [Fact]
    public void FeintDrives_LeaveAFakeStepThenACrossover_InTheTrace()
    {
        int crosses = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            GameResult r = run.Result;
            for (int f = 1; f < t.FrameCount; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveCross) continue;
                crosses++;
                // 수비 3초 테크니컬 자유투 프레임이 사이에 끼면 건너뛴다 (슈터가 라인에서 던지고 돌아온다)
                int prev = f - 1;
                while (prev > 0 && r.Events.Skip(t.EventCount(prev)).Take(t.EventCount(prev + 1) - t.EventCount(prev)).Any(e => e.Type == GameEventType.FreeThrow)) prev--;
                Assert.Equal(SpatialTrace.MoveFeint, t.HandlerMove(prev));          // 꺾기 앞에는 치고 나가는 틱
                Assert.Equal(t.BallHolderId(f), t.BallHolderId(prev));             // 같은 선수가 공을 쥔 채
                Assert.True(f + 1 >= t.FrameCount || t.HandlerMove(f + 1) != SpatialTrace.MoveFeint);   // 꺾은 뒤 바로 또 페이크는 없다
            }
        }
        Assert.True(crosses > Games * 20, $"crosses {crosses}");
    }

    [Fact]
    public void ChaseBlocks_Happen_FromBehindTheShooter()
    {
        int chase = 0, fromBehind = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Type != GameEventType.Block || ev.Style != PlayStyle.ChaseBlock) continue;
                chase++;
                int f = FrameBefore(t, e);
                if (!Find(t, f, ev.OtherId, out int sx, out int sy) || !Find(t, f, ev.PlayerId, out int bx, out int by)) continue;
                if (Court.ToRim(bx, by) > Court.ToRim(sx, sy)) fromBehind++;
            }
        }
        Assert.True(chase > 0, "60경기에 체이스 블록이 한 번도 없다");
        Assert.Equal(chase, fromBehind);
        Assert.True(chase <= Games * 3 / 2, $"chase {chase}");
    }

    private static int FrameBefore(SpatialTrace trace, int eventIndex)
    {
        int f = 0;
        while (f + 1 < trace.FrameCount && trace.EventCount(f + 1) <= eventIndex) f++;
        return f;
    }

    private static bool Find(SpatialTrace t, int frame, int id, out int x, out int y)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                if (t.PlayerId(frame, side, slot) != id) continue;
                x = t.X(frame, side, slot);
                y = t.Y(frame, side, slot);
                return true;
            }
        }
        x = y = 0;
        return false;
    }
}
