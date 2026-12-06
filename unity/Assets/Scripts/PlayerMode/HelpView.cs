using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 도움말 본문 그리기 (확정 시안 D04-13 · 14, 창은 D06-06 · 08): 도움말 화면(육성 모드)과 도움말 창이 함께 쓴다.
    // 능력치 = 무리별 4열 카드(머리 띠 + 줄), 작전 카드 4열, 스킬 4열, 훈련과 성장 · 경기 팁 = 3열 카드(머리 띠 + 번호 줄)
    public static class HelpView
    {
        private const float Gap = 16f, WindowGap = 14f, BarPad = 6f;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        // ── 탭 줄 (짙은 판 안, 고른 탭은 보조 강조색). 버튼 이름은 "HelpTab {탭}" ──

        public static float TabsWidth(IReadOnlyList<HelpPage.Tab> tabs, int fontSize) =>
            BarPad * 2f + tabs.Sum(tab => Kit.TextWidth(HelpContent.TabName(tab), fontSize, FontStyle.Bold) + 40f) + (tabs.Count - 1) * BarPad;

        public static void Tabs(Transform parent, float x, float y, IReadOnlyList<HelpPage.Tab> tabs, HelpPage.Tab selected, Theme t, Color bar,
            Action<HelpPage.Tab> pick, float tabH = 52f, int fontSize = 18)
        {
            Image box = Ui.Rect(parent, "HelpTabs", x, y, TabsWidth(tabs, fontSize), tabH + BarPad * 2f, bar, 16);
            float cx = BarPad;
            foreach (HelpPage.Tab tab in tabs)
            {
                HelpPage.Tab captured = tab;
                string name = HelpContent.TabName(tab);
                float w = Kit.TextWidth(name, fontSize, FontStyle.Bold) + 40f;
                bool on = tab == selected;
                Button b = Ui.Button(box.transform, $"HelpTab {tab}", name, cx, BarPad, w, tabH, on ? t.Me : Clear, on ? t.MeOn : t.SideText, 11,
                    () => pick(captured), fontSize: fontSize);
                Text label = b.GetComponentInChildren<Text>();
                label.color = on ? t.MeOn : t.SideText;
                label.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                cx += w + BarPad;
            }
        }

        // ── 본문: (x, y)부터 w × h 안에. window = 도움말 창 안 (칸이 조금 작고 그림자 없음) ──

        public static void Body(Transform parent, HelpPage.Tab tab, float x, float y, float w, float h, Theme t, bool player, bool window)
        {
            switch (tab)
            {
                case HelpPage.Tab.Ratings: Ratings(parent, x, y, w, t, window); break;
                case HelpPage.Tab.Cards: Cards(parent, x, y, w, h, t, window); break;
                case HelpPage.Tab.Skills: Skills(parent, x, y, w, h, t, window); break;
                case HelpPage.Tab.Growth: Sections(parent, HelpContent.GrowthSections(), x, y, w, h, t, window); break;
                default: Sections(parent, HelpContent.TipSections(player), x, y, w, h, t, window); break;
            }
        }

        // 능력치 탭의 표 높이 (아래 설명 줄을 놓을 자리)
        public static float RatingsHeight(bool window) =>
            (window ? 48f : 56f) + HelpContent.Ratings.Max(g => g.items.Length) * (window ? 82f : 92f) + 12f;

        // 카드 바탕: 화면은 그림자 카드, 창 안은 옅은 칸
        private static Transform Box(Transform parent, string name, float x, float y, float w, float h, Theme t, bool window) =>
            window ? Ui.Rect(parent, name, x, y, w, h, t.Panel2, 14).transform : Ui.Card(parent, name, x, y, w, h, t).transform;

        // 카드 머리 띠 (위쪽만 둥글게)
        private static void Band(Transform card, float w, float h, Color fill, Theme t, bool window)
        {
            int radius = window ? 14 : t.Radius;
            Ui.Rect(card, "Band", 0f, 0f, w, h, fill, radius);
            Ui.Rect(card, "BandSquare", 0f, h - radius, w, radius, fill);
        }

        // ── 능력치: 무리별 4열 ──

        private static Color GroupColor(int group, Theme t, bool window)
        {
            if (window) return t.AccentText;
            switch (group)
            {
                case 0: return t.Accent;
                case 1: return Color.Lerp(t.Home, Color.black, 0.45f);
                case 2: return t.GoodText;
                default: return t.Dark;
            }
        }

        private static void Ratings(Transform parent, float x, float y, float w, Theme t, bool window)
        {
            float gap = window ? WindowGap : Gap, headH = window ? 48f : 56f, rowH = window ? 82f : 92f;
            int nameSize = window ? 19 : 21, roleSize = window ? 15 : 16;
            var groups = HelpContent.Ratings;
            float cw = (w - gap * (groups.Length - 1)) / groups.Length;
            for (int i = 0; i < groups.Length; i++)
            {
                (string group, (string name, string role)[] items) = groups[i];
                float ch = headH + items.Length * rowH + 12f;
                Transform c = Box(parent, $"Group {group}", x + i * (cw + gap), y, cw, ch, t, window);
                Color band = GroupColor(i, t, window);
                Band(c, cw, headH, band, t, window);
                Color onBand = band == t.Accent ? t.OnAccent : Color.white;
                Ui.Label(c, "Head", group, 22f, 0f, cw - 120f, headH, window ? 21 : 24, onBand, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, "Count", $"{items.Length}<size=15>개</size>", cw - 122f, 0f, 100f, headH, 24, onBand, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
                for (int k = 0; k < items.Length; k++)
                {
                    float ry = headH + 6f + k * rowH;
                    if (k > 0) Ui.Rect(c, "Line", 20f, ry, cw - 40f, 1f, t.Line);
                    Ui.Label(c, $"Name {items[k].name}", items[k].name, 22f, ry + 12f, cw - 44f, 28f, nameSize, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                    Ui.Label(c, $"Role {items[k].name}", items[k].role, 22f, ry + 42f, cw - 44f, rowH - 44f, roleSize, t.Sub);
                }
            }
        }

        // ── 작전 카드: 12장을 4열로 ──

        private static void Cards(Transform parent, float x, float y, float w, float h, Theme t, bool window)
        {
            const int Columns = 4;
            float gap = window ? WindowGap : Gap;
            IReadOnlyList<TacticBookPage.Entry> entries = TacticBookPage.Entries;
            int rows = Mathf.CeilToInt(entries.Count / (float)Columns);
            float cw = (w - gap * (Columns - 1)) / Columns, ch = (h - gap * (rows - 1)) / rows;
            string good = ColorUtility.ToHtmlStringRGB(t.GoodText), bad = ColorUtility.ToHtmlStringRGB(t.BadText);
            int size = window ? 14 : 15;
            for (int i = 0; i < entries.Count; i++)
            {
                TacticBookPage.Entry e = entries[i];
                TacticCardInfo info = TacticCardInfo.Get(e.Id);
                Transform c = Box(parent, $"HelpCard {e.Id}", x + i % Columns * (cw + gap), y + i / Columns * (ch + gap), cw, ch, t, window);
                Ui.Rect(c, "KindBar", 0f, 18f, 6f, 30f, TacticBookPage.KindColor(info.Kind));
                Ui.Label(c, "Name", TacticCatalog.Get(e.Id).Name, 20f, 14f, cw - 40f, 36f, window ? 19 : 21, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                float step = (ch - 58f) / 4f;
                Ui.Label(c, "About", e.About, 20f, 54f, cw - 40f, step, size, t.Sub);
                Ui.Label(c, "Gain", $"<b><color=#{good}>효과</color></b>  {string.Join(", ", e.Gain)}", 20f, 54f + step, cw - 40f, step, size, t.Text);
                Ui.Label(c, "Cost", $"<b><color=#{bad}>부작용</color></b>  {string.Join(", ", e.Cost)}", 20f, 54f + step * 2f, cw - 40f, step, size, t.Text);
                Ui.Label(c, "Against", Against(info), 20f, 54f + step * 3f, cw - 40f, step, size, t.Sub);
            }
        }

        private static string Against(TacticCardInfo info)
        {
            string strong = string.Join(" · ", info.StrongAgainst.Select(TacticBookPage.ShortName)), weak = string.Join(" · ", info.WeakAgainst.Select(TacticBookPage.ShortName));
            if (strong.Length == 0 && weak.Length == 0) return "뚜렷한 상성 없음";
            return string.Join("   ", new[] { strong.Length > 0 ? $"<b>강함</b> {strong}" : null, weak.Length > 0 ? $"<b>약함</b> {weak}" : null }.Where(s => s != null));
        }

        // ── 스킬: 분야별 4열 ──

        private static void Skills(Transform parent, float x, float y, float w, float h, Theme t, bool window)
        {
            const int Columns = 4;
            float gap = window ? WindowGap : Gap, headH = window ? 44f : 52f;
            List<TrainingLine> lines = ((TrainingLine[])Enum.GetValues(typeof(TrainingLine))).Where(l => SkillCatalog.Of(l).Count > 0).ToList();
            int rows = Mathf.CeilToInt(lines.Count / (float)Columns);
            float cw = (w - gap * (Columns - 1)) / Columns, ch = (h - gap * (rows - 1)) / rows;
            string sub = PlayerUi.Hex(t.Sub);
            for (int i = 0; i < lines.Count; i++)
            {
                IReadOnlyList<SkillInfo> skills = SkillCatalog.Of(lines[i]);
                Transform c = Box(parent, $"Skills {lines[i]}", x + i % Columns * (cw + gap), y + i / Columns * (ch + gap), cw, ch, t, window);
                Band(c, cw, headH, t.Dark, t, window);
                Ui.Label(c, "Head", TrainingDrills.LineName(lines[i]), 20f, 0f, cw - 100f, headH, window ? 19 : 21, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, "Count", $"{skills.Count}<size=14>개</size>", cw - 100f, 0f, 80f, headH, 22, t.SideTitle, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
                float rowH = (ch - headH - 12f) / skills.Count;
                for (int k = 0; k < skills.Count; k++)
                {
                    float ry = headH + 6f + k * rowH;
                    if (k > 0) Ui.Rect(c, "Line", 16f, ry, cw - 32f, 1f, t.Line);
                    Ui.Label(c, $"Skill {skills[k].Name}", $"<b>{skills[k].Name}</b>\n<size={(window ? 13 : 14)}><color=#{sub}>{skills[k].Effect}</color></size>",
                        18f, ry, cw - 36f, rowH, window ? 15 : 17, t.Text, TextAnchor.MiddleLeft);
                }
            }
        }

        // ── 글 묶음 (훈련과 성장 · 경기 팁): 3열 × 2줄, 짙은 머리 띠 + 번호 줄 ──

        private static void Sections(Transform parent, List<(string title, string[] lines)> sections, float x, float y, float w, float h, Theme t, bool window)
        {
            const int Columns = 3;
            float gap = window ? WindowGap : Gap, headH = window ? 50f : 56f;
            int rows = Mathf.Max(2, Mathf.CeilToInt(sections.Count / (float)Columns));
            float cw = (w - gap * (Columns - 1)) / Columns, ch = (h - gap * (rows - 1)) / rows;
            for (int i = 0; i < sections.Count; i++)
            {
                Transform c = Box(parent, $"Tip {sections[i].title}", x + i % Columns * (cw + gap), y + i / Columns * (ch + gap), cw, ch, t, window);
                Band(c, cw, headH, t.Dark, t, window);
                Ui.Rect(c, "BandEdge", 0f, headH, cw, 5f, t.Accent);
                Ui.Label(c, "Head", sections[i].title, 22f, 0f, cw - 44f, headH, window ? 21 : 23, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                string[] lines = sections[i].lines;
                float rowH = (ch - headH - 17f) / 3f;
                for (int k = 0; k < lines.Length; k++)
                {
                    float ry = headH + 11f + k * rowH;
                    if (k > 0) Ui.Rect(c, "Divider", 22f, ry, cw - 44f, 1f, t.Line);
                    Ui.Circle(c, $"No {k}", 22f, ry + (rowH - 30f) / 2f, 30f, t.MeRow, (k + 1).ToString(), 17, t.AccentText);
                    Ui.Label(c, "Line", lines[k], 64f, ry, cw - 86f, rowH, window ? 16 : 18, t.Text, TextAnchor.MiddleLeft);
                }
            }
        }
    }
}
