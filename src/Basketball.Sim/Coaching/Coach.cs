using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Coaching
{
    // 팀 감독 (규칙 판 22). 기조는 감독이 바뀌기 전까지 그대로다 (판 25부터는 로스터와 크게 안 맞으면 감독이 바꾼다).
    // 판 25: 맡은 시즌 수와 부진 연속 기록 (경질 판단용)
    public sealed class Coach
    {
        public Coach(int teamId, string firstName, string lastName, TacticCardId style, int tenure = 0, int lowSeasons = 0, int missedPlayoffs = 0)
        {
            if (string.IsNullOrWhiteSpace(lastName)) throw new ArgumentException("last name is required", nameof(lastName));
            TeamId = teamId;
            FirstName = firstName ?? string.Empty;
            LastName = lastName;
            Style = style;
            Tenure = tenure;
            LowSeasons = lowSeasons;
            MissedPlayoffs = missedPlayoffs;
        }

        public int Tenure { get; }           // 이 팀에서 마친 시즌 수
        public int LowSeasons { get; }       // 승률 .350 미만 시즌이 몇 번 연속인지
        public int MissedPlayoffs { get; }   // 플레이오프 탈락이 몇 번 연속인지

        public Coach WithStyle(TacticCardId style) => new Coach(TeamId, FirstName, LastName, style, Tenure, LowSeasons, MissedPlayoffs);

        public Coach WithRecord(int tenure, int lowSeasons, int missedPlayoffs) =>
            new Coach(TeamId, FirstName, LastName, Style, tenure, lowSeasons, missedPlayoffs);

        public int TeamId { get; }
        public string FirstName { get; }
        public string LastName { get; }
        public TacticCardId Style { get; }
        public string Name => FirstName.Length == 0 ? LastName : FirstName + " " + LastName;
        public string KoreanName => KoreanNames.Of(Name);
    }

    // 감독 배정: 기조 능력치 2개의 (팀 주전 8명 평균 - 리그 평균)이 큰 팀·카드 쌍부터 차례로 정한다.
    // 한 기조는 MaxTeamsPerStyle 팀까지 (리그 기조가 한쪽으로 몰리지 않게). 난수 없이 로스터만으로 정한다 (이름만 팀 Id로 정한 난수)
    public static class CoachAssignment
    {
        private const int RotationSize = 8;
        private const int StyleSharePermille = 133;   // 한 기조 최대 팀 수 = 리그 팀 수의 13.3% (30팀이면 4팀), 최소 1
        private const ulong NameSalt = 0xC0AC_4A3E;

        public static int MaxTeamsPerStyle(int teamCount) => Math.Max(1, (teamCount * StyleSharePermille + 500) / 1000);   // 반올림

        // 기조로 고를 수 있는 카드: 기조 능력치가 있는 카드 (로테이션 확대 제외)
        internal static IReadOnlyList<TacticCardId> Candidates { get; } = ((TacticCardId[])Enum.GetValues(typeof(TacticCardId)))
            .Where(c => c != TacticCardId.RotationExpansion && TrainingPlan.StyleRatingsFor(c, SeasonRules.Coaches).Count > 0)
            .ToArray();

        public static void Assign(League league)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            var fit = Fits(league);
            int cap = MaxTeamsPerStyle(league.Teams.Count);
            var used = Candidates.ToDictionary(c => c, c => 0);
            var styles = new Dictionary<int, TacticCardId>();
            var pairs = league.Teams.SelectMany(t => Candidates.Select(c => (team: t.Id, card: c, value: fit[t.Id][c])))
                .OrderByDescending(x => x.value).ThenBy(x => x.team).ThenBy(x => x.card);
            foreach (var (team, card, _) in pairs)
            {
                if (styles.ContainsKey(team) || used[card] >= cap) continue;
                styles[team] = card;
                used[card]++;
            }

            var names = new NamePool(league, includeCoaches: false);
            league.SetCoaches(league.Teams.Select(t =>
            {
                var (first, last) = names.Pick(Rng.Derive(NameSalt, (ulong)t.Id));
                return new Coach(t.Id, first, last, styles[t.Id]);
            }).ToList());
        }

        // 판 25: 새 감독 (그때 로스터에 맞는 기조, 다른 팀 감독 기조까지 세어 한 기조 상한을 지킨다. except 기조는 피한다)
        internal static Coach Hire(League league, int teamId, TacticCardId? except, Rng rng)
        {
            TacticCardId style = BestStyle(league, Fits(league), teamId, except) ?? except ?? Candidates[0];
            var (first, last) = new NamePool(league, includeCoaches: true).Pick(rng);
            return new Coach(teamId, first, last, style);
        }

        // 이 팀에 가장 맞는 기조 (다른 팀이 이미 상한만큼 쓰는 기조와 except는 빼고). 없으면 null
        internal static TacticCardId? BestStyle(League league, Dictionary<int, Dictionary<TacticCardId, int>> fits, int teamId, TacticCardId? except)
        {
            int cap = MaxTeamsPerStyle(league.Teams.Count);
            var used = league.Coaches.Where(c => c.TeamId != teamId).GroupBy(c => c.Style).ToDictionary(g => g.Key, g => g.Count());
            foreach (var (card, _) in fits[teamId].OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value)))
            {
                if (card == except) continue;
                if (used.TryGetValue(card, out int n) && n >= cap) continue;
                return card;
            }
            return null;
        }

        // 팀 → 카드 → (팀 주전 8명의 기조 능력치 평균 - 리그 평균), 0.01점 단위
        public static Dictionary<int, Dictionary<TacticCardId, int>> FitsFor(League league) => Fits(league);

        private static Dictionary<int, Dictionary<TacticCardId, int>> Fits(League league)
        {
            var raw = league.Teams.ToDictionary(t => t.Id, t =>
            {
                var rotation = t.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(RotationSize).ToList();
                return Candidates.ToDictionary(c => c, c =>
                {
                    IReadOnlyList<RatingId> ids = TrainingPlan.StyleRatingsFor(c, SeasonRules.Coaches);
                    long sum = rotation.Sum(p => ids.Sum(id => (long)p.Ratings[id]));
                    return (int)(sum * 100 / Math.Max(1, rotation.Count * ids.Count));
                });
            });
            var leagueAvg = Candidates.ToDictionary(c => c, c => (int)(raw.Values.Sum(r => (long)r[c]) / Math.Max(1, raw.Count)));
            return raw.ToDictionary(kv => kv.Key, kv => Candidates.ToDictionary(c => c, c => kv.Value[c] - leagueAvg[c]));
        }

        // 감독 이름: 리그 선수들의 이름과 성을 섞는다 (한글 표기가 있는 단어들이다). 지금 선수와 같은 이름은 피한다
        private sealed class NamePool
        {
            private readonly string[] _first;
            private readonly string[] _last;
            private readonly HashSet<string> _taken;

            // includeCoaches: 지금 감독들의 이름도 피한다 (새 감독을 데려올 때)
            public NamePool(League league, bool includeCoaches)
            {
                var players = league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).ToList();
                _first = players.Select(p => p.FirstName).Where(n => n.Length > 0).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
                _last = players.Select(p => p.LastName).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
                _taken = new HashSet<string>(players.Select(p => p.Name), StringComparer.Ordinal);
                if (includeCoaches) _taken.UnionWith(league.Coaches.Select(c => c.Name));
            }

            public (string first, string last) Pick(Rng rng)
            {
                const int tries = 20;
                (string first, string last) name = (string.Empty, "Coach");
                for (int i = 0; i < tries; i++)
                {
                    name = (_first.Length == 0 ? string.Empty : _first[rng.NextInt(_first.Length)], _last.Length == 0 ? "Coach" : _last[rng.NextInt(_last.Length)]);
                    string full = name.first.Length == 0 ? name.last : name.first + " " + name.last;
                    if (_taken.Add(full)) return name;
                }
                return name;
            }
        }
    }
}
