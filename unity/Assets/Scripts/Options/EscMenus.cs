using System;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Options
{
    // ESC 창 두 가지 (작업 89, 확정 시안 P89All ③ · ⑨). 먹색 창(환생 · 감독 교체 알림과 같은 틀), 화면 가운데, 뒤 화면 덮개.
    // 운영 화면 = 메뉴 560 × 610: [계속하기] [옵션] [저장·불러오기] [업데이트 소식] [메인 메뉴로].
    // 경기 화면 = 일시정지 560 × 380: [계속하기] [옵션] (저장 · 메인 메뉴는 없다)
    public static class EscMenus
    {
        public const string MenuName = "EscMenu";
        public const string PauseName = "EscPause";
        private const float W = 560f, MenuH = 610f, PauseH = 380f, Pad = 40f;
        private const float ButtonW = 480f, ButtonH = 64f, ButtonGap = 12f, TitleGap = 24f;
        private static readonly Color Muted = Theme.Hex("#C9CBD0");
        private static readonly Color Shade = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.66f);
        private static readonly Color WindowEdge = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color WindowShadow = new Color(0f, 0f, 0f, 0.45f);

        public static void DrawMenu(Transform parent, bool hasNotes, Action resume, Action options, Action saves, Action notes, Action toTitle)
        {
            Transform d = Window(parent, MenuName, MenuH, "ESC", "메뉴", out float y);
            FixedButtons.Gold(d, "EscResume", "계속하기", Pad, y, ButtonW, ButtonH, () => resume(), 21);
            Outline(d, "EscOptions", "옵션", y += ButtonH + ButtonGap, options);
            Outline(d, "EscSaves", "저장·불러오기", y += ButtonH + ButtonGap, saves);
            Outline(d, "EscNotes", "업데이트 소식", y += ButtonH + ButtonGap, notes, hasNotes);
            Outline(d, "EscToTitle", "메인 메뉴로", y += ButtonH + ButtonGap, toTitle);
            Ui.Label(d, "Hint", "ESC를 한 번 더 누르면 닫힙니다.", Pad, MenuH - Pad - 24f, ButtonW, 24f, 16, Muted, TextAnchor.MiddleLeft);
        }

        public static void DrawPause(Transform parent, Action resume, Action options)
        {
            Transform d = Window(parent, PauseName, PauseH, "경기 화면 · ESC", "일시정지", out float y);
            FixedButtons.Gold(d, "EscResume", "계속하기", Pad, y, ButtonW, ButtonH, () => resume(), 21);
            Outline(d, "EscOptions", "옵션", y + ButtonH + ButtonGap, options);
            Ui.Label(d, "Hint", "경기는 멈춰 있습니다. ESC를 한 번 더 누르면 이어집니다.", Pad, PauseH - Pad - 24f, ButtonW, 24f, 16, Muted, TextAnchor.MiddleLeft);
        }

        // 덮개 + 먹색 창 + 작은 글(17) · 제목(38). 첫 버튼의 y를 돌려준다
        private static Transform Window(Transform parent, string name, float h, string eyebrow, string title, out float firstButtonY)
        {
            Image shade = Ui.Rect(parent, name + "Shade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Image window = Ui.Rect(shade.transform, name, (Ui.Reference.x - W) / 2f, (Ui.Reference.y - h) / 2f, W, h, FixedPalette.Ink, Kit.CardRadius);
            Kit.Drop(window, WindowShadow, 8f);
            Ui.Border(window, WindowEdge);
            Transform d = window.transform;
            Ui.Label(d, "Eyebrow", eyebrow, Pad, Pad, ButtonW, 24f, 17, Muted, TextAnchor.MiddleLeft);
            Ui.Label(d, "Title", title, Pad, Pad + 26f, ButtonW, 48f, 38, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            firstButtonY = Pad + 26f + 48f + TitleGap;
            return d;
        }

        private static void Outline(Transform d, string name, string label, float y, Action click, bool enabled = true) =>
            FixedButtons.Outline(d, name, label, Pad, y, ButtonW, ButtonH, () => click(), Color.clear, Color.white, Color.white, 2f, 20, enabled);
    }
}
