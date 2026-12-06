using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // 시작 연도 실제 리그의 오프시즌 끝: 다음 시즌의 실제 팀 목록(그 해 시즌 팩)에 맞춘다 (2026-11-15).
    // - 같은 구단(Franchise)의 이름·연고·컨퍼런스가 바뀌었으면 이름만 바꾼다 (2001 밴쿠버 → 멤피스, 2008 시애틀 → 오클라호마시티 …)
    // - 리그에 없는 구단은 확장팀으로 들어온다 (1995 토론토·밴쿠버, 2004 샬럿 밥캐츠). 확장 드래프트: 기존 팀은 OVR 상위 8명을 보호하고,
    //   한 팀에서 최대 한 명만 데려간다 (1995 실제 규칙). 그 뒤 모자라는 인원은 로스터 보충(RosterCuts)으로 채운다
    public enum TeamChangeKind
    {
        Joined,    // 확장팀으로 들어왔다
        Renamed,   // 연고 이전·이름 변경
    }

    // 시즌 시작 알림용 팀 변화 한 줄 (League.TeamChanges, 세이브에 남는다). 이름은 한글 전체 이름
    public sealed class TeamChange
    {
        public int SeasonNumber { get; set; }   // 이 변화로 시작한 시즌
        public TeamChangeKind Kind { get; set; }
        public int TeamId { get; set; }
        public string OldName { get; set; } = "";   // Joined는 비어 있다
        public string NewName { get; set; } = "";
    }

    internal static class HistoryTransitions
    {
        public const int Protected = 8;
        public const int ExpansionPicks = 12;

        // 바뀐 팀 Id (이름이 바뀐 팀 + 새로 들어온 팀)
        public static IReadOnlyList<int> Apply(League league, int myPlayerId, List<string> news)
        {
            DataPack? next = league.History?.SeasonPack(league.CurrentYear);
            if (next == null) return Array.Empty<int>();
            var changed = new List<int>();
            var added = new List<TeamIdentity>();
            foreach (TeamIdentity id in next.Teams)
            {
                Team? team = league.Teams.FirstOrDefault(t => t.Identity.Franchise == id.Franchise);
                if (team == null)
                {
                    added.Add(id);
                    continue;
                }
                if (Same(team.Identity, id)) continue;
                news.Add($"{team.Identity.FullName} become the {id.FullName}");
                league.TeamChanges.Add(new TeamChange
                {
                    SeasonNumber = league.SeasonNumber, Kind = TeamChangeKind.Renamed, TeamId = team.Id,
                    OldName = team.Identity.KoreanName, NewName = id.KoreanName,
                });
                team.Rebrand(id);
                changed.Add(team.Id);
            }
            if (added.Count > 0) changed.AddRange(Expand(league, added, myPlayerId, news));
            return changed;
        }

        private static bool Same(TeamIdentity a, TeamIdentity b) =>
            a.Abbr == b.Abbr && a.City == b.City && a.Nickname == b.Nickname && a.Conference == b.Conference
            && a.CityKo == b.CityKo && a.NicknameKo == b.NicknameKo && a.PrimaryColor == b.PrimaryColor && a.SecondaryColor == b.SecondaryColor;

        private static List<int> Expand(League league, List<TeamIdentity> added, int myPlayerId, List<string> news)
        {
            int existing = league.Teams.Count;
            var pools = league.Teams.ToDictionary(t => t.Id, t => t.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id)
                .Skip(Protected).Where(p => p.Id != myPlayerId).ToList());
            var rosters = added.Select(_ => new List<(Player player, int from)>()).ToList();
            var lost = new HashSet<int>();
            for (int round = 0; round < ExpansionPicks; round++)
            {
                for (int k = 0; k < added.Count; k++)
                {
                    // 아직 선수를 내주지 않은 팀의 보호 밖 선수 중 가장 좋은 선수
                    var best = pools.Where(kv => !lost.Contains(kv.Key) && kv.Value.Count > 0)
                        .Select(kv => (player: kv.Value[0], from: kv.Key))
                        .OrderByDescending(x => x.player.Ovr).ThenBy(x => x.player.Id).FirstOrDefault();
                    if (best.player == null) break;
                    lost.Add(best.from);
                    rosters[k].Add(best);
                }
            }
            var ids = new List<int>();
            for (int k = 0; k < added.Count; k++)
            {
                foreach ((Player p, int from) in rosters[k]) league.Teams[from].Remove(p.Id);
                List<Player> roster = rosters[k].Select(x => x.player).ToList();
                // 팀은 최소 5명이 있어야 만들 수 있다 (보호 선수가 많아 모자라면 FA에서)
                foreach (Player fa in league.FreeAgents.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(Math.Max(0, Positions.Count - roster.Count)).ToList())
                {
                    roster.Add(league.RemoveFreeAgent(fa.Id));
                }
                var team = new Team(existing + k, added[k], roster);
                league.AddTeam(team);
                if (league.Coaches.Count == team.Id)
                {
                    var coaches = league.Coaches.ToList();
                    coaches.Add(Coaching.CoachAssignment.Hire(league, team.Id, null, Rng.Derive((ulong)league.CurrentYear, (ulong)team.Id)));
                    league.SetCoaches(coaches);
                }
                news.Add($"Expansion: the {added[k].FullName} join the league with {roster.Count} players");
                league.TeamChanges.Add(new TeamChange { SeasonNumber = league.SeasonNumber, Kind = TeamChangeKind.Joined, TeamId = team.Id, NewName = added[k].KoreanName });
                ids.Add(team.Id);
            }
            return ids;
        }
    }
}
