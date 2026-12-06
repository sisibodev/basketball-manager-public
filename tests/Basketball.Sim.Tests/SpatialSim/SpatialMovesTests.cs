using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 페이더어웨이·페이스 체인지·리드 패스·점프볼: 능력치로 발생하고, 기록에 남는다
public sealed class SpatialMovesTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<List<SpatialRun>> Runs = new(() =>
    {
        var runs = new List<SpatialRun>();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(21000 + i));
            runs.Add(SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }));
        }
        return runs;
    });

    [Fact]
    public void Fadeaway_IsAContestedJumper_MostlyMidRange_NeverAtTheRim_AndNotEveryShot()
    {
        int fades = 0, mid = 0, jumpers = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            foreach (GameEvent ev in run.Result.Events)
            {
                if (ev.Type != GameEventType.Shot) continue;
                if (ev.Shot != ShotKind.Rim) jumpers++;
                if (ev.Style != PlayStyle.Fadeaway) continue;
                fades++;
                if (ev.Shot == ShotKind.Mid) mid++;
                Assert.NotEqual(ShotKind.Rim, ev.Shot);
                Assert.False(ev.FastBreak);
            }
        }
        Assert.True(fades > Games / 2, $"fades {fades}");
        Assert.True(fades * 100 < jumpers * 10, $"fades {fades} / jumpers {jumpers}");
        Assert.True(mid * 100 >= fades * 60, $"중거리 페이더어웨이 {mid}/{fades}");
    }

    // 스텝백은 치고 들어갔다(MoveStepIn) 빠진다(MoveStepBack): 들어가는 틱에 골대와 가까워지고 빠지는 틱에 원래보다 멀어진다. 중거리에서도 나온다
    [Fact]
    public void StepBack_GoesInThenOut_AtMidRangeToo()
    {
        int steps = 0, inThenOut = 0, midShots = 0, threeShots = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            GameResult r = run.Result;
            SpatialTrace t = r.Trace!;
            for (int f = 2; f < t.FrameCount; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveStepBack) continue;
                steps++;
                Assert.Equal(SpatialTrace.MoveStepIn, t.HandlerMove(f - 1));
                int before = Court.ToRim(t.BallX(f - 2), t.BallY(f - 2)), inside = Court.ToRim(t.BallX(f - 1), t.BallY(f - 1)), after = Court.ToRim(t.BallX(f), t.BallY(f));
                if (inside < before && after > before) inThenOut++;
                for (int e = t.EventCount(f); e < t.EventCount(Math.Min(t.FrameCount - 1, f + 1)); e++)
                {
                    GameEvent ev = r.Events[e];
                    if (ev.Type != GameEventType.Shot || ev.Style != PlayStyle.StepBack) continue;
                    if (ev.Shot == ShotKind.Mid) midShots++; else threeShots++;
                }
            }
        }
        Assert.True(steps > Games, $"steps {steps}");
        Assert.True(inThenOut * 100 >= steps * 70, $"들어갔다 나온 스텝백 {inThenOut}/{steps}");
        Assert.True(midShots > 0 && threeShots > 0, $"mid {midShots}, three {threeShots}");
    }

    [Fact]
    public void PaceChange_SlowTickThenBurst_AndTheBurstGainsOnTheDefender()
    {
        int bursts = 0, gained = 0;
        var before = new Dictionary<int, int>();
        foreach (SpatialRun run in Runs.Value)
        {
            SpatialTrace t = run.Result.Trace!;
            for (int f = 2; f < t.FrameCount; f++)
            {
                if (t.HandlerMove(f) != SpatialTrace.MoveBurst) continue;
                before[t.HandlerMove(f - 1)] = before.GetValueOrDefault(t.HandlerMove(f - 1)) + 1;
                bursts++;
                int holder = t.BallHolderId(f - 1);
                int off = t.OffenseSide(f), def = 1 - off;
                if (t.BallHolderId(f) != holder) continue;
                // 끄는 틱은 짧고 치고 나가는 틱은 길다
                int slow = Court.Dist(t.BallX(f - 2), t.BallY(f - 2), t.BallX(f - 1), t.BallY(f - 1));
                int fast = Court.Dist(t.BallX(f - 1), t.BallY(f - 1), t.BallX(f), t.BallY(f));
                if (fast > slow && Nearest(t, f, def, t.BallX(f), t.BallY(f)) >= Nearest(t, f - 1, def, t.BallX(f - 1), t.BallY(f - 1))) gained++;
            }
        }
        Assert.True(bursts > Games, $"bursts {bursts}");
        // 끈 다음 틱에 치고 나간다 (그 사이에 파울·자유투 프레임이 끼면 아니다)
        Assert.True(before.GetValueOrDefault(SpatialTrace.MoveHesitate) * 100 >= bursts * 90, string.Join(", ", before.Select(kv => $"{kv.Key}:{kv.Value}")));
        Assert.True(gained * 100 >= bursts * 50, $"수비보다 빨라진 돌파 {gained}/{bursts}");
    }

    [Fact]
    public void LeadPass_NeedsPassingSense_AndIsTagged()
    {
        int leads = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            foreach (GameEvent ev in run.Result.Events)
            {
                if (ev.Type != GameEventType.Pass || ev.Style != PlayStyle.LeadPass) continue;
                leads++;
                Player passer = Find(ev.PlayerId);
                Assert.True(passer.Ratings[RatingId.Pass] + passer.Ratings[RatingId.IQ] >= SpatialTuning.LeadPassMinSense, $"{passer.Id}");
            }
        }
        Assert.True(leads > Games, $"leads {leads}");
    }

    // 앨리웁은 바로 앞 틱의 패스를 골대 가까이서 받아 꽂은 덩크뿐이다
    [Fact]
    public void AlleyOop_IsCaughtNearTheRim_OnTheTickBefore()
    {
        int oops = 0;
        foreach (SpatialRun run in Runs.Value)
        {
            IReadOnlyList<GameEvent> ev = run.Result.Events;
            for (int e = 1; e < ev.Count; e++)
            {
                if (ev[e].Type != GameEventType.Shot || ev[e].Style != PlayStyle.AlleyOop) continue;
                oops++;
                Assert.True(ev[e].Dunk && ev[e].Made);
                GameEvent pass = ev[e - 1];
                Assert.Equal(GameEventType.Pass, pass.Type);
                Assert.Equal(ev[e].Team, pass.Team);
                Assert.True(ev[e].TimeDs - pass.TimeDs <= SpatialTuning.TickDs, $"패스 뒤 {ev[e].TimeDs - pass.TimeDs}ds");
            }
        }
        Assert.True(oops > 0, "60경기에 앨리웁이 없다");
    }

    // 점프볼: 첫 프레임에 열 명이 센터 서클 주변에 있고, 공은 이긴 팀의 제 진영 쪽 둘레 선수가 잡는다 (멀리 있는 선수에게 날아가지 않는다)
    [Fact]
    public void JumpBall_StartsAtTheCircle_WithTheBallBesideIt()
    {
        foreach (SpatialRun run in Runs.Value.Take(20))
        {
            SpatialTrace t = run.Result.Trace!;
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    // 첫 프레임은 한 틱(최대 9ft 질주) 뒤라 둘레 7.5ft + 9ft 안이면 서클에서 출발한 것이다
                    Assert.True(Court.Dist(t.X(0, side, slot), t.Y(0, side, slot), 0, Court.HalfY) <= 170, $"side {side} slot {slot} far from the circle");
                }
            }
            // 첫 틱에 바로 패스를 돌렸으면 공은 받은 선수에게 가 있다: 그 경우는 뺀다
            bool passed = run.Result.Events.Take(t.EventCount(0)).Any(e => e.Type == GameEventType.Pass);
            if (passed) continue;
            Assert.NotEqual(0, t.BallHolderId(0));
            int d = Court.Dist(t.BallX(0), t.BallY(0), 0, Court.HalfY);
            Assert.True(d <= 170, $"the ball went {d} from the circle");   // 받은 선수가 첫 틱에 하프라인을 넘어 몰고 갈 수는 있다
        }
    }

    [Fact]
    public void JumpBall_FavoursTheBetterJumper_AndTheTipGoesToARandomTeammate_NeverTheJumper()
    {
        Team home = League.Teams[0], away = League.Teams[1];
        // 시뮬은 코트에 선 다섯(선발)만 본다: 첫 프레임에 코트에 있는 선수로 잰다
        SpatialTrace firstTrace = SpatialSimulator.Run(new GameSetup(home, away, 30000), new SpatialOptions { RecordTrace = true }).Result.Trace!;
        int strongJump = BestStarterTip(home, firstTrace, GameResult.HomeSide), weakJump = BestStarterTip(away, firstTrace, GameResult.AwaySide);
        int wins = 0, games = 200;
        var catchers = new HashSet<int>();
        for (int i = 0; i < games; i++)
        {
            GameResult r = SpatialSimulator.Run(new GameSetup(home, away, (ulong)(30000 + i)), new SpatialOptions { RecordTrace = true }).Result;
            SpatialTrace t = r.Trace!;
            // 1쿼터 첫 공격 팀 = 점프볼 승자: 첫 패스·슛·턴오버의 팀 (4%의 루즈볼은 상대가 주울 수 있어 기대치에 섞인다)
            GameEvent first = r.Events.First(e => e.Type == GameEventType.Pass || e.Type == GameEventType.Shot || e.Type == GameEventType.Turnover);
            if (first.Team == GameResult.HomeSide) wins++;
            // 공을 잡은 선수는 뛴 선수가 아니다 (첫 틱에 바로 패스한 경기는 뺀다)
            int holder = t.BallHolderId(0);
            if (holder == 0 || r.Events.Take(t.EventCount(0)).Any(e => e.Type == GameEventType.Pass)) continue;
            int side = first.Team;
            Assert.NotEqual(TipJumperId(side == GameResult.HomeSide ? home : away, t, side), holder);
            catchers.Add(holder);
        }
        int expected = 50 + (strongJump - weakJump) * SpatialTuning.JumpBallPerPointBp / 100;
        Assert.True(Math.Abs(wins * 100 / games - expected) <= 12, $"home won {wins}/{games}, expected about {expected}%");
        Assert.True(catchers.Count >= 4, $"받는 선수가 {catchers.Count}명뿐: 무작위가 아니다");
    }

    private static int TipJumperId(Team team, SpatialTrace t, int side)
    {
        int best = -1, id = 0;
        for (int slot = 0; slot < 5; slot++)
        {
            Player p = team.Roster.First(r => r.Id == t.PlayerId(0, side, slot));
            int score = SpatialSimulator.TipScore(p);
            if (score > best) { best = score; id = p.Id; }
        }
        return id;
    }

    private static int BestStarterTip(Team team, SpatialTrace t, int side) =>
        Enumerable.Range(0, 5).Max(slot => SpatialSimulator.TipScore(team.Roster.First(p => p.Id == t.PlayerId(0, side, slot))));

    private static Player Find(int id) => League.Teams.SelectMany(t => t.Roster).First(p => p.Id == id);

    private static int Nearest(SpatialTrace t, int f, int side, int x, int y)
    {
        int best = int.MaxValue;
        for (int s = 0; s < 5; s++) best = Math.Min(best, Court.Dist(x, y, t.X(f, side, s), t.Y(f, side, s)));
        return best;
    }
}
