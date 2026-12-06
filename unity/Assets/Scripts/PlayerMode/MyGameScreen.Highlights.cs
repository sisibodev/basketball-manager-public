using System.Collections.Generic;
using Basketball.Sim.Replay;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 활약만 보기 (디자인 MyHighlights / MyHighlightsSkip): 내 장면만 코트로 재생하고 장면 사이는 빠르게 넘긴다.
    // 켜고 끈 상태는 PlayerPrefs에 남아 다음 경기에도 그대로다
    public sealed partial class MyGameScreen
    {
        public const string HighlightsKey = "view.myHighlights";
        private const float MinSkipSeconds = 0.6f, MaxSkipSeconds = 2f;   // 장면 사이 하나를 넘기는 실제 시간
        private const float FlowH = 214f, FlowY = SideBottom - FlowH;   // 경기 흐름 칸: 오른쪽 칸 아래쪽 (내 기록 한 줄 옆). 아래 두 줄은 볼 장면 종류 체크 (MyGameScreen.SceneKinds.cs)
        private const float SkipCardW = 620f, SkipCardH = 330f;
        private const int SkipFeedLines = 3;

        private IReadOnlyList<MyScene> _scenes = new List<MyScene>();
        private IReadOnlyList<(int StartDs, int EndDs)> _benchSpans = new List<(int, int)>();
        private float _skipFromDs, _skipToDs, _skipRate;

        public bool HighlightsOnly { get; private set; }
        public IReadOnlyList<MyScene> Scenes => _scenes;

        private void InitHighlights()
        {
            _scenes = MyScenes.Find(_timeline, MyId, View.TraceMode ? MyScenes.TraceTailDs : MyScenes.TailDs);
            _benchSpans = MyScenes.BenchSpans(_timeline, MyId);
            HighlightsOnly = PlayerPrefs.GetInt(HighlightsKey, 0) == 1;
            InitSceneKinds();
        }

        public void SetHighlightsOnly(bool on)
        {
            if (on == HighlightsOnly) return;
            HighlightsOnly = on;
            PlayerPrefs.SetInt(HighlightsKey, on ? 1 : 0);
            PlayerPrefs.Save();
            ForcedCourt = false;
            CheckMode();
            Refresh(force: true);
        }

        // 내 활약만 보기면 장면 안은 코트, 밖은 넘기기. 아니면 코트 위/벤치로
        private MyGameView DecideMode()
        {
            int now = (int)View.TimeDs;
            if (Replaying) return MyGameView.Court;   // 지나간 내 장면을 다시 보는 중이면 벤치에 있던 순간도 코트로 본다 (MyGameScreen.Rewatch.cs)
            if (HighlightsOnly) return ActiveSceneAt(now) >= 0 ? MyGameView.Court : MyGameView.Skip;   // 꺼 둔 종류의 장면도 장면 사이처럼 넘긴다
            return MyGameFlow.Decide(_timeline, now, MyId, ForcedCourt);
        }

        // 다음 장면 시작(없으면 경기 끝)까지 MinSkip~MaxSkip초 안에 넘긴다 (벤치 진행 속도 기준)
        private void BeginSkip()
        {
            _skipFromDs = View.TimeDs;
            int next = NextActiveScene((int)View.TimeDs);
            _skipToDs = next >= 0 ? _scenes[next].StartDs : _timeline.LengthDs;
            float gap = Mathf.Max(0f, _skipToDs - _skipFromDs);
            float real = Mathf.Clamp(gap * BenchRealSeconds / _timeline.LengthDs, MinSkipSeconds, MaxSkipSeconds);
            _skipRate = gap / real;
        }

        // 넘기기 한 걸음 뒤의 시각. 밖에서 시간을 옮겼으면(되감기 등) 그 자리부터 다시 잡는다
        private float SkipStep(float seconds)
        {
            if (NoSceneKinds) return View.TimeDs;   // 볼 장면 종류가 없으면 넘기지 않고 그 자리에서 멈춘다
            if (View.TimeDs < _skipFromDs || View.TimeDs >= _skipToDs) BeginSkip();
            float rate = _skipRate > 0f ? _skipRate : _timeline.LengthDs;
            return Mathf.Min(_skipToDs, View.TimeDs + seconds * rate);
        }

        // 아래 조작 줄 '보기' 묶음의 [내 플레이] / [전체 경기] (시안 순서). 다음 버튼 x를 돌려준다
        private float ViewToggle(Theme t, float x, float y)
        {
            float mineW = Kit.TextWidth("내 플레이", 15, FontStyle.Bold) + 28f, fullW = Kit.TextWidth("전체 경기", 15, FontStyle.Bold) + 28f;
            if (!Spectating)   // 올스타전 관전: 내 장면이 없어 "내 플레이"는 두지 않는다
            {
                Kit.Chip(_controls, "View Mine", "내 플레이", x, y, mineW, FootBtnH, t, HighlightsOnly, () => SetHighlightsOnly(true));
                x += mineW + FootGap;
            }
            Kit.Chip(_controls, "View Full", "전체 경기", x, y, fullW, FootBtnH, t, !HighlightsOnly, () => SetHighlightsOnly(false));
            return x + fullW + FootGap;
        }

        // 코트 위 여백 가운데: "내 장면 · 재생 중" (좌우는 두 팀 작전 칩. 몇 번째인지, 무슨 플레이인지는 미리 보여주지 않는다. 디자인 P27MyScenes).
        // 지나간 장면을 다시 보는 중이면 "내 장면 · 다시 보는 중 · 1쿼터 01:25" (확정 시안 P45SceneWatch: 폭은 글자에 맞춘다)
        public const float SceneBannerW = 170f, SceneBannerH = 38f;

        private void SceneBanner(Transform parent, Theme t)
        {
            int now = (int)View.TimeDs, i = MyScenes.At(_scenes, now);
            if (i < 0) return;
            string lead = SceneBannerLead();
            float chipW = SceneBannerChipW(), w = SceneBannerWidth();
            float x = SceneBannerX(w), y = CourtY + ChipTop - 2f;
            Image banner = Ui.Rect(parent, "SceneBanner", x, y, w, SceneBannerH, t.Side, (int)(SceneBannerH / 2f));
            Ui.Border(banner, new Color(t.Me.r, t.Me.g, t.Me.b, 0.6f));
            Image chip = Ui.Rect(banner.transform, "Chip", 6f, 5f, chipW, 28f, t.Me, 14);
            Ui.Label(chip.transform, "Text", "내 장면", 0f, 0f, chipW, 28f, 15, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
            Text label = Ui.Label(banner.transform, "Lead", lead, 6f + chipW + 10f, 0f, w - chipW - 22f, SceneBannerH, 16, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 코트 가운데에 놓이는 장면 표시의 x (전체 경기 보기에서 다시 보는 중이면 오른쪽에 [이어서 보기]가 붙어 그만큼 왼쪽으로)
        private float SceneBannerX(float w)
        {
            float total = Replaying && !HighlightsOnly ? w + BannerResumeGap + BannerResumeW() : w;
            return CourtX + (CourtW - total) / 2f;
        }

        private string SceneBannerLead() => Replaying ? $"다시 보는 중 · {SceneClock(_scenes[_replayScene].EventDs)}" : "재생 중";

        private float SceneBannerChipW() => Replaying ? Kit.TextWidth("내 장면", 15, FontStyle.Bold) + 24f : 76f;

        private float SceneBannerWidth() =>
            Replaying ? 6f + SceneBannerChipW() + 10f + Kit.TextWidth(SceneBannerLead(), 16, FontStyle.Bold) + 16f : SceneBannerW;

        // 장면 사이: 빈 코트를 어둡게 덮고 가운데 넘기기 카드
        private void SkipCard(Theme t)
        {
            Ui.Rect(_panels, "SkipShade", CourtX, CourtY, CourtW, CourtH, new Color(t.Side.r, t.Side.g, t.Side.b, 0.62f));
            float x = CourtX + (CourtW - SkipCardW) / 2f, y = CourtY + (CourtH - SkipCardH) / 2f;
            Transform c = Ui.Card(_panels, "SkipCard", x, y, SkipCardW, SkipCardH, t).transform;
            float now = View.TimeDs, inner = SkipCardW - 64f;
            int next = NextActiveScene((int)now), prev = PreviousActiveScene((int)now);

            string chip = next >= 0 ? "다음 내 장면" : "남은 내 장면 없음";
            Image chipBox = Ui.Rect(c, "Chip", 32f, 28f, 180f, 30f, t.Me, 6);
            Ui.Label(chipBox.transform, "Text", chip, 0f, 0f, 180f, 30f, 15, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (next >= 0) Ui.Label(c, "NextScene", SceneClock(_scenes[next].EventDs), 226f, 28f, inner - 194f, 30f, 15, t.Sub, TextAnchor.MiddleLeft);
            string title = next >= 0 ? "다음 내 장면까지 넘기는 중" : _scenes.Count == 0 ? "오늘은 내 장면이 없습니다" : "경기 끝까지 넘기는 중";
            Ui.Label(c, "Title", title, 32f, 72f, inner, 44f, 30, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Display(t));

            float span = Mathf.Max(1f, _skipToDs - _skipFromDs);
            _skipBar = Ui.Bar(c, "SkipBar", 32f, 132f, inner, 12f, (now - _skipFromDs) / span, t.Track, t.Me);
            string from = prev >= 0 ? $"{SceneClock(_scenes[prev].EventDs)} {_scenes[prev].Label} 뒤" : "경기 시작부터";
            Ui.Label(c, "From", from, 32f, 152f, inner / 2f, 22f, 14, t.Muted);
            _skipLeft = Ui.Label(c, "Left", SkipLeftText(next, now), 32f + inner / 2f, 152f, inner / 2f, 22f, 14, t.Muted, TextAnchor.UpperRight);

            Ui.Rect(c, "Divider", 32f, 192f, inner, 1f, t.Line);
            Ui.Label(c, "PassedHead", "넘기는 동안", 32f, 204f, inner, 20f, 13, t.Muted);
            _skipCard = c;
            _skipPassed.Clear();
            PassedLines(t);
        }

        private string SkipLeftText(int next, float now) => $"{(next >= 0 ? "다음 장면까지" : "경기 끝까지")} {Duration((int)(_skipToDs - now))}";

        // 넘기는 동안 지나간 중계 줄: 줄 글자를 다시 쓰고, 모자라면 더 만들고, 남으면 숨긴다
        private void PassedLines(Theme t)
        {
            float inner = SkipCardW - 64f, ry = 230f;
            int n = 0;
            foreach (ReplayFrame f in Passed())
            {
                string text = $"<b>{ReplayTimeline.PeriodLabel(f.Period)} {ReplayHud.Clock(f.ClockDs)}</b>  {f.Text}";
                if (n < _skipPassed.Count)
                {
                    Text label = _skipPassed[n];
                    label.gameObject.SetActive(true);
                    if (label.text != text) label.text = text;
                }
                else _skipPassed.Add(Ui.Label(_skipCard, "Passed", text, 32f, ry, inner, 28f, 15, t.Sub, TextAnchor.MiddleLeft));
                ry += 30f;
                n++;
            }
            for (int i = n; i < _skipPassed.Count; i++) _skipPassed[i].gameObject.SetActive(false);
        }

        // 넘기는 동안 지나간 중계 (최근 3줄, 위가 최신)
        private IEnumerable<ReplayFrame> Passed()
        {
            int shown = 0;
            for (int i = _timeline.IndexAt((int)View.TimeDs); i >= 0 && shown < SkipFeedLines; i--)
            {
                ReplayFrame f = _timeline.Frames[i];
                if (f.TimeDs < _skipFromDs) yield break;
                if (f.Text == null) continue;
                shown++;
                yield return f;
            }
        }

        // 오른쪽 칸 아래 경기 흐름 막대(FlowStrip)는 MyGameScreen.FlowStrip.cs

        private string NextSceneText()
        {
            int now = (int)View.TimeDs, next = NextActiveScene(now);
            if (next < 0) return _scenes.Count == 0 ? "오늘은 내 장면이 없습니다" : "남은 내 장면 없음";
            MyScene scene = _scenes[next];
            // 무슨 플레이인지는 그 장면이 재생될 때 본다
            if (Mode == MyGameView.Skip) return $"다음 장면 · {SceneClock(scene.EventDs)}";
            return $"다음 장면 · {SceneClock(scene.EventDs)} ({Duration(scene.StartDs - now)} 뒤, 빠르게 넘김)";
        }

        private string SceneClock(int timeDs)
        {
            ReplayFrame f = _timeline.Frames[_timeline.IndexAt(timeDs)];
            return $"{ReplayTimeline.PeriodLabel(f.Period)} {ReplayHud.Clock(f.ClockDs)}";
        }

        private static string Duration(int ds)
        {
            int s = Mathf.Max(0, ds) / 10;
            return s >= 60 ? $"{s / 60}분 {s % 60}초" : $"{s}초";
        }
    }
}
