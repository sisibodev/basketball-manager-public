using System.Collections.Generic;
using System.Text;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Replay
{
    // 재생 화면 UI: 위 점수판, 아래 중계 3줄과 버튼 (재생/일시정지, 배속, 쿼터 이동, 끝으로)
    public sealed class ReplayHud : MonoBehaviour
    {
        private const int PlayByPlayLines = 3;
        private const float ControlsBottom = 10f;   // 아래 버튼 판: 화면 아래에서 띄운 거리와 높이
        private const float ControlsH = 170f;
        private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private static readonly Color Panel = new Color(0.07f, 0.09f, 0.13f, 0.88f);
        private static readonly Color ButtonColor = new Color(0.18f, 0.22f, 0.30f);
        private static readonly Color Selected = new Color(0.95f, 0.55f, 0.15f);

        private readonly List<(Image image, float speed)> _speedButtons = new List<(Image, float)>();
        private ReplayView _view;
        private Text _score;
        private Text _clock;
        private Text _playByPlay;
        private Text _playLabel;

        public static ReplayHud Build(Camera camera, ReplayView view)
        {
            var go = new GameObject("Hud", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            var hud = go.AddComponent<ReplayHud>();
            hud._view = view;
            hud.Layout((RectTransform)go.transform);
            hud.Refresh();
            return hud;
        }

        private Text _soundLabel;
        private int _shownIndex = -1;
        private int _shownSecond = -1;
        private bool _shownPlaying;
        private float _shownSpeed;

        // 뷰가 먼저 시간을 진행한 뒤 그린다. 프레임·초·버튼 상태가 바뀔 때만 글자를 다시 만든다
        private void LateUpdate()
        {
            if (_view == null) return;
            int second = (int)_view.TimeDs / 10;
            (int home, int away) pending = _view.PendingPoints();
            if (_view.FrameIndex == _shownIndex && second == _shownSecond && _view.Playing == _shownPlaying
                && Mathf.Approximately(_view.Speed, _shownSpeed) && pending == _shownPending) return;
            _shownPending = pending;
            Refresh();
        }

        private (int home, int away) _shownPending;

        public void Refresh()
        {
            _shownIndex = _view.FrameIndex;
            _shownSecond = (int)_view.TimeDs / 10;
            _shownPlaying = _view.Playing;
            _shownSpeed = _view.Speed;
            if (_soundLabel != null) _soundLabel.text = SoundOpen ? "소리 ▲" : SoundSettings.On ? "소리 켬" : "소리 끔";
            ReplayFrame f = _view.Frame;
            GameResult r = _view.Timeline.Result;
            (int home, int away) pending = _view.Finished ? (0, 0) : _view.PendingPoints();   // 공이 림에 닿을 때 올라간다
            _score.text = $"{r.Home.Team.Identity.Abbr}  {f.HomeScore - pending.home}   -   {f.AwayScore - pending.away}  {r.Away.Team.Identity.Abbr}";
            _clock.text = _view.Finished ? "경기 종료" : $"{PeriodLabel(f.Period)}   {Clock(ClockDs(_view))}{ShotClockText(_view)}";
            _playByPlay.text = RecentPlays(_view.FeedIndex);
            _playLabel.text = _view.Playing ? "일시정지" : "재생";
            foreach (var (image, speed) in _speedButtons) image.color = Mathf.Approximately(_view.Speed, speed) ? Selected : ButtonColor;
        }

        // 지금 재생 시각의 쿼터 남은 시간 (0.1초). 프레임 사이에서도 시계가 흐른다
        public static int ClockDs(ReplayView view)
        {
            ReplayFrame f = view.Frame;
            return Mathf.Max(0, f.ClockDs - Mathf.Max(0, (int)view.TimeDs - f.TimeDs));
        }

        // 24초 공격 시간. 쿼터 남은 시간보다 길면 끈다 (실제 경기처럼)
        public static int ShotClockDs(ReplayView view)
        {
            int left = view.ShotClock.RemainingDs((int)view.TimeDs);
            return left < 0 || left >= ClockDs(view) ? -1 : left;
        }

        private static string ShotClockText(ReplayView view)
        {
            int left = ShotClockDs(view);
            return left < 0 ? "" : $"   <color=#FFA53A>{(left + 9) / 10}</color>";
        }

        private string RecentPlays(int index)
        {
            var lines = new List<string>();
            for (int i = index; i >= 0 && lines.Count < PlayByPlayLines; i--)
            {
                ReplayFrame f = _view.Timeline.Frames[i];
                if (f.Text != null) lines.Add($"{PeriodLabel(f.Period)} {Clock(f.ClockDs)}  {f.Text}");
            }
            var sb = new StringBuilder();
            for (int i = lines.Count - 1; i >= 0; i--) sb.AppendLine(lines[i]);
            return sb.ToString().TrimEnd();
        }

        public static string PeriodLabel(int period) => ReplayTimeline.PeriodLabel(period);

        public static string Clock(int ds)
        {
            int s = Mathf.Max(0, ds) / 10;
            return $"{s / 60:00}:{s % 60:00}";
        }

        private void Layout(RectTransform root)
        {
            RectTransform top = PanelAt(root, "Scoreboard", new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(840f, 76f));
            _score = Label(top, "Score", 44, TextAnchor.MiddleLeft, new Vector2(24f, 0f), new Vector2(500f, 76f));
            _clock = Label(top, "Clock", 32, TextAnchor.MiddleRight, new Vector2(-24f, 0f), new Vector2(300f, 76f), rightAligned: true);
            // 1초마다 바뀌는 시계와 점수는 제 캔버스에 (버튼까지 든 HUD 캔버스 전체를 다시 묶지 않게)
            Basketball.Unity.UI.Ui.OwnCanvas(_score);
            Basketball.Unity.UI.Ui.OwnCanvas(_clock);

            RectTransform bottom = PanelAt(root, "Controls", new Vector2(0.5f, 0f), new Vector2(0f, ControlsBottom), new Vector2(1500f, ControlsH));
            _playByPlay = Label(bottom, "PlayByPlay", 24, TextAnchor.UpperLeft, new Vector2(24f, -10f), new Vector2(1450f, 90f), top: true);

            float x = 24f;
            _playLabel = Button(bottom, "일시정지", ref x, 120f, () => _view.Playing = !_view.Playing).GetComponentInChildren<Text>();
            x += 20f;
            foreach (float speed in ReplayView.Speeds)
            {
                float s = speed;
                Image img = Button(bottom, $"{speed}x", ref x, 80f, () => _view.Speed = s).GetComponent<Image>();
                _speedButtons.Add((img, speed));
            }
            x += 20f;
            for (int p = 1; p <= _view.Timeline.Periods; p++)
            {
                int period = p;
                Button(bottom, PeriodLabel(p), ref x, 80f, () => _view.SeekPeriod(period));
            }
            x += 20f;
            Button(bottom, "끝으로", ref x, 100f, () => _view.Seek(_view.Timeline.LengthDs));
            x += 20f;
            _soundX = (Reference.x - bottom.sizeDelta.x) / 2f + x;
            _soundLabel = Button(bottom, "", ref x, 110f, ToggleSoundPanel).GetComponentInChildren<Text>();
        }

        // ── 사운드 패널 ("소리" 버튼 위에 뜬다. 오른쪽 감독 패널보다 위에 그린다) ──

        private const int SoundSortingOrder = 20;
        private float _soundX;          // 1920×1080 무대에서 "소리" 버튼 왼쪽
        private GameObject _soundLayer;

        public bool SoundOpen => _soundLayer != null;

        public void ToggleSoundPanel()
        {
            if (SoundOpen) CloseSound();
            else OpenSound();
            Refresh();
        }

        private void OpenSound()
        {
            var go = new GameObject("SoundLayer", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SoundSortingOrder;
            go.AddComponent<GraphicRaycaster>();
            _soundLayer = go;
            RectTransform stage = Ui.Stage(rt, "Stage");
            float x = Mathf.Clamp(_soundX + 55f - SoundPanel.W / 2f, 40f, Reference.x - 40f - SoundPanel.W);
            float y = Reference.y - ControlsBottom - ControlsH - 16f - SoundPanel.H;
            SoundPanel.Build(stage, x, y, ThemeSettings.Current, () =>
            {
                CloseSound();
                OpenSound();
                Refresh();
            }, ToggleSoundPanel);
        }

        private void CloseSound()
        {
            if (_soundLayer == null) return;
            if (Application.isPlaying) Destroy(_soundLayer);
            else DestroyImmediate(_soundLayer);
            _soundLayer = null;
        }

        private static RectTransform PanelAt(RectTransform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = Panel;
            return rt;
        }

        private static Text Label(RectTransform parent, string name, int size, TextAnchor align, Vector2 offset, Vector2 box,
            bool rightAligned = false, bool top = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Vector2 anchor = top ? new Vector2(0f, 1f) : rightAligned ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = box;
            var text = go.AddComponent<Text>();
            text.font = Basketball.Unity.UI.Ui.Body; // 한글 글리프가 있는 OS 글꼴
            text.fontSize = size;
            text.alignment = align;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static GameObject Button(RectTransform parent, string label, ref float x, float width, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Button {label}", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, 14f);
            rt.sizeDelta = new Vector2(width, 52f);
            go.GetComponent<Image>().color = ButtonColor;
            go.GetComponent<Button>().onClick.AddListener(onClick);
            go.GetComponent<Button>().onClick.AddListener(UiSound.AfterClick);
            Text t = Label(rt, "Label", 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width, 52f));
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.text = label;
            x += width + 8f;
            return go;
        }
    }
}
