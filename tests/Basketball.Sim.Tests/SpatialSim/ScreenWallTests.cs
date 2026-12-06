using Basketball.Sim.SpatialSim;
using Xunit;

namespace Basketball.Sim.Tests.SpatialSim;

// "스크린!" 글자: 스크리너가 수비수와 수비가 쫓아갈 곳 사이 길목에 섰을 때만
public class ScreenWallTests
{
    [Fact]
    public void Blocks_WhenScreenerStandsInDefendersPath()
    {
        // 수비 (0,0) → 쫓아갈 곳 (100,0), 스크리너는 그 사이 옆으로 살짝 비켜 선 자리
        Assert.True(ScreenWall.Blocks(20, 15, 0, 0, 100, 0));
    }

    [Fact]
    public void DoesNotBlock_WhenScreenerIsBehindDefender()
    {
        // 수비 뒤(쫓아갈 곳 반대쪽)에서 닿은 건 수비 길을 막지 못한다
        Assert.False(ScreenWall.Blocks(-30, 0, 0, 0, 100, 0));
    }

    [Fact]
    public void DoesNotBlock_WhenScreenerIsPastTheTarget()
    {
        Assert.False(ScreenWall.Blocks(130, 0, 0, 0, 100, 0));
    }

    [Fact]
    public void Blocks_WhenBodiesOverlapBesideDefender()
    {
        // 수비 바로 옆 (몸이 겹친 자리, 1ft까지 뒤)도 벽으로 본다
        Assert.True(ScreenWall.Blocks(-8, 25, 0, 0, 100, 0));
    }

    [Fact]
    public void DoesNotBlock_WhenDefenderIsAlreadyOnTarget()
    {
        Assert.False(ScreenWall.Blocks(10, 10, 50, 50, 50, 50));
    }
}
