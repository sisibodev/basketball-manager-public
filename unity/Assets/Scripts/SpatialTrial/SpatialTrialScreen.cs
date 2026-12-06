using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.SpatialTrial
{
    // 신규 시뮬 시험 화면: 패러디 리그에서 무작위 2팀을 뽑아 한 경기를 돌리고, 기록된 좌표 그대로 재생한다.
    // BasketballManager.exe -spatialTrial 로만 켜진다. 인자가 없으면 일반 게임에 아무 영향이 없다.
    // -spatialSeed <수>를 주면 같은 경기가 다시 나온다
    public sealed class SpatialTrialScreen : MonoBehaviour
    {
        public const string TrialArg = "-spatialTrial";
        public const string SeedArg = "-spatialSeed";
        public const string RedrawButton = "Redraw";
        public const string SoundButton = "Sound";
        public const string ScenePrefix = "Scene ";       // 장면 버튼 이름: "Scene FastBreak"처럼
        private const int MaxSceneSeeds = 40;             // 장면이 없으면 이만큼 다른 경기를 뽑아 본다
        private static readonly (SceneKind kind, string label)[] Scenes =
        {
            (SceneKind.FastBreak, "속공"), (SceneKind.DoubleTeam, "더블팀"), (SceneKind.ChaseBlock, "체이스 블록"), (SceneKind.FreeThrow, "자유투"), (SceneKind.Crossover, "크로스오버"), (SceneKind.StepBack, "스텝백"),
            (SceneKind.Dunk, "덩크"), (SceneKind.AlleyOop, "앨리웁"), (SceneKind.Putback, "풋백"), (SceneKind.Fadeaway, "페이더어웨이"), (SceneKind.PaceChange, "페이스 체인지"), (SceneKind.LeadPass, "리드 패스"),
            (SceneKind.JumpBall, "점프볼"), (SceneKind.ThreeSeconds, "3초"), (SceneKind.NoCharge, "노 차지"),
            (SceneKind.Layup, "레이업"), (SceneKind.Rebound, "리바운드"), (SceneKind.NoLaneFreeThrow, "테크니컬"), (SceneKind.Substitution, "교체"),
            // 규칙 판 36 기술 (타이틀의 '연출 보기'는 판 36 경기로 뽑는다)
            (SceneKind.SideStep, "사이드스텝"), (SceneKind.EuroStep, "유로스텝"), (SceneKind.Spin, "스핀 무브"), (SceneKind.DropStep, "드롭스텝"),
            (SceneKind.Handoff, "핸드오프"), (SceneKind.Bank, "뱅크샷"), (SceneKind.Turnaround, "턴어라운드"),
        };
        private const int ScenesPerRow = 7;
        private const float SceneButtonW = 104f, SceneButtonStep = 110f;
        public const string ExitButton = "ExitToTitle";

        // 게임 안 타이틀의 '연출 보기'로 열었다: 위쪽에 '나가기'가 있고 누르면 타이틀로 돌아간다 (-spatialTrial로 켠 것은 나가기가 없다)
        public bool ReturnToTitle { get; private set; }

        public static SpatialTrialScreen OpenFromTitle()
        {
            var screen = new GameObject("SpatialTrial").AddComponent<SpatialTrialScreen>();
            screen.ReturnToTitle = true;
            screen.LatestRules = true;   // 지금 규칙 판(36) 경기: 사이드스텝 · 유로스텝 · 핸드오프 같은 새 기술 장면이 나온다 (첫 그리기는 Start에서)
            return screen;
        }

        // 지금 씬을 다시 불러 타이틀부터
        public void ExitToTitle()
        {
            if (!ReturnToTitle) return;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
        private const float SceneY = 888f, SceneRowGap = 46f, SceneButtonH = 40f;   // 장면 버튼 네 줄 (아래 판 880~1074 안)
        private const int SceneFont = 16;

        private const float CameraSize = 38f;     // 기존 경기 화면과 같은 구도 (코트 58 + 위 점수판·아래 버튼)
        private const float CameraY = -3f;
        private const float CameraX = -14.8f;     // 코트를 오른쪽으로 밀어 왼쪽에 문자 중계 자리를 둔다
        private const float BallDiameter = 1.5f;
        private const int BallOrder = Replay.ReplayView.BallOrder;   // 공중에 뜬 선수(PlayerToken.JumpRank)보다 늘 위
        private const int FeedLines = 36;
        private const float FeedPanelW = 410f;
        private const float HudX = 440f;          // 위·아래 판이 시작하는 곳 (문자 중계 오른쪽)
        private const float HudW = 1460f;
        private const float MaxFrameSeconds = 0.1f;   // 새 경기를 만드느라 길어진 프레임만큼 재생을 건너뛰지 않게 한다
        private static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f, 8f };
        private static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private static readonly Color Background = new Color(0.10f, 0.12f, 0.17f);
        private static readonly Color Panel = new Color(0.07f, 0.09f, 0.13f, 0.92f);
        private static readonly Color ButtonColor = new Color(0.18f, 0.22f, 0.30f);
        private static readonly Color Selected = new Color(0.95f, 0.55f, 0.15f);
        private static readonly Color BallColor = new Color(0.98f, 0.45f, 0.08f);
        private static readonly Color Muted = new Color(0.72f, 0.76f, 0.84f);

        private readonly Dictionary<int, PlayerToken> _tokens = new Dictionary<int, PlayerToken>();
        private readonly List<PlayerPose> _poses = new List<PlayerPose>();
        private readonly List<(Image image, float speed)> _speedButtons = new List<(Image, float)>();
        private GameObject _content;
        private Transform _ball;
        private Transform _rimShake;
        private static readonly Color RimShakeColor = new Color(0.95f, 0.45f, 0.1f, 0.55f);   // 본 경기와 같다
        private Camera _camera;
        private Text _score;
        private Text _clock;
        private Text _info;
        private Text _feed;
        private Text _playLabel;
        private Text _soundLabel;
        private SpatialSound _sound;
        private int _shownFrame = -1;
        private string _sceneNote = "";

        public SpatialPlayback Playback { get; private set; }
        public float Cursor { get; private set; }
        public float Speed { get; private set; } = 1f;
        public bool Playing { get; private set; } = true;
        public ulong Seed { get; private set; }
        public Transform Ball => _ball;
        public SpatialSound Sound => _sound;
        public IReadOnlyDictionary<int, PlayerToken> Tokens => _tokens;
        public Canvas Canvas => _content == null ? null : _content.GetComponentInChildren<Canvas>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            if (!Environment.GetCommandLineArgs().Contains(TrialArg)) return;
            HomeBootstrap home = FindAnyObjectByType<HomeBootstrap>();
            if (home != null) home.enabled = false;   // Start 전에 꺼서 타이틀이 뜨지 않게 한다
            new GameObject("SpatialTrial").AddComponent<SpatialTrialScreen>();
        }

        private void Start()
        {
            if (Playback == null) TryDraw(FirstSeed());
        }

        private void Update()
        {
            if (Playback == null) return;
            Step(Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds));
        }

        // 지정한 시드로 팀을 뽑아 경기를 만든다. 리그·팀·경기 모두 시드 하나로 정해진다
        public void Draw(ulong seed)
        {
            DataPack pack = UnityPackLoader.Load(LeaguePacks.Parody);
            League league = LeagueGenerator.Generate(pack, new LeagueOptions(0), seed);
            var rng = new Rng(seed);
            int home = rng.NextInt(league.Teams.Count);
            int away = (home + 1 + rng.NextInt(league.Teams.Count - 1)) % league.Teams.Count;
            Team homeTeam = league.Teams[home], awayTeam = league.Teams[away];
            GameSetup setup = LatestRules ? LatestSetup(homeTeam, awayTeam, seed) : new GameSetup(homeTeam, awayTeam, seed, roleBasedPlay: true);
            SpatialRun run = SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true });

            Seed = seed;
            Playback = new SpatialPlayback(run.Result, homeTeam, awayTeam);
            Cursor = 0f;
            Playing = true;
            _shownFrame = -1;
            _sceneNote = "";
            BuildView();
            // 모든 선수의 플레이 글자를 띄운다 (테두리는 팀 색)
            (Color homeEdge, Color awayEdge) = PlayFxColors.For(homeTeam.Identity, awayTeam.Identity, Color.gray, Selected);
            var homeIds = new HashSet<int>(homeTeam.Roster.Select(pl => pl.Id));
            PlayFx = new PlayFxLayer(_content.transform, PlayFxCues.Build(Playback, run.Result.Events, _ => true), id => homeIds.Contains(id) ? homeEdge : awayEdge);
            PlayFx?.Reset(Cursor);
            if (_sound == null) _sound = gameObject.AddComponent<SpatialSound>();
            _sound.Begin(Playback);
            Render();
        }

        public void Redraw() => TryDraw(NextSeed(Seed));

        // 지금 규칙 판(36)의 모든 조정을 켠 경기로 뽑는다 (기술 동작 장면 확인·화면 찍기용)
        public bool LatestRules { get; set; }

        private static GameSetup LatestSetup(Team home, Team away, ulong seed) =>
            new GameSetup(home, away, seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true,
                quarterlyCoaching: true, foulManagement: true, slumpRelief: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true,
                quarterSpread: true, catchFirst: true, nbaSubs: true, passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true,
                bodySpacing: true, inertia: true, matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
                coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true,
                heaveStats: true, freeThrowLane: true, skillMoves: true);

        // 지금 자리 뒤에서 장면을 찾아 2.5초 전으로 간다. 이 경기에 없으면 처음부터, 그래도 없으면 다른 경기를 뽑아 찾는다. 찾았으면 true
        public bool JumpTo(SceneKind kind)
        {
            int frame = Playback.FindScene(kind, Mathf.FloorToInt(Cursor));
            if (frame < 0) frame = Playback.FindScene(kind, -1);
            for (int tries = 0; frame < 0 && tries < MaxSceneSeeds; tries++)
            {
                Draw(NextSeed(Seed));
                frame = Playback.FindScene(kind, -1);
            }
            string label = Array.Find(Scenes, s => s.kind == kind).label ?? kind.ToString();
            if (frame < 0)
            {
                _sceneNote = $"{label} 장면을 {MaxSceneSeeds}경기에서 못 찾았습니다";
                _shownFrame = -1;
                return false;
            }
            Cursor = frame;
            Playing = true;
            _sceneNote = $"장면: {label} (2.5초 뒤)";
            _shownFrame = -1;
            PlayFx?.Reset(Cursor);
            Render();
            _sound.Advance(Cursor, Speed, Playing);
            return true;
        }

        // 재생 위치를 정한다 (멈춘 채. 화면 찍기용): 글자는 lead 프레임 앞에서부터 다시 흘려 지금 떠 있을 글자를 띄운다
        public void SeekTo(float cursor, float lead = 1f)
        {
            Playing = false;
            Cursor = Mathf.Max(0f, cursor - lead);
            PlayFx?.Reset(Cursor);
            const int Steps = 20;
            float seconds = Playback.PlaySeconds(Cursor, cursor) / Steps;
            for (int i = 0; i < Steps; i++)
            {
                Cursor = Playback.AdvanceCursor(Cursor, seconds);
                PlayFx?.Advance(Cursor, seconds, TokenAt, Crowd());
            }
            Cursor = cursor;
            _shownFrame = -1;
            Render();
        }

        public Camera ShotCamera => _camera;

        public void Step(float seconds)
        {
            // 슛·자유투 프레임은 길게 재생한다 (공이 날아가는 시간)
            if (Playing) Cursor = Playback.AdvanceCursor(Cursor, seconds * Speed);
            Render();
            PlayFx?.Advance(Cursor, Playing ? seconds : 0f, TokenAt, Crowd());
            int leg = Mathf.FloorToInt(Cursor);
            PlayFx?.ClearOnFreeThrow(leg, Playback.IsFreeThrowLeg(leg));
            _sound.Advance(Cursor, Speed, Playing);
        }

        public PlayFxLayer PlayFx { get; private set; }

        private readonly List<Vector2> _crowd = new List<Vector2>();

        private List<Vector2> Crowd()
        {
            _crowd.Clear();
            foreach (PlayerToken t in _tokens.Values) if (t.Visible) _crowd.Add(t.Position);
            return _crowd;
        }

        private (bool shown, Vector2 at) TokenAt(int id) =>
            _tokens.TryGetValue(id, out PlayerToken t) && t.Visible ? (true, t.Position) : (false, Vector2.zero);

        public void SeekToEnd()
        {
            Cursor = Playback.LastFrame;
            PlayFx?.Reset(Cursor);
            Render();
            _sound.Advance(Cursor, Speed, Playing);
        }

        public void ToggleSound()
        {
            SoundSettings.On = !SoundSettings.On;
            _shownFrame = -1;
        }

        public void SetSpeed(float speed)
        {
            Speed = speed;
            _shownFrame = -1;
        }

        public void TogglePlay()
        {
            Playing = !Playing;
            _shownFrame = -1;
        }

        private void TryDraw(ulong seed)
        {
            try
            {
                Draw(seed);
            }
            catch (Exception e)
            {
                Debug.LogError($"SpatialTrial: could not build the game (seed {seed}): {e}");
                Playback = null;
                ShowError();
            }
        }

        private static ulong FirstSeed()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, SeedArg);
            if (i >= 0 && i + 1 < args.Length && ulong.TryParse(args[i + 1], out ulong seed)) return seed;
            return (ulong)new System.Random().Next();
        }

        private static ulong NextSeed(ulong seed) => (ulong)new System.Random(unchecked((int)seed)).Next() + 1UL;

        private void ClearView()
        {
            _tokens.Clear();
            _speedButtons.Clear();
            if (_content == null) return;
            if (Application.isPlaying) Destroy(_content);
            else DestroyImmediate(_content);
            _content = null;
        }

        private void BuildView()
        {
            ClearView();
            if (_camera == null) _camera = SetUpCamera();
            _content = new GameObject("Content");
            _content.transform.SetParent(transform, false);
            CourtRenderer.Build(_content.transform, Playback.HomeTeam.Identity);   // 노 차지 존도 코트 라인에 있다
            AddTokens(Playback.HomeTeam, true);
            AddTokens(Playback.AwayTeam, false);
            _ball = Shapes.Sprite(_content.transform, "Ball", Shapes.Circle, BallColor, Vector2.zero, Vector2.one * BallDiameter, BallOrder).transform;
            _rimShake = Shapes.Sprite(_content.transform, "RimShake", Shapes.Circle, RimShakeColor, Vector2.zero, Vector2.one * CourtLayout.RimRadius * 2f, 6).transform;
            _rimShake.gameObject.SetActive(false);
            BuildHud();
            Ui.EnsureEventSystem();
        }

        private void AddTokens(Team team, bool home)
        {
            TeamUniform uniform = TeamUniforms.Game(team.Identity, home, home ? Color.gray : Selected);
            Dictionary<int, int> numbers = JerseyNumbers.Assign(team.Roster);
            foreach (Player p in team.Roster)
            {
                var token = new PlayerToken(_content.transform, p, numbers[p.Id], uniform) { Visible = false };
                _tokens[p.Id] = token;
            }
        }

        private Camera SetUpCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = CameraSize;
            cam.transform.position = new Vector3(CameraX, CameraY, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            return cam;
        }

        private void Render()
        {
            Playback.PlayersAt(Cursor, _poses);
            foreach (KeyValuePair<int, PlayerToken> pair in _tokens)
            {
                bool onCourt = false;
                foreach (PlayerPose pose in _poses)
                {
                    if (pose.Id != pair.Key) continue;
                    onCourt = true;
                    pair.Value.Position = pose.Position;
                    pair.Value.Lift = Playback.LiftAt(pose.Id, Cursor);
                    break;
                }
                if (pair.Value.Visible != onCourt) pair.Value.Visible = onCourt;
            }
            PlayerToken.RankJumpers(_tokens.Values);   // 높이 뜬 선수가 위에 (리바운드 다툼)
            // 덩크 뒤 림이 흔들린다
            bool shaking = Playback.RimShakeAt(Cursor, out Vector2 basket, out float shake);
            _rimShake.gameObject.SetActive(shaking);
            if (shaking)
            {
                float size = CourtLayout.RimRadius * 2f * shake;
                _rimShake.localPosition = new Vector3(basket.x, basket.y, 0f);
                _rimShake.localScale = new Vector3(size, size, 1f);
            }

            Vector2 ball = Playback.BallAt(Cursor);
            _ball.localPosition = new Vector3(ball.x, ball.y, 0f);
            float ballScale = Playback.BallScaleAt(Cursor);
            _ball.localScale = new Vector3(BallDiameter * ballScale, BallDiameter * ballScale, 1f);

            int frame = Mathf.FloorToInt(Cursor);
            if (frame != _shownFrame) RefreshHud(frame);
        }

        // ── 화면 글자·버튼 ──

        private RectTransform BuildCanvas()
        {
            var go = new GameObject("Hud", typeof(RectTransform));
            go.transform.SetParent(_content.transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _camera;
            canvas.planeDistance = 5f;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            // 기준 해상도 크기의 판을 가운데 둔다 (창 비율이 달라도 글자·버튼이 흩어지지 않는다)
            RectTransform stage = Ui.Fill(go.transform, "Stage");
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = Reference;
            return stage;
        }

        private void BuildHud()
        {
            RectTransform stage = BuildCanvas();
            Ui.Rect(stage, "FeedPanel", 10f, 6f, FeedPanelW, 1064f, Panel, 10);
            Ui.Label(stage, "FeedTitle", "문자 중계", 28f, 14f, FeedPanelW - 36f, 40f, 26, Selected, TextAnchor.MiddleLeft, FontStyle.Bold);
            _feed = Ui.Label(stage, "Feed", "", 28f, 60f, FeedPanelW - 36f, 1000f, 22, Color.white);

            Ui.Rect(stage, "Top", HudX, 6f, HudW, 74f, Panel, 10);
            _score = Ui.Label(stage, "Score", "", HudX + 20f, 12f, 700f, 60f, 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            _info = Ui.Label(stage, "Info", "", HudX + 740f, 10f, ReturnToTitle ? 330f : 380f, 64f, 18, Muted);
            float clockRight = ReturnToTitle ? 130f : 20f;
            _clock = Ui.Label(stage, "Clock", "", HudX + HudW - clockRight - 300f, 12f, 300f, 60f, 32, Selected, TextAnchor.MiddleRight, FontStyle.Bold);
            if (ReturnToTitle) Ui.Button(stage, ExitButton, "나가기", HudX + HudW - 120f, 16f, 104f, 54f, ButtonColor, Color.white, 8, ExitToTitle, fontSize: 20);

            Ui.Rect(stage, "Bottom", HudX, 880f, HudW, 194f, Panel, 10);

            float y = 925f, h = 54f;
            // 장면 찾기: 지금 자리 뒤에서 그 장면을 찾아 2.5초 전부터 보여준다 (네 줄)
            for (int i = 0; i < Scenes.Length; i++)
            {
                SceneKind chosen = Scenes[i].kind;
                float sx = HudX + 20f + (i % ScenesPerRow) * SceneButtonStep, sy = SceneY + (i / ScenesPerRow) * SceneRowGap;
                Ui.Button(stage, ScenePrefix + chosen, Scenes[i].label, sx, sy, SceneButtonW, SceneButtonH, ButtonColor, Color.white, 8, () => JumpTo(chosen),
                    fontSize: Kit.FitSize(Scenes[i].label, SceneFont, 12, SceneButtonW - 10f));
            }
            Button play = Ui.Button(stage, "Play", "", 1250f, y, 130f, h, ButtonColor, Color.white, 8, TogglePlay, fontSize: 22);
            _playLabel = play.GetComponentInChildren<Text>();
            Button sound = Ui.Button(stage, SoundButton, "", 1390f, y, 110f, h, ButtonColor, Color.white, 8, ToggleSound, fontSize: 22);
            _soundLabel = sound.GetComponentInChildren<Text>();
            Ui.Button(stage, RedrawButton, "다른 두 팀으로 다시 뽑기", 1510f, y, 370f, h, Selected, Color.black, 8, Redraw, fontSize: 22);

            float x = 1250f;
            foreach (float speed in Speeds)
            {
                float chosen = speed;
                Button b = Ui.Button(stage, $"Speed {speed}", $"{speed}배", x, y + h + 10f, 110f, h, ButtonColor, Color.white, 8, () => SetSpeed(chosen), fontSize: 22);
                _speedButtons.Add(((Image)b.targetGraphic, speed));
                x += 118f;
            }
        }

        private void RefreshHud(int frame)
        {
            _shownFrame = frame;
            Team home = Playback.HomeTeam, away = Playback.AwayTeam;
            _score.text = $"{home.Identity.KoreanName} {Playback.HomeScore(frame)} : {Playback.AwayScore(frame)} {away.Identity.KoreanName}";
            int seconds = Mathf.CeilToInt(Playback.ClockDs(frame) / 10f);
            bool finished = frame >= Playback.LastFrame;
            _clock.text = finished ? "경기 종료" : $"{SpatialPlayback.PeriodLabel(Playback.Period(frame))} {seconds / 60}:{seconds % 60:00}";
            _feed.text = string.Join("\n", Playback.FeedAt(frame, FeedLines).Reverse());   // 최신 줄이 맨 위
            string attacking = (Playback.OffenseSide(frame) == GameResult.HomeSide ? home : away).Identity.KoreanName;
            _info.text = $"시드 {Seed} · 홈(흰색)은 오른쪽 공격 · 지금 공격: {attacking}\n{_sceneNote}";
            _playLabel.text = Playing ? "일시정지" : "재생";
            _soundLabel.text = SoundSettings.On ? "소리 켬" : "소리 끔";
            foreach ((Image image, float speed) in _speedButtons) image.color = Mathf.Approximately(speed, Speed) ? Selected : ButtonColor;
        }

        private void ShowError()
        {
            ClearView();
            if (_camera == null) _camera = SetUpCamera();
            _content = new GameObject("Content");
            _content.transform.SetParent(transform, false);
            RectTransform stage = BuildCanvas();
            Ui.Label(stage, "Error", "경기를 만들지 못했습니다. 로그 파일을 확인해 주세요.", 360f, 480f, 1200f, 60f, 32, Color.white, TextAnchor.MiddleCenter);
            Ui.Button(stage, RedrawButton, "다른 두 팀으로 다시 뽑기", 755f, 560f, 410f, 58f, Selected, Color.black, 8, Redraw, fontSize: 24);
            Ui.EnsureEventSystem();
        }
    }
}
