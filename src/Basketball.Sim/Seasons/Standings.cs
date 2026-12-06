using System.Collections.Generic;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    public sealed class TeamRecord
    {
        internal TeamRecord(Team team)
        {
            Team = team;
        }

        public Team Team { get; }
        public int TeamId => Team.Id;
        public int Wins { get; internal set; }
        public int Losses { get; internal set; }
        public int HomeWins { get; internal set; }
        public int HomeLosses { get; internal set; }
        public int ConfWins { get; internal set; }
        public int ConfLosses { get; internal set; }
        public int PointsFor { get; internal set; }
        public int PointsAgainst { get; internal set; }
        public int Streak { get; internal set; } // 양수 = 연승, 음수 = 연패

        public int Games => Wins + Losses;
        public int PointDiff => PointsFor - PointsAgainst;
        public int AwayWins => Wins - HomeWins;
        public int AwayLosses => Losses - HomeLosses;

        // 표시용 승률 (1000분율)
        public int WinPctPermille => Games == 0 ? 0 : Wins * 1000 / Games;
    }

    // 순위 규칙: 승률 → (2팀 동률이면) 상대 전적 → 컨퍼런스 승률 → 득실차 → 팀 Id
    public sealed class Standings
    {
        private readonly TeamRecord[] _records;
        private readonly int[,] _headToHeadWins;

        internal Standings(League league)
        {
            int n = league.Teams.Count;
            _records = new TeamRecord[n];
            _headToHeadWins = new int[n, n];
            foreach (Team team in league.Teams) _records[team.Id] = new TeamRecord(team);
        }

        public TeamRecord Of(int teamId) => _records[teamId];

        public int HeadToHeadWins(int teamId, int opponentId) => _headToHeadWins[teamId, opponentId];

        public IReadOnlyList<TeamRecord> All => _records;

        // 리더와의 승차를 "반 경기" 단위로 돌려준다 (2 = 1경기 차)
        public static int HalfGamesBehind(TeamRecord leader, TeamRecord record) =>
            (leader.Wins - record.Wins) + (record.Losses - leader.Losses);

        public IReadOnlyList<TeamRecord> Ranked(Conference? conference = null)
        {
            var list = new List<TeamRecord>(_records.Length);
            foreach (TeamRecord r in _records)
            {
                if (conference == null || r.Team.Identity.Conference == conference) list.Add(r);
            }

            list.Sort(Compare);
            ApplyHeadToHead(list);
            return list;
        }

        internal void Record(int homeId, int awayId, int homePoints, int awayPoints)
        {
            bool homeWon = homePoints > awayPoints;
            int winner = homeWon ? homeId : awayId;
            bool sameConference = _records[homeId].Team.Identity.Conference == _records[awayId].Team.Identity.Conference;

            Apply(_records[homeId], homeWon, true, sameConference, homePoints, awayPoints);
            Apply(_records[awayId], !homeWon, false, sameConference, awayPoints, homePoints);
            _headToHeadWins[winner, winner == homeId ? awayId : homeId]++;
        }

        private static void Apply(TeamRecord r, bool won, bool home, bool sameConference, int pointsFor, int pointsAgainst)
        {
            if (won) r.Wins++;
            else r.Losses++;
            if (home && won) r.HomeWins++;
            if (home && !won) r.HomeLosses++;
            if (sameConference && won) r.ConfWins++;
            if (sameConference && !won) r.ConfLosses++;
            r.PointsFor += pointsFor;
            r.PointsAgainst += pointsAgainst;
            r.Streak = won ? (r.Streak > 0 ? r.Streak + 1 : 1) : (r.Streak < 0 ? r.Streak - 1 : -1);
        }

        private static int Compare(TeamRecord a, TeamRecord b)
        {
            int c = ComparePct(b.Wins, b.Games, a.Wins, a.Games);
            if (c != 0) return c;
            c = ComparePct(b.ConfWins, b.ConfWins + b.ConfLosses, a.ConfWins, a.ConfWins + a.ConfLosses);
            if (c != 0) return c;
            c = b.PointDiff.CompareTo(a.PointDiff);
            return c != 0 ? c : a.TeamId.CompareTo(b.TeamId);
        }

        // 승률을 백만분율 정수로 비교한다 (부동소수 없이). 경기 수가 164 이하라 서로 다른 승률이 같아질 일이 없다.
        // 0경기는 승률 0으로 본다 (교차곱은 0경기를 모든 팀과 같다고 판정해 쓰지 않는다)
        private static int ComparePct(int winsA, int gamesA, int winsB, int gamesB) =>
            ScaledPct(winsA, gamesA).CompareTo(ScaledPct(winsB, gamesB));

        private static long ScaledPct(int wins, int games) => games == 0 ? 0 : (long)wins * 1_000_000 / games;

        // 정확히 2팀이 같은 승률이면 상대 전적으로 순서를 정한다 (3팀 이상 동률은 위 규칙 유지)
        private void ApplyHeadToHead(List<TeamRecord> list)
        {
            int i = 0;
            while (i < list.Count)
            {
                int j = i + 1;
                while (j < list.Count && ComparePct(list[i].Wins, list[i].Games, list[j].Wins, list[j].Games) == 0) j++;
                if (j - i == 2)
                {
                    TeamRecord a = list[i];
                    TeamRecord b = list[i + 1];
                    if (_headToHeadWins[b.TeamId, a.TeamId] > _headToHeadWins[a.TeamId, b.TeamId])
                    {
                        list[i] = b;
                        list[i + 1] = a;
                    }
                }
                i = j;
            }
        }
    }
}
