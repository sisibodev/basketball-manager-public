using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;

namespace Basketball.Unity.PlayerMode
{
    public enum MyGameView
    {
        Bench,  // 진행 막대 화면 (내 선수가 벤치에 있다)
        Court,  // 코트 재생 화면
        Skip,   // 내 활약만 보기: 내 장면 사이를 빠르게 넘긴다 (빈 코트 위에 넘기기 카드)
    }

    // 경기 중 어느 화면을 보여 줄지: 내 선수가 코트 위면 코트, 벤치면 진행 막대.
    // 벤치에서 "경기 화면 보기"를 누르면(forcedCourt) 벤치에 있어도 코트를 보여 준다. 명단에 없는 경기는 늘 진행 막대
    public static class MyGameFlow
    {
        public static bool IsOnCourt(ReplayTimeline timeline, int timeDs, int playerId)
        {
            if (playerId < 0) return false;
            ReplayFrame f = timeline.Frames[timeline.IndexAt(timeDs)];
            return f.OnCourt(GameResult.HomeSide).Contains(playerId) || f.OnCourt(GameResult.AwaySide).Contains(playerId);
        }

        public static MyGameView Decide(ReplayTimeline timeline, int timeDs, int playerId, bool forcedCourt) =>
            forcedCourt || IsOnCourt(timeline, timeDs, playerId) ? MyGameView.Court : MyGameView.Bench;

        // 처음 코트에 선 시각 (0.1초). 한 번도 뛰지 않았으면 -1
        public static int FirstEntryDs(ReplayTimeline timeline, int playerId)
        {
            foreach (ReplayFrame f in timeline.Frames)
            {
                if (f.OnCourt(GameResult.HomeSide).Contains(playerId) || f.OnCourt(GameResult.AwaySide).Contains(playerId)) return f.TimeDs;
            }
            return -1;
        }

        // 지금 코트에 연속으로 서 있은 시간 (0.1초). 벤치면 0
        public static int StintDs(ReplayTimeline timeline, int timeDs, int playerId)
        {
            int index = timeline.IndexAt(timeDs);
            if (!IsOnCourt(timeline, timeDs, playerId)) return 0;
            int start = index;
            while (start > 0)
            {
                ReplayFrame prev = timeline.Frames[start - 1];
                if (!prev.OnCourt(GameResult.HomeSide).Contains(playerId) && !prev.OnCourt(GameResult.AwaySide).Contains(playerId)) break;
                start--;
            }
            return Math.Max(0, timeDs - timeline.Frames[start].TimeDs);
        }
    }

    // 시뮬 SimTuning(internal)의 체력 상수를 옮겨 둔 것. 시뮬 값이 바뀌면 같이 바꾼다 (어림값이라 조금 달라도 결과에는 영향 없음)
    internal static class EnergyModel
    {
        public const int MaxEnergy = 100_000;
        public const int DrainPerDsAtStamina60 = 7;
        public const int RecoverPerDs = 12;
        public const int QuarterBreakRecovery = 12_000;
        public const int HalftimeRecovery = 35_000;
    }

    // 경기 중 어느 순간까지의 개인 기록 (이벤트 로그를 다시 세서 만든다). 체력은 시뮬 공식을 따른 어림값 (컨디션·작전 효과는 빼고)
    public sealed class LiveLine
    {
        public int TimeDs, Fgm, Fga, Tpm, Tpa, Ftm, Fta, Reb, Orb, Drb, Ast, Stl, Blk, Tov, Pf, PlusMinus;
        public int Energy = EnergyModel.MaxEnergy;
        public int Points => Fgm * 2 + Tpm + Ftm;
        public int EnergyPct => Energy * 100 / EnergyModel.MaxEnergy;
        public string Minutes => $"{TimeDs / 600}:{TimeDs / 10 % 60:00}";

        public LiveLine Copy() => (LiveLine)MemberwiseClone();

        public void CopyFrom(LiveLine o)
        {
            TimeDs = o.TimeDs; Fgm = o.Fgm; Fga = o.Fga; Tpm = o.Tpm; Tpa = o.Tpa; Ftm = o.Ftm; Fta = o.Fta; Reb = o.Reb; Orb = o.Orb; Drb = o.Drb;
            Ast = o.Ast; Stl = o.Stl; Blk = o.Blk; Tov = o.Tov; Pf = o.Pf; PlusMinus = o.PlusMinus; Energy = o.Energy;
        }
    }

    // 경기를 앞으로 보며 묻는 개인 기록: 지난번까지 센 곳을 기억해 새 기록만 더 센다 (처음부터 다시 세면 경기 후반에 화면이 끊긴다).
    // 뒤로 가면 처음부터 다시 센다. 결과는 LiveBox.At과 같다 (At도 이걸 쓴다)
    public sealed class LiveBoxCursor
    {
        private readonly ReplayTimeline _timeline;
        private Dictionary<int, LiveLine> _lines;
        private int _next;   // 기록 [0, _next)는 다 세었고 시간도 frames[_next].TimeDs까지 흘렸다

        public LiveBoxCursor(ReplayTimeline timeline)
        {
            _timeline = timeline;
            Reset();
        }

        private void Reset()
        {
            _lines = LiveBox.Empty(_timeline);
            _next = 0;
        }

        public Dictionary<int, LiveLine> At(int timeDs)
        {
            IReadOnlyList<ReplayFrame> frames = _timeline.Frames;
            int last = Math.Min(_timeline.IndexAt(timeDs), frames.Count - 1);
            if (_next > last) Reset();
            while (_next < last && frames[_next].TimeDs <= timeDs)
            {
                LiveBox.Step(_timeline, _lines, _next, frames[_next + 1].TimeDs);
                _next++;
            }
            // 돌려주는 표와 줄은 다음 At까지 쓰는 같은 것을 다시 채운다 (화면이 1초마다 묻는다: 매번 26줄을 새로 만들지 않는다)
            _now.Clear();
            foreach (KeyValuePair<int, LiveLine> kv in _lines)
            {
                if (!_copies.TryGetValue(kv.Key, out LiveLine copy)) _copies[kv.Key] = copy = new LiveLine();
                copy.CopyFrom(kv.Value);
                _now[kv.Key] = copy;
            }
            if (_next == last && last >= 0 && frames[last].TimeDs <= timeDs) LiveBox.Step(_timeline, _now, last, timeDs);
            return _now;
        }

        private readonly Dictionary<int, LiveLine> _now = new Dictionary<int, LiveLine>();
        private readonly Dictionary<int, LiveLine> _copies = new Dictionary<int, LiveLine>();
    }

    public static class LiveBox
    {
        // timeDs까지 일어난 일로 두 팀 모든 선수의 기록
        public static Dictionary<int, LiveLine> At(ReplayTimeline timeline, int timeDs) => new LiveBoxCursor(timeline).At(timeDs);

        internal static Dictionary<int, LiveLine> Empty(ReplayTimeline timeline)
        {
            var lines = new Dictionary<int, LiveLine>();
            foreach (TeamBox box in new[] { timeline.Result.Home, timeline.Result.Away })
            {
                foreach (PlayerLine l in box.Lines) lines[l.Player.Id] = new LiveLine();
            }
            return lines;
        }

        // 기록 i 하나를 세고 untilDs까지 시간을 흘린다
        internal static void Step(ReplayTimeline timeline, Dictionary<int, LiveLine> lines, int i, int untilDs)
        {
            IReadOnlyList<ReplayFrame> frames = timeline.Frames;
            ReplayFrame f = frames[i];
            GameEvent e = f.Event;
            if (e.Type == GameEventType.PeriodStart && e.Period > 1)
            {
                int recovery = e.Period == 3 ? EnergyModel.HalftimeRecovery : EnergyModel.QuarterBreakRecovery;
                foreach (LiveLine l in lines.Values) l.Energy = Math.Min(EnergyModel.MaxEnergy, l.Energy + recovery);
            }
            Count(timeline, lines, frames, i, e);
            Elapse(timeline, lines, f, Math.Max(0, untilDs - f.TimeDs));
        }

        // 기록 판정은 시뮬 박스 스코어와 같은 공용 규칙(ReplayTimeline)을 쓴다: 경기 끝의 집계가 최종 기록과 같아야 한다
        private static void Count(ReplayTimeline timeline, Dictionary<int, LiveLine> lines, IReadOnlyList<ReplayFrame> frames, int i, GameEvent e)
        {
            lines.TryGetValue(e.PlayerId, out LiveLine p);
            switch (e.Type)
            {
                case GameEventType.Shot when p != null:
                    bool three = e.Shot == ShotKind.Three;
                    // 슈팅 파울을 당한 실패 슛과 규칙 판 33 팀 헤이브(빗나간 장거리 버저 헤이브)는 슈터의 야투 시도로 세지 않는다
                    if (timeline.CountsForShooter(i))
                    {
                        p.Fga++;
                        if (three) p.Tpa++;
                    }
                    if (e.Made)
                    {
                        p.Fgm++;
                        if (three) p.Tpm++;
                        AddPlusMinus(lines, frames[i], e.Team, three ? 3 : 2);
                        // 어시스트: 2초 안에 이 슈터에게 준 같은 팀의 마지막 패스 (사이의 파울·교체·작전 타임은 건너뛴다)
                        int assister = timeline.AssisterOf(i);
                        if (assister != 0 && lines.TryGetValue(assister, out LiveLine passer)) passer.Ast++;
                    }
                    break;
                case GameEventType.FreeThrow when p != null:
                    p.Fta++;
                    if (e.Made)
                    {
                        p.Ftm++;
                        AddPlusMinus(lines, frames[i], e.Team, 1);
                    }
                    break;
                case GameEventType.Rebound when p != null:
                    p.Reb++;
                    if (e.Offensive) p.Orb++;
                    else p.Drb++;
                    break;
                case GameEventType.Steal when p != null:
                    p.Stl++;
                    break;
                case GameEventType.Block when p != null:
                    p.Blk++;
                    break;
                case GameEventType.Turnover when p != null:
                    p.Tov++;
                    break;
                case GameEventType.Foul when p != null && ReplayTimeline.IsPersonalFoul(e):   // 테크니컬·수비 3초는 개인 파울이 아니다
                    p.Pf++;
                    break;
            }
        }

        private static void AddPlusMinus(Dictionary<int, LiveLine> lines, ReplayFrame f, int side, int points)
        {
            foreach (int id in f.OnCourt(side))
            {
                if (lines.TryGetValue(id, out LiveLine l)) l.PlusMinus += points;
            }
            foreach (int id in f.OnCourt(1 - side))
            {
                if (lines.TryGetValue(id, out LiveLine l)) l.PlusMinus -= points;
            }
        }

        // 시뮬 GameState.Advance와 같은 식: 코트 위는 체력 소모 + 출전 시간, 벤치는 회복
        private static void Elapse(ReplayTimeline timeline, Dictionary<int, LiveLine> lines, ReplayFrame f, int ds)
        {
            if (ds <= 0) return;
            var court = new HashSet<int>(f.OnCourt(GameResult.HomeSide).Concat(f.OnCourt(GameResult.AwaySide)));
            foreach (KeyValuePair<int, LiveLine> kv in lines)
            {
                LiveLine l = kv.Value;
                if (court.Contains(kv.Key))
                {
                    l.TimeDs += ds;
                    int stamina = timeline.PlayerOf(kv.Key).Ratings[RatingId.Stamina];
                    int drain = EnergyModel.DrainPerDsAtStamina60 * (140 - stamina) / 80;
                    l.Energy = Math.Max(0, l.Energy - drain * ds);
                }
                else
                {
                    l.Energy = Math.Min(EnergyModel.MaxEnergy, l.Energy + EnergyModel.RecoverPerDs * ds);
                }
            }
        }
    }
}
