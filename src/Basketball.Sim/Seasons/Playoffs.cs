using System;
using System.Collections.Generic;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 7전 4선승. 홈 2-2-1-1-1 (상위 시드가 1·2·5·7차전 홈)
    public sealed class PlayoffSeries
    {
        public const int WinsNeeded = 4;
        private static readonly bool[] HighSeedHome = { true, true, false, false, true, false, true };

        internal PlayoffSeries(int round, int pool, int highId, int highSeed, int lowId, int lowSeed)
        {
            Round = round;
            Pool = pool;
            HighId = highId;
            HighSeed = highSeed;
            LowId = lowId;
            LowSeed = lowSeed;
        }

        public int Round { get; }      // 1부터
        public int Pool { get; }       // 0 = 동부(또는 단일 풀), 1 = 서부, -1 = 파이널
        public int HighId { get; }
        public int HighSeed { get; }
        public int LowId { get; }
        public int LowSeed { get; }
        public int HighWins { get; private set; }
        public int LowWins { get; private set; }

        public int GamesPlayed => HighWins + LowWins;
        public bool IsOver => HighWins == WinsNeeded || LowWins == WinsNeeded;
        public int NextHomeId => IsOver
            ? throw new InvalidOperationException("series is over")
            : HighSeedHome[GamesPlayed] ? HighId : LowId;
        public int NextAwayId => NextHomeId == HighId ? LowId : HighId;

        // gameNumber차전(1~7)의 홈 팀 (2-2-1-1-1)
        public int HomeIdOfGame(int gameNumber)
        {
            if (gameNumber < 1 || gameNumber > HighSeedHome.Length) throw new ArgumentOutOfRangeException(nameof(gameNumber), gameNumber, "must be 1-7");
            return HighSeedHome[gameNumber - 1] ? HighId : LowId;
        }

        public const int MaxGames = WinsNeeded * 2 - 1;

        public int WinnerId => IsOver ? (HighWins == WinsNeeded ? HighId : LowId) : throw new InvalidOperationException("series is not over");
        public int WinnerSeed => WinnerId == HighId ? HighSeed : LowSeed;

        internal void RecordWin(int teamId)
        {
            if (IsOver) throw new InvalidOperationException("series is already over");
            if (teamId == HighId) HighWins++;
            else if (teamId == LowId) LowWins++;
            else throw new ArgumentException($"team {teamId} is not in this series", nameof(teamId));
        }
    }

    // 치른 플레이오프 경기 하나 (일정 화면용. 시즌을 다시 진행하면 다시 채워진다)
    public readonly struct PlayoffGame
    {
        public PlayoffGame(int day, int round, int gameNumber, int homeId, int awayId, int homeScore, int awayScore)
        {
            Day = day;
            Round = round;
            GameNumber = gameNumber;
            HomeId = homeId;
            AwayId = awayId;
            HomeScore = homeScore;
            AwayScore = awayScore;
        }

        public int Day { get; }
        public int Round { get; }        // 1부터
        public int GameNumber { get; }   // 시리즈의 몇 차전
        public int HomeId { get; }
        public int AwayId { get; }
        public int HomeScore { get; }
        public int AwayScore { get; }
    }

    // 컨퍼런스별 시드 브래킷 → 컨퍼런스 우승팀끼리 파이널.
    // 한쪽 컨퍼런스 팀이 2팀 미만이면 리그 전체를 한 풀로 시드한다
    public sealed class PlayoffBracket
    {
        private readonly List<List<PlayoffSeries>> _rounds = new List<List<PlayoffSeries>>();
        private readonly List<int> _overallRank; // 팀 Id → 전체 순위 (파이널 홈 코트 판정)

        private PlayoffBracket(List<int> overallRank)
        {
            _overallRank = overallRank;
        }

        public IReadOnlyList<IReadOnlyList<PlayoffSeries>> Rounds => _rounds;
        public IReadOnlyList<PlayoffSeries> CurrentRound => _rounds[_rounds.Count - 1];
        public int? ChampionId { get; private set; }
        public bool IsComplete => ChampionId.HasValue;

        // playIn이 끝났으면 1~6위는 순위 그대로, 7·8번 시드는 플레이인 승자로 채운다
        internal static PlayoffBracket Create(Standings standings, League league, int teamsPerConference, PlayInTournament? playIn = null)
        {
            IReadOnlyList<TeamRecord> overall = standings.Ranked();
            var rank = new List<int>(new int[league.Teams.Count]);
            for (int i = 0; i < overall.Count; i++) rank[overall[i].TeamId] = i;

            var bracket = new PlayoffBracket(rank);
            var pools = new List<List<int>>();
            IReadOnlyList<TeamRecord> east = standings.Ranked(Conference.East);
            IReadOnlyList<TeamRecord> west = standings.Ranked(Conference.West);
            if (playIn != null && playIn.IsComplete)
            {
                for (int p = 0; p < playIn.PoolCount; p++)
                {
                    var pool = new List<int>();
                    for (int seed = 1; seed <= PlayInTournament.PlayoffSize; seed++) pool.Add(playIn.SeedHolder(p, seed));
                    pools.Add(pool);
                }
            }
            else if (east.Count >= 2 && west.Count >= 2)
            {
                // 두 풀의 크기가 같아야 라운드가 맞물린다
                int size = Math.Min(teamsPerConference, PowerOfTwoFloor(Math.Min(east.Count, west.Count)));
                pools.Add(TopIds(east, size));
                pools.Add(TopIds(west, size));
            }
            else
            {
                pools.Add(TopIds(overall, Math.Min(teamsPerConference * 2, PowerOfTwoFloor(overall.Count))));
            }

            var first = new List<PlayoffSeries>();
            for (int p = 0; p < pools.Count; p++)
            {
                int[] order = SeedOrder(pools[p].Count);
                for (int i = 0; i < order.Length; i += 2)
                {
                    int s1 = order[i], s2 = order[i + 1];
                    first.Add(new PlayoffSeries(1, p, pools[p][s1 - 1], s1, pools[p][s2 - 1], s2));
                }
            }
            bracket._rounds.Add(first);
            return bracket;
        }

        // 현재 라운드가 끝났으면 다음 라운드를 만들거나 우승팀을 정한다
        internal void AdvanceIfRoundComplete()
        {
            if (IsComplete) return;
            foreach (PlayoffSeries s in CurrentRound)
            {
                if (!s.IsOver) return;
            }

            List<PlayoffSeries> current = _rounds[_rounds.Count - 1];
            if (current.Count == 1)
            {
                ChampionId = current[0].WinnerId;
                return;
            }

            int round = _rounds.Count + 1;
            var next = new List<PlayoffSeries>();
            bool isFinals = current.Count == 2;
            for (int i = 0; i < current.Count; i += 2)
            {
                next.Add(Pair(round, isFinals ? -1 : current[i].Pool, current[i], current[i + 1], isFinals));
            }
            _rounds.Add(next);
        }

        // 컨퍼런스 안에서는 시드, 파이널은 정규 시즌 전체 성적으로 홈 코트를 정한다
        private PlayoffSeries Pair(int round, int pool, PlayoffSeries a, PlayoffSeries b, bool byRecord)
        {
            bool aHigher = !byRecord && a.WinnerSeed != b.WinnerSeed
                ? a.WinnerSeed < b.WinnerSeed
                : _overallRank[a.WinnerId] < _overallRank[b.WinnerId];
            PlayoffSeries hi = aHigher ? a : b;
            PlayoffSeries lo = aHigher ? b : a;
            return new PlayoffSeries(round, pool, hi.WinnerId, hi.WinnerSeed, lo.WinnerId, lo.WinnerSeed);
        }

        // 표준 브래킷 순서: 2 → [1,2], 4 → [1,4,2,3], 8 → [1,8,4,5,2,7,3,6]
        public static int[] SeedOrder(int teams)
        {
            int[] order = { 1, 2 };
            while (order.Length < teams)
            {
                int size = order.Length * 2;
                var next = new int[size];
                for (int i = 0; i < order.Length; i++)
                {
                    next[i * 2] = order[i];
                    next[i * 2 + 1] = size + 1 - order[i];
                }
                order = next;
            }
            return order;
        }

        private static List<int> TopIds(IReadOnlyList<TeamRecord> ranked, int count)
        {
            var ids = new List<int>(count);
            for (int i = 0; i < count; i++) ids.Add(ranked[i].TeamId);
            return ids;
        }

        private static int PowerOfTwoFloor(int n)
        {
            int p = 1;
            while (p * 2 <= n) p *= 2;
            return p;
        }
    }
}
