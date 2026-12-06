using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 플레이 보기의 경기 흐름 칸 (오른쪽 칸 아래): 쿼터 눈금, 벤치 구간, 내 장면 점, 지금 위치.
    // 지나간 점(이미 재생된 장면)은 마우스를 올리면 커지고 그 위에 "1쿼터 04:16 · 3점슛 실패" 말풍선, 누르면 그 장면을 다시 본다 (확정 시안 P45SceneHover).
    // 아직 안 나온 점은 올려도 눌러도 반응이 없다 (무슨 플레이인지 미리 보여 주지 않는다). 다시 보는 중이면 그 점이 크게 + 강조 테두리,
    // 지금 위치 막대는 경기 진행 자리 그대로 (P45SceneWatch). 그림은 패널 층, 누르는 점 · [이어서 보기]는 버튼 층 (다시 그려도 사라지지 않게)
    public sealed partial class MyGameScreen
    {
        private const float FlowBarX = 18f, FlowBarY = 82f, FlowBarW = SideW - 36f, FlowBarH = 10f;
        private const float FlowDotSize = 14f, FlowNextDotSize = 20f, FlowPickDotSize = 24f, FlowPickRing = 4f, FlowPickHalo = 4f;
        private const float FlowDotHitW = 20f, FlowDotHitH = 30f;
        private const float FlowLineY = 40f, FlowLineH = 22f, FlowResumeY = 36f, FlowResumeH = 32f;
        private const float TipY = 24f, TipH = 34f, TipPad = 12f, TipEdge = 8f;   // 말풍선: 흐름 칸 위에서 24 (시안 868 − 844)
        public const string FlowHint = "지나간 점을 누르면 다시 봅니다";
        private static readonly Color TipInk = MyLineHex("#14161B");

        private void FlowStrip(Theme t)
        {
            Transform s = Ui.Card(_panels, "FlowStrip", SideX, FlowY, SideW, FlowH, t).transform;
            Ui.Label(s, "Head", "경기 흐름", 18f, 12f, 120f, 24f, 16, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Circle(s, "LegendScene", SideW - 196f, 18f, 12f, t.Me, "", 1);
            Ui.Label(s, "LegendSceneText", "내 장면", SideW - 178f, 12f, 80f, 24f, 14, t.Sub, TextAnchor.MiddleLeft);
            Ui.Rect(s, "LegendBench", SideW - 102f, 19f, 22f, 10f, t.Line2, 2);
            Ui.Label(s, "LegendBenchText", "벤치", SideW - 74f, 12f, 56f, 24f, 14, t.Sub, TextAnchor.MiddleLeft);
            if (KindsFiltered) LegendOff(s, t);
            FlowSecondLine(s, t);
            FlowBar(s, t);
            FlowDots(s, t);
            float ratio = Mathf.Clamp01(LiveDs / _timeline.LengthDs);
            _flowPlayhead = Ui.Rect(s, "Playhead", FlowBarX + FlowBarW * ratio - 2f, FlowBarY - 12f, 4f, 34f, t.Accent, 2).rectTransform;
            KindRowsBackdrop(s, t);   // 볼 장면 종류 체크 줄의 선 · 머리 (체크는 버튼 층, MyGameScreen.SceneKinds.cs)
        }

        private RectTransform _flowPlayed, _flowPlayhead;   // 넘기는 동안 값만 바꾸는 흐름 칸의 지나간 구간 · 지금 위치 (MyGameScreen.SkipValues.cs)

        private void FlowPlayValues()
        {
            float ratio = Mathf.Clamp01(LiveDs / _timeline.LengthDs);
            if (_flowPlayed != null)
            {
                _flowPlayed.gameObject.SetActive(ratio > 0f);
                _flowPlayed.sizeDelta = new Vector2(FlowBarW * ratio, FlowBarH);
            }
            _flowPlayhead.anchoredPosition = new Vector2(FlowBarX + FlowBarW * ratio - 2f, -(FlowBarY - 12f));
        }

        // 걸러 보는 중: "내 장면" 왼쪽에 "○ 꺼 둔 종류"
        private static void LegendOff(Transform s, Theme t)
        {
            float textW = Kit.TextWidth(LegendOffText, 14) + 4f, right = SideW - 196f - 12f;
            HollowDot(s, t, "LegendOff", right - textW - 6f - 6f, 18f + 6f, 12f);
            Ui.Label(s, "LegendOffText", LegendOffText, right - textW, 12f, textW, 24f, 14, t.Sub, TextAnchor.MiddleLeft);
        }

        public const string LegendOffText = "꺼 둔 종류", NoKindsLine = "볼 장면 종류를 고르지 않았습니다";

        // 둘째 줄: 평소 "다음 장면 · …" + 오른쪽 안내, 다시 보는 중이면 "다시 보는 장면 · 1쿼터 01:25 턴오버 → 슈팅 파울" (오른쪽은 버튼 층의 [이어서 보기])
        private void FlowSecondLine(Transform s, Theme t)
        {
            float full = SideW - 36f;
            if (Replaying)
            {
                MyScene scene = _scenes[_replayScene];
                string text = $"다시 보는 장면 · <b><color=#{ColorUtility.ToHtmlStringRGB(t.Text)}>{SceneClock(scene.EventDs)} {scene.Label}</color></b>";
                FitLine(Ui.Label(s, "NextScene", text, 18f, FlowLineY, full - BannerResumeW() - 12f, FlowLineH, 14, t.Sub, TextAnchor.MiddleLeft));
                return;
            }
            float hintW = _scenes.Count > 0 ? Kit.TextWidth(FlowHint, 13) + 4f : 0f;
            float textW = hintW > 0f ? full - hintW - 12f : full;
            if (NoSceneKinds) Ui.Label(s, "NextScene", NoKindsLine, 18f, FlowLineY, textW, FlowLineH, 14, t.Bad, TextAnchor.MiddleLeft, FontStyle.Bold);
            else FitLine(Ui.Label(s, "NextScene", NextSceneText(), 18f, FlowLineY, textW, FlowLineH, 14, t.Sub, TextAnchor.MiddleLeft));
            if (hintW > 0f) Ui.Label(s, "FlowHint", FlowHint, SideW - 18f - hintW, FlowLineY, hintW, FlowLineH, 13, t.Sub, TextAnchor.MiddleRight);
        }

        // 긴 글은 한 줄에 들어가게 글자를 줄인다
        private static void FitLine(Text label)
        {
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = label.fontSize;
        }

        // 막대 · 벤치 구간 · 지나간 구간 · 쿼터 눈금 (지나간 구간은 경기 진행 자리까지)
        private void FlowBar(Transform s, Theme t)
        {
            float length = _timeline.LengthDs;
            Ui.Rect(s, "Track", FlowBarX, FlowBarY, FlowBarW, FlowBarH, t.Track, 5);
            foreach ((int start, int end) in _benchSpans)
                Ui.Rect(s, "Bench", FlowBarX + FlowBarW * start / length, FlowBarY, FlowBarW * (end - start) / length, FlowBarH, t.Line2);
            float ratio = Mathf.Clamp01(LiveDs / length);
            _flowPlayed = ratio > 0f ? Ui.Rect(s, "Played", FlowBarX, FlowBarY, FlowBarW * ratio, FlowBarH, new Color(t.Muted.r, t.Muted.g, t.Muted.b, 0.55f), 5).rectTransform : null;
            for (int p = 1; p <= _timeline.Periods; p++)
            {
                float px = FlowBarX + FlowBarW * _timeline.PeriodStartDs(p) / length;
                if (p > 1) Ui.Rect(s, $"Quarter {p}", px, FlowBarY - 6f, 1f, 22f, t.Dim);
                Ui.Label(s, $"QuarterLabel {p}", ReplayTimeline.PeriodLabel(p), px + 2f, FlowBarY + 18f, 120f, 18f, 12, t.Muted);
            }
        }

        // 내 장면 점: 꺼 둔 종류는 속 빈 점, 지나간 점은 흐린 금색, 지금 · 다음 장면은 크게 (다시 보는 중에는 크게 하지 않는다), 다시 보는 장면은 크게 + 강조 테두리
        private void FlowDots(Transform s, Theme t)
        {
            int live = (int)LiveDs, current = ActiveSceneAt(live);
            if (current < 0) current = NextActiveScene(live);   // 켠 종류 가운데 지금 · 다음 장면 (하나도 안 켰으면 없다)
            Color past = FlowPastColor(t);
            float cy = FlowBarY + FlowBarH / 2f;
            for (int i = 0; i < _scenes.Count; i++)
            {
                float cx = FlowDotX(i) - SideX;
                if (i == _replayScene)
                {
                    PickedDot(s, t, $"Scene {i}", cx, cy);
                    continue;
                }
                if (!SceneShown(i))
                {
                    HollowDot(s, t, $"Scene {i}", cx, cy, FlowDotSize);   // 꺼 둔 종류
                    continue;
                }
                float size = i == current && !Replaying ? FlowNextDotSize : FlowDotSize;
                Ui.Circle(s, $"Scene {i}", cx - size / 2f, cy - size / 2f, size, ScenePast(i) ? past : t.Me, "", 1);
            }
        }

        private static Color FlowPastColor(Theme t) => Color.Lerp(t.Me, t.Text, 0.35f);

        // 고른 점 (다시 보는 중 · 마우스를 올림): 옅은 강조색 둘레 + 강조색 테두리 4px + 금색 속
        private static Image PickedDot(Transform parent, Theme t, string name, float cx, float cy)
        {
            float halo = FlowPickDotSize + FlowPickHalo * 2f;
            Image outer = Ui.Circle(parent, name, cx - halo / 2f, cy - halo / 2f, halo, new Color(t.Accent.r, t.Accent.g, t.Accent.b, 0.22f), "", 1);
            Image ring = Ui.Circle(outer.transform, "Ring", FlowPickHalo, FlowPickHalo, FlowPickDotSize, t.Accent, "", 1);
            Ui.Circle(ring.transform, "Fill", FlowPickRing, FlowPickRing, FlowPickDotSize - FlowPickRing * 2f, t.Me, "", 1);
            return outer;
        }

        // 장면 점의 화면 x (가운데)
        private float FlowDotX(int i) => SideX + FlowBarX + FlowBarW * _scenes[i].EventDs / _timeline.LengthDs;

        private const float FlowDotY = FlowY + FlowBarY + FlowBarH / 2f;

        // 버튼 층: 지나간 점마다 투명 버튼 + 마우스를 올리면 보이는 말풍선 (아직 안 나온 점에는 아무것도 없다)
        private void FlowDotButtons(Theme t)
        {
            for (int i = 0; i < _scenes.Count && ScenePast(i); i++)
            {
                int index = i;
                float cx = FlowDotX(i);
                Button hit = Ui.Button(_controls, $"SceneDot {i}", "", cx - FlowDotHitW / 2f, FlowDotY - FlowDotHitH / 2f, FlowDotHitW, FlowDotHitH,
                    Color.clear, Color.clear, 0, () => ReplayScene(index));
                hit.gameObject.AddComponent<FlowDotHover>().Target = SceneTip(t, i, cx);
            }
        }

        // 말풍선: 커진 점 + 점 위 먹색 칸 "<b>1쿼터 04:16</b> · 3점슛 실패" + 아래 꼭지. 처음에는 숨겨 둔다
        private GameObject SceneTip(Theme t, int i, float cx)
        {
            RectTransform tip = Ui.Box(_controls, $"SceneTip {i}", 0f, 0f, Ui.Reference.x, Ui.Reference.y);
            PickedDot(tip, t, "Dot", cx, FlowDotY);
            string text = SceneTipText(i);
            float w = Kit.TextWidth(text, 14) + TipPad * 2f + 6f;
            float x = Mathf.Clamp(cx - w / 2f, SideX + TipEdge, SideX + SideW - TipEdge - w);
            Image box = Ui.Rect(tip, "Box", x, FlowY + TipY, w, TipH, TipInk, 8);
            Ui.Label(box.transform, "Text", text, 0f, 0f, w, TipH, 14, Color.white, TextAnchor.MiddleCenter);
            Ui.Label(tip, "Arrow", "▼", cx - 10f, FlowY + TipY + TipH - 9f, 20f, 16f, 14, TipInk, TextAnchor.MiddleCenter);
            foreach (Graphic g in tip.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;   // 말풍선이 마우스를 가로채 깜박이지 않게
            tip.gameObject.SetActive(false);
            return tip.gameObject;
        }

        public string SceneTipText(int i) => $"<b>{SceneClock(_scenes[i].EventDs)}</b> · {_scenes[i].Label}";

        // 다시 보는 중: 흐름 칸 둘째 줄 오른쪽 [이어서 보기]
        private void FlowResumeButton(Theme t)
        {
            float w = BannerResumeW();
            Kit.Primary(_controls, "ResumeLive", "이어서 보기", SideX + SideW - 18f - w, FlowY + FlowResumeY, w, FlowResumeH, t, ResumeLive, 14);
        }
    }
}
