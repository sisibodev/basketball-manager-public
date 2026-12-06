using Basketball.Sim.Game;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Game;

// 규칙 판 41 (2026-11-20): 자유투는 수비 없이 던지니 능력치 70 위쪽을 더 가파르게, 상한 99% (99 → 99%)
public sealed class FreeThrowTouchTests
{
    [Theory]
    [InlineData(50, 6520, 6520)]
    [InlineData(70, 7720, 7720)]
    [InlineData(80, 8320, 8470)]
    [InlineData(90, 8920, 9220)]
    [InlineData(99, 9460, 9895)]   // 98.95%
    public void FreeThrowBp_SteeperAbove70_With99Cap(int rating, int before, int after)
    {
        Assert.Equal(before, ShotModel.FreeThrowBp(rating, master: false, touch: false));
        Assert.Equal(after, ShotModel.FreeThrowBp(rating, master: false, touch: true));
    }

    [Fact]
    public void FreeThrowMaster_IsCappedAt96Before_And99After()
    {
        Assert.Equal(9600, ShotModel.FreeThrowBp(99, master: true, touch: false));
        Assert.Equal(9900, ShotModel.FreeThrowBp(95, master: true, touch: true));
    }

    [Fact]
    public void Rules41_TurnsOnTheTouch()
    {
        Assert.Equal(41, SeasonRules.FreeThrowTouch);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.FreeThrowTouch);
        Assert.True(SeasonRules.Latest >= SeasonRules.FreeThrowTouch);
        Assert.True(new SeasonOptions(rulesVersion: SeasonRules.FreeThrowTouch).UsesFreeThrowTouch);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.DraftRookies).UsesFreeThrowTouch);
    }
}
