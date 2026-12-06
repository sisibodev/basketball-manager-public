using System.Collections.Generic;
using Basketball.Sim.Game;

namespace Basketball.Sim.Replay
{
    // 골밑 슛(덩크 포함)의 마무리 종류. 중계·경기 화면·내 활약 장면이 같은 이름을 쓴다
    public enum RimFinish
    {
        Layup,      // 골대 쪽으로 달려가며 올려 놓는다
        CloseShot,  // 골밑에서 제자리로 뛰어 쏜다
        Putback,    // 공격 리바운드를 잡자마자 쏜다
    }

    public static class RimFinishes
    {
        public const int PutbackGapDs = 10;   // 공격 리바운드를 잡고 이 안에 그 선수가 쏜 골밑 슛 = 풋백 (예전 경기 어림)
        private const int AssistWindowDs = SpatialSim.SpatialTuning.AssistWindowDs;

        // 규칙 판 28부터는 시뮬이 기록한 마무리. 그 전 경기는 이벤트로 어림한다:
        // 풋백 모양 → 풋백, 속공·혼자 몰고 들어감 → 레이업, 패스를 받아 바로 → 골밑슛
        public static RimFinish Of(IReadOnlyList<GameEvent> events, int i)
        {
            GameEvent e = events[i];
            switch (e.Style)
            {
                case PlayStyle.Layup: return RimFinish.Layup;
                case PlayStyle.EuroStep: return RimFinish.Layup;      // 판 36: 유로스텝도 레이업
                case PlayStyle.CloseShot: return RimFinish.CloseShot;
                case PlayStyle.DropStep: return RimFinish.CloseShot;  // 판 36: 드롭스텝은 골밑에서 돌아 올린다
                case PlayStyle.Putback: return RimFinish.Putback;
                case PlayStyle.AlleyOop: return RimFinish.CloseShot;
                case PlayStyle.OneManBreak: return RimFinish.Layup;
            }
            if (IsPutback(events, i)) return RimFinish.Putback;
            if (e.FastBreak) return RimFinish.Layup;
            return AfterPass(events, i) ? RimFinish.CloseShot : RimFinish.Layup;
        }

        // 앞뒤 이벤트 없이 슛 하나만 볼 때: 기록이 없으면 레이업
        public static RimFinish OfStyle(GameEvent e)
        {
            switch (e.Style)
            {
                case PlayStyle.CloseShot:
                case PlayStyle.DropStep:
                case PlayStyle.AlleyOop: return RimFinish.CloseShot;
                case PlayStyle.Putback: return RimFinish.Putback;
                default: return RimFinish.Layup;
            }
        }

        // 규칙 판 30: 골밑(4ft) 밖 페인트 슛의 이름 (플로터·훅슛). 아니면 null
        public static string? PaintName(GameEvent e) => e.Style switch
        {
            PlayStyle.Floater => "플로터",
            PlayStyle.Hook => "훅슛",
            _ => null,
        };

        // 덩크면 덩크 (풋백은 풋백 덩크)
        public static string Name(RimFinish finish, bool dunk)
        {
            if (finish == RimFinish.Putback) return dunk ? "풋백 덩크" : "풋백슛";
            if (dunk) return "덩크";
            return finish == RimFinish.Layup ? "레이업" : "골밑슛";
        }

        // 바로 앞(패스 말고)이 같은 선수의 공격 리바운드이고 곧바로 쏜 골밑 슛
        private static bool IsPutback(IReadOnlyList<GameEvent> events, int i)
        {
            GameEvent shot = events[i];
            for (int k = i - 1; k >= 0; k--)
            {
                GameEvent before = events[k];
                if (before.Type == GameEventType.Pass) return false;
                if (before.Type != GameEventType.Rebound) continue;
                return before.Offensive && before.PlayerId == shot.PlayerId && shot.TimeDs - before.TimeDs <= PutbackGapDs;
            }
            return false;
        }

        // 2초 안에 같은 팀의 패스를 받아 쏜 슛 (리바운드·스틸로 공이 바뀌었으면 아니다)
        private static bool AfterPass(IReadOnlyList<GameEvent> events, int i)
        {
            GameEvent shot = events[i];
            for (int k = i - 1; k >= 0 && shot.TimeDs - events[k].TimeDs <= AssistWindowDs; k--)
            {
                GameEvent before = events[k];
                if (before.Type == GameEventType.Pass) return before.Team == shot.Team && before.OtherId == shot.PlayerId;
                if (before.Type is GameEventType.Rebound or GameEventType.Steal or GameEventType.Turnover) return false;
            }
            return false;
        }
    }
}
