using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 육성 모드 소속 팀 경기 (디자인 BenchProgress / MyLiveGame). 경기는 이미 치렀고 그 기록을 다시 보여 준다 (감독 지시가 없어 결과가 같다).
    // 내 선수가 벤치면 진행 막대 화면이 빠르게 흐르고, 코트에 들어가면 코트 재생으로 바뀐다. 교체되어 나오면 다시 진행 막대.
    // "내 활약만 보기"(디자인 MyHighlights / MyHighlightsSkip)면 내 장면만 코트로 재생하고 그 사이는 빠르게 넘긴다 (MyGameScreen.Highlights.cs).
    // 다른 팀 경기는 보여 주지 않는다. 끝나면 경기 요약으로 간다
    public sealed partial class MyGameScreen : MonoBehaviour
    {
        public const float BenchRealSeconds = 20f;     // 벤치 진행 막대로 한 경기 전체가 흐르는 시간 (실제 초)
        public static readonly float[] Speeds = { 1f, 2f, 4f };
        // 배치 (확정 시안 D01-08): 여백 22 · 26 · 24, 왼쪽 칸 + 오른쪽 580 칸, 간격 16.
        // 점수판 머리띠(96) → 코트(726) | 오른쪽 칸 → 내 기록 한 줄(96) → 조작 줄(68)
        private const float CameraSize = 43.30f;       // 코트(102×58피트)가 왼쪽 1272×726px에 들어가게
        private const float CameraX = 23.90f;
        private const float CameraY = -3.45f;
        private const float PageX = 26f, PageW = 1920f - 52f;
        private const float HeadY = 22f, HeadH = 96f;
        private const float CourtX = 26f, CourtY = 134f, CourtW = 1272f, CourtH = 726f;
        private const float SideX = 1314f, SideW = 580f;
        private const float SideBottom = 972f;         // 오른쪽 칸 아래 끝 (내 기록 줄 아래 끝과 같다)
        private const float MyStripY = 876f, MyStripH = 96f;
        private const float FootY = 988f, FootH = 68f;
        private const int FeedLines = 24;   // 촘촘한 줄(34)로 전체 경기 화면에 19줄쯤 보인다. 칸 아래로 넘치는 줄은 FeedRows가 그리지 않는다

        private Shell _shell;
        private PlayerCareerSession _player;
        private Camera _camera;
        private ReplayTimeline _timeline;
        private Transform _court;
        private Canvas _hud;
        private RectTransform _content;
        private RectTransform _controls;     // 버튼 층: 시간이 흘러도 다시 만들지 않아 누르는 도중 사라지지 않는다
        private float _realSeconds;          // 넘기기 화면을 실제 시간 기준으로 다시 그리려고 센다
        private float _endHold;              // 코트에서 경기가 끝난 뒤 흐른 실제 시간
        public const float HighlightsEndHoldSeconds = 2.5f;
        private Page? _rewatchBack;          // 지난 경기를 다시 보는 중이면 끝나고 돌아갈 화면
        private string _starterReason;       // 오늘 선발이 된 이유 (주전 결장). 없으면 null
        private const float StarterBannerSeconds = 3f;
        private const float SkipRedrawsPerSecond = 6f;
        private int _mySide;
        private int _lastGameEntryDs = -1;   // 지난 경기 첫 투입 시각 (진행 막대의 금색 선)
        private bool _done;

        public ReplayView View { get; private set; }
        public GameResult Result => _timeline.Result;
        public MyGameView Mode { get; private set; }
        public bool ForcedCourt { get; private set; }     // 벤치에 있는데도 경기 화면을 보는 중
        public bool Paused { get; private set; }
        public float Speed { get; private set; } = 1f;     // Init에서 지난번 배속으로 (SpeedSettings)
        public float TimeDs => View.TimeDs;
        public bool Finished => View.Finished;   // 버저비터 공이 림에 닿을 때까지 (ReplayView.Finished)
        public bool Done => _done;
        public Canvas Hud => _hud;
        public int MyId => _player.MyId;

        public static MyGameScreen Begin(Shell shell, Camera camera, PlayerCareerSession player, GameResult result, Page? rewatchBack = null)
        {
            shell.Canvas.gameObject.SetActive(false);
            var screen = new GameObject("MyGame").AddComponent<MyGameScreen>();
            screen._rewatchBack = rewatchBack;
            screen.Init(shell, camera, player, result);
            return screen;
        }

        // 방금 먼저 치른 경기: 그날 다른 경기는 뒤에서 도는 중이고, 화면이 끝날 때 그날을 마친다 (Finish)
        public static MyGameScreen Begin(Shell shell, Camera camera, PlayerCareerSession player, PendingGame game)
        {
            shell.Canvas.gameObject.SetActive(false);
            var screen = new GameObject("MyGame").AddComponent<MyGameScreen>();
            screen._pending = game;
            screen.Init(shell, camera, player, game.Result);
            return screen;
        }

        private PendingGame _pending;

        // 그날 경기가 아직 시즌에 반영되지 않았다 (순위·부상·최근 경기가 오늘 경기 전 그대로)
        public bool DayPending => _pending != null && !_pending.IsFinished;

        private void Init(Shell shell, Camera camera, PlayerCareerSession player, GameResult result)
        {
            _shell = shell;
            _player = player;
            _camera = camera;
            _timeline = ReplayTimeline.Build(result);
            _lastTextAsked = int.MinValue;   // 새 경기: 중계 글 위치 기억과 개인 기록 커서를 비운다
            _liveBox = null;
            int team = player.TeamId;
            _mySide = result.Home.Lines.Any(l => l.Player.Id == player.MyId) ? GameResult.HomeSide
                : result.Away.Lines.Any(l => l.Player.Id == player.MyId) ? GameResult.AwaySide
                : AllStarStyle.IsAllStar(result) ? GameResult.HomeSide   // 올스타전 관전: 동부(홈)가 왼쪽
                : result.Home.Team.Id == team ? GameResult.HomeSide : GameResult.AwaySide;
            // 지난 경기: 그날이 아직 반영 전이면 최근 경기 맨 앞이 지난 경기다 (반영 뒤에는 오늘 경기가 맨 앞)
            GameResult previous = _rewatchBack.HasValue ? null : player.RecentGames.Skip(DayPending ? 0 : 1).FirstOrDefault();
            if (previous != null) _lastGameEntryDs = MyGameFlow.FirstEntryDs(ReplayTimeline.Build(previous), player.MyId);
            _starterReason = _rewatchBack.HasValue ? null : TeamInjuryNotice.StarterReason(result, previous, player.MyId, player.Season, DayPending);

            Theme t = ScreenTheme(ThemeSettings.Current);
            camera.orthographic = true;
            camera.orthographicSize = CameraSize;
            camera.transform.position = new Vector3(CameraX, CameraY, -10f);
            camera.backgroundColor = t.Bg;

            _court = new GameObject("CourtRoot").transform;
            _court.SetParent(transform, false);
            CourtRenderer.Build(_court, CourtTeam());   // 올스타전은 올해 개최 팀 코트
            View = new GameObject("Players").AddComponent<ReplayView>();
            View.transform.SetParent(_court, false);
            Color mine = t.Home, theirs = t.Away;
            if (AllStar) View.Init(_timeline, AllStarStyle.East, AllStarStyle.West);   // 동부(홈) 파랑 · 서부 빨강
            else View.Init(_timeline, _mySide == GameResult.HomeSide ? mine : theirs, _mySide == GameResult.HomeSide ? theirs : mine);
            View.LeftBenchSide = _mySide;   // 작전 타임: 내 팀은 하프라인 왼쪽 벤치 (점수판도 내 팀이 왼쪽)
            View.Playing = false;   // 시간은 이 화면이 직접 진행한다
            Speed = SpeedSettings.Get(SpeedSettings.MyGameKey, Speeds);
            InitHighlights();
            if (Spectating)
            {
                HighlightsOnly = false;   // 내 장면이 없다: 늘 전체 경기를 코트로 본다 (벤치 진행 막대 없음)
                ForcedCourt = true;
            }
            PlayerToken me = View.Tokens.FirstOrDefault(tk => tk.PlayerId == player.MyId);
            me?.MarkAsMe(FixedPalette.Gold, FixedPalette.OnGold);   // 코트 위 내 선수 고리 · "나" 태그는 팀 색과 상관없는 고정 금색 + 안쪽 어두운 선 (2026-11-16 확정 P55Badge)
            View.FxTimeScale = Speed;
            ApplyPlayFx();   // 코트 위 선수들의 돌파·슛·스틸·파울 등을 머리 위 글자로 (테두리는 팀 색)

            _hud = Ui.Root("MyGameHud", camera);
            _hud.sortingOrder = 30;
            _hud.transform.SetParent(transform, false);
            Mode = DecideMode();
            Apply();
            if (!_rewatchBack.HasValue) ShowIntro();
        }

        private void Update()
        {
            float seconds = RealDelta();
            if (!_done && Input.GetKeyDown(KeyCode.Escape)) PressEscape();   // ESC 일시정지 창 (MyGameScreen.EscPause.cs)
            if (EscPaused) return;
            if (_done || IntroTick(seconds)) return;
            Advance(seconds);
        }

        // 지난 프레임부터 실제로 흐른 시간. Time.deltaTime은 한 프레임이 0.33초를 넘으면 그 넘친 시간을 버려서,
        // 느린 PC에서 화면을 다시 만드는 프레임이 길어지면 경기가 실제보다 느리게 흘렀다 (2배속은 더 자주 버려 1배속보다 느려 보였다).
        // 창을 내렸다 올린 것처럼 아주 긴 공백은 MaxFrameSeconds까지만 센다
        private const float MaxFrameSeconds = 1f;
        private double _lastRealtime = -1d;

        private float RealDelta()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            float seconds = _lastRealtime < 0d ? Time.deltaTime : (float)(now - _lastRealtime);
            _lastRealtime = now;
            return Mathf.Clamp(seconds, 0f, MaxFrameSeconds);
        }

        // 실제 시간 seconds만큼 진행 (테스트는 이걸로 돌린다). 시간을 직접 밀면 스타팅 소개는 닫힌다
        public void Advance(float seconds)
        {
            if (_done || EscPaused) return;   // ESC 일시정지 중에는 벤치 진행 · 넘기기까지 모두 멈춘다
            DismissIntro();
            if (Finished)
            {
                // 경기 끝 장면을 다시 보다가 끝에 닿으면 다시 보기 전 자리(경기 끝)와 같다: 다시 보기를 마친다
                if (Replaying)
                {
                    CancelReplay();
                    Refresh(force: true);
                }
                // 내 활약만 보기: 마지막 장면이 경기 끝까지 이어져도 잠깐 점수를 보여 준 뒤 요약으로 넘어간다
                _endHold += seconds;
                if (HighlightsOnly && _endHold >= HighlightsEndHoldSeconds) Finish();
                return;
            }
            _realSeconds += seconds;
            if (Mode == MyGameView.Bench) View.Seek(View.TimeDs + seconds * _timeline.LengthDs / BenchRealSeconds);
            else if (Mode == MyGameView.Skip) View.Seek(SkipStep(seconds));
            else if (!Paused && !AlertPause) View.Step(seconds * Speed);
            View.OuterHold = AlertPause;
            if (Replaying) CheckReplayEnd();   // 다시 보던 흐름이 끊기면 경기 진행 자리로 (MyGameScreen.Rewatch.cs)
            CheckMode();
            if (Finished && Mode != MyGameView.Court) Finish();
            else Refresh();
        }

        // 지금 순간에 맞는 화면으로 바꾼다. 코트에 들어가면 "벤치에서 보기"는 풀린다 (다음에 나오면 진행 막대로)
        private void CheckMode()
        {
            bool onCourt = MyGameFlow.IsOnCourt(_timeline, (int)View.TimeDs, MyId);
            if (onCourt) ForcedCourt = false;
            MyGameView next = Finished ? Mode : DecideMode();
            if (next != Mode)
            {
                Mode = next;
                Apply();
            }
            WatchTacticChange();
        }

        public void WatchFromBench()
        {
            ForcedCourt = true;
            CheckMode();
            Refresh(force: true);
        }

        public void BackToBench()
        {
            if (Replaying) ResumeLive();   // 다시 보던 장면은 접고 경기 진행 자리의 진행 화면으로
            ForcedCourt = false;
            CheckMode();
            Refresh(force: true);
        }

        public void TogglePause()
        {
            Paused = !Paused;
            Refresh(force: true);
        }

        public void SetSpeed(float speed)
        {
            Speed = speed;
            View.FxTimeScale = speed;
            SpeedSettings.Set(SpeedSettings.MyGameKey, speed);
            Refresh(force: true);
        }

        // 경기 끝까지 건너뛰고 경기 요약으로
        public void SkipToEnd()
        {
            CancelReplay();
            View.Seek(_timeline.LengthDs);
            Finish();
        }

        public void Finish()
        {
            if (_done) return;
            _done = true;
            _pending?.Finish();   // 뒤에서 돌던 그날 다른 경기를 기다려 반영한다 (요약·자동 저장보다 먼저)
            _shell.Canvas.gameObject.SetActive(true);
            if (_rewatchBack.HasValue && _rewatchBack.Value != Page.Result) _shell.Navigate(_rewatchBack.Value);
            else if (AllStar) _shell.ShowPastResult(Result, Page.PlayerHome);   // 올스타전: 자동 저장 · 방금 경기로 남기지 않는다
            else _shell.ShowResult(Result, 0);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void Apply()
        {
            _court.gameObject.SetActive(Mode != MyGameView.Bench);
            View.gameObject.SetActive(Mode == MyGameView.Court);     // 넘기는 동안은 빈 코트
            if (Mode == MyGameView.Skip) BeginSkip();
            if (Mode == MyGameView.Court) View.Seek(View.TimeDs); // 숨어 있던 동안의 자리로 바로
            Refresh(force: true);
        }

        // 화면 글자는 경기 시간 1초(벤치는 30초: 진행 바가 빨라 초당 5번 정도, 넘기기는 실제 시간 초당 6번)마다 다시 만든다.
        // 버튼은 따로 두고 상태가 바뀔 때만 다시 만든다
        // 글자판 그리기(Refresh)는 MyGameScreen.Board.cs

        private static void Clear(RectTransform stage)
        {
            if (stage == null) return;
            if (Application.isPlaying) Destroy(stage.gameObject);
            else DestroyImmediate(stage.gameObject);
        }

        // 이 경기에서 그 쪽 팀이 입은 유니폼 (팀 색이 없으면 내 팀 t.Home, 상대 t.Away)
        private TeamUniform SideUniform(int side, Theme t) =>
            TeamUniforms.Game(Result.Box(side).Team.Identity, side == GameResult.HomeSide, side == _mySide ? t.Home : t.Away);

        // 벤치 진행 화면(BenchPage · BenchButtons)은 MyGameScreen.Bench.cs

        private static string SlotName(int slot) => slot >= 0 && slot < PlayerLabels.Positions.Length ? PlayerLabels.Positions[slot].ToString() : "";

        // 경기 시작 3초 동안 코트 위에 "오늘 선발 · 주전 J.리 부상 결장 (남은 5경기)" (디자인 TeamInjuryNews ②)
        public string StarterReason => _starterReason;
        public bool StarterBannerShown => _starterReason != null && Mode == MyGameView.Court && !HighlightsOnly && _realSeconds < StarterBannerSeconds;

        private const float StarterBannerTop = 58f;   // 코트 위 양쪽 작전 칩 아래

        private void StarterBanner(Theme t)
        {
            Transform b = Ui.Rect(_content, "StarterBanner", CourtX + 12f, CourtY + StarterBannerTop, CourtW - 24f, 52f, t.Side, 10).transform;
            Ui.Rect(b, "Tag", 16f, 12f, 92f, 28f, t.Me, 6);
            Ui.Label(b, "TagText", "오늘 선발", 16f, 12f, 92f, 28f, 15, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(b, "Text", _starterReason, 124f, 0f, CourtW - 24f - 140f, 52f, 17, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        public static string PlusMinusText(int pm) => pm > 0 ? $"+{pm}" : pm.ToString();

        // 내 기록 한 줄 (확정 시안 D01-08): 칸 이름. 화면 배치(큰 숫자 셋 · 두 줄 표)는 MyGameScreen.MyLine.cs
        public static readonly string[] MyLineHeads = { "포지션", "득점", "+/-", "파울", "야투", "3점", "자유투", "턴오버", "리바", "어시", "스틸", "블록" };

        // 포지션 칸: 코트에서 지금 맡은 자리 (토큰 표시와 같다). 벤치에 있으면 원래 포지션
        public string PositionNow(Player me)
        {
            if (MyGameFlow.IsOnCourt(_timeline, (int)View.TimeDs, MyId))
            {
                PlayerToken token = View.Tokens.FirstOrDefault(x => x.PlayerId == MyId);
                if (token?.PositionLabel != null) return token.PositionLabel;
            }
            return me?.Primary.ToString();
        }

        // 짙은 판(사이드 색) 위 파울 숫자 색: 흰색 (바탕이 밝은 테마는 카드 제목 색). 내 기록이 밝은 칸으로 옮겨 가 지금 경기 화면에는 쓰지 않는다
        public static Color FoulValueColor(Theme t)
        {
            Color.RGBToHSV(t.Side, out _, out _, out float v);
            return v < 0.5f ? Color.white : t.SideTitle;
        }

        // 짙은 판(사이드 색) 위의 +/− 색: + 녹색, − 빨간색, 0 흐린 색. 바탕이 밝은 테마는 진한 빨강 (지금 경기 화면은 밝은 칸이라 GoodText/BadText를 쓴다)
        public static Color PlusMinusColor(int pm, Theme t)
        {
            if (pm > 0) return t.SideGood;
            if (pm == 0) return t.SideMuted;
            Color.RGBToHSV(t.Side, out _, out _, out float v);
            return v < 0.5f ? new Color(1f, 0.48f, 0.42f) : new Color(0.71f, 0.14f, 0.09f);
        }

        private static string ShortLine(LiveLine l)
        {
            var parts = new List<string> { $"{l.Points}점" };
            if (l.Reb > 0) parts.Add($"{l.Reb}리바");
            if (l.Ast > 0) parts.Add($"{l.Ast}어시");
            return string.Join(" · ", parts);
        }

        private string EntryText(int timeDs)
        {
            int period = 1;
            for (int p = 1; p <= _timeline.Periods; p++)
            {
                if (_timeline.PeriodStartDs(p) <= timeDs) period = p;
            }
            int into = timeDs - _timeline.PeriodStartDs(period);
            return $"{ReplayTimeline.PeriodLabel(period)} {into / 600}분 {into / 10 % 60}초";
        }

        // 코트 화면 패널(CourtPanels)은 MyGameScreen.Board.cs, 아래 조작 줄(Footer)은 MyGameScreen.Footer.cs

        // 문자 중계 (확정 시안 P46GameFull): 줄을 촘촘하게. 본문 14, 왼쪽 시간 칸은 12px 보통 · 흐린 색, "나" 꼬리표 11px
        private const float FeedRowH = 34f;          // 문자 중계 한 줄 최소 높이 (긴 글은 줄을 바꿔 늘린다)
        private const float FeedClockW = 78f;        // 문자 중계 왼쪽 시간 칸 (쿼터 + 시계)
        private const int FeedTextSize = 14, FeedClockSize = 12, FeedTagSize = 11;

        // 플레이 글자를 누구에게 띄울지: 모두 → 우리 팀 → 나만 → 끄기 (다음 경기에도 그대로)
        public void CyclePlayFx()
        {
            PlayFxSettings.Show = PlayFxSettings.Next(PlayFxSettings.Show);
            ApplyPlayFx();
            Refresh(force: true);
        }

        private void ApplyPlayFx()
        {
            var mine = new HashSet<int>((_mySide == GameResult.HomeSide ? Result.Home : Result.Away).Lines.Select(l => l.Player.Id));
            View.ShowPlayFx(PlayFxSettings.Who(PlayFxSettings.Show, MyId, mine.Contains), PlayFxSettings.Received(PlayFxSettings.Show, MyId, mine.Contains));
        }

        // 최근 중계 줄 (위가 최신). keyOnly면 득점·블록·스틸·교체·타임아웃만
        private IEnumerable<(ReplayFrame frame, bool me)> Feed(int count, bool keyOnly)
        {
            int index = View.FeedIndex;
            int shown = 0;
            for (int i = index; i >= 0 && shown < count; i--)
            {
                ReplayFrame f = _timeline.Frames[i];
                if (f.Text == null) continue;
                GameEvent e = f.Event;
                if (keyOnly && !IsKey(e)) continue;
                shown++;
                yield return (f, e.PlayerId == MyId || e.OtherId == MyId || _timeline.AssisterOf(i) == MyId);   // 내 어시스트로 들어간 슛도 내 줄
            }
        }

        private static bool IsKey(GameEvent e) =>
            (e.Type == GameEventType.Shot && e.Made) || e.Type == GameEventType.Block || e.Type == GameEventType.Steal
            || e.Type == GameEventType.Substitution || e.Type == GameEventType.Timeout || e.Type == GameEventType.PeriodStart;

        // 중계 한 줄 그리기는 MyGameScreen.FeedPool.cs (줄 칸을 다시 쓴다)
    }
}
