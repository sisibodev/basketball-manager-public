using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 실제 규칙에 가깝게: 수비 3초(테크니컬 자유투 1개, 공격권 유지), 데드볼 인바운드 위치, 노 차지 존에서 슛 동작 중 블로킹이면 자유투
public sealed class SpatialDeadBallTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(17000 + i));
            runs.Add(SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }));
        }
        return runs;
    });

    [Fact]
    public void DefensiveThreeSeconds_IsATechnical_OneFreeThrow_OffenseKeepsTheBall()
    {
        int calls = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            IReadOnlyList<GameEvent> ev = run.Result.Events;
            for (int e = 0; e + 1 < ev.Count; e++)
            {
                if (ev[e].Type != GameEventType.Foul || ev[e].Style != PlayStyle.DefensiveThreeSeconds) continue;
                calls++;
                GameEvent ft = ev[e + 1];
                Assert.Equal(GameEventType.FreeThrow, ft.Type);
                Assert.NotEqual(ev[e].Team, ft.Team);                       // 공격 팀이 던진다
                Assert.True(e + 2 >= ev.Count || ev[e + 2].Type != GameEventType.FreeThrow);   // 하나뿐
                // 그 뒤 처음 나오는 슛·턴오버는 같은 공격 팀의 것이다 (공격권 유지). 쿼터가 끝나거나 자유투를 놓쳐 리바운드가 나거나 다른 파울(보너스 자유투를 넣으면 공격권이 바뀐다)이 나면 거기서 그만 본다
                for (int k = e + 2; k < ev.Count && ev[k].Type != GameEventType.PeriodEnd && ev[k].Type != GameEventType.Rebound && ev[k].Type != GameEventType.Foul; k++)
                {
                    if (ev[k].Type != GameEventType.Shot && ev[k].Type != GameEventType.Turnover) continue;
                    Assert.True(ft.Team == ev[k].Team, string.Join(" | ", ev.Skip(e).Take(k - e + 1).Select(x => $"{x.Type} t{x.Team} {x.Style}")));
                    break;
                }
            }
        }
        Assert.True(calls > 0, "60경기에 수비 3초가 한 번도 없다");
        Assert.True(calls <= Games * 3, $"calls {calls}");
    }

    [Fact]
    public void DeadBallTurnovers_InboundFromTheNearestSideline_MadeBaskets_FromTheEndline()
    {
        int sideline = 0, endline = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                bool deadTurnover = ev.Type == GameEventType.Turnover && (ev.Style == PlayStyle.ThreeSeconds || ev.Style == PlayStyle.ThreeSecondsJammed || ev.Style == PlayStyle.Backcourt);
                // 앤드원(득점 뒤 파울 → 자유투)은 자유투를 놓치면 공이 살아 있으므로 뺀다
                bool made = ev.Type == GameEventType.Shot && ev.Made && !(e + 1 < r.Events.Count && r.Events[e + 1].Type == GameEventType.Foul);
                if (!deadTurnover && !made) continue;
                int f = FirstHolderFrameAfter(t, e);
                if (f < 0 || t.OffenseSide(f) == ev.Team) continue;   // 쿼터 끝 등으로 공격권이 안 바뀐 경우는 뺀다
                // 그 사이에 파울(테크니컬·플래그런트)이 있었으면 자유투 선수가 라인에 서 있으므로 뺀다
                if (r.Events.Skip(e + 1).Take(t.EventCount(f) - e - 1).Any(x => x.Type == GameEventType.Foul)) continue;
                if (deadTurnover)
                {
                    Assert.Equal(Court.SideX, Math.Abs(t.BallX(f)));   // 사이드라인에서
                    sideline++;
                }
                else
                {
                    Assert.True(t.BallY(f) >= Court.HoopGap + SpatialTuning.EndlineInboundDepth - 1,
                        $"y {t.BallY(f)} frame {f} time {t.TimeDs(f)} holder {t.BallHolderId(f)} events: " + string.Join(",", r.Events.Skip(e).Take(t.EventCount(f) - e).Select(x => $"{x.Type}/{x.Style}/t{x.Team}")));   // 자기 엔드라인에서
                    endline++;
                }
            }
        }
        Assert.True(sideline > 0 && endline > Games * 50, $"sideline {sideline}, endline {endline}");
    }

    [Fact]
    public void NoChargeBlocking_OnAShooter_GivesFreeThrows()
    {
        int shooting = 0, plain = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            IReadOnlyList<GameEvent> ev = run.Result.Events;
            for (int e = 0; e + 1 < ev.Count; e++)
            {
                if (ev[e].Type != GameEventType.Foul || ev[e].Style != PlayStyle.NoCharge) continue;
                if (ev[e + 1].Type == GameEventType.FreeThrow) shooting++;
                else plain++;
            }
        }
        // 반원은 골대 4ft 안이라 거기서 부딪히면 사실상 늘 슛 동작이다
        Assert.True(shooting > 0, "슛 동작 중 노 차지 블로킹이 한 번도 없다");
        Assert.True(shooting >= plain, $"shooting {shooting}, plain {plain}");
    }

    // 이벤트 뒤 누가 처음 공을 쥐는 프레임 (떠 있는 프레임과 자유투 프레임은 건너뛴다)
    private static int FirstHolderFrameAfter(SpatialTrace t, int eventIndex)
    {
        int f = 0;
        while (f < t.FrameCount && t.EventCount(f) <= eventIndex) f++;
        while (f < t.FrameCount && (t.BallHolderId(f) == 0 || IsFreeThrowFrame(t, f))) f++;
        return f < t.FrameCount ? f : -1;
    }

    private static bool IsFreeThrowFrame(SpatialTrace t, int f)
    {
        if (f + 1 >= t.FrameCount) return false;
        return t.EventCount(f + 1) > t.EventCount(f) && Runs.Value.Any(r => ReferenceEquals(r.Result.Trace, t)
            && r.Result.Events.Skip(t.EventCount(f)).Take(t.EventCount(f + 1) - t.EventCount(f)).Any(e => e.Type == GameEventType.FreeThrow));
    }
}
