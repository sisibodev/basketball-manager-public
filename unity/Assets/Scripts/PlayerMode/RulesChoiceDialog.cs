using System;
using System.Collections.Generic;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 규칙 변경 선택 창 (확정 시안 페이즈 54 B안 P62RuleB · P62RuleBRedo, 2026-11-17 사용자 "B안 막대 그림"):
    // 패치로 규칙 판이 올라간 뒤 시즌 도중 세이브를 처음 열면 내 선수 홈 위에 뜬다. 먹색 창 하나에 머리 · 왼쪽 "무엇이 바뀌었나" ·
    // 오른쪽 선택 세 줄(시즌 막대) · 아래 진행 버튼 하나. 닫기 버튼은 없고 뒤 화면은 어둡게 덮여 누를 수 없다.
    // "시즌 처음부터 다시"는 확인 창(RulesChoiceDialog.Confirm.cs)을 한 번 거친다. 시즌 막대는 RulesChoiceDialog.Bar.cs
    public static partial class RulesChoiceDialog
    {
        public enum Pick { Next, Now, Restart }

        public sealed class Actions
        {
            public Action<Pick> Select;     // 줄을 고른다 (창은 그대로)
            public Action Go;               // 아래 진행 버튼 (처음부터 다시면 확인 창으로)
            public Action Back;             // 확인 창 "돌아가기"
            public Action Restart;          // 확인 창 "처음부터 다시 시작"
        }

        private const float X = 260f, Y = 134f, W = 1400f, H = 812f, PadX = 48f, PadTop = 38f, PadBottom = 36f;
        private const float BodyY = 176f, LeftW = 400f, RightX = 476f, RightW = 876f;
        private const float RowH = 150f, RowGap = 12f, LegendH = 20f, RowPadX = 22f, RowPadY = 18f, Radio = 26f, TextW = 330f;
        private const float GoW = 300f, GoH = 60f;
        private const int RowRadius = 14, PanelRadius = 12;

        internal static readonly Color Dim = Theme.Hex("#C9CBD0");
        internal static readonly Color Up = Theme.Hex("#6FD6AE");
        internal static readonly Color Down = Theme.Hex("#FF9A8F");
        private static readonly Color RadioOff = Theme.Hex("#8A8E96");
        private static readonly Color MorePill = Theme.Hex("#45484E");
        private static readonly Color RowLine = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color RedShadow = Theme.Hex("#6E1611");
        private static readonly Color Shade = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.66f);
        private static readonly Color WindowEdge = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color WindowShadow = new Color(0f, 0f, 0f, 0.45f);

        public const string Once = "한 번 고르면 이 업데이트로는 다시 묻지 않습니다.";
        public const string KeepLine = "자금 · 집 · 도구는 지금 그대로 남습니다";
        public const string TitleText = "경기 규칙이 바뀌었습니다";

        // 고르는 창 또는 확인 창 (confirming)
        public static void Draw(Transform parent, PlayerCareerSession p, Pick pick, bool confirming, Actions actions)
        {
            Image shade = Ui.Rect(parent, "RulesShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            if (confirming) DrawConfirm(parent, p, actions);
            else DrawChoice(parent, p, pick, actions);
        }

        private static Transform Window(Transform parent, string name, float x, float y, float w, float h)
        {
            Image window = Ui.Rect(parent, name, x, y, w, h, FixedPalette.Ink, Kit.CardRadius);
            Kit.Drop(window, WindowShadow, 8f);
            Ui.Border(window, WindowEdge);
            return window.transform;
        }

        private static void DrawChoice(Transform parent, PlayerCareerSession p, Pick pick, Actions actions)
        {
            if (pick == Pick.Now && !p.CanApplyRulesNow) pick = Pick.Next;
            Transform d = Window(parent, "RulesChoice", X, Y, W, H);
            SeasonSpot spot = SeasonSpot.Of(p);
            Head(d, p, spot);

            float bodyH = LegendH + RowGap + 3f * RowH + 2f * RowGap;
            Changes(d, p, PadX, BodyY, LeftW, bodyH);

            Ui.Label(d, "PickHead", "언제부터 쓸까요 — 하나를 고르세요", RightX, BodyY, 400f, LegendH, 14, Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            Legend(d, p, RightX + RightW, BodyY);
            float y = BodyY + LegendH + RowGap;
            foreach (Pick key in new[] { Pick.Next, Pick.Now, Pick.Restart })
            {
                Row(d, p, spot, key, key == pick, key != Pick.Now || p.CanApplyRulesNow, RightX, y, actions.Select);
                y += RowH + RowGap;
            }

            float by = H - PadBottom - GoH;
            Ui.Label(d, "Once", Once, PadX, by, 700f, GoH, 15, Dim, TextAnchor.MiddleLeft);
            float gx = W - PadX - GoW;
            if (pick == Pick.Restart) RedButton(d, "RulesGo", "처음부터 다시…", gx, by, GoW, GoH, actions.Go, 20);
            else FixedButtons.Gold(d, "RulesGo", pick == Pick.Next ? "다음 시즌부터 적용" : "지금부터 적용", gx, by, GoW, GoH, () => actions.Go(), 20);
        }

        // 머리: 작은 글(판 34 → 35) · 금색 제목 · 지금 어디까지 치렀는지
        private static void Head(Transform d, PlayerCareerSession p, SeasonSpot spot)
        {
            int from = p.SeasonRulesVersion, to = PlayerCareerSession.NewRulesVersion;
            int steps = RulesChangeNotes.Versions(from, to).Count;
            var parts = new List<(string, bool)> { ("업데이트 뒤 처음 연 세이브 · 규칙 판 ", false), (from.ToString(), true), (" → ", false), (to.ToString(), true) };
            if (steps > 1) parts.Add(($" · {steps}번 바뀜", false));
            Runs(d, "Eyebrow", PadX, PadTop, 24f, 17, Dim, parts);
            Ui.Label(d, "Title", TitleText, PadX, PadTop + 26f, 900f, 44f, 36, FixedPalette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            string now = spot.RegularDone
                ? $"지금은 <b>시즌 {p.Year} · 정규 시즌 {spot.Total}경기</b>를 마쳤습니다. 새 규칙을 언제부터 쓸지 고르세요."
                : $"지금은 <b>시즌 {p.Year} · {spot.Total}경기 중 {spot.Played}경기</b>를 치렀습니다. 새 규칙을 언제부터 쓸지 고르세요.";
            Ui.Label(d, "Now", now, PadX, PadTop + 76f, W - PadX * 2f, 28f, 18, Color.white, TextAnchor.MiddleLeft);
        }

        // 글자 조각을 옆으로 잇는다 (num = Barlow Condensed 숫자, 1.15배)
        private static void Runs(Transform d, string name, float x, float y, float h, int size, Color color, IReadOnlyList<(string text, bool num)> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                (string text, bool num) = parts[i];
                Font font = num ? Ui.Num : Ui.Body;
                int s = num ? Mathf.RoundToInt(size * 1.15f) : size;
                FontStyle style = num ? FontStyle.Bold : FontStyle.Normal;
                float w = Kit.TextWidth(text.Replace(' ', ' '), s, style, font);
                Text label = Ui.Label(d, $"{name} {i}", text, x, y, w + 2f, h, s, color, TextAnchor.MiddleLeft, style, font);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                x += w;
            }
        }

        // 오른쪽 위 범례: 회색 "옛 규칙 (판 34)" · 흰색 "새 규칙 (판 35)" · 금색 세로 줄 "지금"
        private static void Legend(Transform d, PlayerCareerSession p, float right, float y)
        {
            (string text, Color c, float sw, float sh)[] items =
            {
                ($"옛 규칙 (판 {p.SeasonRulesVersion})", OldColor, 22f, 12f),
                ($"새 규칙 (판 {PlayerCareerSession.NewRulesVersion})", NewColor, 22f, 12f),
                ("지금", FixedPalette.Gold, 2f, 16f),
            };
            float x = right;
            for (int i = items.Length - 1; i >= 0; i--)
            {
                float tw = Kit.TextWidth(items[i].text, 14);
                x -= tw;
                Text label = Ui.Label(d, $"Legend {i}", items[i].text, x, y, tw + 2f, LegendH, 14, Dim, TextAnchor.MiddleLeft);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                x -= 6f + items[i].sw;
                Ui.Rect(d, $"Swatch {i}", x, y + (LegendH - items[i].sh) / 2f, items[i].sw, items[i].sh, items[i].c, items[i].sw > 4f ? 3 : 0);
                x -= 18f;
            }
        }

        // 선택 한 줄: 동그란 선택 표시 · 이름 · 꼬리표 · 설명 · 오른쪽 시즌 막대. 못 고르는 줄(지금부터 — 옛 시즌 구조)은 흐리게
        private static void Row(Transform d, PlayerCareerSession p, SeasonSpot spot, Pick key, bool on, bool enabled, float x, float y, Action<Pick> select)
        {
            Button b = Ui.Button(d, $"Rule {key}", "", x, y, RightW, RowH, FixedPalette.InkCell, Color.white, RowRadius,
                enabled ? () => select(key) : (UnityEngine.Events.UnityAction)null);
            ColorBlock colors = b.colors;
            colors.disabledColor = Color.white;   // 흐림은 아래 CanvasGroup으로 (바탕이 비치지 않게)
            b.colors = colors;
            Transform r = b.transform;
            if (!enabled) r.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            FixedButtons.Ring(r, "Ring", 0f, 0f, RightW, RowH, on ? FixedPalette.Gold : RowLine, RowRadius, on ? 3f : 1f);

            FixedButtons.Ring(r, "Radio", RowPadX, RowPadY, Radio, Radio, on ? FixedPalette.Gold : RadioOff, 13, 3f);
            if (on) Ui.Rect(r, "RadioDot", RowPadX + 7f, RowPadY + 7f, 12f, 12f, FixedPalette.Gold, 6).raycastTarget = false;

            float tx = RowPadX + Radio + 16f;
            string name = key == Pick.Next ? "다음 시즌부터 적용" : key == Pick.Now ? "지금부터 새 규칙 적용" : "시즌 처음부터 다시";
            Text title = Ui.Label(r, "Name", name, tx, RowPadY, TextW, 26f, 24, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            float tagX = tx + Kit.TextWidth(name, 24, FontStyle.Bold) + 10f;
            if (key == Pick.Next) Kit.Tag(r, "Tag", "기본", tagX, RowPadY + 1.5f, FixedPalette.Gold, FixedPalette.OnGold, 13, 23f);
            else if (key == Pick.Restart) Kit.Tag(r, "Tag", "되돌릴 수 없음", tagX, RowPadY + 1.5f, FixedPalette.Bad, Color.white, 13, 23f);

            (string text, Color color) = RowText(p, spot, key, enabled);
            float cy = RowPadY + 26f + 8f;
            Text body = Ui.Label(r, "Text", text, tx, cy, TextW, 22f, 15, color);
            cy += Wrapped(body, TextW, 15f * 1.45f);
            if (key == Pick.Restart && !p.HasSeasonStartCopy) Ui.Label(r, "Keep", KeepLine, tx, cy, TextW, 20f, 14, Dim);

            Bar(r, p, spot, key, RightW - RowPadX - BarW - 8f - NextW, RowPadY + 40f);
        }

        // 줄 설명 글과 색 (좋은 것 초록 · 잃는 것 붉은색 · 못 고르면 회색)
        internal static (string text, Color color) RowText(PlayerCareerSession p, SeasonSpot spot, Pick key, bool enabled)
        {
            switch (key)
            {
                case Pick.Next:
                    return ("이번 시즌이 한 가지 규칙으로 끝납니다", Up);
                case Pick.Now:
                    if (!enabled) return ($"이 시즌은 옛 시즌 구조(판 {p.SeasonRulesVersion})라 도중에 바꿀 수 없습니다", Dim);
                    return (spot.RegularDone
                        ? "한 시즌에 규칙이 둘 — 정규 시즌은 옛 규칙, 남은 플레이오프는 새 규칙으로 치른 기록이 남습니다"
                        : $"한 시즌에 규칙이 둘 — 앞 {spot.Played}경기는 옛 규칙, 뒤 {spot.Rest}경기는 새 규칙으로 치른 기록 · 순위가 남습니다", Down);
                default:
                    return (p.HasSeasonStartCopy
                        ? "이번 시즌 경기 결과 · 기록 · 순위 · 성장 · 이적과 그동안 번 돈 · 산 것이 모두 사라집니다"
                        : "이번 시즌 경기 결과 · 기록 · 순위 · 성장 · 이적이 모두 사라집니다", Down);
            }
        }

        // 왼쪽 "무엇이 바뀌었나": 규칙마다 이름(금색) + 설명. 여러 판이면 "판 35" 머리로 묶어 최신부터. 넘치면 스크롤 + 아래 가운데 ↓
        private static void Changes(Transform d, PlayerCareerSession p, float x, float y, float w, float h)
        {
            const float padX = 22f, padY = 14f, headH = 22f;
            Transform box = Ui.Rect(d, "Changes", x, y, w, h, FixedPalette.InkCell, PanelRadius).transform;
            Ui.Label(box, "Head", "무엇이 바뀌었나", padX, padY, w - padX * 2f, 20f, 14, Dim, TextAnchor.MiddleLeft, FontStyle.Bold);

            float vw = w - padX * 2f, vh = h - padY * 2f - headH;
            RectTransform viewport = Ui.Box(box, "ChangesBody", padX, padY + headH, vw, vh);
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);   // 휠 · 끌기를 받는다
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Ui.Box(viewport, "Content", 0f, 0f, vw, vh);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            IReadOnlyList<int> versions = RulesChangeNotes.Versions(p.SeasonRulesVersion, PlayerCareerSession.NewRulesVersion);
            float cy = 0f;
            foreach (int v in versions)
            {
                if (versions.Count > 1)
                {
                    Ui.Label(content, $"Version {v}", $"판 {v}", 0f, cy + 4f, vw, 20f, 14, Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cy += 28f;
                }
                foreach (RulesChangeNotes.Change c in RulesChangeNotes.Of(v))
                {
                    Ui.Label(content, $"Rule {v} {c.Name}", c.Name, 0f, cy, vw, 26f, 18, FixedPalette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cy += 28f;
                    Text text = Ui.Label(content, $"RuleText {v} {c.Name}", c.Text, 0f, cy, vw, 22f, 15, Color.white);
                    cy += Wrapped(text, vw, 15f * 1.5f) + 14f;
                }
            }
            content.sizeDelta = new Vector2(vw, Mathf.Max(vh, cy));
            if (cy <= vh) return;
            // 내용이 더 있으면 아래 가운데에 화살표만 (업데이트 소식 창과 같다)
            const float arrow = 30f;
            Image pill = Ui.Rect(box, "MoreHint", (w - arrow) / 2f, h - arrow - 6f, arrow, arrow, MorePill, 15);
            pill.raycastTarget = false;
            Ui.Label(pill.transform, "Text", "↓", 0f, 0f, arrow, arrow, 17, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 줄을 바꿔 쓴 글의 높이 (lineH = 한 줄 높이). 글 칸 높이도 거기에 맞춘다
        internal static float Wrapped(Text label, float width, float lineH)
        {
            label.lineSpacing = 1.1f;
            TextGenerator lines = label.cachedTextGeneratorForLayout;
            lines.Populate(label.text, label.GetGenerationSettings(new Vector2(width, 0f)));
            float h = Mathf.Max(1, lines.lineCount) * lineH;
            label.rectTransform.sizeDelta = new Vector2(width, h);
            return h;
        }

        // 되돌릴 수 없는 일: 빨강 채움 + 흰 글자 + 짙은 빨강 그림자
        internal static Button RedButton(Transform parent, string name, string label, float x, float y, float w, float h, Action onClick, int fontSize)
        {
            Button b = Ui.Button(parent, name, label, x, y, w, h, FixedPalette.Bad, Color.white, Kit.ButtonRadius, () => onClick(), fontSize: fontSize);
            Kit.Drop(b.targetGraphic, RedShadow, 4f);
            return b;
        }
    }
}
