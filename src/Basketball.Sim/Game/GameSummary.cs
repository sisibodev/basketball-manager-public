using Basketball.Sim.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Basketball.Sim.Game
{
    public enum KeyMomentKind
    {
        WinningBasket, // 이긴 팀이 끝까지 앞서게 된 득점
        Run,           // 한 팀의 가장 긴 연속 득점
        BiggestLead,   // 경기 최대 점수 차
    }

    // 경기 요약 화면의 장면 하나
    public readonly struct KeyMoment
    {
        public KeyMoment(KeyMomentKind kind, int side, int period, int timeDs, int playerId, int points, int homeScore, int awayScore, string text)
        {
            Kind = kind;
            Side = side;
            Period = period;
            TimeDs = timeDs;
            PlayerId = playerId;
            Points = points;
            HomeScore = homeScore;
            AwayScore = awayScore;
            Text = text;
        }

        public KeyMomentKind Kind { get; }
        public int Side { get; }
        public int Period { get; }
        public int TimeDs { get; }       // 경기 시작부터 (0.1초)
        public int PlayerId { get; }     // 득점한 선수 (Run·BiggestLead는 마지막 득점자)
        public int Points { get; }       // 결승 득점의 점수, 연속 득점 합, 최대 점수 차
        public int HomeScore { get; }    // 그 순간 점수
        public int AwayScore { get; }
        public string Text { get; }      // 한 줄 설명 (한글)
    }

    // 경기 결과 요약: MVP, 팀별 주요 선수, 내 선수 기록, 점수 흐름. 감독 모드·육성 모드가 함께 쓴다
    public sealed class GameSummary
    {
        public const int TopPerformerCount = 3;
        private const int MinRunPoints = 8;

        private readonly PlayerLine[][] _top;
        private readonly int[] _biggestLead;

        private GameSummary(GameResult result, PlayerLine mvp, int mvpSide, PlayerLine[][] top, PlayerLine? mine, int mySide,
            int[] biggestLead, int leadChanges, int ties, IReadOnlyList<KeyMoment> moments)
        {
            Result = result;
            Mvp = mvp;
            MvpSide = mvpSide;
            _top = top;
            MyLine = mine;
            MySide = mySide;
            _biggestLead = biggestLead;
            LeadChanges = leadChanges;
            Ties = ties;
            Moments = moments;
        }

        public GameResult Result { get; }
        public int WinnerSide => Result.HomeWon ? GameResult.HomeSide : GameResult.AwaySide;
        public PlayerLine Mvp { get; }
        public int MvpSide { get; }
        public PlayerLine? MyLine { get; }   // 육성 모드 내 선수 (이 경기 명단에 없으면 null)
        public int MySide { get; }           // MyLine이 없으면 -1
        public int LeadChanges { get; }
        public int Ties { get; }
        public IReadOnlyList<KeyMoment> Moments { get; }

        // 팀별 게임 스코어 상위 3명
        public IReadOnlyList<PlayerLine> TopPerformers(int side) => _top[side];

        // 그 팀이 가장 크게 앞선 점수 차 (한 번도 앞서지 않았으면 0)
        public int BiggestLead(int side) => _biggestLead[side];

        // 박스스코어 상세 화면용: 출전한 선수 먼저(선발 → 출전 시간 순), 나머지는 뒤
        public static IReadOnlyList<PlayerLine> DetailLines(TeamBox box) =>
            box.Lines.OrderByDescending(l => l.Played).ThenByDescending(l => l.Started).ThenByDescending(l => l.TimeDs)
                .ThenBy(l => l.Player.Id).ToList();

        // 게임 스코어 ×10 (Hollinger): PTS + 0.4 FGM − 0.7 FGA − 0.4 (FTA − FTM) + 0.7 ORB + 0.3 DRB + STL + 0.7 AST + 0.7 BLK − 0.4 PF − TOV
        public static int GameScoreTenths(PlayerLine l) =>
            l.Points * 10 + l.Fgm * 4 - l.Fga * 7 - (l.Fta - l.Ftm) * 4 + l.Orb * 7 + l.Drb * 3
            + l.Stl * 10 + l.Ast * 7 + l.Blk * 7 - l.Pf * 4 - l.Tov * 10;

        public static GameSummary Build(GameResult result, int myPlayerId = -1)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var top = new PlayerLine[2][];
            for (int side = 0; side < 2; side++) top[side] = Ranked(result.Box(side)).Take(TopPerformerCount).ToArray();

            int winner = result.HomeWon ? GameResult.HomeSide : GameResult.AwaySide;
            PlayerLine mvp = MvpOf(result);

            PlayerLine? mine = null;
            int mySide = -1;
            for (int side = 0; side < 2 && myPlayerId >= 0; side++)
            {
                PlayerLine? l = result.Box(side).Lines.FirstOrDefault(x => x.Player.Id == myPlayerId);
                if (l != null)
                {
                    mine = l;
                    mySide = side;
                }
            }

            var flow = ScoreFlow.Read(result);
            return new GameSummary(result, mvp, winner, top, mine, mySide, flow.BiggestLead, flow.LeadChanges, flow.Ties,
                flow.Moments(result, winner));
        }

        // 경기 MVP: 이긴 팀에서 게임 스코어 1위
        public static PlayerLine MvpOf(GameResult result) =>
            Ranked(result.Box(result.HomeWon ? GameResult.HomeSide : GameResult.AwaySide)).First();

        private static IEnumerable<PlayerLine> Ranked(TeamBox box) =>
            box.Lines.OrderByDescending(GameScoreTenths).ThenByDescending(l => l.Points).ThenBy(l => l.Player.Id);

        // 이벤트 로그로 점수 흐름을 다시 센다
        private sealed class ScoreFlow
        {
            private readonly List<(GameEvent e, int points, int home, int away)> _scores = new List<(GameEvent, int, int, int)>();

            public int[] BiggestLead { get; } = new int[2];
            public int LeadChanges { get; private set; }
            public int Ties { get; private set; }

            public static ScoreFlow Read(GameResult r)
            {
                var flow = new ScoreFlow();
                int home = 0, away = 0, leader = -1;
                foreach (GameEvent e in r.Events)
                {
                    int pts = Points(e);
                    if (pts == 0) continue;
                    if (e.Team == GameResult.HomeSide) home += pts;
                    else away += pts;
                    flow._scores.Add((e, pts, home, away));

                    int margin = home - away;
                    if (margin > flow.BiggestLead[0]) flow.BiggestLead[0] = margin;
                    if (-margin > flow.BiggestLead[1]) flow.BiggestLead[1] = -margin;
                    int now = margin > 0 ? GameResult.HomeSide : margin < 0 ? GameResult.AwaySide : -1;
                    if (now == -1) flow.Ties++;
                    else if (leader != -1 && now != leader) flow.LeadChanges++;
                    if (now != -1) leader = now;
                }
                return flow;
            }

            private static int Points(GameEvent e)
            {
                if (!e.Made) return 0;
                if (e.Type == GameEventType.Shot) return e.Shot == ShotKind.Three ? 3 : 2;
                return e.Type == GameEventType.FreeThrow ? 1 : 0;
            }

            public IReadOnlyList<KeyMoment> Moments(GameResult r, int winner)
            {
                var moments = new List<KeyMoment>();
                if (_scores.Count == 0) return moments;

                // 결승 득점: 이긴 팀이 마지막으로 리드를 잡은(동점·열세에서 앞서게 된) 득점
                for (int i = _scores.Count - 1; i >= 0; i--)
                {
                    var s = _scores[i];
                    int before = (s.home - s.away) - (s.e.Team == GameResult.HomeSide ? s.points : -s.points);
                    bool aheadBefore = winner == GameResult.HomeSide ? before > 0 : before < 0;
                    if (s.e.Team == winner && !aheadBefore)
                    {
                        moments.Add(Moment(KeyMomentKind.WinningBasket, s.e, s.points, s.home, s.away,
                            $"{Clock(s.e)} {Name(r, s.e.PlayerId)}의 {PointsWord(s.points)}으로 {Josa.Of(r.Box(winner).Team.Identity.KoreanName, "이", "가")} 끝까지 앞섰다"));
                        break;
                    }
                }

                // 가장 긴 연속 득점
                int bestRun = 0, bestEnd = -1, run = 0, runSide = -1;
                for (int i = 0; i < _scores.Count; i++)
                {
                    var s = _scores[i];
                    run = s.e.Team == runSide ? run + s.points : s.points;
                    runSide = s.e.Team;
                    if (run > bestRun)
                    {
                        bestRun = run;
                        bestEnd = i;
                    }
                }
                if (bestRun >= MinRunPoints)
                {
                    var s = _scores[bestEnd];
                    moments.Add(Moment(KeyMomentKind.Run, s.e, bestRun, s.home, s.away,
                        $"{Clock(s.e)}까지 {r.Box(s.e.Team).Team.Identity.KoreanName} {bestRun}-0 연속 득점 ({s.home}-{s.away})"));
                }

                // 최대 점수 차
                int side = BiggestLead[0] >= BiggestLead[1] ? GameResult.HomeSide : GameResult.AwaySide;
                int lead = BiggestLead[side];
                if (lead > 0)
                {
                    var s = _scores.First(x => (side == GameResult.HomeSide ? x.home - x.away : x.away - x.home) == lead);
                    moments.Add(Moment(KeyMomentKind.BiggestLead, s.e, lead, s.home, s.away,
                        $"{Clock(s.e)} {r.Box(side).Team.Identity.KoreanName} 최대 {lead}점 차 ({s.home}-{s.away})"));
                }
                // 화면에서 아래가 먼저, 위가 나중: 경기 흐름이 아래에서 위로 올라온다
                return moments.OrderByDescending(m => m.TimeDs).ToList();
            }

            private static KeyMoment Moment(KeyMomentKind kind, GameEvent e, int points, int home, int away, string text) =>
                new KeyMoment(kind, e.Team, e.Period, e.TimeDs, e.PlayerId, points, home, away, text);

            private static string Name(GameResult r, int playerId)
            {
                for (int side = 0; side < 2; side++)
                {
                    PlayerLine? l = r.Box(side).Lines.FirstOrDefault(x => x.Player.Id == playerId);
                    if (l != null) return l.Player.KoreanName;
                }
                return "?";
            }

            private static string PointsWord(int points) => points == 3 ? "3점슛" : points == 1 ? "자유투" : "2점슛";

            // "4쿼터 1:23" (쿼터 남은 시간)
            private static string Clock(GameEvent e)
            {
                int start = 0;
                for (int p = 1; p < e.Period; p++) start += SimTuning.PeriodLengthDs(p);
                int length = SimTuning.PeriodLengthDs(e.Period);
                int remaining = Math.Max(0, length - (e.TimeDs - start));
                int seconds = remaining / 10;
                string period = e.Period <= SimTuning.RegulationPeriods ? $"{e.Period}쿼터" : $"연장 {e.Period - SimTuning.RegulationPeriods}";
                return $"{period} {seconds / 60}:{seconds % 60:00}";
            }
        }
    }
}
