using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 도움말 (감독·육성 모드 공용): 능력치, 작전 카드, 스킬, 훈련과 성장, 경기 팁. 내용은 HelpContent 한 곳에서 가져온다.
    // 육성 모드는 확정 시안 D04-13 · 14 배치(제목 옆 짙은 탭 줄, 머리 띠 카드)를 HelpView로 그리고, 감독 모드는 예전 모양 그대로
    public sealed class HelpPage : IPage
    {
        public enum Tab
        {
            Ratings,
            Cards,
            Skills,
            Growth,
            Tips,
        }

        private const float TabY = 96f, TabH = 46f, TabW = 150f, TabGap = 8f, BodyY = 158f, BodyBottom = 1048f, Gap = 14f, Pad = 20f;
        private const float PlayerBodyY = 116f, ToggleGap = 12f;

        public static readonly (string group, (string name, string role)[] items)[] Ratings = HelpContent.Ratings;

        private Shell _shell;
        private Theme _t;
        private Tab _tab;
        private bool _cardsTable;          // 작전 카드 탭: false = 카드, true = 상성표
        private TacticCardId? _cardPick;   // 상성표에서 고른 작전 (없으면 우리 팀 기조, 그것도 없으면 첫 카드)

        public void Pick(Tab tab)
        {
            UiSound.MarkSelect();
            _tab = tab;
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            bool player = shell.IsPlayerMode;
            List<Tab> tabs = HelpContent.Tabs(player);
            if (!tabs.Contains(_tab)) _tab = Tab.Ratings;
            if (player) RenderPlayer(content, tabs);
            else RenderManager(content, tabs);
        }

        // ── 육성 모드 (확정 시안 D04-13 · 14) ──

        private void RenderPlayer(RectTransform content, List<Tab> tabs)
        {
            float left = Shell.PlayerLeft + 14f, right = Shell.PlayerRight - 14f, w = right - left;
            Ui.Label(content, "Title", "도움말", left, Shell.PlayerTop + 8f, 400f, 60f, 44, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float tw = HelpView.TabsWidth(tabs, 18);
            HelpView.Tabs(content, right - tw, Shell.PlayerTop + 4f, tabs, _tab, _t, _t.Dark, Pick);

            float bottom = Shell.PlayerBottom - 8f;
            if (_tab == Tab.Cards)
            {
                RenderPlayerCards(content, left, right - tw - ToggleGap, w, bottom);
                return;
            }
            HelpView.Body(content, _tab, left, PlayerBodyY, w, bottom - PlayerBodyY, _t, true, false);
            if (_tab == Tab.Ratings)
                Ui.Label(content, "RatingsNote", HelpContent.RatingsNote, left, PlayerBodyY + HelpView.RatingsHeight(false) + 18f, w, 26f, 16, _t.Sub);
        }

        // 작전 카드 탭 (확정 시안 D13-01 · 02): 제목 위 "작전 카드 · 12장", 탭 묶음 왼쪽 [카드 | 상성표] 전환
        private void RenderPlayerCards(RectTransform content, float left, float toggleRight, float w, float bottom)
        {
            Ui.Label(content, "TitleSub", HelpTacticCards.Count, left, Shell.PlayerTop - 8f, 400f, 20f, 15, _t.BgSub, TextAnchor.MiddleLeft);
            HelpTacticCards.Toggle(content, toggleRight - HelpTacticCards.ToggleWidth(18), Shell.PlayerTop + 4f, _cardsTable, _t, PickCardsView);
            TacticCardId? ours = _shell.Player?.Season.MyTeamStyle;
            float h = bottom - PlayerBodyY;
            if (!_cardsTable)
            {
                HelpTacticCards.Cards(content, left, PlayerBodyY, w, h, _t, ours);
                return;
            }
            TacticCardId picked = _cardPick ?? ours ?? TacticBookPage.Entries[0].Id;
            HelpTacticCards.Table(content, left, PlayerBodyY, w, h, _t, ours, picked, PickCard);
        }

        public void PickCardsView(bool table)
        {
            UiSound.MarkSelect();
            _cardsTable = table;
            _shell.Rebuild();
        }

        public void PickCard(TacticCardId id)
        {
            UiSound.MarkSelect();
            _cardPick = id;
            _shell.Rebuild();
        }

        // ── 감독 모드 (예전 모양) ──

        private void RenderManager(RectTransform content, List<Tab> tabs)
        {
            Ui.Label(content, "Title", "도움말", Shell.Left, 26f, 600f, 60f, 44, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            for (int i = 0; i < tabs.Count; i++)
            {
                Tab tab = tabs[i];
                bool on = tab == _tab;
                Ui.Button(content, $"HelpTab {tab}", HelpContent.TabName(tab), Shell.Left + i * (TabW + TabGap), TabY, TabW, TabH, on ? _t.Dark : _t.Panel, on ? _t.SideTitle : _t.Text, 10,
                    () => Pick(tab), on ? (Color?)null : _t.Line2, 16);
            }

            switch (_tab)
            {
                case Tab.Ratings: RatingsTab(content); break;
                case Tab.Cards: CardsTab(content); break;
                default: Sections(content, HelpContent.TipSections(false)); break;
            }
        }

        private void RatingsTab(RectTransform content)
        {
            const float RowH = 68f, HeadH = 50f;
            float w = (Shell.Right - Shell.Left - Gap * (Ratings.Length - 1)) / Ratings.Length;
            float tallest = 0f;
            for (int i = 0; i < Ratings.Length; i++)
            {
                var (group, items) = Ratings[i];
                float h = HeadH + items.Length * RowH + 10f;
                tallest = Mathf.Max(tallest, h);
                Transform c = Ui.Card(content, $"Group {group}", Shell.Left + i * (w + Gap), BodyY, w, h, _t).transform;
                Ui.Label(c, "Head", group, Pad, 12f, w - Pad * 2f, 30f, 21, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int k = 0; k < items.Length; k++)
                {
                    float y = HeadH + k * RowH;
                    Ui.Rect(c, "Line", Pad, y, w - Pad * 2f, 1f, _t.Line);
                    Ui.Label(c, $"Name {items[k].name}", items[k].name, Pad, y + 8f, w - Pad * 2f, 22f, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                    Ui.Label(c, $"Role {items[k].name}", items[k].role, Pad, y + 30f, w - Pad * 2f, 36f, 14, _t.Sub);
                }
            }
            Ui.Label(content, "RatingsNote", HelpContent.RatingsNote, Shell.Left, BodyY + tallest + Gap, Shell.Right - Shell.Left, 24f, 15, _t.Sub);
        }

        private void CardsTab(RectTransform content)
        {
            const int Columns = 4;
            IReadOnlyList<TacticBookPage.Entry> entries = TacticBookPage.Entries;
            int rows = Mathf.CeilToInt(entries.Count / (float)Columns);
            float w = (Shell.Right - Shell.Left - Gap * (Columns - 1)) / Columns;
            float h = (BodyBottom - BodyY - Gap * (rows - 1)) / rows;
            string good = ColorUtility.ToHtmlStringRGB(_t.GoodText), bad = ColorUtility.ToHtmlStringRGB(_t.BadText);
            for (int i = 0; i < entries.Count; i++)
            {
                TacticBookPage.Entry e = entries[i];
                TacticCardInfo info = TacticCardInfo.Get(e.Id);
                Transform c = Ui.Card(content, $"HelpCard {e.Id}", Shell.Left + i % Columns * (w + Gap), BodyY + i / Columns * (h + Gap), w, h, _t).transform;
                Ui.Label(c, "Name", TacticCatalog.Get(e.Id).Name, Pad, 12f, w - Pad * 2f, 28f, 19, TacticBookPage.KindColor(info.Kind), TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, "About", e.About, Pad, 42f, w - Pad * 2f, 40f, 14, _t.Sub);
                Ui.Label(c, "Gain", $"<b><color=#{good}>효과</color></b>  {string.Join(", ", e.Gain)}", Pad, 88f, w - Pad * 2f, 44f, 14, _t.Text);
                Ui.Label(c, "Cost", $"<b><color=#{bad}>부작용</color></b>  {string.Join(", ", e.Cost)}", Pad, 134f, w - Pad * 2f, 44f, 14, _t.Text);
                string strong = string.Join(" · ", info.StrongAgainst.Select(TacticBookPage.ShortName)), weak = string.Join(" · ", info.WeakAgainst.Select(TacticBookPage.ShortName));
                string against = strong.Length == 0 && weak.Length == 0 ? "뚜렷한 상성 없음"
                    : string.Join("   ", new[] { strong.Length > 0 ? $"<b>강함</b> {strong}" : null, weak.Length > 0 ? $"<b>약함</b> {weak}" : null }.Where(s => s != null));
                Ui.Label(c, "Against", against, Pad, 180f, w - Pad * 2f, 44f, 14, _t.Sub);
            }
        }

        private void Sections(RectTransform content, List<(string title, string[] lines)> sections)
        {
            const int Columns = 3;
            const float H = 262f;
            float w = (Shell.Right - Shell.Left - Gap * (Columns - 1)) / Columns;
            for (int i = 0; i < sections.Count; i++)
            {
                Transform c = Ui.Card(content, $"Tip {sections[i].title}", Shell.Left + i % Columns * (w + Gap), BodyY + i / Columns * (H + Gap), w, H, _t).transform;
                Ui.Label(c, "Head", sections[i].title, 24f, 18f, w - 48f, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                float y = 60f;
                foreach (string line in sections[i].lines)
                {
                    Ui.Label(c, "Line", $"·  {line}", 24f, y, w - 48f, 60f, 16, _t.Sub);
                    y += 62f;
                }
            }
        }
    }
}
