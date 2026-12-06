using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 도움말 · 작전 카드 탭 (육성 모드, 확정 시안 D13-01 분류별 카드 · D13-02 상성표).
    // 상성 자료는 TacticCardInfo의 강함 · 약함, 설명 · 효과 · 부작용은 TacticBookPage.Entries를 그대로 쓴다.
    // 감독 모드 도움말 · 도움말 창 · 경기 중 작전 팝업 · 작전 안내 화면은 예전 그리기를 그대로 쓴다
    public static partial class HelpTacticCards
    {
        public const string OursLabel = "우리 팀 기조";
        private const float BandH = 46f, CardPad = 14f, KeyW = 46f, KeyGap = 6f;
        private const float StatChipH = 30f, StatChipGap = 5f, MatchChipH = 26f, MatchChipGap = 4f;
        private const float GridGap = 12f, HeadH = 24f, SectionGap = 10f, BarPad = 6f;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        // 분류 색 (시안 D13 고정 색: 공격 · 수비 · 운영). 작전 안내 화면의 색과는 따로 둔다
        private static readonly Color OffenseColor = new Color32(0xB9, 0x3A, 0x0E, 0xFF);
        private static readonly Color DefenseColor = new Color32(0x0F, 0x5E, 0x86, 0xFF);
        private static readonly Color OperationColor = new Color32(0x1F, 0x7A, 0x4D, 0xFF);

        public static Color KindColor(CardKind kind) => kind == CardKind.Offense ? OffenseColor : kind == CardKind.Defense ? DefenseColor : OperationColor;

        public static List<TacticBookPage.Entry> OfKind(CardKind kind) =>
            TacticBookPage.Entries.Where(e => TacticCardInfo.Get(e.Id).Kind == kind).ToList();

        // 제목 위 작은 글 ("작전 카드 · 12장")
        public static string Count => $"작전 카드 · {TacticBookPage.Entries.Count}장";

        // ── [카드 | 상성표] 전환 (짙은 판 안, 고른 쪽은 보조 강조색). 버튼 이름은 "HelpCardsView Cards" / "HelpCardsView Table" ──

        private static readonly (string label, bool table)[] Views = { ("카드", false), ("상성표", true) };

        public static float ToggleWidth(int fontSize) =>
            BarPad * 2f + Views.Sum(v => Kit.TextWidth(v.label, fontSize, FontStyle.Bold) + 40f) + (Views.Length - 1) * BarPad;

        public static void Toggle(Transform parent, float x, float y, bool table, Theme t, Action<bool> pick, float tabH = 52f, int fontSize = 18)
        {
            Image box = Ui.Rect(parent, "HelpCardsViews", x, y, ToggleWidth(fontSize), tabH + BarPad * 2f, t.Dark, 16);
            float cx = BarPad;
            foreach ((string label, bool isTable) in Views)
            {
                bool captured = isTable, on = isTable == table;
                float w = Kit.TextWidth(label, fontSize, FontStyle.Bold) + 40f;
                Button b = Ui.Button(box.transform, $"HelpCardsView {(isTable ? "Table" : "Cards")}", label, cx, BarPad, w, tabH, on ? t.Me : Clear,
                    on ? t.MeOn : t.SideText, 11, () => pick(captured), fontSize: fontSize);
                Text text = b.GetComponentInChildren<Text>();
                text.color = on ? t.MeOn : t.SideText;
                text.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                cx += w + BarPad;
            }
        }

        // ── 카드 보기 (D13-01): 윗줄 공격 6장, 아랫줄 수비 4장 + 운영 2장. 줄 머리에 분류 이름과 장 수 ──

        public static void Cards(Transform parent, float x, float y, float w, float h, Theme t, TacticCardId? ours)
        {
            const int Columns = 6;
            float cw = (w - GridGap * (Columns - 1)) / Columns;
            float rowH = (h - HeadH * 2f - SectionGap * 3f) / 2f;
            List<TacticBookPage.Entry> offense = OfKind(CardKind.Offense), defense = OfKind(CardKind.Defense), operation = OfKind(CardKind.Operation);

            RowHead(parent, CardKind.Offense, offense.Count, "우리 공격을 어떻게 풀지", x, y, t);
            float gy = y + HeadH + SectionGap;
            CardRow(parent, offense, x, gy, cw, rowH, t, ours);

            float y2 = gy + rowH + SectionGap;
            RowHead(parent, CardKind.Defense, defense.Count, "상대 공격을 어떻게 막을지", x, y2, t);
            RowHead(parent, CardKind.Operation, operation.Count, "체력과 속도 조절", x + defense.Count * (cw + GridGap), y2, t);
            CardRow(parent, defense.Concat(operation).ToList(), x, y2 + HeadH + SectionGap, cw, rowH, t, ours);
        }

        private static void CardRow(Transform parent, List<TacticBookPage.Entry> entries, float x, float y, float cw, float ch, Theme t, TacticCardId? ours)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                TacticBookPage.Entry e = entries[i];
                Card(parent, $"HelpCard {e.Id}", t, e, x + i * (cw + GridGap), y, cw, ch, e.Id == ours);
            }
        }

        // 줄 머리: 분류 색 네모(흰 테두리) + 분류 이름 + "n장 · 설명" (바탕 위 글자)
        private static void RowHead(Transform parent, CardKind kind, int count, string about, float x, float y, Theme t)
        {
            string key = kind.ToString();
            Image dot = Ui.Rect(parent, $"KindDot {key}", x + 2f, y + (HeadH - 16f) / 2f, 16f, 16f, KindColor(kind), 4);
            Ui.Border(dot, Color.white, 2f);
            string name = TacticCardInfo.KindLabel(kind);
            float nw = Kit.TextWidth(name, 20, FontStyle.Bold) + 4f;
            Ui.Label(parent, $"KindHead {key}", name, x + 28f, y, nw, HeadH, 20, t.BgText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(parent, $"KindSub {key}", $"{count}장 · {about}", x + 28f + nw + 8f, y, 400f, HeadH, 14, t.BgSub, TextAnchor.MiddleLeft);
        }

        // ── 카드 한 장: 분류 색 머리띠 + 이름, 한 줄 설명, 효과 · 부작용 칩, ▲ 강함 · ▼ 약함 작전 칩.
        // h <= 0 이면 내용 높이에 맞춘다. 우리 팀 기조는 금색 테두리 + "우리 팀 기조" 칩. 그린 높이를 돌려준다 ──

        public static float Card(Transform parent, string name, Theme t, TacticBookPage.Entry e, float x, float y, float w, float h, bool ours)
        {
            TacticCardInfo info = TacticCardInfo.Get(e.Id);
            Image card = Ui.Card(parent, name, x, y, w, h > 0f ? h : 100f, t);
            if (ours) Ui.Border(card, t.Me, 3f);
            Transform c = card.transform;
            Head(c, TacticCatalog.Get(e.Id).Name, KindColor(info.Kind), w, t, ours);

            float inner = w - CardPad * 2f, cy = BandH + 10f;
            Ui.Label(c, "About", e.About, CardPad, cy, inner, 40f, 14, t.Sub);
            cy += 40f + 8f;
            cy = StatRow(c, "Gain", "효과", e.Gain, cy, w, t.GoodBg, t.GoodText) + 8f;
            cy = StatRow(c, "Cost", "부작용", e.Cost, cy, w, t.BadBg, t.BadText) + 8f;
            Ui.Rect(c, "MatchLine", CardPad, cy, inner, 1f, t.Line);
            cy += 9f;
            cy = MatchRow(c, "Strong", "▲ 강함", info.StrongAgainst, cy, w, t) + 8f;
            cy = MatchRow(c, "Weak", "▼ 약함", info.WeakAgainst, cy, w, t) + 12f;
            if (h > 0f) return h;
            card.rectTransform.sizeDelta = new Vector2(w, cy);
            return cy;
        }

        // 머리띠 (위쪽만 둥글게) + 이름 + 우리 팀 기조 칩
        private static void Head(Transform c, string name, Color fill, float w, Theme t, bool ours)
        {
            Ui.Rect(c, "Band", 0f, 0f, w, BandH, fill, t.Radius);
            Ui.Rect(c, "BandSquare", 0f, BandH - t.Radius, w, t.Radius, fill);
            float tagW = ours ? Kit.TextWidth(OursLabel, 12, FontStyle.Bold) + 18f : 0f;
            Ui.Label(c, "Name", name, CardPad, 0f, w - CardPad * 2f - (ours ? tagW + 8f : 0f), BandH, 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (!ours) return;
            Image tag = Ui.Rect(c, "OursTag", w - CardPad - tagW, (BandH - 22f) / 2f, tagW, 22f, t.Me, 11);
            Ui.Label(tag.transform, "Text", OursLabel, 0f, 0f, tagW, 22f, 12, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 효과 · 부작용 줄: 왼쪽 이름 + 칩 (칩 안 숫자는 숫자 글꼴). 줄 아래 y를 돌려준다
        private static float StatRow(Transform c, string key, string label, IReadOnlyList<string> items, float y, float w, Color fill, Color ink)
        {
            Ui.Label(c, $"{key}Key", label, CardPad, y + 6f, KeyW, 18f, 13, ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            float x0 = CardPad + KeyW + KeyGap;
            List<float> widths = items.Select(StatChipWidth).ToList();
            List<Vector2> at = Place(widths, x0, w - CardPad, w - 4f, y, StatChipH, StatChipGap, out float bottom);
            for (int i = 0; i < items.Count; i++) StatChip(c, $"{key} {i}", items[i], at[i].x, at[i].y, widths[i], fill, ink);
            return bottom;
        }

        // "3점 시도 +30%" → ("3점 시도", "+30%"). 숫자가 없는 끝말("감소")도 굵게 따로 쓴다
        private static (string word, string tail) Split(string text)
        {
            int i = text.LastIndexOf(' ');
            return i < 0 ? (text, "") : (text.Substring(0, i), text.Substring(i + 1));
        }

        private static (Font font, int size) TailFont(string tail)
        {
            Font font = Kit.NumFont(tail);
            return font == Ui.Num ? (font, 20) : (font, 15);
        }

        private static float StatChipWidth(string text)
        {
            (string word, string tail) = Split(text);
            (Font font, int size) = TailFont(tail);
            float tw = tail.Length > 0 ? 6f + Kit.TextWidth(tail, size, FontStyle.Bold, font) : 0f;
            return 20f + Kit.TextWidth(word, 15, FontStyle.Bold) + tw + 2f;
        }

        private static void StatChip(Transform c, string name, string text, float x, float y, float w, Color fill, Color ink)
        {
            (string word, string tail) = Split(text);
            Image chip = Ui.Rect(c, name, x, y, w, StatChipH, fill, 8);
            float ww = Kit.TextWidth(word, 15, FontStyle.Bold) + 2f;
            Ui.Label(chip.transform, "Text", word, 10f, 0f, ww + 4f, StatChipH, 15, ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (tail.Length == 0) return;
            (Font font, int size) = TailFont(tail);
            Ui.Label(chip.transform, "Value", tail, 10f + ww + 4f, 0f, Mathf.Max(10f, w - ww - 14f), StatChipH, size, ink, TextAnchor.MiddleLeft, FontStyle.Bold, font);
        }

        // ▲ 강함 · ▼ 약함 줄: 상대 작전 이름 칩(앞에 그 작전의 분류 색 점). 없으면 "없음"
        private static float MatchRow(Transform c, string key, string label, IReadOnlyList<TacticCardId> ids, float y, float w, Theme t)
        {
            Ui.Label(c, $"{key}Key", label, CardPad, y + 4f, KeyW + 6f, 18f, 13, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float x0 = CardPad + KeyW + KeyGap;
            if (ids.Count == 0)
            {
                Ui.Label(c, $"{key}None", "없음", x0, y, 120f, MatchChipH, 14, t.Sub, TextAnchor.MiddleLeft);
                return y + MatchChipH;
            }
            List<float> widths = ids.Select(id => MatchChipWidth(id, 14)).ToList();
            List<Vector2> at = Place(widths, x0, w - CardPad, w - 4f, y, MatchChipH, MatchChipGap, out float bottom);
            for (int i = 0; i < ids.Count; i++) MatchChip(c, $"{key} {ids[i]}", ids[i], at[i].x, at[i].y, widths[i], MatchChipH, 14, t, null);
            return bottom;
        }

        private static float MatchChipWidth(TacticCardId id, int fontSize) =>
            7f + 10f + 6f + Kit.TextWidth(TacticCatalog.Get(id).Name, fontSize, FontStyle.Bold) + 2f + 9f;

        // 작전 이름 칩 (흰 바탕 · 옅은 테두리 · 분류 색 점). onClick이 있으면 누를 수 있다
        private static void MatchChip(Transform c, string name, TacticCardId id, float x, float y, float w, float h, int fontSize, Theme t, Action onClick)
        {
            Image chip;
            if (onClick != null) chip = Ui.Button(c, name, "", x, y, w, h, t.Panel, t.Text, 8, () => onClick(), t.Line2).GetComponent<Image>();
            else
            {
                chip = Ui.Rect(c, name, x, y, w, h, t.Panel, 8);
                Ui.Border(chip, t.Line2);
            }
            Ui.Rect(chip.transform, "Dot", 7f, (h - 10f) / 2f, 10f, 10f, KindColor(TacticCardInfo.Get(id).Kind), 3);
            Ui.Label(chip.transform, "Text", TacticCatalog.Get(id).Name, 23f, 0f, w - 23f, h, fontSize, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 칩을 줄 바꿈하며 놓는다. 한 줄에도 다 못 들어가는 긴 칩은 hardMax까지만 넘친다. 마지막 줄 아래 y를 돌려준다
        private static List<Vector2> Place(IList<float> widths, float x0, float xMax, float hardMax, float y, float h, float gap, out float bottom)
        {
            var at = new List<Vector2>(widths.Count);
            float x = x0;
            for (int i = 0; i < widths.Count; i++)
            {
                if (x > x0 && x + widths[i] > xMax)
                {
                    x = x0;
                    y += h + gap;
                }
                if (x + widths[i] > hardMax) widths[i] = hardMax - x;
                at.Add(new Vector2(x, y));
                x += widths[i] + gap;
            }
            bottom = y + h;
            return at;
        }
    }
}
