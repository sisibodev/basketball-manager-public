using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // 드래프트 신인과 로스터 보충용 선수 생성. 이름은 데이터 팩에서, Id는 리그에서 이어서 발급한다
    internal static class DraftClass
    {
        private const int TopQualityAdjust = 3;   // 1순위급 신인의 능력치 보정 (리그 평균 주전보다 조금 낮게 출발)
        private const int QualitySpread = 16;     // 1순위와 꼴찌 신인의 보정 차이
        private const int QualityNoise = 3;
        private const int MaxNameRetries = 20;

        // 나이별 비율: 19세 40%, 20세 25%, 21세 20%, 22세 15%
        private static readonly int[] AgeCumulativeBp = { 4000, 6500, 8500, 10000 };

        public static List<Player> Generate(League league, DataPack names, Rng rng, int count)
        {
            var used = ExistingNames(league);
            var prospects = new List<Player>(count);
            for (int k = 0; k < count; k++)
            {
                int age = 19 + PickAgeIndex(rng);
                int adjust = TopQualityAdjust - k * QualitySpread / Math.Max(1, count) + rng.NextInclusive(-QualityNoise, QualityNoise);
                // 상위 10% 신인은 주특기가 주전급(84)으로 나온다
                Player raw = Create(league, names, rng, used, age, adjust, k < count / 10 ? Data.PlayerTier.Starter : Data.PlayerTier.Bench);

                // 잠재력: 어릴수록 크게 남는다. 상위 신인은 조금 더
                int years = 25 - age;
                int headroom = years + rng.NextInclusive(0, years * 2) + (k < count / 12 ? 4 : 0);
                prospects.Add(raw.Developed(raw.Age, raw.Ratings, Math.Min(RatingIds.Max, raw.Ovr + headroom)));
            }
            return prospects;
        }

        // 로스터 13명을 못 채울 때 쓰는 최소 연봉급 베테랑
        public static Player Filler(League league, DataPack names, Rng rng)
        {
            int age = rng.NextInclusive(25, 31);
            return Create(league, names, rng, ExistingNames(league), age, -2);
        }

        private static Player Create(League league, DataPack names, Rng rng, HashSet<string> used, int age, int adjust,
            Data.PlayerTier tier = Data.PlayerTier.Bench)
        {
            Position pos = Positions.All[rng.NextInt(Positions.Count)];
            PickName(names, rng, used, out string first, out string last);
            return PlayerFactory.Create(rng, league.AllocatePlayerId(), first, last, pos, null,
                tier, age, null, Array.Empty<RatingId>(), Array.Empty<RatingId>(), adjust, specialty: true);
        }

        private static int PickAgeIndex(Rng rng)
        {
            int roll = rng.NextInt(Bp.Scale);
            for (int i = 0; i < AgeCumulativeBp.Length; i++)
            {
                if (roll < AgeCumulativeBp[i]) return i;
            }
            return AgeCumulativeBp.Length - 1;
        }

        private static void PickName(DataPack names, Rng rng, HashSet<string> used, out string first, out string last)
        {
            for (int attempt = 0; ; attempt++)
            {
                first = names.FirstNames[rng.NextInt(names.FirstNames.Count)];
                last = names.LastNames[rng.NextInt(names.LastNames.Count)];
                if (used.Add(first + " " + last) || attempt >= MaxNameRetries) return;
            }
        }

        private static HashSet<string> ExistingNames(League league)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (Team t in league.Teams)
            {
                foreach (Player p in t.Roster) set.Add(p.Name);
            }
            foreach (Player p in league.FreeAgents) set.Add(p.Name);
            return set;
        }
    }
}
