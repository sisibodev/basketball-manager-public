using Basketball.Sim.Model;
using Xunit;

namespace Basketball.Sim.Tests.Core;

public class OvrScaleTests
{
    [Theory]
    [InlineData(40, 40)]
    [InlineData(50, 50)]
    [InlineData(55, 56)]
    [InlineData(59, 60)]   // 리그 중앙값
    [InlineData(62, 65)]   // 새로 만든 내 선수
    [InlineData(70, 78)]
    [InlineData(75, 87)]   // 10위
    [InlineData(82, 96)]   // 1위
    [InlineData(85, 99)]
    [InlineData(90, 99)]
    public void Scale_StretchesAboveFifty_TopPlayersNear95_CapsAt99(int raw, int shown)
    {
        Assert.Equal(shown, Ovr.Scale(raw));
    }

    // 스킬 수와 명예의 전당이 쓰는 옛 척도: 바꾸면 옛 세이브의 결과가 달라진다
    [Theory]
    [InlineData(50, 50)]
    [InlineData(59, 64)]
    [InlineData(62, 70)]
    [InlineData(71, 87)]
    [InlineData(75, 92)]
    [InlineData(82, 97)]
    [InlineData(85, 99)]
    public void RulesScale_StaysFrozen(int raw, int rules)
    {
        Assert.Equal(rules, Ovr.RulesScale(raw));
    }

    [Theory]
    [InlineData(92, 87)]
    [InlineData(64, 60)]
    public void ShownFromRules_ConvertsSavedPeaks(int rules, int shown)
    {
        Assert.Equal(shown, Ovr.ShownFromRules(rules));
    }

    [Fact]
    public void Scale_NeverDecreases()
    {
        for (int raw = 0; raw < 99; raw++) Assert.True(Ovr.Scale(raw + 1) >= Ovr.Scale(raw));
    }
}
