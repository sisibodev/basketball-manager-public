using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Results
{
    // 경기 진행: 이미 치른 경기를 몇 초 동안 빠르게 보여 준다 (실제 경기 기록 그대로 점수·쿼터·시계·최근 중계가 올라가고 진행 막대가 찬다).
    // 클릭·Enter·Space·Esc로 건너뛰고, 끝나면 결과 화면으로 간다
    public sealed class GameProgress : MonoBehaviour
    {
        public const float DurationSeconds = 4f;
        private const float BarW = 1200f;

        private Shell _shell;
        private ReplayTimeline _timeline;
        private int _rankBefore;
        private float _elapsed;
        private bool _done;
        private Canvas _canvas;
        private Text _awayScore, _homeScore, _clock, _play;
        private RectTransform _barFill;
        private int _shownIndex = -1;
        private bool _shownEnd;

        public GameResult Result => _timeline.Result;
        public float Progress => Mathf.Clamp01(_elapsed / DurationSeconds);
        public bool Done => _done;
        public string AwayScoreText => _awayScore.text;
        public string HomeScoreText => _homeScore.text;

        public static GameProgress Begin(Shell shell, Camera camera, GameResult result, int rankBefore)
        {
            shell.Canvas.gameObject.SetActive(false);
            Canvas canvas = Ui.Root("GameProgress", camera);
            var p = canvas.gameObject.AddComponent<GameProgress>();
            p._shell = shell;
            p._canvas = canvas;
            p._timeline = ReplayTimeline.Build(result);
            p._rankBefore = rankBefore;
            p.Build(shell.T);
            p.Show();
            return p;
        }

        private void Update()
        {
            if (_done) return;
            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
            {
                Skip();
                return;
            }
            Advance(Time.deltaTime);
        }

        public void Advance(float seconds)
        {
            if (_done) return;
            _elapsed += seconds;
            Show();
            if (_elapsed >= DurationSeconds) Finish();
        }

        public void Skip()
        {
            if (_done) return;
            _elapsed = DurationSeconds;
            Show();
            Finish();
        }

        private void Finish()
        {
            _done = true;
            _shell.Canvas.gameObject.SetActive(true);
            _shell.ShowResult(Result, _rankBefore);
            if (Application.isPlaying) Destroy(_canvas.gameObject);
            else DestroyImmediate(_canvas.gameObject);
        }

        // 지금 진행률에 해당하는 경기 시각의 점수·시계·최근 중계
        private void Show()
        {
            int timeDs = Mathf.RoundToInt(Progress * _timeline.LengthDs);
            int index = _timeline.IndexAt(timeDs);
            ReplayFrame f = _timeline.Frames[index];
            bool end = Progress >= 1f;
            // 점수 · 시계 · 중계는 보이는 기록이 바뀔 때만 글자를 만든다 (막대만 매 프레임 움직인다)
            if (index != _shownIndex || end != _shownEnd)
            {
                _shownIndex = index;
                _shownEnd = end;
                _awayScore.text = (end ? Result.AwayScore : f.AwayScore).ToString();
                _homeScore.text = (end ? Result.HomeScore : f.HomeScore).ToString();
                _clock.text = end ? "경기 종료" : $"{ReplayTimeline.PeriodLabel(f.Period)}  {f.ClockDs / 600}:{f.ClockDs / 10 % 60:00}";
                for (int i = index; i >= 0; i--)
                {
                    if (_timeline.Frames[i].Text == null) continue;
                    _play.text = _timeline.Frames[i].Text;
                    break;
                }
            }
            _barFill.sizeDelta = new Vector2(Mathf.Max(BarW * Progress, 12f), _barFill.sizeDelta.y);
        }

        private void Build(Theme t)
        {
            RectTransform stage = Ui.Stage(_canvas.transform, "Content");
            Ui.Rect(stage, "Background", 0f, 0f, Ui.Reference.x, Ui.Reference.y, t.Bg);
            float cardX = (Ui.Reference.x - 1400f) / 2f;
            Transform c = Ui.Card(stage, "Card", cardX, 240f, 1400f, 600f, t).transform;
            Ui.Label(c, "Title", "경기 진행", 0f, 30f, 1400f, 30f, 18, t.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            _clock = Ui.Label(c, "Clock", "", 0f, 70f, 1400f, 40f, 28, t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);

            int ours = _shell.Session.TeamId;
            TeamBlock(c, t, Result.Away, false, ours, 80f, out _awayScore);
            TeamBlock(c, t, Result.Home, true, ours, 1400f - 80f - 560f, out _homeScore);
            Ui.Label(c, "At", "@", 650f, 200f, 100f, 100f, 48, t.Dim, TextAnchor.MiddleCenter, FontStyle.Bold);

            Ui.Rect(c, "BarTrack", 100f, 430f, BarW, 14f, t.Track, 7);
            _barFill = (RectTransform)Ui.Rect(c, "BarFill", 100f, 430f, 12f, 14f, t.Accent, 7).transform;
            _play = Ui.Label(c, "Play", "", 100f, 466f, BarW, 30f, 18, t.Sub, TextAnchor.MiddleCenter);
            Ui.Label(c, "Hint", "클릭하거나 Enter를 누르면 건너뜁니다", 0f, 540f, 1400f, 24f, 14, t.Muted, TextAnchor.MiddleCenter);
        }

        private static void TeamBlock(Transform c, Theme t, TeamBox box, bool home, int ourTeamId, float x, out Text score)
        {
            bool ours = box.Team.Id == ourTeamId;
            TeamUniform uniform = TeamUniforms.Game(box.Team.Identity, home, ours ? t.Home : t.Away);
            Ui.TeamBadge(c, "Badge", x + 232f, 130f, 96f, uniform, box.Team.Identity.Abbr, 28);
            Ui.Label(c, "Name", box.Team.Identity.KoreanName, x, 236f, 560f, 36f, 24, t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            score = Ui.Label(c, "Score", "0", x, 276f, 560f, 120f, 96, t.Text, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Display(t));
        }
    }
}
