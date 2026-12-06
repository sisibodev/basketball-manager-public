using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Seasons
{
    public enum NewsKind
    {
        Trade,    // 트레이드 (TeamId ↔ OtherTeamId)
        Signing,  // FA 계약 (다른 팀에서 왔거나 무소속)
        ReSign,   // 원소속 팀과 재계약
        Release,  // 방출
    }

    // 소식에 나온 선수 (그때의 나이·종합으로 남긴다)
    public sealed class NewsPlayer
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Position Position { get; set; }
        public int Age { get; set; }
        public int Ovr { get; set; }              // 표시 종합
        public int FromTeamId { get; set; } = -1;  // 직전 소속 팀 (-1 = 무소속)
    }

    // 리그 이적 소식 한 건. 시즌 중이면 Day = 그 날, 오프시즌이면 FA 시장 라운드 순서
    public sealed class LeagueNewsItem
    {
        public int Day { get; set; }
        public NewsKind Kind { get; set; }
        public int TeamId { get; set; }                 // 받는 팀 (방출이면 내보낸 팀)
        public int OtherTeamId { get; set; } = -1;      // 트레이드 상대 팀
        public List<NewsPlayer> ToTeam { get; set; } = new List<NewsPlayer>();   // TeamId가 받은 선수 (방출이면 내보낸 선수)
        public List<NewsPlayer> ToOther { get; set; } = new List<NewsPlayer>();  // OtherTeamId가 받은 선수
        public int Years { get; set; }
        public long FirstYear { get; set; }
        public bool Big { get; set; }                   // 큰 소식: 종합 78 이상이거나 팀 상위 3명이 움직였다

        public IEnumerable<NewsPlayer> Players => ToTeam.Concat(ToOther);
        public int TopOvr => Players.Select(p => p.Ovr).DefaultIfEmpty(0).Max();
        public bool Involves(int teamId) => teamId >= 0 && (TeamId == teamId || OtherTeamId == teamId || Players.Any(p => p.FromTeamId == teamId));
    }

    // 소식 만들기: 선수가 움직이기 전에 불러야 그때 소속·순위가 남는다
    public static class LeagueNews
    {
        public const int BigOvr = 78;
        public const int BigRank = 3;

        public static LeagueNewsItem Trade(League league, TradeProposal p, int day)
        {
            Team a = league.Teams[p.TeamA], b = league.Teams[p.TeamB];
            var item = new LeagueNewsItem
            {
                Day = day,
                Kind = NewsKind.Trade,
                TeamId = a.Id,
                OtherTeamId = b.Id,
                ToTeam = p.BSends.Select(id => Snap(league.FindPlayer(id)!, b.Id)).ToList(),
                ToOther = p.ASends.Select(id => Snap(league.FindPlayer(id)!, a.Id)).ToList(),
            };
            item.Big = p.ASends.Any(id => IsBig(a, id)) || p.BSends.Any(id => IsBig(b, id));
            // 종합이 더 높은 선수를 받은 팀을 앞에 (제목은 그 팀 기준)
            if (item.ToOther.Select(x => x.Ovr).DefaultIfEmpty(0).Max() > item.ToTeam.Select(x => x.Ovr).DefaultIfEmpty(0).Max()) Swap(item);
            return item;
        }

        // 계약: 선수가 팀에 들어간 뒤에 부른다 (팀 상위 3명인지는 들어간 팀 기준)
        public static LeagueNewsItem Signing(Team team, Player player, int fromTeamId, int years, long firstYear, int day) => new LeagueNewsItem
        {
            Day = day,
            Kind = fromTeamId == team.Id ? NewsKind.ReSign : NewsKind.Signing,
            TeamId = team.Id,
            ToTeam = new List<NewsPlayer> { Snap(player, fromTeamId) },
            Years = years,
            FirstYear = firstYear,
            Big = IsBig(team, player.Id),
        };

        // 방출: 팀에서 빼기 전에 부른다
        public static LeagueNewsItem Release(Team team, Player player, int day) => new LeagueNewsItem
        {
            Day = day,
            Kind = NewsKind.Release,
            TeamId = team.Id,
            ToTeam = new List<NewsPlayer> { Snap(player, team.Id) },
            Big = IsBig(team, player.Id),
        };

        private static NewsPlayer Snap(Player p, int fromTeamId) => new NewsPlayer
        {
            Id = p.Id, Name = p.Name, Position = p.Primary, Age = p.Age, Ovr = p.DisplayOvr, FromTeamId = fromTeamId,
        };

        private static bool IsBig(Team team, int playerId)
        {
            Player? p = team.Roster.FirstOrDefault(x => x.Id == playerId);
            if (p == null) return false;
            if (p.DisplayOvr >= BigOvr) return true;
            int rank = team.Roster.Count(x => x.Ovr > p.Ovr || (x.Ovr == p.Ovr && x.Id < p.Id));
            return rank < BigRank;
        }

        private static void Swap(LeagueNewsItem item)
        {
            (item.TeamId, item.OtherTeamId) = (item.OtherTeamId, item.TeamId);
            (item.ToTeam, item.ToOther) = (item.ToOther, item.ToTeam);
        }
    }
}
