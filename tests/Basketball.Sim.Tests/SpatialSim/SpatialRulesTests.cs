using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 좌표로 판정하는 규칙: 공격 3초, 노 차지 존, 블록된 공의 행방
public sealed class SpatialRulesTests
{
    private const int Games = 60;
    private const int ViolationFrames = 7;   // 3초를 넘긴 첫 프레임 (0.5초 틱)
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(5000 + i));
            runs.Add(SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }));
        }
        return runs;
    });

    // 이벤트가 일어난 프레임: 그 이벤트가 처음 포함된 프레임의 바로 앞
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

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(80, 137, true)]
    [InlineData(81, 100, false)]
    [InlineData(-81, 100, false)]
    [InlineData(0, 139, false)]
    [InlineData(0, -52, true)]
    [InlineData(0, -53, false)]
    public void InPaint_FollowsTheKeyLines(int x, int y, bool expected)
    {
        Assert.Equal(expected, Court.InPaint(x, y));
    }

    [Theory]
    [InlineData(0, 40, true)]
    [InlineData(28, 28, true)]
    [InlineData(40, 0, true)]
    [InlineData(0, 41, false)]
    [InlineData(30, 30, false)]
    [InlineData(0, -10, false)]   // 골대 뒤는 반원 밖이다
    public void InNoChargeZone_IsTheFourFootArcInFrontOfTheHoop(int x, int y, bool expected)
    {
        Assert.Equal(expected, Court.InNoChargeZone(x, y));
    }

    [Fact]
    public void LeavePaintSpot_IsOutsideTheKey_AndTheClosestWayOut()
    {
        Court.LeavePaintSpot(70, 60, out int sx, out int sy);
        Assert.False(Court.InPaint(sx, sy));
        Assert.True(sx > 80);

        Court.LeavePaintSpot(-5, 130, out sx, out sy);
        Assert.False(Court.InPaint(sx, sy));
        Assert.True(sy > 137);
    }

    [Fact]
    public void ThreeSeconds_HappensOnlyAfterThreeSecondsInThePaint()
    {
        int violations = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Style != PlayStyle.ThreeSeconds && ev.Style != PlayStyle.ThreeSecondsJammed) continue;
                Assert.Equal(GameEventType.Turnover, ev.Type);
                violations++;
                int last = FrameBefore(t, e);
                for (int f = last; f > last - ViolationFrames; f--)
                {
                    Assert.True(Find(t, f, ev.PlayerId, out int x, out int y));
                    Assert.True(Court.InPaint(x, y), $"frame {f}: {x},{y}");
                }
            }
        }
        Assert.True(violations > 0, "60경기에 한 번도 안 나오면 규칙이 작동하는지 알 수 없다");
    }

    [Fact]
    public void ThreeSeconds_StaysRare_BecausePlayersLeaveThePaintInTime()
    {
        long violations = 0, exits = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            violations += run.Diagnostics.ThreeSeconds;
            exits += run.Diagnostics.PaintExits;
        }
        Assert.True(violations <= Games * 2, $"violations {violations}");
        Assert.True(exits > violations * 20, $"exits {exits}, violations {violations}");
    }

    [Fact]
    public void Ball_BackOverTheHalfLine_IsAlwaysABackcourtViolation()
    {
        int violations = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                if (t.OffenseSide(f) != t.OffenseSide(f - 1) || t.BallHolderId(f) == 0 || t.BallHolderId(f - 1) == 0) continue;
                bool live = true;
                for (int e = t.EventCount(f - 1); e < t.EventCount(f); e++) live &= r.Events[e].Type == GameEventType.Pass;
                if (!live || t.BallY(f - 1) > Court.HalfY || t.BallY(f) <= Court.HalfY) continue;
                GameEvent next = r.Events[t.EventCount(f)];
                Assert.Equal(GameEventType.Turnover, next.Type);
                Assert.Equal(PlayStyle.Backcourt, next.Style);
                violations++;
            }
        }
        Assert.True(violations > 0, "60경기에 한 번도 안 나오면 규칙이 작동하는지 알 수 없다");
    }

    [Fact]
    public void Backcourt_IsCalledOnlyOnThePlayerWhoCrossedTheLine()
    {
        int violations = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Style != PlayStyle.Backcourt) continue;
                violations++;
                Assert.Equal(GameEventType.Turnover, ev.Type);
                int f = FrameBefore(t, e);
                Assert.Equal(ev.PlayerId, t.BallHolderId(f));
                Assert.True(t.BallY(f) > Court.HalfY, $"y {t.BallY(f)}");
                Assert.True(t.BallY(f - 1) <= Court.HalfY, $"y {t.BallY(f - 1)}");
            }
        }
        Assert.InRange(violations, 1, Games);   // 드물지만 나온다: 경기당 1번 이하
    }

    [Fact]
    public void ThreeSeconds_SometimesComesFromADefenderBlockingTheWayOut()
    {
        int jammed = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Style != PlayStyle.ThreeSecondsJammed) continue;
                jammed++;
                int f = FrameBefore(t, e);
                Assert.True(Find(t, f, ev.PlayerId, out int x, out int y));
                int nearest = int.MaxValue;
                int defense = 1 - t.OffenseSide(f);
                for (int slot = 0; slot < 5; slot++) nearest = Math.Min(nearest, Court.Dist(x, y, t.X(f, defense, slot), t.Y(f, defense, slot)));
                Assert.True(nearest <= 60, $"nearest defender {nearest} (0.1ft)");
            }
        }
        Assert.True(jammed > 0, "수비에 막힌 3초가 한 번도 안 나왔다");
    }

    [Fact]
    public void PaintJams_DoNotTurnEveryExitIntoAViolation()
    {
        long violations = 0, jams = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            violations += run.Diagnostics.ThreeSecondsJammed;
            jams += run.Diagnostics.PaintJams;
        }
        Assert.True(jams > violations * 2, $"jams {jams}, jammed violations {violations}");
    }

    [Theory]
    [InlineData(40, 60)]
    [InlineData(60, 80)]
    [InlineData(80, 99)]
    public void FeintChance_GrowsWithDribble(int low, int high)
    {
        Assert.True(DriveAi.FeintChanceBp(high) > DriveAi.FeintChanceBp(low));
    }

    [Fact]
    public void Feints_SometimesFoolTheDefender_ButNotAlways()
    {
        long feints = 0, bites = 0, drives = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            feints += run.Diagnostics.Feints;
            bites += run.Diagnostics.FeintBites;
            drives += run.Diagnostics.Drives;
        }
        Assert.True(feints * 10 >= drives, $"feints {feints} of {drives} drives");
        Assert.True(bites > 0 && bites < feints, $"bites {bites} of {feints}");
    }

    // 페이크는 좌표에 보여야 한다: 골대 쪽 방향에 대해 옆으로 갔다가 다음 틱에 반대쪽으로 꺾는다
    [Fact]
    public void Feint_ReversesTheHandlersSidewaysDirection_OnTheCourt()
    {
        const int minSide = 15;   // 1.5ft 이상 옆으로
        long reversals = 0, feints = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            feints += run.Diagnostics.Feints;
            SpatialTrace t = run.Result.Trace!;
            for (int f = 2; f < t.FrameCount; f++)
            {
                int id = t.BallHolderId(f);
                if (id == 0 || t.BallHolderId(f - 1) != id || t.BallHolderId(f - 2) != id) continue;
                if (t.OffenseSide(f) != t.OffenseSide(f - 2)) continue;
                int ox = t.BallX(f - 2), oy = t.BallY(f - 2);
                int d = Court.ToRim(ox, oy);
                if (d == 0) continue;
                // 골대 방향의 옆 성분 (시작 자리 기준)
                int first = ((t.BallX(f - 1) - ox) * oy - (t.BallY(f - 1) - oy) * ox) / d;
                int second = ((t.BallX(f) - t.BallX(f - 1)) * oy - (t.BallY(f) - t.BallY(f - 1)) * ox) / d;
                if (first >= minSide && second <= -minSide || first <= -minSide && second >= minSide) reversals++;
            }
        }
        Assert.True(reversals * 2 >= feints, $"reversals {reversals}, feints {feints}");
    }

    [Fact]
    public void Handler_MovesUpFromTheHalfLine_InsteadOfWanderingThere()
    {
        const int zone = 60;   // 하프라인 앞 6ft
        long frontcourt = 0, nearLine = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            for (int f = 0; f < t.FrameCount; f++)
            {
                if (t.BallHolderId(f) == 0 || t.BallY(f) > Court.HalfY) continue;
                frontcourt++;
                if (t.BallY(f) > Court.HalfY - zone) nearLine++;
            }
        }
        Assert.True(nearLine * 100 <= frontcourt * 10, $"{nearLine}/{frontcourt} frames within 6ft of the half line");
    }

    [Fact]
    public void Charge_IsNeverDrawnInsideTheNoChargeZone()
    {
        int charges = 0, zoneFouls = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Type != GameEventType.Foul) continue;
                int f = FrameBefore(t, e);
                if (ev.Style == PlayStyle.Charge)
                {
                    charges++;
                    Assert.True(Find(t, f, ev.OtherId, out int x, out int y));
                    Assert.False(Court.InNoChargeZone(x, y), $"charge drawn at {x},{y}");
                }
                else if (ev.Style == PlayStyle.NoCharge)
                {
                    zoneFouls++;
                    Assert.True(Find(t, f, ev.PlayerId, out int x, out int y));
                    Assert.True(Court.InNoChargeZone(x, y), $"zone foul at {x},{y}");
                }
            }
        }
        Assert.True(charges > 0);
        Assert.True(zoneFouls > 0);
    }

    [Fact]
    public void BlockedBall_FliesAwayFromTheShooter_EvenWhenTheBlockerIsRightOnHim()
    {
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                if (r.Events[e].Type != GameEventType.Block) continue;
                if (r.Events[e].Style == PlayStyle.BlockedOut) continue;   // 라인 밖으로 나간 공은 라인 1.5ft 밖에 그리므로 슈터가 라인 앞이면 조금만 움직인 것으로 보인다
                int before = FrameBefore(t, e), air = before + 1;
                int d = Court.Dist(t.BallX(before), t.BallY(before), t.BallX(air), t.BallY(air));
                Assert.True(d >= 30, $"blocked ball moved only {d} (0.1ft)");
            }
        }
    }

    [Fact]
    public void BlockedBall_GoesOutOrIsRecovered_NeverBoth()
    {
        int outOfBounds = 0, recovered = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int e = 0; e < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Type != GameEventType.Block) continue;
                GameEventType? next = e + 1 < r.Events.Count ? r.Events[e + 1].Type : null;
                int air = FrameBefore(t, e) + 1;
                if (ev.Style == PlayStyle.BlockedOut)
                {
                    outOfBounds++;
                    Assert.NotEqual(GameEventType.Rebound, next);
                    Assert.Equal(0, t.BallHolderId(air));
                    Assert.False(Court.InBounds(t.BallX(air), t.BallY(air)), $"{t.BallX(air)},{t.BallY(air)}");
                }
                else if (next == GameEventType.Rebound)
                {
                    recovered++;
                    Assert.True(Court.InBounds(t.BallX(air), t.BallY(air)), $"{t.BallX(air)},{t.BallY(air)}");
                }
            }
        }
        Assert.True(outOfBounds > 0);
        Assert.True(recovered > 0);
    }

    [Fact]
    public void BlockedOut_OffenseKeepsTheBall_AndPassesItIn()
    {
        int seen = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            for (int e = 0; e + 1 < r.Events.Count; e++)
            {
                GameEvent ev = r.Events[e];
                if (ev.Type != GameEventType.Block || ev.Style != PlayStyle.BlockedOut) continue;
                // 인바운드 패스 전에 슛이나 리바운드가 나오면 안 된다 (쿼터 종료·패스 실책은 있을 수 있다)
                int p = e + 1;
                while (p < r.Events.Count && r.Events[p].Type is GameEventType.Substitution or GameEventType.Injury or GameEventType.Timeout) p++;
                if (p >= r.Events.Count) continue;
                GameEvent next = r.Events[p];
                Assert.True(next.Type is GameEventType.Pass or GameEventType.Turnover or GameEventType.PeriodEnd, $"after a block out: {next.Type}");
                if (next.Type == GameEventType.PeriodEnd) continue;
                Assert.NotEqual(ev.Team, next.Team); // 블록 이벤트의 팀은 수비 쪽, 공은 공격 팀이 넣는다
                seen++;
            }
        }
        Assert.True(seen > 0);
    }
}
