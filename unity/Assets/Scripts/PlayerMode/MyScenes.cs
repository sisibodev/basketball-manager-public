using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;

namespace Basketball.Unity.PlayerMode
{
    // 내 장면 하나: 내가 한 일(EventDs)의 6초 전부터 그 일의 결과까지 (TailOf). 가까운 장면은 하나로 묶는다 (Label은 첫 장면 → 다음 장면)
    public readonly struct MyScene
    {
        public MyScene(int startDs, int eventDs, int endDs, string label, MySceneKind kinds)
        {
            StartDs = startDs;
            EventDs = eventDs;
            EndDs = endDs;
            Label = label;
            Kinds = kinds;
        }

        public int StartDs { get; }
        public int EventDs { get; }
        public int EndDs { get; }
        public string Label { get; }
        public MySceneKind Kinds { get; }   // 장면에 든 내 일의 종류 (묶인 장면은 여럿, MySceneKinds.cs)
        public bool Contains(int timeDs) => timeDs >= StartDs && timeDs < EndDs;
    }

    // "내 플레이" 보기: 경기 기록에서 내 장면을 찾는다 (슛·자유투·리바운드·스틸·블록·턴오버·파울·어시스트 패스)
    public static class MyScenes
    {
        public const int LeadDs = 60;    // 장면 앞 6초부터
        public const int TailDs = 20;    // 장면 뒤 2초까지
        public const int TraceTailDs = 40;   // 좌표 재생: 슛 기록이 공을 던진 순간이라(기존은 공이 떨어진 순간) 4초까지 본다
        public const int ChainDs = 240;  // 같은 공격 안에서 이 시간 안에 다시 내 장면이 나오면 끊지 않고 이어 재생

        public static IReadOnlyList<MyScene> Find(ReplayTimeline timeline, int playerId, int tailDs = TailDs)
        {
            var scenes = new List<MyScene>();
            if (playerId < 0) return scenes;
            IReadOnlyList<ReplayFrame> frames = timeline.Frames;
            int lastIndex = -1;
            for (int i = 0; i < frames.Count; i++)
            {
                GameEvent e = frames[i].Event;
                int at = frames[i].TimeDs;
                bool myFreeThrows = FreeThrowsAt(frames, i, playerId);
                // 내가 파울을 얻었다 (슈팅·테크니컬 자유투·플래그런트, 또는 공격자 파울을 유도)
                bool drawn = e.Type == GameEventType.Foul && e.OtherId == playerId && (myFreeThrows || e.Style == PlayStyle.Charge);
                if (e.PlayerId != playerId && !drawn) continue;
                GameEvent? next = i + 1 < frames.Count ? frames[i + 1].Event : (GameEvent?)null;
                string label = drawn ? DrawnLabel(e) : e.Type == GameEventType.Pass ? AssistLabel(timeline, i, playerId) : LabelOf(timeline, i, next);
                if (label == null) continue;
                if (e.Type == GameEventType.Shot && e.Made && myFreeThrows) label = $"{label} · 앤드원";
                MySceneKind kind = MySceneKinds.Of(e, drawn);
                int tail = TailOf(frames, i, drawn, myFreeThrows, tailDs);
                // 경기 끝 시각의 일도 장면 안에 든다 (Contains는 끝을 포함하지 않는다)
                int start = Math.Max(0, at - LeadDs), end = Math.Max(at + 1, Math.Min(timeline.LengthDs, at + tail));
                bool chained = lastIndex >= 0 && SamePlay(frames, lastIndex, i);
                lastIndex = i;
                // 앞 장면이 끝나고 곧 다음 내 장면이 오면 넘기지 않고 이어서 보여 준다
                if (scenes.Count > 0 && (start <= scenes[scenes.Count - 1].EndDs + JoinGapDs || chained))
                {
                    MyScene last = scenes[scenes.Count - 1];
                    // 이어진 흐름은 "공격 리바운드 → 레이업 성공"처럼 두 장면까지 이름을 잇는다
                    // 블록·앤드원·슈팅 파울·자유투는 묶인 장면에서도 이름에 남긴다
                    bool keep = Highlights.Any(w => label.Contains(w) && !last.Label.Contains(w));
                    string merged = (!last.Label.Contains("→") || keep) && last.Label != label ? $"{last.Label} → {label}" : last.Label;
                    scenes[scenes.Count - 1] = new MyScene(last.StartDs, last.EventDs, Math.Max(last.EndDs, end), merged, last.Kinds | kind);
                    continue;
                }
                scenes.Add(new MyScene(start, at, end, label, kind));
            }
            return scenes;
        }

        public const int MaxFreeThrowTailDs = 150;   // 자유투 연출을 기다리는 최대 시간
        public const int JoinGapDs = 60;             // 앞 장면 끝과 다음 장면 시작이 이만큼 안이면 한 장면으로 잇는다
        public const int QuickTailDs = 15;           // 리바운드·턴오버·자유투 없는 파울: 1.5초 뒤까지
        public const int StealTailDs = 20;           // 스틸: 2초 뒤까지
        public const int MadeTailDs = 20;            // 슛 성공: 공이 들어가고 2초 (좌표 재생은 기록이 공을 놓은 순간이라 0.5초 더)
        public const int AfterResultDs = 10;         // 리바운드·동료 슛처럼 결과를 기다린 장면은 결과 1초 뒤까지
        public const int WaitResultDs = 60;          // 결과를 기다리는 최대 시간
        public const int WaitAssistDs = 150;         // 어시스트 패스: 받은 동료가 몰고 들어가 넣을 때까지 (어시스트로 기록되는 패스는 슛 바로 앞 패스다)

        // 장면이 이 일 뒤로 얼마나 이어지는가 (디자인 결정 2026-11-08: 결과가 바로 나는 일은 짧게, 결과를 봐야 하는 일은 결과까지)
        private static int TailOf(IReadOnlyList<ReplayFrame> frames, int i, bool drawn, bool myFreeThrows, int tailDs)
        {
            GameEvent e = frames[i].Event;
            int flight = Math.Min(Math.Max(0, tailDs - TailDs), 5);   // 좌표 재생이면 슛 기록(공을 놓은 순간)과 공이 들어가는 사이
            int made = MadeTailDs + flight;
            // 자유투는 같은 순간의 슛·파울 뒤에 이어서 연출되므로 장면을 자유투가 끝날 때까지 늘린다 (내 파울로 상대가 던지는 자유투도)
            if (myFreeThrows || (e.Type == GameEventType.Foul && !drawn && FreeThrowsAt(frames, i))) return Math.Max(QuickTailDs, FreeThrowTailDs(frames, i));
            switch (e.Type)
            {
                case GameEventType.Shot when e.Made: return made;
                case GameEventType.Shot:
                case GameEventType.Block:
                    return UntilNext(frames, i, f => f.Type == GameEventType.Rebound, AfterResultDs, made);
                case GameEventType.Pass:
                    return UntilNext(frames, i, f => f.Type == GameEventType.Shot, made, made, WaitAssistDs);   // 어시스트: 동료 슛이 들어가는 것까지
                case GameEventType.Steal: return StealTailDs;
                default: return QuickTailDs;
            }
        }

        // 다음 결과(found)가 나오고 after 뒤까지. 없거나 너무 늦으면 fallback
        private static int UntilNext(IReadOnlyList<ReplayFrame> frames, int i, Func<GameEvent, bool> found, int after, int fallback, int wait = WaitResultDs)
        {
            int at = frames[i].TimeDs;
            for (int k = i + 1; k < frames.Count && frames[k].TimeDs - at <= wait; k++)
            {
                GameEvent e = frames[k].Event;
                if (found(e)) return Math.Max(QuickTailDs, frames[k].TimeDs - at + after);
                if (e.Type == GameEventType.PeriodEnd || e.Type == GameEventType.Turnover) break;
            }
            return fallback;
        }

        // 같은 순간에 누구든 자유투를 던지는가
        private static bool FreeThrowsAt(IReadOnlyList<ReplayFrame> frames, int i)
        {
            int t = frames[i].TimeDs;
            for (int k = i; k < frames.Count && frames[k].TimeDs == t; k++)
            {
                if (frames[k].Event.Type == GameEventType.FreeThrow) return true;
            }
            return false;
        }

        // 묶인 장면 이름에서 빠지면 안 되는 말
        private static readonly string[] Highlights = { "블록", "앤드원", "파울 얻음", "자유투", "버저비터", "앨리웁", "원맨 속공", "유도" };

        private static string DrawnLabel(GameEvent e) =>
            e.Style == PlayStyle.Charge ? "공격자 파울(차징) 유도"
            : e.Style == PlayStyle.Technical ? "테크니컬 자유투"
            : e.Style == PlayStyle.Flagrant ? "플래그런트 파울 얻음"
            : "슈팅 파울 얻음";

        // 같은 순간에 내 자유투가 있는가 (슈팅 파울·앤드원)
        private static bool FreeThrowsAt(IReadOnlyList<ReplayFrame> frames, int i, int playerId)
        {
            int t = frames[i].TimeDs;
            for (int k = i; k < frames.Count && frames[k].TimeDs == t; k++)
            {
                if (frames[k].Event.Type == GameEventType.FreeThrow && frames[k].Event.PlayerId == playerId) return true;
            }
            return false;
        }

        // 자유투가 끝날 때까지: 재생은 다음 이벤트까지 남은 시간의 60% 안에 슛·자유투를 연출한다 (PlayScript)
        private static int FreeThrowTailDs(IReadOnlyList<ReplayFrame> frames, int i)
        {
            int t = frames[i].TimeDs, k = i;
            while (k < frames.Count && frames[k].TimeDs == t) k++;
            int gap = k < frames.Count ? frames[k].TimeDs - t : MaxFreeThrowTailDs;
            return Math.Min(MaxFreeThrowTailDs, Math.Max(TailDs, gap * 6 / 10 + TailDs));
        }

        // 앞 내 장면(from)과 이번 장면(to)이 한 흐름인가: 그 사이에 공격권이 넘어가지 않았고(득점·턴오버·스틸·상대 리바운드·쿼터 끝 없음) 오래 걸리지 않았다.
        // 예: 내 공격 리바운드 → 내 슛, 내 스틸 → 내 속공 레이업
        private static bool SamePlay(IReadOnlyList<ReplayFrame> frames, int from, int to)
        {
            if (frames[to].TimeDs - frames[from].TimeDs > ChainDs) return false;
            int team = frames[to].Event.Team;
            for (int k = from + 1; k < to; k++)
            {
                GameEvent e = frames[k].Event;
                switch (e.Type)
                {
                    case GameEventType.Shot when e.Made:
                    case GameEventType.Turnover:
                    case GameEventType.Steal:
                    case GameEventType.PeriodEnd:
                    case GameEventType.PeriodStart:
                        return false;
                    case GameEventType.Rebound when e.Team != team:
                        return false;
                }
            }
            return true;
        }

        // 지금 보고 있는 장면 순번 (없으면 -1)
        public static int At(IReadOnlyList<MyScene> scenes, int timeDs)
        {
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].Contains(timeDs)) return i;
            }
            return -1;
        }

        // 지금 이후 첫 장면 순번 (없으면 -1)
        public static int Next(IReadOnlyList<MyScene> scenes, int timeDs)
        {
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].StartDs > timeDs) return i;
            }
            return -1;
        }

        // 내가 벤치에 있던 구간들 [시작, 끝) (경기 흐름 막대용)
        public static IReadOnlyList<(int StartDs, int EndDs)> BenchSpans(ReplayTimeline timeline, int playerId)
        {
            var spans = new List<(int, int)>();
            int from = -1;
            foreach (ReplayFrame f in timeline.Frames)
            {
                bool on = f.OnCourt(GameResult.HomeSide).Contains(playerId) || f.OnCourt(GameResult.AwaySide).Contains(playerId);
                if (!on && from < 0) from = f.TimeDs;
                else if (on && from >= 0)
                {
                    if (f.TimeDs > from) spans.Add((from, f.TimeDs));
                    from = -1;
                }
            }
            if (from >= 0 && timeline.LengthDs > from) spans.Add((from, timeline.LengthDs));
            return spans;
        }

        private const int AssistLookDs = 30;   // 패스 뒤 이 안의 첫 슛까지 본다 (어시스트 인정은 2초 안, 중계·박스 스코어와 같은 판정)

        // 내 패스가 어시스트가 됐으면 "어시스트" (단순 연결 패스는 장면이 아니다). 사이에 파울·교체가 끼어도 박스 스코어처럼 센다
        private static string AssistLabel(ReplayTimeline timeline, int i, int playerId)
        {
            IReadOnlyList<ReplayFrame> frames = timeline.Frames;
            for (int k = i + 1; k < frames.Count && frames[k].TimeDs - frames[i].TimeDs <= AssistLookDs; k++)
            {
                if (frames[k].Event.Type == GameEventType.Shot) return timeline.AssisterOf(k) == playerId ? "어시스트" : null;
            }
            return null;
        }

        private static string LabelOf(ReplayTimeline timeline, int i, GameEvent? next)
        {
            GameEvent e = timeline.Frames[i].Event;
            switch (e.Type)
            {
                case GameEventType.Shot:
                    // 골밑 슛은 마무리 종류로 (레이업·골밑슛·풋백슛·덩크·풋백 덩크): 중계와 같은 기준 (프레임 i = 이벤트 i)
                    string kind = e.Shot == ShotKind.Rim ? RimFinishes.Name(RimFinishes.Of(timeline.Result.Events, i), e.Dunk)
                        : e.Dunk ? "덩크" : e.Shot == ShotKind.Three ? "3점슛" : RimFinishes.PaintName(e) ?? "미드레인지";
                    if (!e.Made && next.HasValue && next.Value.Type == GameEventType.Block) return $"{kind} 블록 당함";
                    if (e.Style == PlayStyle.AlleyOop) return "앨리웁 덩크";
                    if (e.Style == PlayStyle.BuzzerBeater) return e.Made ? $"버저비터 {kind}" : $"버저와 함께 {kind} 실패";
                    string prefix = e.Style == PlayStyle.OneManBreak ? "원맨 속공 " : "";
                    return e.Made ? $"{prefix}{kind} 성공" : $"{prefix}{kind} 실패";
                case GameEventType.FreeThrow: return e.Made ? "자유투 성공" : "자유투 실패";
                case GameEventType.Rebound: return e.Offensive ? "공격 리바운드" : "수비 리바운드";
                case GameEventType.Steal: return "스틸";
                case GameEventType.Block: return "블록";
                case GameEventType.Turnover: return "턴오버";
                case GameEventType.Foul: return ReplayTimeline.FoulName(e);   // "수비 파울 · 홀딩", "슈팅 파울", "공격자 파울 · 차징" …
                default: return null;   // 패스는 AssistLabel이 본다
            }
        }
    }
}
