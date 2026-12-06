using System;
using System.Collections.Generic;
using Basketball.Sim.Game;

namespace Basketball.Sim.Seasons
{
    // 시즌 최고의 한 경기 (게임 스코어 기준, 같으면 먼저 치른 경기)
    public sealed class SeasonBestGame
    {
        public int Day { get; internal set; }          // 일차 (0부터)
        public int OpponentId { get; internal set; }
        public bool Home { get; internal set; }
        public int ScoreTenths { get; internal set; }  // GameSummary.GameScoreTenths
        public int Points { get; internal set; }
        public int Reb { get; internal set; }
        public int Ast { get; internal set; }
        public int Stl { get; internal set; }
        public int Blk { get; internal set; }
    }

    // 플레이오프 한 라운드 동안의 기록 (라운드가 끝난 시점마다의 누적 기록을 만드는 데 쓴다)
    public sealed class RoundTotals
    {
        public int Round { get; internal set; }   // 1부터
        public int Games { get; internal set; }
        public int TimeDs { get; internal set; }
        public int Points { get; internal set; }
        public int Reb { get; internal set; }
        public int Ast { get; internal set; }
        public int Stl { get; internal set; }

        internal void Add(RoundTotals o)
        {
            Games += o.Games;
            TimeDs += o.TimeDs;
            Points += o.Points;
            Reb += o.Reb;
            Ast += o.Ast;
            Stl += o.Stl;
        }
    }

    // 시상식 · 은퇴식 연출용 기록 (2026-11-16 연출 인계): 경기 MVP · 더블더블 · 트리플더블 횟수, 시즌 최고의 한 경기, 플레이오프 라운드별 기록
    public sealed partial class PlayerSeasonLine
    {
        private const int HeadCount = 13;   // 세이브 앞부분 칸 수
        private const int RoundCount = 7;   // 라운드 한 칸 수

        private readonly List<RoundTotals> _rounds = new List<RoundTotals>();

        public int GameMvps { get; private set; }        // 경기 요약의 경기 MVP (이긴 팀 게임 스코어 1위)
        public int DoubleDoubles { get; private set; }   // 두 자릿수 기록이 정확히 둘인 경기
        public int TripleDoubles { get; private set; }   // 셋 이상인 경기 (쿼드러플도 여기에)
        public SeasonBestGame? Best { get; private set; }
        public IReadOnlyList<RoundTotals> Rounds => _rounds;

        // 1라운드부터 round까지 더한 기록 (플레이오프 기록에서만 의미가 있다)
        public RoundTotals UpToRound(int round)
        {
            var sum = new RoundTotals { Round = round };
            foreach (RoundTotals r in _rounds)
            {
                if (r.Round <= round) sum.Add(r);
            }
            return sum;
        }

        internal void AddExtras(PlayerLine l, int day, int opponentId, bool home, bool gameMvp, int round)
        {
            if (!l.Played) return;
            if (gameMvp) GameMvps++;
            int digits = l.DoubleDigits;
            if (digits == 2) DoubleDoubles++;
            else if (digits > 2) TripleDoubles++;
            int score = GameSummary.GameScoreTenths(l);
            if (Best == null || score > Best.ScoreTenths)
            {
                Best = new SeasonBestGame
                {
                    Day = day, OpponentId = opponentId, Home = home, ScoreTenths = score,
                    Points = l.Points, Reb = l.Reb, Ast = l.Ast, Stl = l.Stl, Blk = l.Blk,
                };
            }
            if (round <= 0) return;
            RoundTotals? now = _rounds.Count > 0 && _rounds[_rounds.Count - 1].Round == round ? _rounds[_rounds.Count - 1] : null;
            if (now == null)
            {
                now = new RoundTotals { Round = round };
                _rounds.Add(now);
            }
            now.Add(new RoundTotals { Games = 1, TimeDs = l.TimeDs, Points = l.Points, Reb = l.Reb, Ast = l.Ast, Stl = l.Stl });
        }

        // 세이브: [경기 MVP, 더블더블, 트리플더블, 최고 경기 있음, 일차, 상대, 홈, 게임 스코어, 득점, 리바, 어시, 스틸, 블록] + 라운드마다 7칸
        internal int[] Extras()
        {
            var e = new List<int>(HeadCount + _rounds.Count * RoundCount) { GameMvps, DoubleDoubles, TripleDoubles };
            SeasonBestGame? b = Best;
            e.AddRange(b == null
                ? new int[HeadCount - 3]
                : new[] { 1, b.Day, b.OpponentId, b.Home ? 1 : 0, b.ScoreTenths, b.Points, b.Reb, b.Ast, b.Stl, b.Blk });
            foreach (RoundTotals r in _rounds) e.AddRange(new[] { r.Round, r.Games, r.TimeDs, r.Points, r.Reb, r.Ast, r.Stl });
            return e.ToArray();
        }

        // 예전 세이브(칸 없음)는 0으로 둔다
        internal void LoadExtras(IReadOnlyList<int>? e)
        {
            if (e == null || e.Count == 0) return;
            if (e.Count < HeadCount || (e.Count - HeadCount) % RoundCount != 0)
                throw new InvalidOperationException($"season line extras of player {Player.Id} have {e.Count} values");
            GameMvps = e[0];
            DoubleDoubles = e[1];
            TripleDoubles = e[2];
            if (e[3] != 0)
            {
                Best = new SeasonBestGame
                {
                    Day = e[4], OpponentId = e[5], Home = e[6] != 0, ScoreTenths = e[7], Points = e[8], Reb = e[9], Ast = e[10], Stl = e[11], Blk = e[12],
                };
            }
            for (int i = HeadCount; i < e.Count; i += RoundCount)
            {
                _rounds.Add(new RoundTotals { Round = e[i], Games = e[i + 1], TimeDs = e[i + 2], Points = e[i + 3], Reb = e[i + 4], Ast = e[i + 5], Stl = e[i + 6] });
            }
        }
    }
}
