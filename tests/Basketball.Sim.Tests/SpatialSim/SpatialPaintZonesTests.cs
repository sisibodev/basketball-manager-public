using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 30: NBA 슛 구역처럼 골밑 슛은 림 4ft 안(노 차지 존)만, 그 밖 페인트는 플로터·훅슛 (미드레인지 계산).
// 그리고 좌표 기록에 스크린을 건 선수를 남긴다 (연출용, 모든 규칙 판)
public sealed class SpatialPaintZonesTests
{
    private static SpatialRun Run(ulong seed, bool rules30, bool trace = false)
    {
        League league = TestLeagues.Generate(3131, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: rules30);
        return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = trace });
    }

    [Fact]
    public void Rules30_PaintShotsOutsideTheRestrictedArea_AreFloatersOrHooks()
    {
        int floaters = 0, hooks = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            foreach (GameEvent e in Run(seed, rules30: true).Result.Events)
            {
                if (e.Type != GameEventType.Shot) continue;
                if (e.Style is PlayStyle.Floater or PlayStyle.Hook)
                {
                    Assert.Equal(ShotKind.Mid, e.Shot);
                    Assert.Equal(CourtZone.Paint, e.Zone);
                    if (e.Style == PlayStyle.Floater) floaters++;
                    else hooks++;
                }
                if (e.Shot == ShotKind.Rim) Assert.Equal(CourtZone.Rim, e.Zone);
            }
        }
        Assert.True(floaters > 0 && hooks > 0, $"floaters {floaters}, hooks {hooks}");
    }

    // 판 29 이하: 골밑은 6ft 그대로, 플로터·훅슛을 기록하지 않는다
    [Fact]
    public void Rules29_RecordsNoFloatersOrHooks()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            Assert.DoesNotContain(Run(seed, rules30: false).Result.Events, e => e.Style is PlayStyle.Floater or PlayStyle.Hook);
        }
    }

    [Fact]
    public void RestrictedArea_IsFourFeet_OldRimRangeStaysSix()
    {
        Assert.Equal(ShotKind.Rim, Court.KindAt(0, 39, 39, Court.RestrictedArea));
        Assert.Equal(ShotKind.Mid, Court.KindAt(0, 50, 50, Court.RestrictedArea));
        Assert.Equal(ShotKind.Rim, Court.KindAt(0, 50, 50));   // 판 29 이하 (6ft)
        Assert.Equal(CourtZone.Paint, Court.ZoneAt(0, 50, 50, Court.RestrictedArea));
    }

    // 스크린: 공격 선수가 수비를 몸으로 막은 프레임에 그 선수가 남는다 (그 프레임 코트 위 공격 팀 선수)
    [Fact]
    public void Trace_RecordsWhoSetEachScreen()
    {
        int screens = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            SpatialTrace t = Run(seed, rules30: true, trace: true).Result.Trace!;
            for (int f = 0; f < t.FrameCount; f++)
            {
                int id = t.ScreenerId(f);
                if (id == 0) continue;
                screens++;
                int off = t.OffenseSide(f);
                Assert.Contains(id, Enumerable.Range(0, 5).Select(s => t.PlayerId(f, off, s)));
            }
        }
        Assert.True(screens >= 10, $"screens {screens}");
    }

    [Fact]
    public void PaintZones_AreRules30PlayerMode()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.PaintZones);
        Assert.True(SeasonRules.Latest >= SeasonRules.PaintZones);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PaintZones).UsesPaintZones);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.RimFinishRates).UsesPaintZones);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesPaintZones);
    }
}
