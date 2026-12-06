using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 32: 포지션 역할, 클러치 템포, 제자리 골밑슛 +4%p, NBA식 어시스트
public sealed class SpatialPositionRolesTests
{
    private static GameSetup Setup(League league, ulong seed, bool rules32) =>
        new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: rules32);

    private static SpatialTrace Traced(League league, ulong seed, bool rules32) =>
        SpatialSimulator.Run(Setup(league, seed, rules32), new SpatialOptions { RecordTrace = true }).Result.Trace!;

    [Fact]
    public void PositionRoles_IsRules32PlayerMode()
    {
        Assert.Equal(32, SeasonRules.PositionRoles);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.PositionRoles);
        Assert.True(SeasonRules.Latest >= SeasonRules.PositionRoles);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PositionRoles).UsesPositionRoles);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.ThreeBalance).UsesPositionRoles);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesPositionRoles);
    }

    // 같은 경기들에서 판 32는 센터가 공을 덜 쥐고 덜 치고 들어가며, 포인트가드가 더 쥔다
    [Fact]
    public void Rules32_GuardsHandleMore_CentersLess()
    {
        League league = TestLeagues.Generate(3232, teamCount: 4);
        var pos = league.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id, p => p.Primary);
        var hold = new long[2, 5];
        var drive = new long[2, 5];
        for (ulong seed = 1; seed <= 8; seed++)
        {
            for (int v = 0; v < 2; v++)
            {
                SpatialTrace tr = Traced(league, seed, v == 1);
                for (int f = 0; f < tr.FrameCount; f++)
                {
                    if (!pos.TryGetValue(tr.BallHolderId(f), out Position p)) continue;
                    hold[v, (int)p]++;
                    int m = tr.HandlerMove(f);
                    if (m == SpatialTrace.MoveDrive || m == SpatialTrace.MoveFeint || m == SpatialTrace.MoveHesitate) drive[v, (int)p]++;
                }
            }
        }
        double Share(long[,] a, int v, Position p)
        {
            long total = 0;
            for (int i = 0; i < 5; i++) total += a[v, i];
            return (double)a[v, (int)p] / total;
        }
        Assert.True(Share(hold, 1, Position.C) < Share(hold, 0, Position.C), $"C holding {Share(hold, 0, Position.C):P1} → {Share(hold, 1, Position.C):P1}");
        Assert.True(Share(drive, 1, Position.C) < Share(drive, 0, Position.C), $"C drives {Share(drive, 0, Position.C):P1} → {Share(drive, 1, Position.C):P1}");
        Assert.True(Share(hold, 1, Position.PG) > Share(hold, 0, Position.PG), $"PG holding {Share(hold, 0, Position.PG):P1} → {Share(hold, 1, Position.PG):P1}");
    }

    // 판 32 성공 슛은 어시스트한 선수(같은 팀, 슈터가 아님)나 -1을 남기고, 재생의 AssisterOf가 그대로 읽는다. 실패 슛은 0
    [Fact]
    public void Rules32_MadeShots_CarryTheAssister()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        int assisted = 0, unassisted = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            GameResult r = SpatialSimulator.Simulate(Setup(league, seed, rules32: true));
            var teamOf = new Dictionary<int, int>();
            foreach (PlayerLine l in r.Home.Lines) teamOf[l.Player.Id] = 0;
            foreach (PlayerLine l in r.Away.Lines) teamOf[l.Player.Id] = 1;
            ReplayTimeline t = ReplayTimeline.Build(r);
            for (int i = 0; i < r.Events.Count; i++)
            {
                GameEvent e = r.Events[i];
                if (e.Type != GameEventType.Shot) continue;
                if (!e.Made)
                {
                    Assert.Equal(0, e.OtherId);
                    continue;
                }
                Assert.NotEqual(0, e.OtherId);
                if (e.OtherId < 0)
                {
                    unassisted++;
                    Assert.Equal(0, t.AssisterOf(i));
                    continue;
                }
                assisted++;
                Assert.NotEqual(e.PlayerId, e.OtherId);
                Assert.Equal(e.Team, teamOf[e.OtherId]);
                Assert.Equal(e.OtherId, t.AssisterOf(i));
            }
        }
        Assert.True(assisted > 0 && unassisted > 0, $"assisted {assisted}, unassisted {unassisted}");
    }

    // 옛 경기(판 31까지)의 슛 이벤트는 OtherId가 0이라 재생은 예전 2초 규칙으로 센다
    [Fact]
    public void OlderRules_ShotsHaveNoAssisterField()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        GameResult r = SpatialSimulator.Simulate(Setup(league, 2, rules32: false));
        Assert.All(r.Events.Where(e => e.Type == GameEventType.Shot), e => Assert.Equal(0, e.OtherId));
    }

    // NBA식 어시스트는 2초 창보다 넓다 (받고 몇 번 드리블해도 스스로 제치지 않았으면 어시스트)
    [Fact]
    public void Rules32_CountsMoreAssists()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        int ast31 = 0, ast32 = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            ast31 += SpatialSimulator.Simulate(Setup(league, seed, false)).Home.Lines.Sum(l => l.Ast);
            ast32 += SpatialSimulator.Simulate(Setup(league, seed, true)).Home.Lines.Sum(l => l.Ast);
        }
        Assert.True(ast32 > ast31, $"assists {ast31} → {ast32}");
    }

    [Fact]
    public void CloseShot_GetsFourPoints_OnlyFromRules32()
    {
        Assert.Equal(400, SpatialTuning.CloseShotMakeBpV32);
        Assert.Equal(150, SpatialTuning.CloseShotMakeBpV29);
    }

    // 클러치: 4쿼터 마지막 3분, 지는 팀은 서두르고 이기는 팀은 공격 시간을 쓴다 (판 32만)
    [Fact]
    public void Clutch_TrailingTeamsShootSooner_LeadingTeamsLater()
    {
        League league = TestLeagues.Generate(3232, teamCount: 4);
        var trail = new long[2];
        var trailN = new long[2];
        var lead = new long[2];
        var leadN = new long[2];
        for (ulong seed = 1; seed <= 40; seed++)
        {
            for (int v = 0; v < 2; v++)
            {
                GameResult r = SpatialSimulator.Simulate(Setup(league, seed, v == 1));
                ClutchShotTimes(r, (margin, used) =>
                {
                    if (margin <= -4) { trail[v] += used; trailN[v]++; }
                    if (margin > 0) { lead[v] += used; leadN[v]++; }
                });
            }
        }
        double T(long[] s, long[] n, int v) => (double)s[v] / Math.Max(1, n[v]);
        Assert.True(T(trail, trailN, 1) < T(trail, trailN, 0), $"trailing {T(trail, trailN, 0) / 10:F1}s → {T(trail, trailN, 1) / 10:F1}s");
        Assert.True(T(lead, leadN, 1) > T(lead, leadN, 0), $"leading {T(lead, leadN, 0) / 10:F1}s → {T(lead, leadN, 1) / 10:F1}s");
    }

    // 4쿼터 마지막 3분의 슛마다 (슛 직전 점수 차, 공을 잡은 뒤 슛까지 걸린 시간 0.1초)
    private static void ClutchShotTimes(GameResult r, Action<int, int> onShot)
    {
        int[] score = new int[2], start = new int[2];
        const int q4End = 4 * 7200;
        foreach (GameEvent e in r.Events)
        {
            int t = e.Team;
            switch (e.Type)
            {
                case GameEventType.PeriodStart:
                    start[0] = start[1] = e.TimeDs;
                    break;
                case GameEventType.Shot:
                    if (e.Period == 4 && q4End - e.TimeDs <= SpatialTuning.ClutchWindowDs) onShot(score[t] - score[1 - t], e.TimeDs - start[t]);
                    if (e.Made) { score[t] += e.Shot == ShotKind.Three ? 3 : 2; start[1 - t] = e.TimeDs; }
                    break;
                case GameEventType.FreeThrow:
                    if (e.Made) { score[t]++; start[1 - t] = e.TimeDs; }
                    break;
                case GameEventType.Rebound:
                    if (!e.Offensive) start[t] = e.TimeDs;
                    break;
                case GameEventType.Steal:
                    start[t] = e.TimeDs;
                    break;
                case GameEventType.Turnover:
                    start[1 - t] = e.TimeDs;
                    break;
            }
        }
    }
}
