using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Offseasons
{
    public sealed class DraftPick
    {
        internal DraftPick(int number, int round, int teamId)
        {
            Number = number;
            Round = round;
            TeamId = teamId;
        }

        public int Number { get; }  // 전체 순번 (1부터)
        public int Round { get; }
        public int TeamId { get; }
        public int? PlayerId { get; internal set; }
    }

    public sealed class DraftBoard
    {
        private readonly List<Player> _available;

        internal DraftBoard(IReadOnlyList<DraftPick> picks, List<Player> prospects, IReadOnlyDictionary<int, int>? realPicks = null)
        {
            Picks = picks;
            _available = prospects;
            RealPicks = realPicks ?? new Dictionary<int, int>();
        }

        // 시작 연도 실제 리그의 실제 신인: id → 실제 지명 순번. 비어 있으면 생성 신인 드래프트
        internal IReadOnlyDictionary<int, int> RealPicks { get; }
        public bool FollowsRealOrder => RealPicks.Count > 0;

        public IReadOnlyList<DraftPick> Picks { get; }

        // 아직 안 뽑힌 신인 (스냅샷, 생성 순서 = 대략 기대치 순)
        public IReadOnlyList<Player> Available => _available.ToArray();
        public int CurrentIndex { get; private set; }
        public DraftPick? Current => CurrentIndex < Picks.Count ? Picks[CurrentIndex] : null;
        public bool IsComplete => CurrentIndex >= Picks.Count || _available.Count == 0;

        internal Player Take(int playerId)
        {
            int i = _available.FindIndex(p => p.Id == playerId);
            if (i < 0) throw new ArgumentException($"player {playerId} is not available in this draft");
            Player p = _available[i];
            _available.RemoveAt(i);
            Picks[CurrentIndex].PlayerId = p.Id;
            CurrentIndex++;
            return p;
        }

        internal List<Player> TakeUndrafted()
        {
            var rest = new List<Player>(_available);
            _available.Clear();
            return rest;
        }
    }

    internal static class DraftEngine
    {
        private const int NeedBonusPct = 15;   // 그 포지션이 2명 미만인 팀은 해당 포지션 신인을 15% 높게 본다
        private const int NeedThreshold = 2;

        // 지명 순서: 플레이오프 탈락 팀 로터리(상위 LotteryPicks개 추첨) → 나머지 탈락 팀 성적 역순 → 진출 팀 성적 역순.
        // 2라운드부터는 전체 성적 역순
        public static List<DraftPick> BuildOrder(Season season, LeagueRules r, Rng rng, List<string> news)
        {
            IReadOnlyList<TeamRecord> worstFirst = season.Standings.Ranked().Reverse().ToList();
            var playoffTeams = new HashSet<int>();
            if (season.Playoffs != null)
            {
                foreach (PlayoffSeries s in season.Playoffs.Rounds[0])
                {
                    playoffTeams.Add(s.HighId);
                    playoffTeams.Add(s.LowId);
                }
            }

            var lottery = worstFirst.Where(t => !playoffTeams.Contains(t.TeamId)).Select(t => t.TeamId).ToList();
            var others = worstFirst.Where(t => playoffTeams.Contains(t.TeamId)).Select(t => t.TeamId).ToList();
            List<int> firstRound = DrawLottery(lottery, r, rng, season.League, news);
            firstRound.AddRange(others);

            var picks = new List<DraftPick>();
            for (int round = 1; round <= r.DraftRounds; round++)
            {
                IEnumerable<int> order = round == 1 ? firstRound : worstFirst.Select(t => t.TeamId);
                foreach (int teamId in order) picks.Add(new DraftPick(picks.Count + 1, round, teamId));
            }
            return picks;
        }

        private static List<int> DrawLottery(List<int> worstFirst, LeagueRules r, Rng rng, League league, List<string> news)
        {
            var remaining = new List<int>(worstFirst);
            var odds = new List<long>();
            for (int i = 0; i < remaining.Count; i++)
            {
                odds.Add(r.LotteryOddsPerMille[Math.Min(i, r.LotteryOddsPerMille.Count - 1)]);
            }

            var result = new List<int>();
            int draws = Math.Min(r.LotteryPicks, remaining.Count);
            for (int pick = 0; pick < draws; pick++)
            {
                int i = rng.PickWeighted(odds.ToArray());
                int teamId = remaining[i];
                int seed = worstFirst.IndexOf(teamId) + 1;
                news.Add($"Lottery: pick #{pick + 1} goes to {league.Teams[teamId].Identity.Abbr} (worst-record rank {seed})");
                result.Add(teamId);
                remaining.RemoveAt(i);
                odds.RemoveAt(i);
            }
            result.AddRange(remaining);
            return result;
        }

        // 구 시즌 실제 신인 (사용자 결정 2026-11-16: 실제 순번 존중): 남은 실제 신인 중 실제 순번이 가장 빠른 선수.
        // 환생·생성 신인은 기대치가 그 선수보다 높을 때만 먼저 뽑힌다 (전설 환생이 2라운드 밖으로 밀리지 않게)
        public static int RealOrderChoice(DraftBoard board)
        {
            IReadOnlyList<Player> available = board.Available;
            Player? real = available.Where(p => board.RealPicks.ContainsKey(p.Id)).OrderBy(p => board.RealPicks[p.Id]).FirstOrDefault();
            Player? other = available.Where(p => !board.RealPicks.ContainsKey(p.Id)).OrderByDescending(Expected).FirstOrDefault();
            if (real == null) return other!.Id;
            return other != null && Expected(other) > Expected(real) ? other.Id : real.Id;
        }

        private static int Expected(Player p) => (p.Ovr + 2 * p.Potential) / 3;

        // AI 지명: 현재 실력과 잠재력(2배 가중)을 섞은 기대치 + 포지션 필요.
        // fit이 있으면 (판 24) 포지션 2명 미만 +15% 대신 팀 적합도를 곱한다
        public static int AiChoice(Team team, DraftBoard board, TeamFitContext? fit = null)
        {
            Player best = board.Available[0];
            long bestScore = long.MinValue;
            foreach (Player p in board.Available)
            {
                long score = TradeValue.Talent((p.Ovr + 2 * p.Potential) / 3);
                if (fit != null)
                {
                    score = fit.Apply(team, p, score);
                }
                else
                {
                    int atPosition = team.Roster.Count(x => x.Primary == p.Primary);
                    if (atPosition < NeedThreshold) score = score * (100 + NeedBonusPct) / 100;
                }
                if (score > bestScore)
                {
                    best = p;
                    bestScore = score;
                }
            }
            return best.Id;
        }

        // 지명 확정: 로스터에 넣고 루키 계약 (1라운드 = 루키 스케일 + 팀 옵션, 이후 = 최소 연봉). 지명한 순번과 선수를 돌려준다
        public static (DraftPick pick, Player player) MakePick(League league, DraftBoard board, int playerId, List<string> news)
        {
            DraftPick pick = board.Current ?? throw new InvalidOperationException("the draft is over");
            LeagueRules r = league.Rules!;
            Player p = board.Take(playerId);
            Team team = league.Teams[pick.TeamId];
            team.Add(p);

            Contract contract = pick.Round == 1 && pick.Number <= r.RookieScale.Count
                ? Contract.WithRaises(r.RookieScale[pick.Number - 1], r.RookieYears, r.RookieRaiseBp, ContractKind.Rookie, ContractOption.Team)
                : Contract.WithRaises(CapMath.MinSalary(r, 0), r.SecondRoundYears, 0, ContractKind.Minimum);
            league.Contracts.Set(p.Id, contract, 0);
            news.Add($"Draft #{pick.Number}: {team.Identity.Abbr} selects {p.Name} ({p.PositionLabel}, {p.Age}, OVR {p.DisplayOvr}/POT {p.DisplayPotential})");
            return (pick, p);
        }
    }
}
