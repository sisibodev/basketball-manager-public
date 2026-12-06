using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 28: 빈 길 마무리, 골밑 슛을 레이업·골밑슛·풋백으로 나눠 기록 (레이업 +4%p, 골밑슛 -4%p), 레이업 도움 블록
public sealed class SpatialDriveFinishTests
{
    private static GameResult Game(ulong seed, bool rules28)
    {
        League league = TestLeagues.Generate(2828, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: rules28);
        return SpatialSimulator.Run(setup, new SpatialOptions()).Result;
    }

    private static bool IsFinish(PlayStyle s) => s is PlayStyle.Layup or PlayStyle.CloseShot or PlayStyle.Putback;

    [Fact]
    public void Rules28_PlainRimShots_RecordLayupCloseShotOrPutback()
    {
        int layups = 0, closeShots = 0, putbacks = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            GameResult r = Game(seed, rules28: true);
            for (int i = 0; i < r.Events.Count; i++)
            {
                GameEvent e = r.Events[i];
                if (e.Type != GameEventType.Shot) continue;
                if (e.Shot != ShotKind.Rim)
                {
                    Assert.False(IsFinish(e.Style), $"seed {seed}: {e.Shot} shot recorded {e.Style}");
                    continue;
                }
                Assert.True(IsFinish(e.Style) || e.Style is PlayStyle.AlleyOop or PlayStyle.OneManBreak or PlayStyle.BuzzerBeater, $"seed {seed}: rim shot style {e.Style}");
                if (e.Style == PlayStyle.Layup) layups++;
                if (e.Style == PlayStyle.CloseShot) closeShots++;
                if (e.Style != PlayStyle.Putback) continue;
                putbacks++;
                GameEvent before = r.Events[i - 1];
                Assert.True(before.Type == GameEventType.Rebound && before.Offensive && before.PlayerId == e.PlayerId, $"seed {seed}: putback after {before.Type}");
            }
        }
        Assert.True(layups > 0 && closeShots > 0 && putbacks > 0, $"layups {layups}, close shots {closeShots}, putbacks {putbacks}");
    }

    // 판 27 이하: 마무리 종류를 기록하지 않는다 (예전 경기 그대로)
    [Fact]
    public void Rules27_RecordsNoFinish()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            Assert.DoesNotContain(Game(seed, rules28: false).Events, e => IsFinish(e.Style));
        }
    }

    [Fact]
    public void Rules28_LayupsGoInMoreOftenThanCloseShots()
    {
        int layupMade = 0, layupTaken = 0, closeMade = 0, closeTaken = 0;
        for (ulong seed = 1; seed <= 24; seed++)
        {
            foreach (GameEvent e in Game(seed, rules28: true).Events)
            {
                if (e.Type != GameEventType.Shot) continue;
                if (e.Style == PlayStyle.Layup) { layupTaken++; if (e.Made) layupMade++; }
                if (e.Style == PlayStyle.CloseShot) { closeTaken++; if (e.Made) closeMade++; }
            }
        }
        Assert.True(layupMade * closeTaken > closeMade * layupTaken,
            $"layup {layupMade}/{layupTaken}, close shot {closeMade}/{closeTaken}");
    }

    [Fact]
    public void DriveFinish_IsRules28PlayerMode()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.DriveFinish);
        Assert.True(SeasonRules.Latest >= SeasonRules.DriveFinish);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.DriveFinish).UsesDriveFinish);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TimeoutInbounds).UsesDriveFinish);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesDriveFinish);
    }

    // ── 중계·화면 이름 (RimFinishes) ──

    private static GameEvent Shot(int t, int team, int id, PlayStyle style = PlayStyle.None, bool fastBreak = false, bool dunk = false) =>
        new GameEvent(t, 1, GameEventType.Shot, team, id, zone: CourtZone.Rim, shot: ShotKind.Rim, made: true, fastBreak: fastBreak, style: style, dunk: dunk);

    [Fact]
    public void RecordedFinish_IsUsedAsIs()
    {
        Assert.Equal(RimFinish.CloseShot, RimFinishes.Of(new[] { Shot(100, 0, 7, PlayStyle.CloseShot) }, 0));
        Assert.Equal(RimFinish.Layup, RimFinishes.Of(new[] { Shot(100, 0, 7, PlayStyle.Layup) }, 0));
        Assert.Equal(RimFinish.Putback, RimFinishes.Of(new[] { Shot(100, 0, 7, PlayStyle.Putback) }, 0));
    }

    // 판 27 이하 경기: 공격 리바운드 바로 뒤 → 풋백, 패스를 받아 바로 → 골밑슛, 혼자 몰고 들어감·속공 → 레이업
    [Fact]
    public void OlderGames_AreNamedFromTheEventsAround()
    {
        var putback = new[]
        {
            new GameEvent(95, 1, GameEventType.Rebound, 0, 7, zone: CourtZone.Rim, offensive: true),
            Shot(100, 0, 7),
        };
        Assert.Equal(RimFinish.Putback, RimFinishes.Of(putback, 1));

        var afterPass = new[] { new GameEvent(90, 1, GameEventType.Pass, 0, 3, 7), Shot(100, 0, 7) };
        Assert.Equal(RimFinish.CloseShot, RimFinishes.Of(afterPass, 1));

        var solo = new[] { new GameEvent(60, 1, GameEventType.Pass, 0, 3, 7), Shot(100, 0, 7) };   // 4초 전에 받아 몰고 들어갔다
        Assert.Equal(RimFinish.Layup, RimFinishes.Of(solo, 1));

        var fastBreak = new[] { new GameEvent(95, 1, GameEventType.Pass, 0, 3, 7), Shot(100, 0, 7, fastBreak: true) };
        Assert.Equal(RimFinish.Layup, RimFinishes.Of(fastBreak, 1));
    }

    [Fact]
    public void Names_FollowTheFinishAndTheDunk()
    {
        Assert.Equal("레이업", RimFinishes.Name(RimFinish.Layup, dunk: false));
        Assert.Equal("골밑슛", RimFinishes.Name(RimFinish.CloseShot, dunk: false));
        Assert.Equal("풋백슛", RimFinishes.Name(RimFinish.Putback, dunk: false));
        Assert.Equal("풋백 덩크", RimFinishes.Name(RimFinish.Putback, dunk: true));
        Assert.Equal("덩크", RimFinishes.Name(RimFinish.Layup, dunk: true));
    }
}
