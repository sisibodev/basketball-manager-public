using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.Career;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Watch
{
    // 우리 경기 관전: 코트 재생 + 감독 지시 패널 (작전 타임·선수 교체·자동 교체).
    // 지시를 내리면 그 순간부터 다시 시뮬해 재생을 이어 간다 (그 순간까지는 결정론이라 똑같다).
    // 나가면 같은 지시 목록으로 시즌 하루를 진행해 본 경기 그대로 기록한다
    public sealed class WatchGame : MonoBehaviour
    {
        private const float CameraSize = 38f;   // ReplayBootstrap과 같은 화면 구성 (코트 + 위 점수판·아래 버튼)
        private const float CameraY = -3f;
        private const float PanelW = 250f;
        private const float RightX = 1920f - 10f - PanelW;
        private const float CardH = 40f;
        private const float RowH = 40f;
        private const int RefreshEveryDs = 100;  // 교체 패널의 체력·파울은 경기 시간 10초마다 다시 읽는다

        private readonly List<CoachCommand> _commands = new List<CoachCommand>();
        private Shell _shell;
        private Camera _camera;
        private GameSetup _setup;
        private int _side;
        private int _rankBefore;   // 결과 화면에 순위 변화를 보여 주려고 관전 전 순위를 둔다
        private ReplayHud _hud;
        private Canvas _panel;
        private RectTransform _content;
        private (int tick, bool finished, int commands, bool choosing, int selectedOut, int queued, string theme) _shownState;
        private GameSession _now;
        private (int commands, int period, int clockDs) _nowKey;
        private GameSimulator.SessionCursor _cursor;   // 지금 지시 목록으로 이어서 진행하는 세션 (지시가 바뀌면 새로)

        public ReplayView View { get; private set; }
        public GameResult Watched => View.Timeline.Result;
        public Canvas Panel => _panel;
        public IReadOnlyList<CoachCommand> Commands => _commands;
        public bool ChoosingTactic { get; private set; }   // 타임아웃을 부르고 작전을 고르는 중 (재생 멈춤)
        public int SelectedOut { get; private set; }       // 교체로 뺄 선수 (0 = 없음)

        private CareerSession Session => _shell.Session;

        // 우리 경기 날까지 진행하고 관전을 시작한다 (운영 화면은 숨긴다)
        public static WatchGame Begin(Shell shell, Camera camera)
        {
            int rank = shell.Session.ConferenceRank();
            GameSetup setup = shell.Session.AdvanceToGameDay();
            shell.Canvas.gameObject.SetActive(false);
            var watch = new GameObject("Watch").AddComponent<WatchGame>();
            watch._rankBefore = rank;
            watch.Init(shell, camera, setup);
            return watch;
        }

        private void Init(Shell shell, Camera camera, GameSetup setup)
        {
            _shell = shell;
            _camera = camera;
            _setup = setup;
            _side = shell.Session.HumanSide(setup);
            Theme t = ThemeSettings.Current;
            camera.orthographic = true;
            camera.orthographicSize = CameraSize;
            camera.transform.position = new Vector3(0f, CameraY, -10f);
            camera.backgroundColor = t.Side;

            CourtRenderer.Build(transform, setup.Home.Identity);
            View = new GameObject("Players").AddComponent<ReplayView>();
            View.transform.SetParent(transform, false);
            Color homeColor = _side == GameResult.HomeSide ? t.Home : t.Away;
            Color awayColor = _side == GameResult.HomeSide ? t.Away : t.Home;
            View.Init(ReplayTimeline.Build(GameSimulator.Simulate(setup)), homeColor, awayColor);
            _hud = ReplayHud.Build(camera, View);

            _panel = Ui.Root("WatchPanel", camera);
            _panel.sortingOrder = 10;
            _panel.transform.SetParent(transform, false);
            RenderPanel();
        }

        private void Update()
        {
            if (View == null) return;
            ApplyQueuedSubs();
            var state = State();
            if (state == _shownState) return;
            // 경기 시간만 흘렀으면 (10초마다) 패널 모양이 같은 동안 글자만 바꾼다
            bool onlyTime = state.finished == _shownState.finished && state.commands == _shownState.commands && state.choosing == _shownState.choosing
                && state.selectedOut == _shownState.selectedOut && state.queued == _shownState.queued && state.theme == _shownState.theme;
            if (onlyTime && RefreshValues())
            {
                _shownState = state;
                return;
            }
            RenderPanel();
        }

        // ── 교체 대기: 신청해도 경기는 멈추지 않고, 다음 데드볼(득점·파울·공이 나감·타임아웃·쿼터 끝)에 들어간다 ──

        private readonly List<(int outId, int inId)> _queuedSubs = new List<(int outId, int inId)>();
        private int _queueFrame;

        public IReadOnlyList<(int outId, int inId)> QueuedSubs => _queuedSubs;

        public void QueueSubstitution(int outId, int inId)
        {
            SelectedOut = 0;
            _queuedSubs.RemoveAll(s => s.outId == outId || s.inId == inId);
            _queuedSubs.Add((outId, inId));
            _queueFrame = View.FrameIndex;
            RenderPanel();
        }

        public void CancelQueuedSub(int outId)
        {
            _queuedSubs.RemoveAll(s => s.outId == outId);
            RenderPanel();
        }

        // 지금 재생 시각까지 데드볼이 지났으면 대기 중인 교체를 그 순간에 넣는다
        public void ApplyQueuedSubs()
        {
            if (_queuedSubs.Count == 0) return;
            int now = View.FrameIndex;
            int stop = -1;
            for (int i = _queueFrame + 1; i <= now && stop < 0; i++)
            {
                if (IsDeadBall(View.Timeline.Frames, i)) stop = i;
            }
            _queueFrame = now;
            if (stop < 0) return;
            // 데드볼 그 순간의 시각으로 낸다: 그 뒤 시각이면 시뮬은 다음 공격을 끝낸 뒤에야 교체한다
            ReplayFrame at = View.Timeline.Frames[stop];
            var due = _queuedSubs.ToList();
            _queuedSubs.Clear();
            foreach (var (outId, inId) in due) Issue(CoachCommand.Substitution(at.Period, at.ClockDs, outId, inId));
        }

        private static bool IsDeadBall(IReadOnlyList<ReplayFrame> frames, int i)
        {
            GameEvent e = frames[i].Event;
            switch (e.Type)
            {
                case GameEventType.Shot: return e.Made;
                case GameEventType.Foul:
                case GameEventType.Timeout:
                case GameEventType.PeriodEnd:
                    return true;
                case GameEventType.Turnover:
                    return i + 1 >= frames.Count || frames[i + 1].Event.Type != GameEventType.Steal;   // 스틸은 공이 살아 있다
                default:
                    return false;
            }
        }

        // 패널을 다시 그릴지 정하는 상태 (예전에는 매 프레임 문자열을 만들어 비교했다)
        private (int tick, bool finished, int commands, bool choosing, int selectedOut, int queued, string theme) State() =>
            ((int)View.TimeDs / RefreshEveryDs, View.Finished, _commands.Count, ChoosingTactic, SelectedOut, _queuedSubs.Count, ThemeSettings.Current.Name);

        private int CurrentPeriod() => Mathf.Max(1, View.Frame.Period);

        // 지금 재생 시각까지 진행한 경기 상태 (지금까지 내린 지시 반영). 패널은 같은 순간이면 다시 시뮬하지 않는다.
        // 세션 하나를 앞으로 이어서 진행한다 (예전에는 10초마다 경기 처음부터 다시 돌려 경기 후반일수록 느렸다). 되감으면 처음부터. 결과는 SessionAt과 같다
        private GameSession Now()
        {
            var key = (_commands.Count, CurrentPeriod(), ReplayHud.ClockDs(View));
            if (_now == null || key != _nowKey)
            {
                _cursor ??= new GameSimulator.SessionCursor(_setup, _side, _commands);
                _now = _cursor.At(key.Item2, key.Item3);
                _nowKey = key;
            }
            return _now;
        }

        // ── 지시 ──

        // 작전 타임: card를 이 쿼터 끝까지 쓴다 (null = 팀 기조로). 타임아웃이 없거나 경기가 끝났으면 false
        public bool CallTimeout(TacticCardId? card)
        {
            ChoosingTactic = false;
            View.Playing = !View.Finished;
            return Issue(CoachCommand.Timeout(CurrentPeriod(), ReplayHud.ClockDs(View), card));
        }

        public bool Substitute(int outId, int inId)
        {
            SelectedOut = 0;
            return Issue(CoachCommand.Substitution(CurrentPeriod(), ReplayHud.ClockDs(View), outId, inId));
        }

        public bool SetAutoSubs(bool auto) => Issue(CoachCommand.AutoSubs(CurrentPeriod(), ReplayHud.ClockDs(View), auto));

        public void BeginTimeout()
        {
            if (View.Finished || Now().TimeoutsLeft(_side) == 0) return;
            ChoosingTactic = true;
            View.Playing = false;
            RenderPanel();
        }

        public void CancelTimeout()
        {
            ChoosingTactic = false;
            View.Playing = !View.Finished;
            RenderPanel();
        }

        // 코트 위 선수를 누르면 뺄 선수로 고르고, 벤치 선수를 누르면 교체를 신청한다 (경기는 멈추지 않는다). 대기 중인 선수를 다시 누르면 취소
        public void ClickPlayer(CourtPlayerStatus p)
        {
            if (p.OnCourt)
            {
                if (_queuedSubs.Any(s => s.outId == p.PlayerId))
                {
                    CancelQueuedSub(p.PlayerId);
                    return;
                }
                SelectedOut = SelectedOut == p.PlayerId ? 0 : p.PlayerId;
                RenderPanel();
                return;
            }
            if (SelectedOut != 0 && !p.IsOut) QueueSubstitution(SelectedOut, p.PlayerId);
        }

        // 지금 순간에 낼 수 있는 지시면 목록에 넣고 그 순간부터 다시 시뮬해 재생을 잇는다
        private bool Issue(CoachCommand command)
        {
            if (View.Finished) return false;
            // 되감아서 낸 지시면 그 뒤에 냈던 지시는 버린다 (그 뒤 경기가 달라지므로)
            List<CoachCommand> kept = _commands.Where(c => GameSimulator.CompareTime(c, command) <= 0).ToList();
            GameSession now = GameSimulator.SessionAt(_setup, _side, kept, command.Period, command.RemainingDs);
            if (now.IsFinished || !now.Apply(_side, command)) return false;
            _commands.Clear();
            _commands.AddRange(kept);
            _commands.Add(command);
            _now = null;
            _cursor = null;   // 지시가 바뀌었다: 이어 가던 세션은 버린다
            View.Swap(ReplayTimeline.Build(GameSimulator.SimulateWithCommands(_setup, _side, _commands)));
            Remove(_hud.gameObject);
            _hud = ReplayHud.Build(_camera, View); // 연장 수가 바뀌면 쿼터 버튼도 달라진다
            RenderPanel();
            return true;
        }

        // 본 경기를 시즌에 반영하고 운영 화면으로 돌아간다
        public GameResult Finish()
        {
            GameResult played = Session.CommitWatchedGame(_commands);
            if (played.Hash != Watched.Hash) Debug.LogError("the season recorded a different game than the one watched");
            Remove(_hud.gameObject);
            _shell.Canvas.gameObject.SetActive(true);
            _shell.ShowResult(played, _rankBefore);
            Remove(gameObject);
            return played;
        }

        private static void Remove(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        // ── 패널 ──

        // 패널 모양을 정하는 값 (선수 순서 · 코트 위 · 아웃, 자동 교체, 타임아웃 가능). 같으면 글자만 바꾼다
        private string _panelShape;
        private Text _leftLabel, _mineLabel, _theirsLabel;
        private readonly Dictionary<int, (Text energy, Text fouls, Color text, bool selected)> _rows = new Dictionary<int, (Text, Text, Color, bool)>();

        private void RenderPanel()
        {
            _shownState = State();
            if (_content != null) Remove(_content.gameObject);
            _content = Ui.Stage(_panel.transform, "Content");
            Theme t = ThemeSettings.Current;
            GameSession now = Now();
            Ui.Button(_content, "Exit", View.Finished ? "경기 결과 보기" : "결과 반영하고 나가기", RightX, 16f, PanelW, 56f,
                t.Accent, t.OnAccent, 12, () => Finish(), fontSize: 16);
            List<CourtPlayerStatus> players = OrderedPlayers(now);
            _panelShape = PanelShape(now, players);
            TacticPanel(t, now);
            BenchPanel(t, now, players);
        }

        // 경기 시간만 흐른 때: 모양이 같으면 남은 타임아웃 · 작전 · 체력 · 파울 글자만 바꾼다 (다르면 false → 다시 그린다)
        private bool RefreshValues()
        {
            if (_content == null || _leftLabel == null) return false;
            GameSession now = Now();
            List<CourtPlayerStatus> players = OrderedPlayers(now);
            if (PanelShape(now, players) != _panelShape) return false;
            Theme t = ThemeSettings.Current;
            _leftLabel.text = LeftText(now.TimeoutsLeft(_side));
            _mineLabel.text = $"우리: {ActiveLabel(now, _side)}";
            _theirsLabel.text = $"상대: {ActiveLabel(now, 1 - _side)}";
            foreach (CourtPlayerStatus p in players)
            {
                if (!_rows.TryGetValue(p.PlayerId, out var row)) return false;
                row.energy.text = $"{p.EnergyPct}%";
                row.energy.color = row.selected ? t.OnAccent : EnergyColor(t, p.EnergyPct);
                row.fouls.text = p.Fouls.ToString();
                row.fouls.color = p.Fouls >= 5 ? t.Bad : row.text;
            }
            return true;
        }

        private List<CourtPlayerStatus> OrderedPlayers(GameSession now) =>
            now.Players(_side).OrderByDescending(p => p.OnCourt).ThenBy(p => p.OnCourt ? p.Slot : 0).ToList();

        private string PanelShape(GameSession now, List<CourtPlayerStatus> players)
        {
            int left = now.TimeoutsLeft(_side);
            bool can = left > 0 && !View.Finished && !now.IsFinished;
            var sb = new System.Text.StringBuilder();
            sb.Append(left > 0).Append('|').Append(can).Append('|').Append(now.AutoSubs(_side)).Append('|').Append(View.Finished);
            foreach (CourtPlayerStatus p in players) sb.Append('|').Append(p.PlayerId).Append(p.OnCourt ? 'c' : 'b').Append(p.IsOut ? 'x' : 'o');
            return sb.ToString();
        }

        private static string LeftText(int left) => $"남은 타임아웃 {left}/{GameSession.TimeoutsPerGame}";

        private void TacticPanel(Theme t, GameSession now)
        {
            int left = now.TimeoutsLeft(_side);
            float h = ChoosingTactic ? 150f + (TacticCardInfo.All.Count + 2) * (CardH + 6f) : 300f;
            Transform c = Ui.Card(_content, "Tactics", RightX, 84f, PanelW, h, t).transform;
            Ui.Label(c, "Title", "작전 타임", 16f, 14f, PanelW - 32f, 26f, 20, t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            _leftLabel = Ui.Label(c, "Left", LeftText(left), 16f, 44f, PanelW - 32f, 20f, 14, left > 0 ? t.Sub : t.Bad);
            _mineLabel = Ui.Label(c, "Mine", $"우리: {ActiveLabel(now, _side)}", 16f, 70f, PanelW - 32f, 40f, 14, t.Home, TextAnchor.UpperLeft, FontStyle.Bold);
            _theirsLabel = Ui.Label(c, "Theirs", $"상대: {ActiveLabel(now, 1 - _side)}", 16f, 112f, PanelW - 32f, 40f, 14, t.Away);

            if (!ChoosingTactic)
            {
                bool can = left > 0 && !View.Finished && !now.IsFinished;
                Ui.Button(c, "Timeout", "타임아웃", 16f, 166f, PanelW - 32f, 52f, can ? t.Accent : t.Panel2, can ? t.OnAccent : t.Muted, 10,
                    can ? BeginTimeout : (UnityAction)null, fontSize: 18);
                Ui.Label(c, "Rule", "고른 작전은 이번 쿼터 끝(또는 다음 타임아웃)까지 쓰고, 다음 쿼터에는 팀 기조로 돌아간다.",
                    16f, 228f, PanelW - 32f, 64f, 13, t.Muted);
                return;
            }

            Ui.Label(c, "Choose", "이번 쿼터 작전을 고른다", 16f, 160f, PanelW - 32f, 20f, 14, t.Sub);
            float y = 190f;
            TacticCardId? style = Session.Style;
            Ui.Button(c, "Tactic Style", style.HasValue ? $"팀 기조로 ({TacticCatalog.Get(style.Value).Name})" : "팀 기조로 (작전 없음)",
                16f, y, PanelW - 32f, CardH, t.Panel2, t.Text, 8, () => CallTimeout(null), fontSize: 14);
            y += CardH + 6f;
            foreach (TacticCardInfo info in TacticCardInfo.All)
            {
                TacticCardId id = info.Id;
                Button b = Ui.Button(c, $"Tactic {id}", TacticCatalog.Get(id).Name, 16f, y, PanelW - 32f, CardH, t.Panel2, t.Text, 8,
                    () => CallTimeout(id), fontSize: 15);
                Ui.Rect(b.transform, "Kind", 0f, 6f, 4f, CardH - 12f, KindColor(t, info.Kind));
                y += CardH + 6f;
            }
            Ui.Button(c, "CancelTimeout", "취소", 16f, y, PanelW - 32f, CardH, t.Panel, t.Sub, 8, CancelTimeout, t.Line2, 14);
        }

        private static string ActiveLabel(GameSession now, int side)
        {
            IReadOnlyList<TacticCardId> cards = now.ActiveCards(side);
            return cards.Count == 0 ? "작전 없음" : string.Join(", ", cards.Select(c => TacticCatalog.Get(c).Name));
        }

        // 왼쪽: 우리 선수 (코트 위 5명 먼저). 체력·파울을 보고 교체한다
        private void BenchPanel(Theme t, GameSession now, List<CourtPlayerStatus> players)
        {
            _rows.Clear();
            float h = 128f + players.Count * RowH + 30f;
            Transform c = Ui.Card(_content, "Bench", 10f, 84f, PanelW, h, t).transform;
            Ui.Label(c, "Title", "선수 교체", 16f, 14f, 140f, 26f, 20, t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            bool auto = now.AutoSubs(_side);
            Ui.Button(c, "AutoSubs", auto ? "자동 교체 켜짐" : "자동 교체 꺼짐", 16f, 48f, PanelW - 32f, 36f,
                auto ? t.Good : t.Panel2, auto ? Color.white : t.Text, 8, () => SetAutoSubs(!auto), fontSize: 14);
            string hint = _queuedSubs.Count > 0 ? $"교체 대기 {_queuedSubs.Count}건 · 다음 데드볼에 들어간다" : SelectedOut != 0 ? "들어갈 벤치 선수를 누른다" : auto ? "자동 교체 중에도 직접 바꿀 수 있다" : "파울 아웃·부상만 자동으로 바꾼다";
            Ui.Label(c, "Hint", hint, 16f, 92f, PanelW - 32f, 20f, 12, SelectedOut != 0 || _queuedSubs.Count > 0 ? t.AccentText : t.Muted);
            Ui.Label(c, "Head", "이름                체력  파울", 16f, 112f, PanelW - 32f, 16f, 11, t.Muted);

            float y = 130f;
            foreach (CourtPlayerStatus p in players)
            {
                Player player = View.Timeline.PlayerOf(p.PlayerId);
                bool selected = p.PlayerId == SelectedOut;
                bool clickable = !View.Finished && (p.OnCourt || (SelectedOut != 0 && !p.IsOut));
                Color fill = selected ? t.Accent : p.OnCourt ? t.RowHi : t.Panel;
                CourtPlayerStatus status = p;
                Button b = Ui.Button(c, $"Player {p.PlayerId}", "", 12f, y, PanelW - 24f, RowH - 4f, fill, t.Text, 6,
                    clickable ? () => ClickPlayer(status) : (UnityAction)null);
                Transform r = b.transform;
                Color text = selected ? t.OnAccent : p.IsOut ? t.Muted : t.Text;
                bool queued = _queuedSubs.Any(s => s.outId == p.PlayerId || s.inId == p.PlayerId);
                string name = p.IsOut ? $"{player.ShortKoreanName} (아웃)" : queued ? $"{player.ShortKoreanName} (대기)" : player.ShortKoreanName;
                Ui.Label(r, "Name", name, 8f, 0f, 140f, RowH - 4f, 14, text, TextAnchor.MiddleLeft, p.OnCourt ? FontStyle.Bold : FontStyle.Normal);
                Text energy = Ui.Label(r, "Energy", $"{p.EnergyPct}%", 148f, 0f, 46f, RowH - 4f, 13, selected ? t.OnAccent : EnergyColor(t, p.EnergyPct), TextAnchor.MiddleRight);
                Text fouls = Ui.Label(r, "Fouls", p.Fouls.ToString(), 198f, 0f, 22f, RowH - 4f, 13, p.Fouls >= 5 ? t.Bad : text, TextAnchor.MiddleRight);
                _rows[p.PlayerId] = (energy, fouls, text, selected);
                y += RowH;
            }
        }

        private static Color EnergyColor(Theme t, int pct) => pct >= 75 ? t.Good : pct >= 55 ? t.Warn : t.Bad;

        private static Color KindColor(Theme t, CardKind k) => k == CardKind.Offense ? t.Accent : k == CardKind.Defense ? t.Home : t.Good;
    }
}
