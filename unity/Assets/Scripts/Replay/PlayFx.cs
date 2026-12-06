using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.SpatialTrial;

namespace Basketball.Unity.Replay
{
    // 선수 머리 위에 잠깐 뜨는 플레이 글자 (Resources/PlayFx/<이름>.png, 코덱스로 뽑은 한글 스탬프)
    public enum PlayWord
    {
        Three, DeepThree, MidRange, StepBack, Fadeaway, Layup, CloseShot, Putback, Dunk, AlleyOop, BuzzerBeater, AndOne, OneManBreak,
        Steal, Block, ChaseBlock, Rebound, OffRebound, Pass, Assist,
        Foul, ChargeDrawn, Turnover, ThreeSeconds,
        Drive, Crossover, Feint, PaceChange,
        Screen, Floater, Hook,
        FoulDrawn, Blocked, Stolen,   // 내가 당한 것 ('나만' 보기에서만): 파울 얻음·블록 당함·스틸 당함
        SideStep, LeadPass, Handoff, Backdoor, Switch,   // 규칙 판 36: 사이드스텝 슛·리드 패스·핸드오프·백도어 컷 슛·스크린 스위치
        EuroStep, Spin,   // 규칙 판 36: 유로스텝 레이업 · 스핀 무브 (2026-11-17 사용자: 글자를 띄워 보고 남길지 정한다)
        Turnaround,       // 규칙 판 36: 등지고 받아 돌며 쏜 턴어라운드 점퍼 (연출을 보고 남길지 정한다)
    }

    public readonly struct PlayFxCue
    {
        public PlayFxCue(float at, int playerId, PlayWord word)
        {
            At = at;
            PlayerId = playerId;
            Word = word;
        }

        public float At { get; }         // 재생 위치 (SpatialPlayback 프레임 번호 + 소수): 커서가 여기를 지나면 뜬다
        public int PlayerId { get; }
        public PlayWord Word { get; }
    }

    // 경기 기록에서 글자를 띄울 순간을 뽑는다. 문자 중계 이벤트(슛·블록·스틸·리바운드·패스·어시스트·파울·턴오버)와 좌표 기록의 드리블 기술
    public static class PlayFxCues
    {
        public const float AndOneDelay = 0.5f;     // 앤드원: 슛 글자 뒤에 이만큼(프레임) 늦게 이어서 뜬다
        public const float MoveShare = 0.5f;       // 드리블 기술은 그 동작을 하는 프레임 사이 가운데에서 뜬다
        public const int DriveQuietFrames = 3;     // 다른 드리블 기술 뒤 이 프레임 안의 돌파는 다시 띄우지 않는다
        public const int AssistWindowDs = 20;      // 패스를 받고 이 안에 넣은 슛 = 어시스트 (시뮬 SpatialTuning.AssistWindowDs와 같다)

        // 이미지가 없을 때 대신 쓰는 글자이자 이름표
        public static string Label(PlayWord w)
        {
            switch (w)
            {
                case PlayWord.Three: return "3점슛";
                case PlayWord.DeepThree: return "딥 쓰리";
                case PlayWord.MidRange: return "미드레인지";
                case PlayWord.StepBack: return "스텝백";
                case PlayWord.Fadeaway: return "페이드어웨이";
                case PlayWord.Layup: return "레이업";
                case PlayWord.CloseShot: return "골밑슛";
                case PlayWord.Putback: return "풋백";
                case PlayWord.Dunk: return "덩크!";
                case PlayWord.AlleyOop: return "앨리웁!";
                case PlayWord.BuzzerBeater: return "버저비터!";
                case PlayWord.AndOne: return "앤드원!";
                case PlayWord.OneManBreak: return "원맨 속공";
                case PlayWord.Steal: return "스틸!";
                case PlayWord.Block: return "블록!";
                case PlayWord.ChaseBlock: return "체이스 블록!";
                case PlayWord.Rebound: return "리바운드";
                case PlayWord.OffRebound: return "공격 리바운드";
                case PlayWord.Pass: return "패스";
                case PlayWord.Assist: return "어시스트";
                case PlayWord.Foul: return "파울";
                case PlayWord.ChargeDrawn: return "차징 유도";
                case PlayWord.Turnover: return "턴오버";
                case PlayWord.ThreeSeconds: return "3초 바이올레이션";
                case PlayWord.Drive: return "돌파!";
                case PlayWord.Crossover: return "크로스오버";
                case PlayWord.Feint: return "페이크";
                case PlayWord.Screen: return "스크린!";
                case PlayWord.Floater: return "플로터";
                case PlayWord.Hook: return "훅슛";
                case PlayWord.FoulDrawn: return "파울 얻음";
                case PlayWord.Blocked: return "블록 당함";
                case PlayWord.Stolen: return "스틸 당함";
                case PlayWord.SideStep: return "사이드스텝";
                case PlayWord.LeadPass: return "리드 패스";
                case PlayWord.Handoff: return "핸드오프";
                case PlayWord.Backdoor: return "백도어";
                case PlayWord.Switch: return "스위치";
                case PlayWord.EuroStep: return "유로스텝";
                case PlayWord.Spin: return "스핀 무브";
                case PlayWord.Turnaround: return "턴어라운드";
                default: return "페이스 체인지";
            }
        }

        // 슛 글자 (들어갔든 아니든 쏜 순간에 뜬다. 앨리웁·덩크는 들어간 슛만): 특별한 플레이 → 덩크 → 거리 → 골밑 마무리(레이업·골밑슛·풋백).
        // 버저비터는 슛 글자가 아니다: 들어가면 공이 림에 닿을 때 따로 뜬다
        public static PlayWord ShotWord(IReadOnlyList<GameEvent> events, int i)
        {
            GameEvent e = events[i];
            switch (e.Style)
            {
                case PlayStyle.AlleyOop when e.Made: return PlayWord.AlleyOop;
                case PlayStyle.OneManBreak: return e.Dunk ? PlayWord.Dunk : PlayWord.OneManBreak;
                case PlayStyle.StepBack: return PlayWord.StepBack;
                case PlayStyle.SideStep: return PlayWord.SideStep;
                case PlayStyle.EuroStep: return PlayWord.EuroStep;   // 유로스텝 레이업 (레이업 글자 대신)
                case PlayStyle.Turnaround: return PlayWord.Turnaround;
                case PlayStyle.Fadeaway: return PlayWord.Fadeaway;
                case PlayStyle.DeepThree: return PlayWord.DeepThree;
                case PlayStyle.Floater: return PlayWord.Floater;
                case PlayStyle.Hook: return PlayWord.Hook;
            }
            if (e.Dunk && e.Made) return PlayWord.Dunk;
            switch (e.Shot)
            {
                case ShotKind.Three: return PlayWord.Three;
                case ShotKind.Mid: return PlayWord.MidRange;
            }
            switch (RimFinishes.Of(events, i))
            {
                case RimFinish.Putback: return PlayWord.Putback;
                case RimFinish.CloseShot: return PlayWord.CloseShot;
                default: return PlayWord.Layup;
            }
        }

        // shown(id)인 선수의 글자들, 재생 순서대로. received(id)인 선수에게는 당한 글자(파울 얻음·블록 당함·스틸 당함)도 띄운다 ('나만' 보기)
        public static List<PlayFxCue> Build(SpatialPlayback p, IReadOnlyList<GameEvent> events, Func<int, bool> shown, Func<int, bool> received = null)
        {
            // 같은 자리면 드리블 기술이 먼저: 그 뒤의 스틸·파울 같은 이벤트 글자가 남는다 (안정 정렬)
            var moves = new List<PlayFxCue>();
            var plays = new List<PlayFxCue>();
            AddMoves(p, shown, moves);
            AddScreens(p, shown, moves);
            AddMarks(p, events, shown, moves);
            AddEvents(p, events, shown, received ?? (_ => false), plays);
            return moves.Concat(plays).OrderBy(c => c.At).ToList();
        }

        // 당한 글자가 내 글자를 가리지 않게: 슛 글자는 공을 놓을 때(블록·파울보다 먼저) 뜨고, 앤드원 파울은 앤드원 글자만 띄운다.
        // 스틸당하면 바로 앞 '턴오버' 대신 '스틸 당함' 하나만 (같은 순간이라 한 장만 남는다)
        private static void AddEvents(SpatialPlayback p, IReadOnlyList<GameEvent> events, Func<int, bool> shown, Func<int, bool> received, List<PlayFxCue> cues)
        {
            int count = Math.Min(events.Count, p.EventCount);
            float latest = 0f;
            for (int i = 0; i < count; i++)
            {
                latest = Math.Max(latest, p.EventAt(i));   // 앞 이벤트보다 먼저 보이지 않는다 (TraceDriver와 같다)
                GameEvent e = events[i];
                float at = e.Type == GameEventType.Shot ? ReleaseAt(p, i, latest) : latest;
                if (Mine(e, shown, out PlayWord word, events, i) && !(word == PlayWord.Turnover && StolenNext(events, i, count, received)))
                    cues.Add(new PlayFxCue(at, e.PlayerId, word));
                if (Theirs(e, shown, out PlayWord other, events, i)) cues.Add(new PlayFxCue(latest, e.OtherId, other));
                if (Received(e, received, out PlayWord taken, events, i)) cues.Add(new PlayFxCue(latest, e.OtherId, taken));
                if (e.Type != GameEventType.Shot || !e.Made) continue;
                if (e.Style == PlayStyle.BuzzerBeater && shown(e.PlayerId)) cues.Add(new PlayFxCue(latest, e.PlayerId, PlayWord.BuzzerBeater));
                if (IsAndOne(events, i) && shown(e.PlayerId)) cues.Add(new PlayFxCue(latest + AndOneDelay, e.PlayerId, PlayWord.AndOne));
                if (AssistOf(events, i, out int passer) && shown(passer)) cues.Add(new PlayFxCue(latest, passer, PlayWord.Assist));
            }
        }

        // 이벤트를 한 선수(PlayerId)의 글자
        private static bool Mine(GameEvent e, Func<int, bool> shown, out PlayWord word, IReadOnlyList<GameEvent> events, int i)
        {
            word = default;
            if (e.PlayerId == 0 || !shown(e.PlayerId)) return false;
            switch (e.Type)
            {
                case GameEventType.Shot:
                    word = ShotWord(events, i);
                    return true;
                case GameEventType.Block:
                    word = e.Style == PlayStyle.ChaseBlock ? PlayWord.ChaseBlock : PlayWord.Block;
                    return true;
                case GameEventType.Steal:
                    word = PlayWord.Steal;
                    return true;
                case GameEventType.Pass:
                    word = e.Style == PlayStyle.LeadPass ? PlayWord.LeadPass : e.Style == PlayStyle.Handoff ? PlayWord.Handoff : PlayWord.Pass;   // 골이 되면 공이 림에 닿을 때 어시스트가 이어서 뜬다
                    return true;
                case GameEventType.Rebound:
                    word = e.Offensive ? PlayWord.OffRebound : PlayWord.Rebound;
                    return true;
                case GameEventType.Turnover:
                    word = e.Style == PlayStyle.ThreeSeconds || e.Style == PlayStyle.ThreeSecondsJammed ? PlayWord.ThreeSeconds : PlayWord.Turnover;
                    return true;
                case GameEventType.Foul:
                    word = PlayWord.Foul;
                    return true;
                default:
                    return false;
            }
        }

        // 이벤트를 당한 선수(OtherId)의 글자: 차징 유도 (공격자 파울을 끌어낸 수비수만. 앤드원은 슛에서 띄운다)
        private static bool Theirs(GameEvent e, Func<int, bool> shown, out PlayWord word, IReadOnlyList<GameEvent> events, int i)
        {
            word = PlayWord.ChargeDrawn;
            return e.OtherId != 0 && shown(e.OtherId) && e.Type == GameEventType.Foul && e.Style == PlayStyle.Charge;
        }

        // 내가 당한 글자 (OtherId): 내 슛이 막힘, 공을 뺏김, 파울을 얻음 (차징 유도는 Theirs, 테크니컬·수비 3초는 상대 행동이라 빼고, 앤드원은 앤드원 글자로)
        private static bool Received(GameEvent e, Func<int, bool> received, out PlayWord word, IReadOnlyList<GameEvent> events, int i)
        {
            word = default;
            if (e.OtherId == 0 || !received(e.OtherId)) return false;
            switch (e.Type)
            {
                case GameEventType.Block:
                    word = PlayWord.Blocked;
                    return true;
                case GameEventType.Steal:
                    word = PlayWord.Stolen;
                    return true;
                case GameEventType.Foul when IsFoulDrawn(e) && !IsAndOne(events, i - 1):
                    word = PlayWord.FoulDrawn;
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsFoulDrawn(GameEvent e) =>
            e.Style != PlayStyle.Charge && e.Style != PlayStyle.Technical && e.Style != PlayStyle.DefensiveThreeSeconds;

        // 이 턴오버 바로 뒤가 그 선수에게서 뺏은 스틸이고, 그 선수에게 당한 글자를 띄운다
        private static bool StolenNext(IReadOnlyList<GameEvent> events, int i, int count, Func<int, bool> received)
        {
            if (i + 1 >= count) return false;
            GameEvent e = events[i], s = events[i + 1];
            return s.Type == GameEventType.Steal && s.OtherId == e.PlayerId && received(e.PlayerId);
        }

        // 슛은 공을 놓는 순간에 띄운다 (공이 림에 닿는 순간은 이벤트 자리). 슛 프레임이 아니면 이벤트 자리
        private static float ReleaseAt(SpatialPlayback p, int i, float fallback)
        {
            int leg = p.EventLeg(i);
            return p.IsShotLeg(leg) ? Math.Min(fallback, leg + p.ReleaseAt(leg)) : fallback;
        }

        // 들어간 슛 바로 뒤의 그 슈터에 대한 슈팅 파울 (ReplayTimeline과 같은 기준)
        private static bool IsAndOne(IReadOnlyList<GameEvent> events, int shot)
        {
            if (shot < 0 || shot + 1 >= events.Count) return false;
            GameEvent s = events[shot], f = events[shot + 1];
            return s.Type == GameEventType.Shot && s.Made && f.Type == GameEventType.Foul && f.Offensive && f.TimeDs == s.TimeDs && f.OtherId == s.PlayerId;
        }

        // 2초 안에 같은 팀이 슈터에게 준 마지막 패스 (리바운드·스틸·턴오버로 공이 바뀌었으면 아니다)
        private static bool AssistOf(IReadOnlyList<GameEvent> events, int shot, out int passer)
        {
            passer = 0;
            GameEvent s = events[shot];
            for (int k = shot - 1; k >= 0 && s.TimeDs - events[k].TimeDs <= AssistWindowDs; k--)
            {
                GameEvent e = events[k];
                if (e.Type == GameEventType.Pass)
                {
                    if (e.Team != s.Team || e.OtherId != s.PlayerId) return false;
                    passer = e.PlayerId;
                    return true;
                }
                if (e.Type is GameEventType.Rebound or GameEventType.Steal or GameEventType.Turnover) return false;
            }
            return false;
        }

        public const int ScreenQuietFrames = 4;   // 같은 선수가 이 프레임 안에 다시 건 스크린은 다시 띄우지 않는다

        // 스크린: 공 가진 동료(픽 앤 롤)나 공 없는 동료(오프볼)를 막던 수비를 몸으로 막은 순간, 스크린을 건 선수 머리 위에
        private static void AddScreens(SpatialPlayback p, Func<int, bool> shown, List<PlayFxCue> cues)
        {
            var last = new Dictionary<int, int>();
            for (int f = 1; f <= p.LastFrame; f++)
            {
                int id = p.ScreenerIdAt(f);
                if (id == 0 || !shown(id)) continue;
                if (last.TryGetValue(id, out int was) && f - was < ScreenQuietFrames) continue;
                last[id] = f;
                cues.Add(new PlayFxCue(f - 1 + MoveShare, id, PlayWord.Screen));
            }
        }

        // 드리블 기술: 크로스오버·페이크·페이스 체인지(끌다 치고 나감)는 할 때마다, 곧장 돌파는 한 번 돌파에 한 번
        private static void AddMoves(SpatialPlayback p, Func<int, bool> shown, List<PlayFxCue> cues)
        {
            int lastMoveFrame = int.MinValue / 2, lastMover = 0;
            for (int f = 1; f <= p.LastFrame; f++)
            {
                int holder = p.HolderIdAt(f);
                if (holder == 0 || !shown(holder)) continue;
                if (!MoveWord(p, f, holder, lastMover == holder && f - lastMoveFrame <= DriveQuietFrames, out PlayWord word)) continue;
                cues.Add(new PlayFxCue(f - 1 + MoveShare, holder, word));
                lastMoveFrame = f;
                lastMover = holder;
            }
        }

        private static bool IsDriveMove(int move) => move == SpatialTrace.MoveDrive || move == SpatialTrace.MoveSpin;

        // 규칙 판 36 연출 표시: 스크린에 바꿔 막은 수비에 "스위치" (공 가진 선수를 새로 맡은 쪽 하나), 백도어 컷으로 받아 2초 안에 쏜 선수에 "백도어" (받는 순간)
        private static void AddMarks(SpatialPlayback p, IReadOnlyList<GameEvent> events, Func<int, bool> shown, List<PlayFxCue> cues)
        {
            for (int f = 1; f <= p.LastFrame; f++)
            {
                int switcher = p.SwitchIdAt(f);
                if (switcher != 0 && shown(switcher)) cues.Add(new PlayFxCue(f - 1 + MoveShare, switcher, PlayWord.Switch));
                int cutter = p.BackdoorIdAt(f);
                if (cutter != 0 && shown(cutter)) cues.Add(new PlayFxCue(BackdoorCatchAt(p, events, f - 1, cutter), cutter, PlayWord.Backdoor));
            }
        }

        // 백도어 컷을 한 선수가 공을 받은 순간: 그 슛(프레임 사이 shotLeg) 앞의 마지막 패스. 못 찾으면 슛 프레임 사이 처음
        private static float BackdoorCatchAt(SpatialPlayback p, IReadOnlyList<GameEvent> events, int shotLeg, int cutter)
        {
            int count = Math.Min(events.Count, p.EventCount);
            for (int e = count - 1; e >= 0; e--)
            {
                if (p.EventLeg(e) > shotLeg) continue;
                if (shotLeg - p.EventLeg(e) > BackdoorLookBackFrames) break;
                if (events[e].Type == GameEventType.Pass && events[e].OtherId == cutter) return p.EventAt(e);
            }
            return shotLeg;
        }

        public const int BackdoorLookBackFrames = 5;   // 백도어로 받은 패스는 슛 2.5초 안

        private static bool MoveWord(SpatialPlayback p, int f, int holder, bool justMoved, out PlayWord word)
        {
            word = default;
            switch (p.HandlerMoveAt(f))
            {
                case SpatialTrace.MoveCross:
                    word = PlayWord.Crossover;
                    return true;
                case SpatialTrace.MoveBurst:
                    word = PlayWord.PaceChange;
                    return true;
                case SpatialTrace.MoveFeint:
                    if (p.HandlerMoveAt(f + 1) == SpatialTrace.MoveCross && p.HolderIdAt(f + 1) == holder) return false;   // 바로 꺾으면 크로스오버만
                    word = PlayWord.Feint;
                    return true;
                case SpatialTrace.MoveSideStep:   // 판 36: 옆으로 뛴 뒤 슛 없이 끊기면(파울 등) 뛴 걸음에 띄운다. 슛이 이어지면 슛 글자가 뜬다
                    if (p.SideStepShotAfter(f)) return false;
                    word = PlayWord.SideStep;
                    return true;
                case SpatialTrace.MoveSpin:   // 판 36 스핀 무브: 돌기 시작한 프레임에 "스핀 무브" (돌파 중이어도 띄운다)
                    if (p.HandlerMoveAt(f - 1) == SpatialTrace.MoveSpin && p.HolderIdAt(f - 1) == holder) return false;
                    word = PlayWord.Spin;
                    return true;
                case SpatialTrace.MoveDrive:
                    bool continuing = IsDriveMove(p.HandlerMoveAt(f - 1)) && p.HolderIdAt(f - 1) == holder;
                    if (continuing || justMoved) return false;
                    word = PlayWord.Drive;
                    return true;
                default:
                    return false;
            }
        }
    }
}
