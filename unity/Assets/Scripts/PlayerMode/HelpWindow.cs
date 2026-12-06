using System;
using System.Collections.Generic;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 도움말 창 (확정 시안 D06-03 · 06 · 08): 도움말 화면과 같은 내용 · 같은 탭을 창으로 띄운다.
    // 선수 만들기("선수 만들기로 돌아가기" · "시작 스킬로 돌아가기")와 처음 시작 안내("안내로 돌아가기")에서 연다.
    // 그리기만 한다: 고른 탭은 부른 쪽이 들고 있다가 pick에서 다시 그린다
    public static class HelpWindow
    {
        public const string RootName = "HelpWindow";
        private const float X = 150f, Y = 60f, W = 1620f, H = 960f, HeadH = 80f, FootH = 84f, Pad = 26f;
        private static readonly Color Dim = new Color(0.09f, 0.05f, 0.02f, 0.76f);

        // from = 머리줄 옅은 글 ("선수 만들기에서 열었다 …"), back = 오른쪽 아래 주 버튼 글, close = 닫기와 돌아가기 (둘 다 창을 닫는다)
        public static RectTransform Draw(Transform parent, Theme t, HelpPage.Tab tab, bool player, string from, string back,
            Action<HelpPage.Tab> pick, Action close)
        {
            RectTransform root = Ui.Box(parent, RootName, 0f, 0f, Ui.Reference.x, Ui.Reference.y);
            Image dim = Ui.Rect(root, "HelpDim", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Dim);
            dim.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Transform win = Ui.Rect(root, "Window", X, Y, W, H, t.Panel, 22).transform;
            Head(win, t, tab, player, from, pick);

            float bodyY = HeadH + 20f, bodyH = H - bodyY - FootH;
            HelpView.Body(win, tab, Pad, bodyY, W - Pad * 2f, bodyH, t, player, true);

            float fy = H - FootH + 14f;
            if (tab == HelpPage.Tab.Ratings)
                Ui.Label(win, "RatingsNote", HelpContent.RatingsNote, Pad, fy, W - Pad * 2f - 560f, 50f, 16, t.Sub, TextAnchor.MiddleLeft);
            float backW = Mathf.Max(260f, Kit.TextWidth(back, 18, FontStyle.Bold) + 48f);
            Kit.Primary(win, "HelpBack", back, W - Pad - backW, fy, backW, 50f, t, () => close(), 18);
            Kit.Secondary(win, "HelpWindowClose", "닫기", W - Pad - backW - 12f - 110f, fy, 110f, 50f, t, () => close(), 18);
            return root;
        }

        private static void Head(Transform win, Theme t, HelpPage.Tab tab, bool player, string from, Action<HelpPage.Tab> pick)
        {
            Ui.Rect(win, "Head", 0f, 0f, W, HeadH, t.Dark, 22);
            Ui.Rect(win, "HeadSquare", 0f, HeadH - 22f, W, 22f, t.Dark);
            Ui.Label(win, "Title", "도움말", Pad, 0f, 140f, HeadH, 30, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            List<HelpPage.Tab> tabs = HelpContent.Tabs(player);
            float tw = HelpView.TabsWidth(tabs, 17);
            Ui.Label(win, "From", from, Pad + 130f, 0f, W - Pad * 2f - 130f - tw - 16f, HeadH, 15, t.SideText, TextAnchor.MiddleLeft);
            HelpView.Tabs(win, W - Pad - tw, (HeadH - 58f) / 2f, tabs, tab, t, t.DarkCell, pick, 46f, 17);
        }

        // 창 지우기 (편집기 테스트에서도)
        public static void Remove(GameObject root)
        {
            if (root == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(root);
            else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
