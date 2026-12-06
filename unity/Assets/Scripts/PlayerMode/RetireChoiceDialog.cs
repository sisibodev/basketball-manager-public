using System;
using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 작업 79 은퇴 창 (2026-11-21): 시즌 마무리를 누른 35세 이상 내 선수에게 훈련 · 계약 · 면담 전에 묻는다.
    // 확정 시안 (페이즈 64 P79All, 2026-11-21 사용자 "다듬은 안이 좋은데 …", 확인 단계는 "충분함"):
    //   ① 선택 960 × 540: 작은 글 · 제목 · 내 선수 칸 · 선택 칸 둘 ([계속 뛴다] 금색 / [은퇴한다…] 흰 테두리 → ②)
    //   ② 확인 960 × 590: "되돌릴 수 없음" 붉은 꼬리표 · "정말 은퇴한다" · 내 선수 칸 · 붉은 점 줄 · 오른쪽 아래 [돌아가기] [은퇴한다]
    // [은퇴한다…]를 한 번 눌러서는 은퇴하지 않는다. ②의 [돌아가기]는 ①로
    public static class RetireChoiceDialog
    {
        public const string Name = "RetireDialog", ContinueName = "RetireContinue", AskName = "RetireAsk", ConfirmName = "RetireConfirm", BackName = "RetireBack";
        private const float W = 960f, ChoiceH = 540f, ConfirmH = 590f, Pad = 48f, Top = 40f, ButtonH = 64f;
        private const float EyebrowH = 24f, TitleGap = 6f, TitleH = 44f, BoxGap = 22f, BoxH = 96f;
        private const float BlockGap = 18f, BlockSpace = 16f, BlockPadY = 22f, BlockPadX = 24f, BlockTitleH = 34f, NoteLineH = 29f;   // 17px · 줄 높이 1.7
        private const float ListGap = 20f, ListLineH = 36.5f, ListSpace = 8f, DotSize = 8f;   // 19px · 줄 높이 1.5 + 줄 사이 8
        private static readonly Color Muted = Theme.Hex("#C9CBD0");
        private static readonly Color Down = RulesChoiceDialog.Down;   // 짙은 칸 위 나쁨 #FF9A8F
        private static readonly Color Shade = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.66f);
        private static readonly Color WindowEdge = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color WindowShadow = new Color(0f, 0f, 0f, 0.45f);

        public sealed class Actions
        {
            public Action Continue;
            public Action Ask;       // [은퇴한다…]: 확인으로
            public Action Back;      // 확인에서 돌아가기
            public Action Retire;    // 확인에서 은퇴한다
        }

        // 확인 창이 뜬 직후 [은퇴한다]를 듣지 않는 시간 (초). 테스트는 0으로 둔다
        public static float ConfirmGuardSeconds = 0.4f;
        private static float _confirmOpenedAt;
        private static bool _wasConfirming;
        public static bool ConfirmLocked => _wasConfirming && Time.realtimeSinceStartup - _confirmOpenedAt < ConfirmGuardSeconds;

        // 지금 그리는 단계를 적는다: 확인 창이 처음 뜬 때만 시각을 잰다 (다시 그려도 그대로)
        public static void NoteStep(bool confirming)
        {
            if (confirming && !_wasConfirming) _confirmOpenedAt = Time.realtimeSinceStartup;
            _wasConfirming = confirming;
        }

        public static void Draw(Transform parent, PlayerCareerSession p, bool confirming, Actions actions)
        {
            Image shade = Ui.Rect(parent, "RetireShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            NoteStep(confirming);
            float h = confirming ? ConfirmH : ChoiceH;
            Image window = Ui.Rect(parent, Name, (Ui.Reference.x - W) / 2f, (Ui.Reference.y - h) / 2f, W, h, FixedPalette.Ink, Kit.CardRadius);
            Kit.Drop(window, WindowShadow, 8f);
            Ui.Border(window, WindowEdge);
            Transform d = window.transform;
            Player me = p.Me;
            bool hasTeam = p.Team != null;
            int left = p.ContractYearsAfterThisSeason;
            float w = W - Pad * 2f;

            float y = Top;
            if (confirming) Kit.Tag(d, "Tag", "되돌릴 수 없음", Pad, y, FixedPalette.Bad, Color.white, 14, EyebrowH);
            else Ui.Label(d, "Eyebrow", $"시즌 {p.Year} 종료 · {me?.Age ?? 0}세", Pad, y, w, EyebrowH, 17, Muted, TextAnchor.MiddleLeft);
            y += EyebrowH + TitleGap;
            Ui.Label(d, "Title", confirming ? "정말 은퇴하시겠습니까?" : "은퇴를 생각합니다", Pad, y, w, TitleH, 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += TitleH + BoxGap;
            Summary(d, p, me, Pad, y, w);
            y += BoxH;

            if (confirming) Confirm(d, h, y + ListGap, ConfirmLines(hasTeam, left), actions);
            else Choices(d, h, y + BlockGap, w, hasTeam, left, actions);
        }

        // ① 선택 칸 둘: 왼쪽 계속 뛴다 · 오른쪽 은퇴한다 (칸은 창 아래 여백 40까지)
        private static void Choices(Transform d, float h, float y, float w, bool hasTeam, int left, Actions actions)
        {
            float bw = (w - BlockSpace) / 2f, bh = h - Top - y;
            float btnY = bh - BlockPadY - ButtonH, btnW = bw - BlockPadX * 2f;
            Transform keep = Block(d, "RetireKeep", Pad, y, bw, bh, "계속 뛴다", ("오프시즌으로 넘어갑니다", Muted), (ContinueNote(hasTeam, left), Muted));
            FixedButtons.Gold(keep, ContinueName, "계속 뛴다", BlockPadX, btnY, btnW, ButtonH, () => actions.Continue(), 22);
            Transform quit = Block(d, "RetireQuit", Pad + bw + BlockSpace, y, bw, bh, "은퇴한다",
                ("이번 시즌을 끝으로 코트를 떠납니다", Muted), (LostContractNote(hasTeam, left), Down));
            FixedButtons.Outline(quit, AskName, "은퇴한다…", BlockPadX, btnY, btnW, ButtonH, () => actions.Ask(),
                Color.clear, Color.white, Color.white, 2f, 20);
        }

        // 선택 칸: 이름 26px 굵게 + 설명 줄 17px (빈 줄은 그리지 않는다)
        private static Transform Block(Transform d, string name, float x, float y, float w, float h, string title, params (string text, Color color)[] notes)
        {
            Transform box = Ui.Rect(d, name, x, y, w, h, FixedPalette.InkCell, Kit.CardRadius).transform;
            float tw = w - BlockPadX * 2f;
            Ui.Label(box, "Name", title, BlockPadX, BlockPadY, tw, BlockTitleH, 26, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            float ny = BlockPadY + BlockTitleH + 10f;
            for (int i = 0; i < notes.Length; i++)
            {
                if (string.IsNullOrEmpty(notes[i].text)) continue;
                Ui.Label(box, "Note" + i, notes[i].text, BlockPadX, ny + i * NoteLineH, tw, NoteLineH, 17, notes[i].color, TextAnchor.MiddleLeft);
            }
            return box;
        }

        // ② 붉은 점 줄 + 오른쪽 아래 [돌아가기] [은퇴한다] (①의 [은퇴한다…]는 오른쪽 칸 아래, 여기는 창 오른쪽 아래 끝)
        private static void Confirm(Transform d, float h, float y, IReadOnlyList<string> lines, Actions actions)
        {
            float textH = ListLineH - ListSpace;
            for (int i = 0; i < lines.Count; i++)
            {
                float ly = y + ListSpace + i * ListLineH;
                Ui.Circle(d, "Dot" + i, Pad, ly + (textH - DotSize) / 2f, DotSize, Down, "", 1);
                Ui.Label(d, "Line" + i, lines[i], Pad + DotSize + 12f, ly, W - Pad * 2f - DotSize - 12f, textH, 19, Color.white, TextAnchor.MiddleLeft);
            }
            float by = h - Top - ButtonH;
            const float mainW = 220f, subW = 200f;
            RulesChoiceDialog.RedButton(d, ConfirmName, "은퇴한다", W - Pad - mainW, by, mainW, ButtonH, () => actions.Retire(), 21);
            FixedButtons.Outline(d, BackName, "돌아가기", W - Pad - mainW - 12f - subW, by, subW, ButtonH, () => actions.Back(),
                Color.clear, Color.white, Color.white, 2f, 20);
        }

        // 내 선수 칸: 이름 + 종합 꼬리표 / 이번 시즌 (긴 줄은 글자를 줄여 맞춘다)
        private static void Summary(Transform d, PlayerCareerSession p, Player me, float x, float y, float w)
        {
            Transform box = Ui.Rect(d, "RetireSummary", x, y, w, BoxH, FixedPalette.InkCell, Kit.CardRadius).transform;
            string name = me?.KoreanName ?? "";
            float nameW = Kit.TextWidth(name, 26, FontStyle.Bold) + 4f;
            Ui.Label(box, "Name", name, 28f, 16f, nameW, 34f, 26, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (me != null) Kit.Tag(box, "Ovr", $"종합 {me.DisplayOvr}", 28f + nameW + 12f, 20f, FixedPalette.Gold, FixedPalette.OnGold, 15, 26f);
            string season = SeasonLine(p);
            float sw = w - 56f;
            Ui.Label(box, "Season", season, 28f, 56f, sw, 24f, Kit.FitSize(season, 17, 13, sw, FontStyle.Normal), Muted, TextAnchor.MiddleLeft);
        }

        // "이번 시즌 72경기 · 평균 18.4점 5.1리바운드 4.2어시스트 · 보스턴 랜턴스 48승 34패"
        internal static string SeasonLine(PlayerCareerSession p)
        {
            PlayerSeasonLine line = p.Season.RegularSeasonStats.Find(p.MyId);
            string stats = line == null || line.Games == 0 ? "이번 시즌 출전 기록 없음"
                : $"이번 시즌 {line.Games}경기 · 평균 {line.Points / (float)line.Games:0.0}점 {(line.Orb + line.Drb) / (float)line.Games:0.0}리바운드 {line.Ast / (float)line.Games:0.0}어시스트";
            Team team = p.Team;
            return team == null ? stats : $"{stats} · {team.Identity.KoreanName} {Labels.Record(p.Season.Standings.Of(team.Id))}";
        }

        // ① 왼쪽 칸 둘째 줄: 계약이 남았다 / 이번 시즌으로 끝난다 (FA) / 소속 팀 없음
        public static string ContinueNote(bool hasTeam, int yearsLeft)
        {
            if (!hasTeam) return "소속 팀 없음";
            return yearsLeft > 0 ? $"계약 {yearsLeft}년 남음" : "이번 시즌으로 계약이 끝납니다 (FA)";
        }

        // ① 오른쪽 칸 붉은 둘째 줄 · ② 셋째 줄: 남은 계약이 있을 때만 (없으면 null)
        public static string LostContractNote(bool hasTeam, int yearsLeft) =>
            hasTeam && yearsLeft > 0 ? $"남은 계약 {yearsLeft}년은 없어집니다" : null;

        // ② 붉은 점 줄 (남은 계약 줄은 계약이 남았을 때만)
        public static string[] ConfirmLines(bool hasTeam, int yearsLeft)
        {
            var lines = new List<string> { "되돌릴 수 없습니다", "이 커리어는 이번 시즌으로 끝납니다" };
            string lost = LostContractNote(hasTeam, yearsLeft);
            if (lost != null) lines.Add(lost);
            lines.Add("은퇴식과 커리어 기록으로 넘어갑니다");
            return lines.ToArray();
        }
    }
}
