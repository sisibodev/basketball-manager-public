using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.PlayerMode
{
    // 은퇴 선수를 어디서 찾았는지: 명예의 전당 · 지난 오프시즌 은퇴 기록 · 이름 장부(이름만 남았다)
    public enum RetiredKind { HallOfFame, Record, NameOnly }

    // 검색에 걸린 은퇴 선수 한 명. PeakOvr는 표시 종합 (0 = 모름), RetiredSeason 0 = 모름 (구단 전설 · 이름 장부)
    public sealed class FoundRetired
    {
        public int PlayerId { get; set; }
        public string KoreanName { get; set; } = "";
        public RetiredKind Kind { get; set; }
        public string LastTeam { get; set; } = "";
        public int RetiredSeason { get; set; }
        public int PeakOvr { get; set; }
        public bool Legend { get; set; }
    }

    // 선수 검색 (작업 목록 73, 2026-11-20 시안 P73): 한글 이름 일부 · 주 포지션 · 표시 종합 하한으로 지금 리그 선수(팀 · FA)를 찾는다.
    // 이름도 조건도 없으면 아무도 찾지 않는다. 은퇴 선수는 이름을 적었을 때만 찾는다 (능력치가 남지 않아 조건을 걸 수 없다)
    public static class PlayerSearch
    {
        public static readonly int[] OvrSteps = { 70, 80, 90 };

        public static bool IsBlank(string? text, Position? position, int minOvr) =>
            string.IsNullOrWhiteSpace(text) && position == null && minOvr <= 0;

        // 종합이 높은 순 (같으면 이름 · Id 순)
        public static IReadOnlyList<Player> Active(League league, string? text, Position? position, int minOvr)
        {
            if (IsBlank(text, position, minOvr)) return Array.Empty<Player>();
            string part = (text ?? "").Trim();
            return league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents)
                .Where(p => position == null || p.Primary == position.Value)
                .Where(p => p.DisplayOvr >= minOvr)
                .Where(p => part.Length == 0 || p.KoreanName.Contains(part, StringComparison.Ordinal))
                .OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.KoreanName, StringComparer.Ordinal).ThenBy(p => p.Id)
                .ToList();
        }

        // 명예의 전당(최고 종합 순) → 지난 오프시즌 은퇴 기록(최고 종합 순) → 이름 장부(이름 순). 같은 선수는 한 번만, 지금 뛰는 선수는 뺀다.
        // lastRetirements는 새 시즌을 시작할 때 채운 지난 오프시즌 은퇴 선수라 은퇴 시즌은 지금 시즌 - 1
        public static IReadOnlyList<FoundRetired> Retired(League league, IEnumerable<RetiredPlayer> lastRetirements, string? text)
        {
            string part = (text ?? "").Trim();
            if (part.Length == 0) return Array.Empty<FoundRetired>();
            bool Match(string name) => name.Contains(part, StringComparison.Ordinal);
            var seen = new HashSet<int>();
            bool Fresh(int id) => league.FindPlayer(id) == null && seen.Add(id);

            var hall = league.HallOfFame.Where(e => Match(e.KoreanName)).OrderByDescending(e => e.PeakOvr).ThenBy(e => e.PlayerId)
                .Where(e => Fresh(e.PlayerId))
                .Select(e => new FoundRetired
                {
                    PlayerId = e.PlayerId, KoreanName = e.KoreanName, Kind = RetiredKind.HallOfFame, LastTeam = e.LastTeam,
                    RetiredSeason = e.RetiredSeason, PeakOvr = Ovr.ShownFromRules(e.PeakOvr), Legend = e.Legend,
                }).ToList();
            var records = lastRetirements.Where(r => Match(KoreanNames.Of(r.Name))).OrderByDescending(r => r.PeakOvr).ThenBy(r => r.PlayerId)
                .Where(r => Fresh(r.PlayerId))
                .Select(r => new FoundRetired
                {
                    PlayerId = r.PlayerId, KoreanName = KoreanNames.Of(r.Name), Kind = RetiredKind.Record, LastTeam = r.LastTeam,
                    RetiredSeason = Math.Max(0, league.SeasonNumber - 1), PeakOvr = r.PeakOvr,
                }).ToList();
            var names = league.FormerNames.Select(kv => (id: kv.Key, name: KoreanNames.Of(kv.Value))).Where(n => Match(n.name))
                .OrderBy(n => n.name, StringComparer.Ordinal).ThenBy(n => n.id)
                .Where(n => Fresh(n.id))
                .Select(n => new FoundRetired { PlayerId = n.id, KoreanName = n.name, Kind = RetiredKind.NameOnly })
                .ToList();
            return hall.Concat(records).Concat(names).ToList();
        }
    }
}
