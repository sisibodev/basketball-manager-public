using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 플레이인 경기 종류. 값은 PlayoffGame.GameNumber에 그대로 쓴다 (플레이인은 Round = 0)
    public enum PlayInKind
    {
        SevenEight = 1,   // 7위 vs 8위: 승자 7번 시드, 패자는 결정전으로
        NineTen = 2,      // 9위 vs 10위: 승자 결정전, 패자 탈락
        Final = 3,        // 8번 시드 결정전: 7·8위전 패자(홈) vs 9·10위전 승자
    }

    public sealed class PlayInGame
    {
        internal PlayInGame(int pool, PlayInKind kind, int homeId, int homeSeed, int awayId, int awaySeed)
        {
            Pool = pool;
            Kind = kind;
            HomeId = homeId;
            HomeSeed = homeSeed;
            AwayId = awayId;
            AwaySeed = awaySeed;
        }

        public int Pool { get; }        // 0 = 동부, 1 = 서부 (PlayoffBracket 풀과 같다)
        public PlayInKind Kind { get; }
        public int HomeId { get; }
        public int HomeSeed { get; }
        public int AwayId { get; }
        public int AwaySeed { get; }
        public bool Played { get; private set; }
        public int WinnerId { get; private set; } = -1;
        public int HomeScore { get; private set; }
        public int AwayScore { get; private set; }

        public int LoserId => !Played ? -1 : WinnerId == HomeId ? AwayId : HomeId;
        public bool Involves(int teamId) => HomeId == teamId || AwayId == teamId;
        public int SeedOf(int teamId) => teamId == HomeId ? HomeSeed : teamId == AwayId ? AwaySeed : 0;

        internal void Record(int homeScore, int awayScore)
        {
            if (Played) throw new InvalidOperationException("play-in game already played");
            Played = true;
            HomeScore = homeScore;
            AwayScore = awayScore;
            WinnerId = homeScore > awayScore ? HomeId : AwayId;
        }
    }

    // 플레이인 토너먼트: 컨퍼런스마다 7~10위가 단판으로 7·8번 시드를 다툰다 (7·8위전·9·10위전 → 다음 날 결정전)
    public sealed class PlayInTournament
    {
        public const int DirectSeeds = 6;    // 1~6위는 바로 1라운드
        public const int FirstSeed = 7;
        public const int LastSeed = 10;
        public const int PlayoffSize = 8;    // 플레이인은 컨퍼런스당 8팀 플레이오프에서만

        private readonly List<List<int>> _pools;   // 풀마다 1~10위 팀 Id
        private readonly List<PlayInGame> _games = new List<PlayInGame>();

        private PlayInTournament(List<List<int>> pools)
        {
            _pools = pools;
            for (int p = 0; p < pools.Count; p++)
            {
                _games.Add(new PlayInGame(p, PlayInKind.SevenEight, pools[p][6], 7, pools[p][7], 8));
                _games.Add(new PlayInGame(p, PlayInKind.NineTen, pools[p][8], 9, pools[p][9], 10));
            }
        }

        public IReadOnlyList<PlayInGame> Games => _games;
        public int PoolCount => _pools.Count;
        public IReadOnlyList<int> PoolTeams(int pool) => _pools[pool];
        public bool IsComplete => _games.Count == _pools.Count * 3 && _games.All(g => g.Played);

        // 두 컨퍼런스 모두 10팀 이상이고 8팀이 플레이오프에 나갈 때만 연다
        internal static bool Applies(Standings standings, int teamsPerConference) =>
            teamsPerConference == PlayoffSize && standings.Ranked(Conference.East).Count >= LastSeed && standings.Ranked(Conference.West).Count >= LastSeed;

        internal static PlayInTournament Create(Standings standings)
        {
            var pools = new List<List<int>>
            {
                standings.Ranked(Conference.East).Take(LastSeed).Select(r => r.TeamId).ToList(),
                standings.Ranked(Conference.West).Take(LastSeed).Select(r => r.TeamId).ToList(),
            };
            return new PlayInTournament(pools);
        }

        // 그날 경기를 마친 뒤: 7·8위전과 9·10위전이 끝난 풀은 결정전을 만든다
        internal void AfterDay()
        {
            for (int p = 0; p < _pools.Count; p++)
            {
                PlayInGame? a = Game(p, PlayInKind.SevenEight), b = Game(p, PlayInKind.NineTen);
                if (a == null || b == null || !a.Played || !b.Played || Game(p, PlayInKind.Final) != null) continue;
                int loser = a.LoserId, winner = b.WinnerId;
                _games.Add(new PlayInGame(p, PlayInKind.Final, loser, a.SeedOf(loser), winner, b.SeedOf(winner)));
            }
        }

        public PlayInGame? Game(int pool, PlayInKind kind) => _games.FirstOrDefault(g => g.Pool == pool && g.Kind == kind);

        // 아직 안 치른, 두 팀이 정해진 경기
        public IEnumerable<PlayInGame> Pending => _games.Where(g => !g.Played);

        // 시드 주인 (1~6위는 순위 그대로, 7 = 7·8위전 승자, 8 = 결정전 승자). 정해지지 않았으면 -1
        public int SeedHolder(int pool, int seed)
        {
            if (seed <= DirectSeeds) return _pools[pool][seed - 1];
            PlayInGame? g = Game(pool, seed == FirstSeed ? PlayInKind.SevenEight : PlayInKind.Final);
            return g != null && g.Played ? g.WinnerId : -1;
        }

        // 플레이인에 나간 팀의 정규 시즌 순위 (7~10), 아니면 0
        public int SeedOf(int teamId)
        {
            foreach (List<int> pool in _pools)
            {
                int i = pool.IndexOf(teamId);
                if (i >= DirectSeeds) return i + 1;
            }
            return 0;
        }

        // 플레이인에서 떨어졌는가 (9·10위전 패배 또는 결정전 패배)
        public bool IsEliminated(int teamId) =>
            _games.Any(g => g.Played && g.LoserId == teamId && g.Kind != PlayInKind.SevenEight);
    }
}
