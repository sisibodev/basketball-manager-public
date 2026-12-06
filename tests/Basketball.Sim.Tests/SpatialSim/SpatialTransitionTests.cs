using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 속공: 공을 잡은 순간 앞선 동료와 돌아온 수비의 수를 읽고 뛸지 정한다. 주사위가 아니다
public sealed class SpatialTransitionTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(7000 + i));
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

    // 공격 팀 0번, 공 가진 선수 0번이 (0, 600)에 있는 코트
    private static SpatialWorld World()
    {
        var setup = new GameSetup(League.Teams[0], League.Teams[1], 1);
        var g = new GameState(setup);
        var w = new SpatialWorld(g, new SpatialDiagnostics(), null);
        w.SetupFormation(0);
        for (int i = 0; i < 5; i++)
        {
            w.X[0][i] = w.X[1][i] = 0;
            w.Y[0][i] = 600;
            w.Y[1][i] = 700;   // 수비는 모두 공 뒤에
        }
        w.Handler = 0;
        return w;
    }

    [Fact]
    public void Numbers_CountsTeammatesAhead_AgainstDefendersBetweenBallAndRim()
    {
        SpatialWorld w = World();
        int margin = SpatialTuning.AheadMargin;
        Assert.Equal(1, TransitionAi.Numbers(w, margin));   // 1대0

        w.Y[0][1] = 400;                                    // 동료 하나가 앞에
        Assert.Equal(2, TransitionAi.Numbers(w, margin));

        w.Y[0][2] = 600 - margin + 1;                       // 거의 나란히는 앞선 게 아니다
        Assert.Equal(2, TransitionAi.Numbers(w, margin));

        w.Y[1][0] = 300;                                    // 수비 하나가 돌아왔다
        w.Y[1][1] = 599;                                    // 공 바로 옆: 잡는 순간에는 돌아온 게 아니지만, 프런트코트 판단에서는 센다
        Assert.Equal(1, TransitionAi.Numbers(w, margin));   // 2대1
        Assert.Equal(0, TransitionAi.Numbers(w, 0));        // 2대2
    }

    [Fact]
    public void Push_FollowsTheNumbers()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.PushChancesAhead > 0 && d.PushChancesBehind > 0, $"ahead {d.PushChancesAhead}, behind {d.PushChancesBehind}");
        double ahead = (double)d.PushesAhead / d.PushChancesAhead;
        double behind = (double)d.PushesBehind / d.PushChancesBehind;
        Assert.True(ahead >= 0.6, $"수적 우위인데 {ahead:P0}만 뛴다");
        Assert.True(behind <= 0.3, $"수적 열세인데 {behind:P0}나 뛴다");
    }

    [Fact]
    public void Push_IsCalledOff_WhenTheDefenseGetsBack()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.PushCallOffs > 0, "한 번도 접지 않는다");
        Assert.True(d.PushCallOffs < d.Pushes, $"callOffs {d.PushCallOffs}, pushes {d.Pushes}");
    }

    [Fact]
    public void OneManBreak_HappensWhenTheStealerHasNobodyAhead()
    {
        SpatialDiagnostics d = Total();
        long solos = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            foreach (GameEvent e in run.Result.Events)
            {
                if (e.Style == PlayStyle.OneManBreak) solos++;
            }
        }
        Assert.True(d.SoloChances > 0, "앞이 빈 스틸이 한 번도 없다");
        Assert.True(solos * 10 >= d.SoloChances * 3, $"앞이 빈 스틸 {d.SoloChances}번 중 원맨 속공 {solos}번");
    }

    [Fact]
    public void BreakPasses_GoForward()
    {
        SpatialDiagnostics d = Total();
        Assert.True(d.BreakPasses > Games, $"breakPasses {d.BreakPasses}");

        int forward = 0, total = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Type != GameEventType.Pass || !ev.FastBreak) continue;
                int f = FrameBefore(t, e);
                if (!Find(t, f, ev.PlayerId, out _, out int fromY) || !Find(t, f, ev.OtherId, out _, out int toY)) continue;
                total++;
                if (toY < fromY) forward++;
            }
        }
        Assert.True(total > 0);
        Assert.True(forward * 10 >= total * 6, $"속공 패스 {total}개 중 앞으로 간 것 {forward}개");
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
