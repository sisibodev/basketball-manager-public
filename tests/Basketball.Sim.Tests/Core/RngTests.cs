using Basketball.Sim.Core;

namespace Basketball.Sim.Tests.Core;

public sealed class RngTests
{
    [Fact]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new Rng(12345);
        var b = new Rng(12345);

        for (int i = 0; i < 1000; i++)
        {
            Assert.Equal(a.NextUInt32(), b.NextUInt32());
        }
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentSequences()
    {
        var a = new Rng(1);
        var b = new Rng(2);

        int same = 0;
        for (int i = 0; i < 100; i++)
        {
            if (a.NextUInt32() == b.NextUInt32()) same++;
        }

        Assert.True(same < 3);
    }

    [Fact]
    public void KnownSeed_ProducesPinnedValue()
    {
        // 구현이 바뀌면 저장된 시드의 결과가 전부 달라지므로 첫 값을 고정해 둔다
        var rng = new Rng(42);

        Assert.Equal(PinnedSeed42, rng.NextUInt32());
    }

    // 최초 구현 시점에 기록한 값
    private const uint PinnedSeed42 = 3508393247u;

    [Fact]
    public void Derive_IsDeterministicAndIndependentOfParentState()
    {
        var parent = new Rng(7);
        Rng childBefore = Rng.Derive(7, 3);
        parent.NextUInt32();
        Rng childAfter = Rng.Derive(7, 3);

        Assert.Equal(childBefore.NextUInt32(), childAfter.NextUInt32());
        Assert.NotEqual(Rng.Derive(7, 3).NextUInt32(), Rng.Derive(7, 4).NextUInt32());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(100)]
    public void NextInt_StaysInRange_AndCoversAllValues(int max)
    {
        var rng = new Rng(99);
        var seen = new bool[max];

        for (int i = 0; i < max * 200; i++)
        {
            int v = rng.NextInt(max);
            Assert.InRange(v, 0, max - 1);
            seen[v] = true;
        }

        Assert.All(seen, Assert.True);
    }

    [Fact]
    public void NextInt_RejectsNonPositiveMax()
    {
        var rng = new Rng(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(0));
    }

    [Fact]
    public void Chance_MatchesProbabilityOverManyTrials()
    {
        var rng = new Rng(5);
        int hits = 0;
        const int trials = 100_000;

        for (int i = 0; i < trials; i++)
        {
            if (rng.Chance(3000)) hits++;
        }

        Assert.InRange(hits, 29_000, 31_000);
    }

    [Fact]
    public void Chance_HandlesBounds()
    {
        var rng = new Rng(5);
        for (int i = 0; i < 1000; i++)
        {
            Assert.False(rng.Chance(0));
            Assert.True(rng.Chance(Bp.Scale));
        }
    }

    [Fact]
    public void PickWeighted_FollowsWeights_AndSkipsZeroWeights()
    {
        var rng = new Rng(11);
        long[] weights = { 0, 1, 3, 0 };
        var counts = new int[weights.Length];

        for (int i = 0; i < 40_000; i++)
        {
            counts[rng.PickWeighted(weights)]++;
        }

        Assert.Equal(0, counts[0]);
        Assert.Equal(0, counts[3]);
        Assert.InRange(counts[2] / (double)counts[1], 2.7, 3.3);
    }

    [Fact]
    public void PickWeighted_RejectsAllZeroWeights()
    {
        var rng = new Rng(1);
        Assert.Throws<ArgumentException>(() => rng.PickWeighted(new long[] { 0, 0 }));
    }

    [Fact]
    public void ApproxNormal_HasRequestedMeanAndSpread()
    {
        var rng = new Rng(3);
        const int n = 50_000;
        long sum = 0;
        long sumSq = 0;

        for (int i = 0; i < n; i++)
        {
            int v = rng.ApproxNormal(50, 10);
            sum += v;
            sumSq += (long)v * v;
        }

        double mean = sum / (double)n;
        double sd = Math.Sqrt(sumSq / (double)n - mean * mean);
        Assert.InRange(mean, 49.5, 50.5);
        Assert.InRange(sd, 9.0, 11.0);
    }
}
