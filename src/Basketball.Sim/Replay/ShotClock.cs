using System;
using System.Collections.Generic;
using Basketball.Sim.Game;

namespace Basketball.Sim.Replay
{
    // 재생 화면의 24초 공격 시간. 공격권이 바뀌면 24초, 림에 맞고 나온 공격 리바운드면 14초로 다시 맞춘다.
    // 블록당한 슛을 공격 팀이 다시 잡으면 림에 안 닿았으니 시뮬처럼 남은 시간을 그대로 이어 간다 (최소 2초, SpatialPossession.AfterShot).
    // 시뮬의 공격 시간이 24초를 조금 넘는 경우(백코트·인바운드 시간 포함)는 시계를 늦게 출발시켜 슛 전에 0이 되지 않게 한다
    public sealed class ShotClock
    {
        public const int FullDs = 240;
        public const int OffensiveReboundDs = 140;
        private const int MarginDs = 5;              // 슛할 때 적어도 0.5초는 남긴다
        private const int BlockMinDs = SpatialSim.SpatialTuning.BlockMinClockDs;   // 블록 뒤 공격 리바운드: 남은 시간이 이보다 적으면 이만큼
        private const int NoKeep = -1;

        private readonly List<(int Start, int End, int Full)> _windows = new List<(int, int, int)>();

        public static ShotClock Build(ReplayTimeline timeline)
        {
            var clock = new ShotClock();
            var resets = new List<(int Time, int Full, int KeepAt)>();   // KeepAt: 블록된 시각 (그때 남은 시간을 이어 간다), 아니면 NoKeep
            IReadOnlyList<ReplayFrame> frames = timeline.Frames;
            int blockAt = NoKeep;
            for (int i = 0; i < frames.Count; i++)
            {
                GameEvent e = frames[i].Event;
                if (e.Type == GameEventType.Block)
                {
                    blockAt = e.TimeDs;
                    continue;
                }
                int full = ResetOf(e);
                if (full == 0) continue;
                int keepAt = e.Type == GameEventType.Rebound && e.Offensive ? blockAt : NoKeep;
                blockAt = NoKeep;
                // 같은 시각의 이벤트는 마지막 것이 공격 시간을 정한다
                if (resets.Count > 0 && resets[resets.Count - 1].Time == e.TimeDs) resets[resets.Count - 1] = (e.TimeDs, full, keepAt);
                else resets.Add((e.TimeDs, full, keepAt));
            }
            for (int i = 0; i < resets.Count; i++)
            {
                int end = i + 1 < resets.Count ? resets[i + 1].Time : timeline.LengthDs;
                int full = resets[i].Full;
                if (resets[i].KeepAt != NoKeep && i > 0) full = Math.Max(BlockMinDs, Remaining(clock._windows[i - 1], resets[i].KeepAt));
                clock._windows.Add((resets[i].Time, end, full));
            }
            return clock;
        }

        private static int ResetOf(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.PeriodStart:
                case GameEventType.Turnover:
                case GameEventType.Steal:
                    return FullDs;
                case GameEventType.Shot:
                case GameEventType.FreeThrow:
                    return e.Made ? FullDs : 0;
                case GameEventType.Rebound:
                    return e.Offensive ? OffensiveReboundDs : FullDs;
                default:
                    return 0;
            }
        }

        // timeDs 시각의 남은 공격 시간 (0.1초). 공격권이 없는 구간은 -1
        public int RemainingDs(int timeDs)
        {
            int lo = 0, hi = _windows.Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_windows[mid].Start <= timeDs) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            if (found < 0) return -1;
            return Remaining(_windows[found], timeDs);
        }

        private static int Remaining((int Start, int End, int Full) window, int timeDs)
        {
            int effectiveStart = Math.Max(window.Start, window.End - window.Full + MarginDs);
            return Math.Max(0, window.Full - Math.Max(0, timeDs - effectiveStart));
        }
    }
}
