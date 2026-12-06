using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 빠른 정수 제곱근이 옛 나눗셈 뉴턴법과 모든 값에서 같은지 (같아야 경기 결과가 그대로다)
public sealed class CourtIsqrtTests
{
    // 2026-11-10 전 Court.Isqrt 그대로
    private static int OldIsqrt(int v)
    {
        if (v <= 0) return 0;
        int x = v <= 4096 ? 64 : v <= 65536 ? 256 : v <= 1048576 ? 1024 : 2048;
        while (true)
        {
            int y = (x + v / x) / 2;
            if (y >= x) return x;
            x = y;
        }
    }

    [Fact]
    public void FastIsqrt_MatchesTheOldNewtonMethod_ForEveryValueUpToTheCap()
    {
        int limit = Court.IsqrtCap * Court.IsqrtCap + 10000;
        for (int v = -5; v <= limit; v++)
        {
            if (Court.Isqrt(v) != OldIsqrt(v)) Assert.Fail($"Isqrt({v}) = {Court.Isqrt(v)}, was {OldIsqrt(v)}");
        }
    }

    [Theory]
    [InlineData(5_000_000)]
    [InlineData(100_000_000)]
    [InlineData(int.MaxValue)]
    public void FastIsqrt_MatchesTheOldNewtonMethod_AboveTheCap(int v) => Assert.Equal(OldIsqrt(v), Court.Isqrt(v));
}
