using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 올스타 한 명: 그 시점 선수와 시즌 기록, 뽑힌 점수
    public sealed class AllStarPick
    {
        internal AllStarPick(Player player, PlayerSeasonLine line, int teamId, int score)
        {
            Player = player;
            Line = line;
            TeamId = teamId;
            Score = score;
        }

        public Player Player { get; }
        public PlayerSeasonLine Line { get; }
        public int TeamId { get; }   // 뽑힐 때 소속 팀
        public int Score { get; }
    }

    // 한 컨퍼런스 올스타: 선발 5 + 후보 7 (포지션은 보지 않는다, 2026 NBA와 같다)
    public sealed class AllStarTeam
    {
        internal AllStarTeam(Conference conference, IReadOnlyList<AllStarPick> picks)
        {
            Conference = conference;
            Picks = picks;
        }

        public Conference Conference { get; }
        public IReadOnlyList<AllStarPick> Picks { get; }   // 점수 순 (앞 Starters명이 선발)
        public IEnumerable<AllStarPick> Starters => Picks.Take(AllStarGame.Starters);
        public IEnumerable<AllStarPick> Reserves => Picks.Skip(AllStarGame.Starters);
    }

    public sealed class AllStarSelection
    {
        internal AllStarSelection(AllStarTeam east, AllStarTeam west)
        {
            East = east;
            West = west;
        }

        public AllStarTeam East { get; }
        public AllStarTeam West { get; }
        public IEnumerable<AllStarPick> All => East.Picks.Concat(West.Picks);
        public bool Contains(int playerId) => All.Any(p => p.Player.Id == playerId);
        public bool IsStarter(int playerId) => East.Starters.Concat(West.Starters).Any(p => p.Player.Id == playerId);
    }

    // NBA 올스타전 (2026-11-16 사용자: 동부 vs 서부 한 경기). 시즌 중간 겨울 휴식기 가운데 날에 그때까지의 정규 시즌 기록으로 뽑는다.
    // 경기는 순위 · 시즌 기록 · 컨디션 · 부상에 들어가지 않고, 시즌 경기와 다른 seed를 써서 정규 시즌 결과를 바꾸지 않는다 (규칙 판을 올리지 않는다)
    public static class AllStarGame
    {
        public const int Starters = 5, Reserves = 7, PerConference = Starters + Reserves;
        public const int MinGamesPct = 50;          // 팀 경기의 절반 이상 뛴 선수 먼저 (모자라면 경기 수 조건 없이 채운다)
        public const int EastTeamId = 1000, WestTeamId = 1001;   // 리그 팀과 겹치지 않는 Id (리그 팀 Id는 0부터)
        private const ulong GameSalt = 1UL << 41;

        // 올스타전이 열리는 날 (휴식기 가운데). 휴식기가 없는 시즌은 -1
        public static int Day(Season season)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            return season.Options.HasWinterBreak ? season.WinterBreakStart + SeasonOptions.WinterBreakDays / 2 : -1;
        }

        // 지금까지의 정규 시즌 기록으로 뽑는다: 경기당 활약 + 팀 승률 (MVP와 같은 식), 부상 중인 선수는 뺀다. 컨퍼런스마다 5명이 안 되면 null
        public static AllStarSelection? Select(Season season)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            AllStarTeam? east = Pick(season, Conference.East), west = Pick(season, Conference.West);
            return east == null || west == null ? null : new AllStarSelection(east, west);
        }

        private static AllStarTeam? Pick(Season season, Conference conference)
        {
            List<AllStarPick> picks = Ranked(season, conference).Take(PerConference).ToList();
            if (picks.Count < Positions.Count) return null;
            return new AllStarTeam(conference, picks.OrderByDescending(p => p.Score).ThenBy(p => p.Player.Id).ToList());
        }

        // 그 선수가 자기 컨퍼런스 후보 중 몇 번째인가 (1부터. 후보가 아니면 null). 못 뽑혔을 때 "동부 15번째" 표시용
        public static (Conference conference, int rank)? RankOf(Season season, int playerId)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            Team? team = season.League.TeamOf(playerId);
            if (team == null) return null;
            int i = Ranked(season, team.Identity.Conference).FindIndex(p => p.Player.Id == playerId);
            return i < 0 ? ((Conference, int)?)null : (team.Identity.Conference, i + 1);
        }

        // 뽑는 순서: 팀 경기의 절반 이상 뛴 선수 먼저, 그 안에서 점수 순
        private static List<AllStarPick> Ranked(Season season, Conference conference)
        {
            var candidates = new List<(AllStarPick pick, bool enough)>();
            foreach (PlayerSeasonLine l in season.RegularSeasonStats.All)
            {
                if (l.Games == 0) continue;
                Player p = season.League.FindPlayer(l.Player.Id) ?? l.Player;
                Team? team = season.League.TeamOf(p.Id);
                if (team == null || team.Identity.Conference != conference) continue;   // 지금 소속 팀 기준 (트레이드된 선수는 새 팀 컨퍼런스)
                if (season.InjuryGamesRemaining(p.Id) > 0) continue;
                TeamRecord record = season.Standings.Of(team.Id);
                int score = SeasonAwards.Impact(l) + (record.WinPctPermille - 500) / 6;
                bool enough = l.Games * 100 >= MinGamesPct * Math.Max(1, record.Games);
                candidates.Add((new AllStarPick(p, l, team.Id, score), enough));
            }
            return candidates
                .OrderByDescending(c => c.enough).ThenByDescending(c => c.pick.Score).ThenBy(c => c.pick.Player.Id)
                .Select(c => c.pick).ToList();
        }

        // 저장해 둔 Id(뽑힌 순서)로 다시 만든다 (불러오기). 리그에 없는 선수는 뺀다
        internal static AllStarTeam? Rebuild(Season season, Conference conference, IReadOnlyList<int> ids)
        {
            var picks = new List<AllStarPick>();
            foreach (int id in ids)
            {
                Player? p = season.League.FindPlayer(id);
                PlayerSeasonLine? line = season.RegularSeasonStats.Find(id);
                if (p == null || line == null) continue;
                int teamId = season.League.TeamOf(id)?.Id ?? line.TeamId;
                picks.Add(new AllStarPick(p, line, teamId, 0));
            }
            return picks.Count < Positions.Count ? null : new AllStarTeam(conference, picks);
        }

        // 올해 개최 팀 (2026-11-16 사용자: 커리어를 만들 때의 시드로 팀 순서를 섞어 해마다 차례로 개최).
        // 한 바퀴(팀 수만큼의 시즌) 안에서는 겹치지 않고, 커리어마다 순서가 다르다. 한 바퀴를 다 돌면 같은 순서로 다시 돈다
        public static int HostTeamId(Generation.League league, ulong careerSeed, int seasonNumber)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            int[] order = league.Teams.Select(t => t.Id).OrderBy(id => id).ToArray();
            if (order.Length == 0) return -1;
            Rng rng = Rng.Derive(careerSeed, HostSalt);
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order[Math.Max(0, seasonNumber - 1) % order.Length];
        }

        private const ulong HostSalt = (1UL << 41) + (1UL << 20);

        public static TeamIdentity Identity(Conference conference) => conference == Conference.East
            ? new TeamIdentity("EAST", "East", "All-Stars", Conference.East, "동부", "올스타", "#1D428A", "#FFFFFF")
            : new TeamIdentity("WEST", "West", "All-Stars", Conference.West, "서부", "올스타", "#C8102E", "#FFFFFF");

        // 올스타전 한 경기: 동부가 홈. 지금 시즌 규칙 그대로, 부상 없음, 컨디션 100%. 순위 · 시즌 기록에 들어가지 않는다
        public static GameResult Play(Season season, AllStarSelection selection)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            if (selection == null) throw new ArgumentNullException(nameof(selection));
            var east = new Team(EastTeamId, Identity(Conference.East), selection.East.Picks.Select(p => p.Player).ToList());
            var west = new Team(WestTeamId, Identity(Conference.West), selection.West.Picks.Select(p => p.Player).ToList());
            ulong seed = Rng.Derive(season.Seed, GameSalt + (ulong)season.League.SeasonNumber).NextUInt32();
            GameSetup setup = season.ExhibitionSetup(east, west, seed, SlotOrder(selection.East.Starters), SlotOrder(selection.West.Starters));
            return season.RunExhibition(setup);
        }

        // 선발 5명을 PG·SG·SF·PF·C 자리에 포지션이 가장 잘 맞게 놓는다 (점수 순 그대로 넣으면 센터가 PG 자리에 서서
        // 경기 시작 데드볼에 바로 교체된다, 2026-11-16). 같은 합이면 점수 순이 앞인 배치
        internal static List<int> SlotOrder(IEnumerable<AllStarPick> starters)
        {
            List<Player> players = starters.Select(p => p.Player).ToList();
            int[]? best = null;
            int bestCost = int.MaxValue;
            foreach (int[] order in Permutations(players.Count))
            {
                int cost = 0;
                for (int slot = 0; slot < order.Length; slot++) cost += StartingLineup.Distance(players[order[slot]], slot);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = order;
                }
            }
            return best == null ? new List<int>() : best.Select(i => players[i].Id).ToList();
        }

        private static IEnumerable<int[]> Permutations(int n)
        {
            if (n == 0)
            {
                yield return Array.Empty<int>();
                yield break;
            }
            foreach (int[] rest in Permutations(n - 1))
            {
                for (int at = rest.Length; at >= 0; at--)
                {
                    var next = new int[n];
                    for (int i = 0, j = 0; i < n; i++) next[i] = i == at ? n - 1 : rest[j++];
                    yield return next;
                }
            }
        }
    }
}
