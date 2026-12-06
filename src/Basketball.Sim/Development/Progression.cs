using System;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Development
{
    // 오프시즌 성장·노화 (브리프 4.3). 나이 +1, 능력치 변화, 잠재력 갱신. 값은 0.1점 단위 정수로 계산한다
    //   ~21세 크게 성장, 22~25세 성장, 26~29세 유지, 30세~ 하락 (신체가 먼저·크게, 슛·IQ는 늦게·작게)
    //   성장은 잠재력과의 차이가 클수록, 멘탈이 높을수록 빠르다
    public static class Progression
    {
        private const int NoiseSdTenths = 12;
        private const int PhysicalDeclinePct = 170;
        private const int SkillDeclinePct = 45;
        private const int IqGrowthPerYearTenths = 5;   // IQ는 30대 초반까지 경험으로 조금씩 오른다
        private const int IqPeakAge = 33;
        private const int PotentialNoise = 2;
        private const int PotentialFixedAge = 25;      // 이 나이부터 잠재력 = 현재 OVR
        public const int FullDeclinePct = 100;         // 노화 하락 그대로

        // ageGrowth = false: 육성 모드 내 선수. 나이에 따른 성장·노이즈·잠재력 변화 없이 노화(하락)만 받는다
        // (성장은 경기마다 GameGrowth가 준다). 난수는 다른 선수와 같게 소비해 결정론을 지킨다
        // declinePct: 하락(음수 변화)에만 곱하는 비율 (100 = 그대로, 70 = 30% 덜 깎인다). 육성 모드 노화 관리 아이템이 쓴다. 오르는 값·난수 소비는 그대로
        // gentleAging (규칙 판 34): 30대 하락을 완만하게 (GentleChangeTenths, 신체 배수 GentlePhysicalDeclinePct)
        // steepOldAge (규칙 판 40): 완만한 노화에서 38세 이상 하락만 −2.4 → −2.8
        // steeperOldAge (규칙 판 42): 완만한 노화에서 37세 −2.8 · 38세 −3.2 · 39세 이상 −3.6
        public static Player Develop(Player p, Rng rng, bool ageGrowth = true, int declinePct = FullDeclinePct, bool gentleAging = false, bool steepOldAge = false,
            bool steeperOldAge = false, bool npcGrowth = false)
        {
            if (declinePct < 0 || declinePct > FullDeclinePct) throw new ArgumentOutOfRangeException(nameof(declinePct), declinePct, "must be 0-100");
            int age = p.Age + 1;
            int baseTenths = gentleAging ? GentleChangeTenths(age, steepOldAge, steeperOldAge) : BaseChangeTenths(age);
            bool npc = npcGrowth && ageGrowth;   // 판 43: NPC만 (내 선수는 ageGrowth = false)
            if (npc) baseTenths = NpcPrimeTenths(age, baseTenths);
            if (!ageGrowth && baseTenths > 0) baseTenths = 0;
            int growthPct = baseTenths > 0 ? GrowthMultiplierPct(p, npc) : 100;

            var values = p.Ratings.ToArray();
            for (int i = 0; i < values.Length; i++)
            {
                var id = (RatingId)i;
                int tenths = baseTenths * growthPct / 100;
                if (baseTenths < 0) tenths = tenths * (gentleAging && RatingIds.IsPhysical(id) ? GentlePhysicalDeclinePct : DeclineFactorPct(id)) / 100;
                if (ageGrowth && id == RatingId.IQ && age <= IqPeakAge) tenths = Math.Max(tenths, IqGrowthPerYearTenths);
                if (id == RatingId.Mental) tenths = 0; // 성격은 나이로 바뀌지 않는다
                int noise = rng.ApproxNormal(0, NoiseSdTenths);
                if (ageGrowth) tenths += noise;
                if (tenths < 0) tenths = tenths * declinePct / FullDeclinePct;
                values[i] += RoundTenths(tenths);
            }

            var ratings = new Ratings(values);
            int ovr = Ovr.At(ratings, p.Primary);
            if (!ageGrowth)
            {
                if (age < PotentialFixedAge) rng.NextInclusive(-PotentialNoise, PotentialNoise);
                return p.Developed(age, ratings, Math.Max(p.Potential, ovr));
            }
            int potential = age < PotentialFixedAge
                ? Math.Max(ovr, p.Potential + rng.NextInclusive(-PotentialNoise, PotentialNoise))
                : ovr;
            return p.Developed(age, ratings, Math.Min(RatingIds.Max, potential));
        }

        // 해당 나이가 되면서 능력치당 평균 변화 (0.1점)
        internal static int BaseChangeTenths(int age)
        {
            if (age <= 21) return 30;
            if (age <= 23) return 17;
            if (age <= 25) return 6;
            if (age <= 27) return -2;
            if (age <= 29) return -10;
            if (age <= 31) return -20;
            if (age <= 33) return -30;
            return -42;
        }

        // 규칙 판 34 (2026-11-15): 30대 하락을 완만하게. 사용자 "더 뛸 수 있는 선수도 일찍 은퇴하는 느낌" — 판 33까지는 전성기 95 스타가 34세에 67까지 떨어졌다.
        // 성장(27세까지)은 그대로, 28세부터 하락만 줄인다
        // 2026-11-15 시뮬(실제 리그 4개 × 15시즌): 전성기 90+ 은퇴 나이 중앙값 35 → 37, 38세 이상 12% → 21%, 33세 이상 종합 80+ 0.2명 → 8.5명, 상위 10명 평균 93.4 → 94.8
        public const int GentlePhysicalDeclinePct = 130;
        private static readonly int[] GentleLateTenths = { -1, -6, -12, -18, -24 };   // 28~29 · 30~31 · 32~33 · 34~36 · 37세 이상

        private const int SteepOldAge = 38;
        private const int SteepOldAgeTenths = -28;

        // 규칙 판 42 (2026-11-21): 37세 −2.8 · 38세 −3.2 · 39세 이상 −3.6 (36세까지는 그대로)
        private const int SteeperOldAgeFrom = 37;
        private static readonly int[] SteeperOldAgeTenths = { -28, -32, -36 };   // 37 · 38 · 39세 이상

        internal static int GentleChangeTenths(int age, bool steepOldAge = false, bool steeperOldAge = false)
        {
            if (steeperOldAge && age >= SteeperOldAgeFrom)
                return SteeperOldAgeTenths[Math.Min(age - SteeperOldAgeFrom, SteeperOldAgeTenths.Length - 1)];
            if (steepOldAge && age >= SteepOldAge) return SteepOldAgeTenths;
            if (age <= 27) return BaseChangeTenths(age);
            if (age <= 29) return GentleLateTenths[0];
            if (age <= 31) return GentleLateTenths[1];
            if (age <= 33) return GentleLateTenths[2];
            if (age <= 36) return GentleLateTenths[3];
            return GentleLateTenths[4];
        }

        // 잠재력이 많이 남았을수록 크게 성장 (남은 잠재력 0이면 30%, 10 이상이면 130%), 멘탈 50 기준 ±
        // 판 43 (NPC 성장): 24~25세 +0.6 → +0.8, 26~27세 −0.2 → +0.1. 그 밖의 나이는 그대로
        private const int NpcPrime2425Tenths = 8, NpcPrime2627Tenths = 1;
        internal static int NpcPrimeTenths(int age, int baseTenths) =>
            age >= 24 && age <= 25 ? NpcPrime2425Tenths : age >= 26 && age <= 27 ? NpcPrime2627Tenths : baseTenths;

        private static int GrowthMultiplierPct(Player p, bool npc = false)
        {
            int headroom = Math.Max(0, Math.Min(10, p.Potential - p.Ovr));
            int byPotential = npc ? 40 + headroom * 9 : 30 + headroom * 10;   // 판 43 NPC: 잠재력 근처 최소 40% (여유 10이면 그대로 130%)
            int byMental = 80 + p.Ratings[RatingId.Mental] * 2 / 5;
            return byPotential * byMental / 100;
        }

        private static int DeclineFactorPct(RatingId id)
        {
            if (RatingIds.IsPhysical(id)) return PhysicalDeclinePct;
            switch (id)
            {
                case RatingId.Three:
                case RatingId.MidRange:
                case RatingId.FreeThrow:
                case RatingId.Pass:
                case RatingId.IQ:
                    return SkillDeclinePct;
                default:
                    return 100;
            }
        }

        // 0.1점 → 정수 반올림 (음수도 0에서 먼 쪽으로)
        private static int RoundTenths(int tenths) => tenths >= 0 ? (tenths + 5) / 10 : -((-tenths + 5) / 10);
    }
}
