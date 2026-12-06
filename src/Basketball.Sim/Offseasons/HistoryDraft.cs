using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // 시작 연도 실제 리그의 드래프트 (2026-11-15): 그 해 실제 신인을 실제 지명 순번 순으로 내놓는다.
    // 첫 시즌 실력은 실제 첫 시즌 등급, 잠재력은 실제 커리어 최고 시즌 등급의 종합 (사용자 결정: 실제 커리어 기준).
    // 모자라는 자리는 생성 신인으로 채운다. 이미 리그에 같은 이름이 있으면 (환생 등) 건너뛴다
    internal static class HistoryDraft
    {
        private const int PeakAge = 27;

        // realPicks: 실제 신인 id → 실제 지명 순번 (AI가 이 순번대로 뽑는다, 2026-11-16)
        public static List<Player> Prospects(League league, IReadOnlyList<HistoryRookie> real, DataPack names, Rng rng, int count,
            out Dictionary<int, int> realPicks)
        {
            realPicks = new Dictionary<int, int>();
            var existing = new HashSet<string>(league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).Select(p => p.Name), StringComparer.Ordinal);
            var prospects = new List<Player>(count);
            foreach (HistoryRookie r in real.OrderBy(r => r.Pick))
            {
                if (prospects.Count >= count) break;
                if (!existing.Add(r.Name)) continue;
                Player rookie = Create(league, r, rng);
                realPicks[rookie.Id] = r.Pick;
                prospects.Add(rookie);
            }
            if (prospects.Count < count)
            {
                prospects.AddRange(DraftClass.Generate(league, names, rng, count - prospects.Count));
            }
            return prospects;
        }

        private static Player Create(League league, HistoryRookie r, Rng rng)
        {
            Split(r.Name, out string first, out string last);
            int id = league.AllocatePlayerId();
            Player rookie = PlayerFactory.Create(rng, id, first, last, r.Primary, r.Secondary, r.Tier, r.Age, r.HeightCm,
                r.Strengths, Array.Empty<RatingId>(), specialty: true);
            // 전성기 모습을 같은 체형으로 한 번 만들어 그 종합을 잠재력으로 쓴다 (난수는 따로 떼어 신인 능력치와 섞이지 않게)
            Player peak = PlayerFactory.Create(Rng.Derive(rng.NextUInt32(), (ulong)id), id, first, last, r.Primary, r.Secondary, r.PeakTier,
                PeakAge, r.HeightCm, r.Strengths, Array.Empty<RatingId>(), specialty: true);
            int potential = Math.Min(RatingIds.Max, Math.Max(rookie.Ovr, peak.Ovr));
            if (r.Jersey is int n) league.Careers[id] = new CareerPeak { PlayerId = id, FirstSeason = league.SeasonNumber, Jersey = n };
            return rookie.Developed(rookie.Age, rookie.Ratings, potential);
        }

        private static void Split(string name, out string first, out string last)
        {
            int space = name.IndexOf(' ');
            first = space <= 0 ? string.Empty : name.Substring(0, space);
            last = space <= 0 ? name : name.Substring(space + 1);
        }
    }
}
