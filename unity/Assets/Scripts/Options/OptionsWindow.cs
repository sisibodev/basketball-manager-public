using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Options
{
    public enum OptionsTab { View, Sound, Server, Career }

    // 옵션 창 (작업 89, 확정 시안 P89All ④~⑧): 밝은 카드 1240 × 800, 화면 가운데, 뒤 화면 덮개.
    // 왼쪽 탭 줄(화면 · 소리 · 서버 선수 · 이 커리어) + 오른쪽 내용 + 아래 줄 [닫기].
    // 왼쪽 메뉴 · ESC 메뉴 · 저장·불러오기 줄 · 경기 화면 ESC · 타이틀에서 같은 창을 연다. 창을 연 곳(host)이 상태를 들고,
    // 바뀔 때마다 redraw로 그 화면을 다시 그리게 한다. 서버 선수 탭은 공유 설정이 있는 빌드에서만, 이 커리어 탭은 커리어 안에서 열었을 때만
    public sealed partial class OptionsWindow
    {
        public const string WindowName = "OptionsWindow";
        public const string ShadeName = "OptionsShade";
        public const float W = 1240f, H = 800f;
        private const float Side = 36f, TabY = 104f, TabW = 220f, TabH = 54f, TabGap = 8f;
        private const float BodyX = 308f, BodyR = 40f, FootH = 100f, CloseW = 200f, CloseH = 60f;
        private const int TabFont = 19, TitleFont = 36;
        private static readonly Color Shade = new Color(0f, 0f, 0f, 0.55f);

        private readonly Action _redraw;
        private readonly Func<PlayerCareerSession> _career;

        public OptionsWindow(Action redraw, Func<PlayerCareerSession> career)
        {
            _redraw = redraw ?? throw new ArgumentNullException(nameof(redraw));
            _career = career ?? (() => null);
        }

        public bool IsOpen { get; private set; }
        public OptionsTab Tab { get; private set; } = OptionsTab.View;

        private PlayerCareerSession Career => _career();

        public IReadOnlyList<OptionsTab> Tabs
        {
            get
            {
                var tabs = new List<OptionsTab> { OptionsTab.View, OptionsTab.Sound };
                if (RetireeShare.Enabled) tabs.Add(OptionsTab.Server);
                if (Career != null) tabs.Add(OptionsTab.Career);
                return tabs;
            }
        }

        public static string TabLabel(OptionsTab tab) =>
            tab == OptionsTab.View ? "화면" : tab == OptionsTab.Sound ? "소리" : tab == OptionsTab.Server ? "서버 선수" : "이 커리어";

        // 저장·불러오기 화면의 한 줄 버튼 글 (서버 선수 탭이 없는 빌드는 셋)
        public static string SummaryLine(bool server) => server ? "테마 · 소리 · 환생 · 서버 선수" : "테마 · 소리 · 환생";

        public void Open(OptionsTab tab = OptionsTab.View)
        {
            IsOpen = true;
            Tab = Tabs.Contains(tab) ? tab : OptionsTab.View;
            _redraw();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _redraw();
        }

        public void Pick(OptionsTab tab)
        {
            if (!Tabs.Contains(tab)) return;
            Tab = tab;
            _redraw();
        }

        // parent는 1920×1080 무대. team = 지금 소속 팀 (팀 색 테마 미리 보기 색, 타이틀은 null)
        public void Draw(Transform parent, Theme t, TeamIdentity team)
        {
            if (!IsOpen) return;
            if (!Tabs.Contains(Tab)) Tab = OptionsTab.View;
            Image shade = Ui.Rect(parent, ShadeName, 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Image window = Ui.Rect(shade.transform, WindowName, (Ui.Reference.x - W) / 2f, (Ui.Reference.y - H) / 2f, W, H, t.Panel, Kit.CardRadius);
            Kit.Drop(window, new Color(0f, 0f, 0f, 0.35f), 8f);
            Transform c = window.transform;

            Ui.Label(c, "Title", "옵션", Side, 28f, 400f, 48f, TitleFont, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Button(c, "OptionsCloseChip", "ESC · 닫기", W - BodyR - 150f, 32f, 150f, 40f, t.Panel, t.Sub, Kit.ButtonRadius, Close, t.Line2, 15);
            TabColumn(c, t);

            float bx = BodyX, bw = W - BodyR - BodyX;
            Transform body = Ui.Box(c, "Body", bx, TabY, bw, H - FootH - TabY - 16f);
            switch (Tab)
            {
                case OptionsTab.View: ViewTab(body, t, bw, team); break;
                case OptionsTab.Sound: SoundTab(body, t, bw); break;
                case OptionsTab.Server: ServerTab(body, t, bw); break;
                default: CareerTab(body, t, bw); break;
            }
            Foot(c, t);
        }

        private void TabColumn(Transform c, Theme t)
        {
            IReadOnlyList<OptionsTab> tabs = Tabs;
            for (int i = 0; i < tabs.Count; i++)
            {
                OptionsTab tab = tabs[i];
                bool on = tab == Tab;
                float y = TabY + i * (TabH + TabGap);
                string name = $"Tab {TabLabel(tab)}";
                Graphic g = on ? (Graphic)Ui.Rect(c, name, Side, y, TabW, TabH, t.Accent, Kit.ButtonRadius)   // 고른 탭은 누를 것이 없다 (흐리게 하지 않게 버튼이 아닌 칸)
                    : Ui.Button(c, name, "", Side, y, TabW, TabH, t.Panel2, t.Text, Kit.ButtonRadius, () => Pick(tab)).targetGraphic;
                Ui.Label(g.transform, "Text", TabLabel(tab), 20f, 0f, TabW - 40f, TabH, TabFont, on ? t.OnAccent : t.Text, TextAnchor.MiddleLeft,
                    on ? FontStyle.Bold : FontStyle.Normal);
            }
            Ui.Rect(c, "TabLine", Side + TabW + 24f, TabY, 1f, H - FootH - TabY - 16f, t.Line);
        }

        private void Foot(Transform c, Theme t)
        {
            float y = H - FootH;
            Ui.Rect(c, "FootLine", 0f, y, W, 1f, t.Line);
            Ui.Label(c, "FootNote", "바꾸면 바로 적용되고, 다음 실행에도 그대로입니다.", Side, y, 700f, FootH, 15, t.Sub, TextAnchor.MiddleLeft);
            Kit.Primary(c, "OptionsClose", "닫기", W - BodyR - CloseW, y + (FootH - CloseH) / 2f, CloseW, CloseH, t, Close, 20);
        }

        // 켬/끔 알약 (켬 = 강조색, 끔 = 회색 칸)
        private static Button Pill(Transform parent, string name, string label, float x, float y, float w, float h, bool on, Theme t, UnityAction click, int font = 16) =>
            Ui.Button(parent, name, label, x, y, w, h, on ? t.Accent : t.Panel2, on ? t.OnAccent : t.Sub, Mathf.RoundToInt(h / 2f), click, on ? (Color?)null : t.Line2, font);

        // 탭 제목 (22 굵게). 오른쪽 끝 x를 돌려준다
        private static float Heading(Transform body, string name, string text, float y, Theme t)
        {
            float w = Kit.TextWidth(text, 22, FontStyle.Bold) + 6f;
            Ui.Label(body, name, text, 0f, y, w, 40f, 22, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            return w;
        }
    }
}
