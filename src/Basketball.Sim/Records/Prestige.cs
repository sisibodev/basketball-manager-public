using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.Records
{
    // 등번호 명성 (2026-11-15). 종합(OVR)이 아니라 업적으로 정한다: 같은 팀에서 선호 번호가 겹치면 명성이 높은 선수가 번호를 지킨다.
    // 사용자 예: 커리가 7번을 달고 이적했는데 그 팀 7번이 OVR이 더 높아도, 커리의 MVP·우승이 많으면 커리가 7번
    public static class Prestige
    {
        public const int Numbers = 100;

        public const int MvpPoints = 100;
        public const int FinalsMvpPoints = 60;
        public const int TitlePoints = 40;
        public const int AwardPoints = 20;
        public const int AllStarPoints = 10;
        public const int SeasonPoints = 3;   // 경력 연차 1년 (업적이 같으면 오래 뛴 선수가 지킨다)

        public static int Of(League? league, Player player)
        {
            int score = player.YearsPro * SeasonPoints;
            if (league == null || !league.Careers.TryGetValue(player.Id, out CareerPeak? c)) return score;
            return score + c.Mvps * MvpPoints + c.FinalsMvps * FinalsMvpPoints + c.Titles * TitlePoints
                + c.Awards * AwardPoints + c.AllStars * AllStarPoints;
        }

        // 선호 번호: 팩의 실제 번호, 없으면 선수 Id로 정한 번호 (늘 같다)
        public static int PreferredJersey(League? league, Player player)
        {
            if (league != null && league.Careers.TryGetValue(player.Id, out CareerPeak? c) && c.Jersey is int n) return n;
            return HashJersey(player.Id);
        }

        public static int HashJersey(int playerId) => (int)((uint)playerId * 2654435761u % Numbers);

        // 한 팀의 등번호: 명성 높은 순으로 선호 번호를 고르고, 이미 쓰인 번호면 다음 빈 번호. 고정 번호(pins)는 먼저 준다
        public static Dictionary<int, int> Assign(League? league, IEnumerable<Player> roster, IReadOnlyDictionary<int, int>? pins = null)
        {
            var result = new Dictionary<int, int>();
            var used = new HashSet<int>();
            List<Player> players = roster.OrderByDescending(p => Of(league, p)).ThenBy(p => p.Id).ToList();
            if (pins != null)
            {
                foreach (Player p in players)
                {
                    if (pins.TryGetValue(p.Id, out int pin) && used.Add(pin)) result[p.Id] = pin;
                }
            }
            foreach (Player p in players)
            {
                if (result.ContainsKey(p.Id)) continue;
                int n = PreferredJersey(league, p);
                while (!used.Add(n)) n = (n + 1) % Numbers;
                result[p.Id] = n;
            }
            return result;
        }
    }
}
