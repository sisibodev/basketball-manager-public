using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 팀 성향: 로스터 프로필이 속공·트랩·슛 선호·픽앤롤·크래시·에이스 사용을 같은 방향으로 움직인다
public sealed class SpatialStyleTests
{
    private static TeamProfile Profile(int three = SpatialTuning.StyleThreeReference, int speed = SpatialTuning.StyleSpeedReference,
        int aceGap = SpatialTuning.StyleAceGapReference, int rim = SpatialTuning.StyleRimReference, int handling = SpatialTuning.StyleHandlingReference) =>
        new TeamProfile(three, speed, aceGap, rim, handling, Condition.Full);

    [Fact]
    public void AverageRoster_IsTheDefaultStyle()
    {
        SpatialStyle s = SpatialStyle.From(Profile());
        Assert.Equal(0, s.PushBp);
        Assert.Equal(100, s.TrapPct);
        Assert.Equal(0, s.ThreeTaste);
        Assert.Equal(0, s.RimTaste);
        Assert.Equal(0, s.ScreenBp);
        Assert.Equal(0, s.CrashRange);
        Assert.Equal(0, s.AceUsageBp);
    }

    [Fact]
    public void FastTeam_RunsAndTrapsMore_SlowTeamLess()
    {
        SpatialStyle fast = SpatialStyle.From(Profile(speed: 72)), slow = SpatialStyle.From(Profile(speed: 52));
        Assert.True(fast.PushBp > 0 && slow.PushBp < 0, $"{fast.PushBp} {slow.PushBp}");
        Assert.True(fast.TrapPct > 100 && slow.TrapPct < 100);
        Assert.True(fast.PushBp <= SpatialTuning.StylePushMax);
    }

    [Fact]
    public void Shooters_LikeThrees_BigTeams_LikeTheRim_AndCrash()
    {
        SpatialStyle shooters = SpatialStyle.From(Profile(three: 66)), bigs = SpatialStyle.From(Profile(rim: 72));
        Assert.True(shooters.ThreeTaste > 0 && shooters.RimTaste == 0);
        Assert.True(bigs.RimTaste > 0 && bigs.CrashRange > 0 && bigs.ThreeTaste == 0);
        SpatialStyle extreme = SpatialStyle.From(Profile(three: 99));
        Assert.Equal(SpatialTuning.StyleTasteMax, extreme.ThreeTaste);
    }

    [Fact]
    public void Handlers_ScreenMore_AndAnAce_GetsMoreUsage_NeverLess()
    {
        Assert.True(SpatialStyle.From(Profile(handling: 80)).ScreenBp > 0);
        Assert.True(SpatialStyle.From(Profile(handling: 60)).ScreenBp < 0);
        Assert.True(SpatialStyle.From(Profile(aceGap: 16)).AceUsageBp > 0);
        Assert.Equal(0, SpatialStyle.From(Profile(aceGap: 2)).AceUsageBp);
    }

    [Fact]
    public void Game_UsesTheRosterStyle_AndStaysDeterministic()
    {
        League league = TestLeagues.Generate(2026, teamCount: 8);
        var setup = new GameSetup(league.Teams[0], league.Teams[1], 77);
        GameResult a = SpatialSimulator.Simulate(setup), b = SpatialSimulator.Simulate(setup);
        Assert.Equal(a.Hash, b.Hash);
        SpatialStyle home = SpatialStyle.From(AiCoach.Profile(league.Teams[0]));
        Assert.InRange(home.TrapPct, SpatialTuning.StyleTrapMinPct, SpatialTuning.StyleTrapMaxPct);
    }
}
