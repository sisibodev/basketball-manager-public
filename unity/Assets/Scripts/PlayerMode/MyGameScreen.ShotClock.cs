using Basketball.Sim.Replay;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 점수판 가운데 샷 클락 칸 (2026-11-16 확정 3안, 시안 P56ShotClock): 쿼터 · 시계 옆에 숫자를 크게 적는 칸.
    // 칸 84 × 68, 모서리 10, 테두리 3, 숫자 Barlow Condensed 50. 팀 색과 상관없는 고정 색이고, 남은 초에 따라 색이 바뀐다.
    // 11초 이상: 옅은 칸 + 먹색 글자 / 10초 이하: 글자만 주황 / 5초 이하: 연한 빨강 칸 + 빨강 테두리 · 글자.
    // 코트 골대 위 작은 시계는 넣지 않는다
    public sealed partial class MyGameScreen
    {
        public const float ShotBoxW = 84f, ShotBoxH = 68f, ShotBoxBorder = 3f;
        private const int ShotBoxRadius = 10, ShotBoxInnerRadius = 7, ShotBoxFontSize = 50;
        private const float ClockBlockW = 100f, ShotBoxGap = 16f;   // 쿼터 · 시계 칸 폭, 시계와 샷 클락 칸 사이
        private const float ShotCenterW = ClockBlockW + ShotBoxGap + ShotBoxW;
        private const float PeriodY = 20f, PeriodH = 18f, TimeY = 38f, TimeH = 38f;
        private const int PeriodFontSize = 13, TimeFontSize = 34;
        public const int ShotWarnSeconds = 10, ShotDangerSeconds = 5;

        private Image _shotBox, _shotFill;
        private Text _shotValue;
        private int _shotShown = int.MinValue;

        // 남은 초 → 칸 바탕 · 테두리 · 글자 색. seconds < 0(샷 클락 없음)은 평소 색
        public static (Color fill, Color line, Color text) ShotClockColors(int seconds)
        {
            if (seconds >= 0 && seconds <= ShotDangerSeconds) return (FixedPalette.ClockDangerFill, FixedPalette.ClockDanger, FixedPalette.ClockDanger);
            if (seconds >= 0 && seconds <= ShotWarnSeconds) return (FixedPalette.Soft, FixedPalette.SoftLine, FixedPalette.ClockWarn);
            return (FixedPalette.Soft, FixedPalette.SoftLine, FixedPalette.Text);
        }

        // 남은 시간(1/10초)을 칸에 적는 초로 (올림: 0.1초 남으면 1). 샷 클락이 없으면 -1
        public static int ShotClockSeconds(int ds) => ds < 0 ? -1 : (ds + 9) / 10;

        private static string PeriodText(ReplayFrame f) => ReplayTimeline.PeriodLabel(f.Period);

        private string TimeText() => ReplayHud.Clock(ReplayHud.ClockDs(View));

        // 머리띠의 가운데 글자(쿼터 · 시계)를 왼쪽으로 모으고 오른쪽에 샷 클락 칸을 놓는다. 머리띠는 ShotCenterW만큼 가운데를 비워 그렸다
        private void ShotClockBox(Transform band, Theme t)
        {
            float left = PageW / 2f - ShotCenterW / 2f;
            Place(_periodLabel, left, PeriodY, ClockBlockW, PeriodH);
            if (_periodLabel != null)
            {
                _periodLabel.fontSize = PeriodFontSize;
                _periodLabel.color = t.Sub;
            }
            Place(_clockLabel, left, TimeY, ClockBlockW, TimeH);
            if (_clockLabel != null)
            {
                _clockLabel.font = Ui.Num;
                _clockLabel.fontSize = TimeFontSize;
                _clockLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            // 테두리 색 둥근 칸 위에 바탕 색 둥근 칸을 3 안쪽으로 겹쳐 테두리를 만든다 (Outline 효과는 바깥으로 번진다)
            _shotBox = Ui.Rect(band, "ShotClock", left + ClockBlockW + ShotBoxGap, (ScoreBand.Height - ShotBoxH) / 2f, ShotBoxW, ShotBoxH, FixedPalette.SoftLine, ShotBoxRadius);
            _shotFill = Ui.Rect(_shotBox.transform, "Fill", ShotBoxBorder, ShotBoxBorder, ShotBoxW - ShotBoxBorder * 2f, ShotBoxH - ShotBoxBorder * 2f, FixedPalette.Soft, ShotBoxInnerRadius);
            _shotValue = Ui.Label(_shotBox.transform, "Value", "24", 0f, 0f, ShotBoxW, ShotBoxH, ShotBoxFontSize, FixedPalette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            _shotValue.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.CenterOnGlyphs(_shotValue);   // 숫자는 높이가 같아 한 번 맞추면 된다
            _shotShown = int.MinValue;
            RefreshShotClock();
        }

        private static void Place(Text label, float x, float y, float w, float h)
        {
            if (label == null) return;
            RectTransform rt = label.rectTransform;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // 초가 바뀔 때만 글자 · 색을 바꾼다
        private void RefreshShotClock()
        {
            if (_shotBox == null) return;
            int seconds = ShotClockSeconds(ReplayHud.ShotClockDs(View));
            if (seconds == _shotShown) return;
            _shotShown = seconds;
            (Color fill, Color line, Color text) = ShotClockColors(seconds);
            _shotBox.color = line;
            _shotFill.color = fill;
            _shotValue.color = text;
            _shotValue.text = seconds < 0 ? "-" : seconds.ToString();
        }
    }
}
