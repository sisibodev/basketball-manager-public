using System;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 선수 사기 (0~100, 50 = 보통). 따로 저장하지 않고 시즌 기록에서 구한다:
    // 기대 출전 시간(이번 시즌 리그에서 같은 팀 내 OVR 순위 선수들의 평균) 대비 실제 출전 시간 + 팀 성적.
    // 시즌이 끝나면 FA 재계약에 반영된다 (사기가 높으면 원소속 팀을 더 쳐주고, 낮으면 떠나려 한다)
    public static class Morale
    {
        public const int Neutral = 50;
        private const int RolePointsPerMinute = 2;
        private const int RoleFloor = -30;
        private const int RoleCeiling = 20;
        private const int WinPermillePerPoint = 20;   // 승률 .500에서 0.020마다 ±1 (최대 ±25)
        private const int LoyaltyPerPointBp = 20;     // 원소속 팀 가산: 사기 1점당 0.2%
        private const int LoyaltyZeroMorale = 25;     // 사기 25에서 가산 0, 그보다 낮으면 감점 (보통 50이면 +5%)

        private const int DsPerMinute = 600;

        public static int Of(Season season, int playerId)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            Team? team = season.League.TeamOf(playerId);
            if (team == null) return Neutral;
            TeamRecord record = season.Standings.Of(team.Id);
            if (record.Games == 0) return Neutral;

            int win = (record.WinPctPermille - 500) / WinPermillePerPoint;
            PlayerSeasonLine? line = season.RegularSeasonStats.Find(playerId);
            int role = 0;
            if (line != null && line.Games > 0)
            {
                int diffMinutes = (line.TimeDs / line.Games - ExpectedDsPerGame(season, RankOf(team, playerId))) / DsPerMinute;
                role = Math.Max(RoleFloor, Math.Min(RoleCeiling, diffMinutes * RolePointsPerMinute));
            }
            return Math.Max(0, Math.Min(100, Neutral + role + win));
        }

        // FA에서 원소속 팀 제안을 몇 bp 더(덜) 쳐주는지
        public static int LoyaltyBonusBp(int morale) => (morale - LoyaltyZeroMorale) * LoyaltyPerPointBp;

        // 리그 전체에서 팀 내 OVR 순위가 rank인 선수들의 경기당 평균 출전 시간 (0.1초 단위, 경기에 나온 선수만)
        public static int ExpectedDsPerGame(Season season, int rank)
        {
            long sum = 0;
            int count = 0;
            foreach (Team t in season.League.Teams)
            {
                foreach (Player p in t.Roster)
                {
                    if (RankOf(t, p.Id) != rank) continue;
                    PlayerSeasonLine? line = season.RegularSeasonStats.Find(p.Id);
                    if (line == null || line.Games == 0) continue;
                    sum += line.TimeDs / line.Games;
                    count++;
                }
            }
            return count == 0 ? 0 : (int)(sum / count);
        }

        private static int RankOf(Team team, int playerId)
        {
            int ovr = 0;
            foreach (Player p in team.Roster)
            {
                if (p.Id == playerId) ovr = p.Ovr;
            }
            int rank = 0;
            foreach (Player p in team.Roster)
            {
                if (p.Ovr > ovr || (p.Ovr == ovr && p.Id < playerId)) rank++;
            }
            return rank;
        }
    }
}
