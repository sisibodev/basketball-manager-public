using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 19: 테크니컬·플래그런트·수비 3초 자유투 뒤에는 멈춘 자리에서 이어 가지 않고 인바운드로 다시 시작한다.
// 테크니컬·수비 3초는 공이 있던 자리의 가까운 사이드라인, 플래그런트는 프런트코트 자유투 라인 연장선의 사이드라인
public sealed class SpatialStoppageInboundTests
{
    // 테크니컬 1·2·9, 수비 3초 1·3·4, 플래그런트 56·64·70·74 (판 19 설정으로 찾은 시드)
    private static readonly ulong[] Seeds = { 1, 2, 3, 4, 9, 56, 64, 70, 74 };

    private static GameResult Game(ulong seed, bool rules19)
    {
        League league = TestLeagues.Generate(1919, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: rules19, stoppageInbounds: rules19);
        return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
    }

    private readonly record struct Restart(PlayStyle Style, int Frame, SpatialTrace Trace);

    // 그 파울의 자유투가 끝난 뒤 첫 프레임 (교체 이벤트는 건너뛴다). 쿼터가 끝나 프레임이 없으면 빠진다
    private static List<Restart> Restarts(GameResult r)
    {
        var list = new List<Restart>();
        SpatialTrace t = r.Trace!;
        for (int i = 0; i < r.Events.Count; i++)
        {
            GameEvent e = r.Events[i];
            if (e.Type != GameEventType.Foul || e.Style is not (PlayStyle.Technical or PlayStyle.Flagrant or PlayStyle.DefensiveThreeSeconds)) continue;
            int last = i;
            for (int j = i + 1; j < r.Events.Count && r.Events[j].Type is GameEventType.FreeThrow or GameEventType.Substitution; j++)
            {
                if (r.Events[j].Type == GameEventType.FreeThrow) last = j;
            }
            for (int f = 0; f < t.FrameCount; f++)
            {
                if (t.EventCount(f) <= last) continue;
                list.Add(new Restart(e.Style, f, t));
                break;
            }
        }
        return list;
    }

    private static bool OnSideline(SpatialTrace t, int f) => System.Math.Abs(t.BallX(f)) == Court.SideX;
    private static bool Inbounding(SpatialTrace t, int f) => t.HandlerMove(f) == SpatialTrace.MoveInbound;

    [Fact]
    public void Rules19_TechnicalAndDefensiveThreeSeconds_RestartWithASidelineInbound()
    {
        int checkedCount = 0, sideline = 0;
        foreach (ulong seed in Seeds)
        {
            foreach (Restart x in Restarts(Game(seed, rules19: true)))
            {
                if (x.Style == PlayStyle.Flagrant) continue;
                checkedCount++;
                // 공격을 시작하려던 인바운드(엔드라인·사이드라인)였으면 그 인바운드를 그대로 한다. 어느 쪽이든 다음 프레임은 라인 밖에서 넣는 중이다
                Assert.True(Inbounding(x.Trace, x.Frame), $"seed {seed} {x.Style}: frame {x.Frame} is not an inbound");
                if (OnSideline(x.Trace, x.Frame)) sideline++;
            }
        }
        Assert.True(checkedCount >= 8, $"technicals and defensive 3 seconds {checkedCount}");
        Assert.True(sideline >= checkedCount / 2, $"{sideline} of {checkedCount} on the sideline");
    }

    [Fact]
    public void Rules19_Flagrant_InboundsFromTheFreeThrowLineExtended()
    {
        int flagrants = 0;
        foreach (ulong seed in Seeds)
        {
            foreach (Restart x in Restarts(Game(seed, rules19: true)))
            {
                if (x.Style != PlayStyle.Flagrant) continue;
                flagrants++;
                Assert.True(Inbounding(x.Trace, x.Frame), $"seed {seed}: frame {x.Frame} is not an inbound");
                Assert.True(OnSideline(x.Trace, x.Frame), $"seed {seed}: ball x {x.Trace.BallX(x.Frame)}");
                Assert.InRange(x.Trace.BallY(x.Frame), Court.PaintTopY - 20, Court.PaintTopY + 20);   // 자유투 라인 연장선 (첫 틱에 몸이 겹치지 않게 조금 밀릴 수 있다)
            }
        }
        Assert.True(flagrants >= 3, $"flagrants {flagrants}");
    }

    // 판 18 이하: 수비 3초 뒤에도 인바운드 없이 그 자리에서 이어 간다 (예전 경기 그대로)
    [Fact]
    public void Rules18_KeepsPlayingFromWherePlayStopped()
    {
        int live = 0;
        foreach (ulong seed in new ulong[] { 1, 3, 4 })
        {
            foreach (Restart x in Restarts(Game(seed, rules19: false)))
            {
                if (x.Style == PlayStyle.DefensiveThreeSeconds && !Inbounding(x.Trace, x.Frame)) live++;
            }
        }
        Assert.True(live > 0, "defensive 3 seconds without an inbound under rules 18");
    }

    [Fact]
    public void StoppageInbounds_AreRules19PlayerMode()
    {
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TacticBalance).UsesStoppageInbounds);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.QuickWhileHurt).UsesStoppageInbounds);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesStoppageInbounds);
    }
}
