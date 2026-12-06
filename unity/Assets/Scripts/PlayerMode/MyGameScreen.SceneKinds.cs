using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 플레이 보기 · 볼 장면 종류 체크 (작업 목록 66, 확정 시안 B안 P66FlowAll · P66FlowSome · P66Zero).
    // 경기 흐름 칸 아래쪽 두 줄: "볼 장면" + 득점 · 슛 실패 · 어시스트 · 리바운드 · 스틸 / 블록 · 턴오버 · 파울 · [전부 체크] [전부 해제].
    // 꺼 둔 종류의 장면은 장면 사이처럼 넘긴다. 하나도 안 골랐으면 넘기지 않고 그 자리에서 멈춰 가운데 카드를 띄운다.
    // 고른 종류는 PlayerPrefs에 남아 다음 경기에도 그대로다. 체크는 버튼 층(흐름 칸을 다시 그려도 사라지지 않게)
    public sealed partial class MyGameScreen
    {
        public const string SceneKindsKey = "view.mySceneKinds";
        private const float KindRuleY = 124f, KindRowY = 134f, KindRowGap = 6f, KindH = 30f, KindHeadW = 48f, KindGap = 6f;
        private const float KindBox = 18f, KindBoxLine = 2f, KindPadL = 7f, KindPadR = 10f, KindBoxGap = 6f, KindMiniPad = 12f, KindMiniLine = 1.5f;
        private const int KindFont = 14, KindHeadFont = 13, KindRadius = 8, KindBoxRadius = 4;
        private const float ZeroPad = 32f, ZeroTagY = 28f, ZeroTagH = 30f, ZeroTitleY = 72f, ZeroBodyY = 128f, ZeroButtonY = 210f, ZeroButtonH = 56f, ZeroButtonGap = 12f;
        public const string ZeroTag = "볼 장면 종류 없음", ZeroTitle = "고른 장면 종류가 없습니다";
        private const string ZeroBody = "종류를 하나 이상 고르면 그 종류의 내 장면부터 재생합니다.\n고르기 전까지 경기는 여기서 멈춰 있습니다.";

        public MySceneKind SceneKinds { get; private set; } = MySceneKind.All;
        public bool NoSceneKinds => SceneKinds == MySceneKind.None;
        private bool KindsFiltered => SceneKinds != MySceneKind.All;

        private void InitSceneKinds() =>
            SceneKinds = (MySceneKind)PlayerPrefs.GetInt(SceneKindsKey, (int)MySceneKind.All) & MySceneKind.All;

        public void SetSceneKinds(MySceneKind kinds)
        {
            kinds &= MySceneKind.All;
            if (kinds == SceneKinds) return;
            UiSound.MarkSelect();
            SceneKinds = kinds;
            PlayerPrefs.SetInt(SceneKindsKey, (int)kinds);
            PlayerPrefs.Save();
            CheckMode();
            if (Mode == MyGameView.Skip) BeginSkip();   // 넘겨 갈 다음 장면이 바뀌었다
            Refresh(force: true);
        }

        public void ToggleSceneKind(MySceneKind kind) => SetSceneKinds(SceneKinds ^ kind);

        // 켠 종류 기준의 지금 장면 · 다음 장면 · 지난 장면 (없으면 -1)
        private int ActiveSceneAt(int timeDs) => MySceneKinds.At(_scenes, timeDs, SceneKinds);
        private int NextActiveScene(int timeDs) => MySceneKinds.Next(_scenes, timeDs, SceneKinds);
        private int PreviousActiveScene(int timeDs) => MySceneKinds.Previous(_scenes, timeDs, SceneKinds);
        private bool SceneShown(int i) => MySceneKinds.Shows(_scenes[i], SceneKinds);

        // 패널 층: 막대 아래 가는 가로선 + 첫 줄 머리 "볼 장면"
        private void KindRowsBackdrop(Transform strip, Theme t)
        {
            Ui.Rect(strip, "KindRule", 18f, KindRuleY, SideW - 36f, 1f, t.Line);
            Ui.Label(strip, "KindHead", "볼 장면", 18f, KindRowY, KindHeadW, KindH, KindHeadFont, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 버튼 층: 체크 알약 여덟 + 둘째 줄 오른쪽 끝 [전부 체크] [전부 해제]
        private void SceneKindChecks(Theme t)
        {
            float left = SideX + 18f + KindHeadW + KindGap, x = left, y = FlowY + KindRowY;
            for (int i = 0; i < MySceneKinds.Order.Length; i++)
            {
                if (i == MySceneKinds.FirstRow)
                {
                    x = left;
                    y += KindH + KindRowGap;
                }
                MySceneKind kind = MySceneKinds.Order[i];
                float w = KindCheckW(MySceneKinds.Name(kind));
                KindCheck(t, kind, x, y, w);
                x += w + KindGap;
            }
            float right = SideX + SideW - 18f, noneW = KindMiniW("전부 해제"), allW = KindMiniW("전부 체크");
            KindMini(t, "SceneKinds None", "전부 해제", right - noneW, y, noneW, NoSceneKinds ? null : (UnityAction)(() => SetSceneKinds(MySceneKind.None)));
            KindMini(t, "SceneKinds All", "전부 체크", right - noneW - KindGap - allW, y, allW, KindsFiltered ? (UnityAction)(() => SetSceneKinds(MySceneKind.All)) : null);
        }

        private static float KindCheckW(string name) => KindPadL + KindBox + KindBoxGap + Kit.TextWidth(name, KindFont, FontStyle.Bold) + KindPadR;

        private static float KindMiniW(string label) => Kit.TextWidth(label, KindFont, FontStyle.Bold) + KindMiniPad * 2f;

        // 체크 알약: 켬 = 옅은 금색 바탕 + 금색 테두리 + 금색 네모에 ✓ + 먹색 글자, 끔 = 흰 바탕 + 옅은 테두리 + 빈 네모 + 회색 글자
        private void KindCheck(Theme t, MySceneKind kind, float x, float y, float w)
        {
            bool on = (SceneKinds & kind) != 0;
            string name = MySceneKinds.Name(kind);
            Button b = Ui.Button(_controls, $"SceneKind {name}", "", x, y, w, KindH, on ? t.MeRow : t.Panel, t.Text, KindRadius,
                () => ToggleSceneKind(kind), on ? t.Me : t.Line2, KindFont);
            Transform r = b.transform;
            float by = (KindH - KindBox) / 2f;
            if (on)
            {
                Image box = Ui.Rect(r, "Box", KindPadL, by, KindBox, KindBox, t.Me, KindBoxRadius);
                Ui.Label(box.transform, "Mark", "✓", 0f, 0f, KindBox, KindBox, 13, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else
            {
                Image box = Ui.Rect(r, "Box", KindPadL, by, KindBox, KindBox, t.Muted, KindBoxRadius);
                Ui.Rect(box.transform, "Hole", KindBoxLine, KindBoxLine, KindBox - KindBoxLine * 2f, KindBox - KindBoxLine * 2f, t.Panel, KindBoxRadius - 1);
            }
            float tx = KindPadL + KindBox + KindBoxGap;
            Ui.Label(r, "Text", name, tx, 0f, w - tx, KindH, KindFont, on ? t.Text : t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            foreach (Graphic g in r.GetComponentsInChildren<Graphic>(true))
            {
                if (g.transform != r) g.raycastTarget = false;
            }
        }

        // 테두리 버튼 (먹색 테두리 1.5). 누를 게 없으면 흐리게
        private void KindMini(Theme t, string name, string label, float x, float y, float w, UnityAction onClick)
        {
            bool live = onClick != null;
            Button b = Ui.Button(_controls, name, label, x, y, w, KindH, t.Panel, live ? t.Text : t.Muted, KindRadius, onClick, null, KindFont);
            Ui.Border(b.targetGraphic, live ? t.Text : t.Line2, KindMiniLine);
            if (live) return;
            ColorBlock colors = b.colors;
            colors.disabledColor = Color.white;   // 흰 바탕은 그대로, 테두리 · 글자만 흐리게
            b.colors = colors;
            b.GetComponentInChildren<Text>().color = t.Muted;
        }

        // 고른 종류가 0개: 코트를 어둡게 덮고 넘기기 카드 자리에 카드 (버튼은 버튼 층의 ZeroCardButtons)
        private void ZeroCard(Theme t)
        {
            Ui.Rect(_panels, "SkipShade", CourtX, CourtY, CourtW, CourtH, new Color(t.Side.r, t.Side.g, t.Side.b, 0.62f));
            Transform c = Ui.Card(_panels, "ZeroCard", ZeroCardX, ZeroCardY, SkipCardW, SkipCardH, t).transform;
            float inner = SkipCardW - ZeroPad * 2f, tagW = Kit.TextWidth(ZeroTag, 15, FontStyle.Bold) + 32f;
            Image tag = Ui.Rect(c, "Tag", ZeroPad, ZeroTagY, tagW, ZeroTagH, t.Bad, 6);
            Ui.Label(tag.transform, "Text", ZeroTag, 0f, 0f, tagW, ZeroTagH, 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "Title", ZeroTitle, ZeroPad, ZeroTitleY, inner, 44f, 30, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Display(t));
            Text body = Ui.Label(c, "Body", ZeroBody, ZeroPad, ZeroBodyY, inner, 60f, 17, t.Sub);
            body.lineSpacing = 1.25f;
        }

        private static float ZeroCardX => CourtX + (CourtW - SkipCardW) / 2f;
        private static float ZeroCardY => CourtY + (CourtH - SkipCardH) / 2f;

        // 버튼 층: 금색 [전부 체크] · 테두리 [전체 경기 보기]
        private void ZeroCardButtons(Theme t)
        {
            float x = ZeroCardX + ZeroPad, y = ZeroCardY + ZeroButtonY;
            float allW = Kit.TextWidth("전부 체크", 20, FontStyle.Bold) + 60f, fullW = Kit.TextWidth("전체 경기 보기", 19, FontStyle.Bold) + 48f;
            Kit.Primary(_controls, "ZeroCheckAll", "전부 체크", x, y, allW, ZeroButtonH, t, () => SetSceneKinds(MySceneKind.All), 20);
            Kit.Secondary(_controls, "ZeroFullGame", "전체 경기 보기", x + allW + ZeroButtonGap, y, fullW, ZeroButtonH, t, () => SetHighlightsOnly(false), 19);
        }

        // 꺼 둔 종류의 점: 흰 속 + 회색 테두리 2
        private static void HollowDot(Transform parent, Theme t, string name, float cx, float cy, float size)
        {
            Image ring = Ui.Circle(parent, name, cx - size / 2f, cy - size / 2f, size, t.Muted, "", 1);
            Ui.Circle(ring.transform, "Hole", KindBoxLine, KindBoxLine, size - KindBoxLine * 2f, t.Panel, "", 1);
        }
    }
}
