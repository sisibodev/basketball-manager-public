using System;

namespace Basketball.Sim.Core
{
    // PCG32 + SplitMix64 시드 확장 (TeamDefence.Sim.Core.Rng과 같은 알고리즘).
    // System.Random은 Unity(Mono)와 .NET 런타임의 구현이 달라 같은 시드라도 결과가 달라지므로 쓰지 않는다.
    // 모든 연산은 정수만 사용한다.
    public sealed class Rng
    {
        private ulong _state;
        private readonly ulong _inc;

        public Rng(ulong seed)
            : this(SplitSeed(seed))
        {
        }

        private Rng((ulong seed, ulong sequence) s)
        {
            _state = 0UL;
            _inc = (s.sequence << 1) | 1UL;
            Step();
            _state += s.seed;
            Step();
        }

        // 부모 RNG의 소비 상태와 무관하게 (seed, salt)만으로 정해지는 하위 RNG.
        // 예: 리그 시드에서 경기 번호별 시드를 뽑을 때 사용
        public static Rng Derive(ulong seed, ulong salt)
        {
            ulong mix = seed ^ (salt * 0x9E3779B97F4A7C15UL);
            return new Rng(SplitMix64(ref mix));
        }

        public uint NextUInt32() => Step();

        // [0, maxExclusive) 균등 분포. 거부 샘플링으로 모듈로 편향을 없앤다
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "must be positive");
            }

            uint bound = (uint)maxExclusive;
            uint threshold = (uint)(-(int)bound) % bound;
            while (true)
            {
                uint r = Step();
                if (r >= threshold)
                {
                    return (int)(r % bound);
                }
            }
        }

        // [min, max] 양끝 포함
        public int NextInclusive(int min, int max)
        {
            if (max < min)
            {
                throw new ArgumentOutOfRangeException(nameof(max), max, "max must be >= min");
            }
            return min + NextInt(max - min + 1);
        }

        // bp/10000 확률로 true
        public bool Chance(int bp)
        {
            if (bp <= 0) return false;
            if (bp >= Bp.Scale) return true;
            return NextInt(Bp.Scale) < bp;
        }

        // 가중치 비례 추첨. 0 이하 가중치는 뽑히지 않는다
        public int PickWeighted(long[] weights)
        {
            return PickWeighted(weights, weights.Length);
        }

        // 앞쪽 count개만 사용 (재사용 버퍼용)
        public int PickWeighted(long[] weights, int count)
        {
            long total = 0;
            for (int i = 0; i < count; i++)
            {
                if (weights[i] > 0) total += weights[i];
            }
            if (total <= 0)
            {
                throw new ArgumentException("at least one weight must be positive", nameof(weights));
            }

            long roll = NextLong(total);
            for (int i = 0; i < count; i++)
            {
                if (weights[i] <= 0) continue;
                if (roll < weights[i]) return i;
                roll -= weights[i];
            }
            throw new InvalidOperationException("unreachable: weighted roll exceeded total");
        }

        // 정수 근사 정규분포 (균등 분포 4개 합, Irwin-Hall). 부동소수 수학 함수를 피해 플랫폼 간 결과를 맞춘다
        public int ApproxNormal(int mean, int sd)
        {
            const int range = 1000;
            const int terms = 4;
            long sum = 0;
            for (int i = 0; i < terms; i++)
            {
                sum += NextInt(range);
            }
            // 균등 [0,1000) 4개 합의 평균 1998, 표준편차 ≈ 577.35 → 2배 하면 표준편차 ≈ 1155
            long centered = sum * 2 - (range - 1) * terms;
            return mean + (int)(centered * sd / 1155);
        }

        private long NextLong(long maxExclusive)
        {
            if (maxExclusive <= int.MaxValue)
            {
                return NextInt((int)maxExclusive);
            }
            ulong bound = (ulong)maxExclusive;
            ulong threshold = (0UL - bound) % bound;
            while (true)
            {
                ulong r = ((ulong)Step() << 32) | Step();
                if (r >= threshold)
                {
                    return (long)(r % bound);
                }
            }
        }

        private uint Step()
        {
            ulong oldState = _state;
            _state = oldState * 6364136223846793005UL + _inc;
            uint xorShifted = (uint)(((oldState >> 18) ^ oldState) >> 27);
            int rot = (int)(oldState >> 59);
            return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
        }

        private static (ulong seed, ulong sequence) SplitSeed(ulong seed)
        {
            ulong mix = seed;
            ulong s = SplitMix64(ref mix);
            ulong q = SplitMix64(ref mix);
            return (s, q);
        }

        private static ulong SplitMix64(ref ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            ulong z = x;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
