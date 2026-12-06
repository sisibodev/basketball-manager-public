using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Model;

namespace Basketball.Sim.Generation
{
    // 포지션 원형 + 등급 보정 + 노이즈로 선수 한 명을 만든다
    public static class PlayerFactory
    {
        private const int MinAge = 19;
        private const int MaxGeneratedAge = 38;
        private const int MeanAge = 26;
        private const int AgeSd = 4;
        private const int PeakGrowthAge = 25;
        private const int GrowthPerYearMax = 3;

        public static Player Create(
            Rng rng,
            int id,
            string firstName,
            string lastName,
            Position primary,
            Position? secondary,
            PlayerTier tier,
            int? age,
            int? heightCm,
            IReadOnlyList<RatingId> strengths,
            IReadOnlyList<RatingId> weaknesses,
            int qualityAdjust = 0,
            bool specialty = false)
        {
            int quality = Archetypes.TierQuality(tier) + qualityAdjust;
            int height = heightCm ?? rng.ApproxNormal(Archetypes.HeightMean(primary), Archetypes.HeightSdCm);
            int heightDev = height - Archetypes.HeightMean(primary);

            var values = new int[RatingIds.Count];
            for (int i = 0; i < RatingIds.Count; i++)
            {
                var rid = (RatingId)i;
                int v = Archetypes.Mean(primary, rid) + rng.ApproxNormal(0, Archetypes.RatingNoiseSd);
                v += IsHalfQuality(rid) ? quality / 2 : quality;
                v += SizeAdjust(rid, heightDev);
                values[i] = v;
            }

            if (specialty)
            {
                // 주특기는 등급별 목표치까지 올린다 (포지션 평균이 낮은 능력치도 특기면 최상위가 된다). 특기가 없으면 포지션에 맞는 하나를 고른다
                IReadOnlyList<RatingId> picks = strengths.Count > 0 ? strengths : new[] { PickSignature(rng, primary) };
                foreach (RatingId skill in picks)
                {
                    int target = Archetypes.SpecialtyTarget(tier) + rng.ApproxNormal(0, Archetypes.SpecialtySd);
                    values[(int)skill] = Math.Max(values[(int)skill] + Archetypes.StrengthBonus, target);
                }
            }
            else ApplyBonus(values, strengths, Archetypes.StrengthBonus);
            ApplyBonus(values, weaknesses, -Archetypes.StrengthBonus);

            int finalAge = age ?? Bp.Clamp(rng.ApproxNormal(MeanAge, AgeSd), MinAge, MaxGeneratedAge);
            int weight = height - 100 + Archetypes.WeightOffset(primary) + rng.ApproxNormal(0, 4);

            var ratings = new Ratings(values);
            int ovr = Ovr.At(ratings, primary);
            int headroom = finalAge < PeakGrowthAge ? rng.NextInclusive(0, (PeakGrowthAge - finalAge) * GrowthPerYearMax) : 0;
            int potential = Math.Min(RatingIds.Max, ovr + headroom);

            return new Player(id, firstName, lastName, finalAge, height, weight, primary, secondary, ratings, potential);
        }

        // 포지션 OVR 가중치에 비례해 주특기 하나를 고른다 (가드는 3점·드리블·패스, 빅맨은 골밑·리바운드·블록이 잘 나온다)
        private static RatingId PickSignature(Rng rng, Position primary)
        {
            int total = 0;
            for (int i = 0; i < RatingIds.Count; i++) total += Ovr.WeightOf(primary, (RatingId)i);
            int roll = rng.NextInt(total);
            for (int i = 0; i < RatingIds.Count; i++)
            {
                roll -= Ovr.WeightOf(primary, (RatingId)i);
                if (roll < 0) return (RatingId)i;
            }
            return RatingId.IQ;
        }

        // 신체·정신 능력치는 등급 보정을 절반만 받는다 (스타도 체력·멘탈은 평범할 수 있게)
        private static bool IsHalfQuality(RatingId id) =>
            RatingIds.IsPhysical(id) || id == RatingId.Clutch || id == RatingId.Mental;

        // 같은 포지션 안에서 키가 크면 리바운드·블록·골밑 수비가 오르고 스피드·드리블이 내려간다
        private static int SizeAdjust(RatingId id, int heightDev)
        {
            switch (id)
            {
                case RatingId.InsideD:
                case RatingId.Block:
                case RatingId.DefReb:
                case RatingId.OffReb:
                    return heightDev / 2;
                case RatingId.Speed:
                case RatingId.Dribble:
                    return -heightDev / 2;
                default:
                    return 0;
            }
        }

        private static void ApplyBonus(int[] values, IReadOnlyList<RatingId> ids, int bonus)
        {
            foreach (RatingId id in ids)
            {
                values[(int)id] += bonus;
            }
        }
    }
}
