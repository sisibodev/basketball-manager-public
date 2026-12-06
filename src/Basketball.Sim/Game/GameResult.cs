using System.Collections.Generic;
using Basketball.Sim.Core;

namespace Basketball.Sim.Game
{
    public sealed class GameResult
    {
        public const int HomeSide = 0;
        public const int AwaySide = 1;

        internal GameResult(ulong seed, TeamBox home, TeamBox away, IReadOnlyList<GameEvent> events, int periods,
            IReadOnlyList<InjuryReport> injuries, SpatialSim.SpatialTrace? trace = null)
        {
            Trace = trace;
            Seed = seed;
            Home = home;
            Away = away;
            Events = events;
            Periods = periods;
            Injuries = injuries;
            Hash = SimHash.Of(this);
        }

        // 이 경기에서 새로 생긴 부상
        public IReadOnlyList<InjuryReport> Injuries { get; }

        // 위치 기반 시험판이 남기는 좌표 기록 (선택 항목, 기존 시뮬은 null). 해시와 저장에는 넣지 않는다
        public SpatialSim.SpatialTrace? Trace { get; }

        public ulong Seed { get; }

        // 연출용 (해시에 넣지 않는다): 공격 스타일을 정한 선수
        public int StyledPlayerId { get; internal set; } = -1;
        public OffenseStyle StyledOffense { get; internal set; }
        public TeamBox Home { get; }
        public TeamBox Away { get; }
        public IReadOnlyList<GameEvent> Events { get; }
        public int Periods { get; }

        public int HomeScore => Home.Points;
        public int AwayScore => Away.Points;
        public bool HomeWon => HomeScore > AwayScore;

        public TeamBox Box(int side) => side == HomeSide ? Home : Away;

        // 좌표 기록만 뺀 같은 경기 (지난 경기 목록에 오래 두는 경기의 메모리를 줄인다). 기록이 없으면 그대로
        public GameResult WithoutTrace()
        {
            if (Trace == null) return this;
            return new GameResult(Seed, Home, Away, Events, Periods, Injuries) { StyledPlayerId = StyledPlayerId, StyledOffense = StyledOffense };
        }

        public int GameLengthDs => SimTuning.GameLengthDs(Periods);

        // 박스스코어 + 이벤트 로그 전체의 해시. 결정론 검사용
        public ulong Hash { get; }
    }
}
