using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.SpatialTrial;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 이벤트 로그 재생: 플레이 대본(PlayScript)을 따라 공격수는 공과 작전 단계에 맞는 자리로, 공은 드리블·패스·슛으로 움직인다.
    // 수비수는 맡은 공격수와 골대 사이에 서고, 공에서 멀수록 골밑 쪽으로 도움 수비를 간다. 선수는 가속·감속하며 따라간다.
    // 홈은 전반에 오른쪽 골대를 공격하고 후반·연장에는 왼쪽을 공격한다
    public sealed class ReplayView : MonoBehaviour
    {
        public static readonly float[] Speeds = { 1f, 2f, 4f, 10f };
        public const float MaxSpeedFtPerSec = 24f;       // 경기 시간 기준 최고 속도 (스피드 60 선수)
        public const float MinPace = 0.8f, MaxPace = 1.2f;   // 스피드 능력치에 따른 배율: 60 = 1.0, 10점마다 0.1 (40 이하 0.8, 80 이상 1.2)
        private const int PaceBase = 60;
        private const float SmoothSeconds = 0.35f;       // 목표를 따라잡는 데 걸리는 시간 (가속·감속)
        private const float StepBackSmoothSeconds = 0.1f;   // 스텝백: 급히 멈춰 방향을 바꾼다
        public const float LooseBallSpeed = 40f;         // 나간 공·인바운드: 공이 줄로 굴러가는 속도 (피트/초)
        public const float BallFlightSpeed = 140f;       // 패스·슛 중에 공이 낼 수 있는 최고 속도 (피트/초)
        public const float RepositionSpeed = 0.62f;      // 공과 상관없이 자리를 잡을 때의 속도 배율 (약 15피트/초, 질주는 24피트/초)
        private const float CatchReachShare = 0.75f;     // 가속 시간을 빼고 토막 안에 실제로 달리는 몫
        private const float InboundWait = 0.4f;          // 인바운드: 공이 줄에 머무는 몫 (넣는 선수가 도착한 뒤 던진다)
        private const float OpenRange = 28f;             // 전환 수비: 공 가진 선수가 이 안에 들어오면 슛을 막으러 붙는다
        public const float StandDribbleRate = 9.8f;      // 서서 드리블하는 빠르기 (rad/s): 약 0.32초에 한 번 튄다
        public const float DriveDribbleRate = 13f;       // 돌파할 때 빠르기 (rad/s): 약 0.24초에 한 번 튄다
        private const float DriveSpeedFtPerSec = 12f;    // 공 가진 선수가 이 속도 이상이면 돌파 빠르기
        private const float BallDiameter = 1.3f;
        private const float OnBallGap = 3f;              // 공 가진 선수를 막는 거리
        private const float OffBallGap = 4.5f;
        private const float HelpRelocateFeet = 16f;   // 공이 이만큼 옮겨 가야 공 없는 수비수가 도움 자리를 바꾼다
        private Vector2 _helpBall;                    // 공 없는 수비수가 기준으로 삼는 공 자리
        private const float MaxHelp = 0.5f;              // 도움 수비로 골밑 쪽에 붙는 최대 비율
        private const float TransitionSag = 0.35f;       // 전환 수비: 맨투맨 자리에서 골대 쪽으로 이만큼 처져 돌아온다
        private const float TransitionDefenseSpeed = 0.85f;   // 전환 수비: 늦게 돌아오는 수비 (공격보다 느리게)
        private const float SprintChaseSpeed = 0.7f;          // 속공 질주: 공을 뒤쫓는 수비 (따라잡지 못한다)
        private const float ChaseGap = 6f;                    // 속공 질주: 공 뒤로 처지는 거리 (수비 순번마다 더 멀리)

        // 속공 질주: 공을 잡고 치고 나가 갈수록 빨라지며 슛 자리까지 멈추지 않는다 (골밑 앞에서 속도를 줄이면 수비를 기다리는 것처럼 보인다)
        public static float SprintCurve(float u) => Mathf.Pow(Mathf.Clamp01(u), 1.25f);

        // 속공 수비: 공보다 앞에 있으면 뒤돌아 뛰지 않고 골밑으로 돌아가고, 뒤에 있으면 공을 쫓는다
        private static Vector2 BreakTarget(Vector2 me, Vector2 ball, Vector2 basket, int dir, int slot)
        {
            return (me.x - ball.x) * dir > 0f ? RimGuardSpot(basket, dir, slot) : ChaseSpot(ball, dir, slot);
        }

        private const float RimGuardDepth = 9f;     // 골대에서 코트 안쪽으로 떨어지는 거리 (가운데 수비수)
        private const float RimGuardDrop = 2f;      // 가장자리로 갈수록 골대 쪽으로 붙는 거리 (순번마다)
        private const float RimGuardSpread = 5f;    // 수비수 사이의 옆 간격

        // 골밑으로 돌아간 수비수의 자리: 골대 앞에 부채꼴로 선다 (순번마다 달라 한 점에 겹치지 않는다)
        private static Vector2 RimGuardSpot(Vector2 basket, int dir, int slot)
        {
            int side = slot - 2;
            return basket - new Vector2(dir * (RimGuardDepth - Mathf.Abs(side) * RimGuardDrop), side * RimGuardSpread);
        }

        // 속공을 뒤쫓는 수비 자리: 공 뒤쪽(공격 방향 반대)으로 순번마다 조금씩 더 처져 퍼진다
        private static Vector2 ChaseSpot(Vector2 ball, int dir, int slot) =>
            ball - new Vector2(dir * (ChaseGap + slot * 3f), (slot - 2) * 4f);
        private static readonly Vector2 HoldOffset = new Vector2(1.1f, 0.7f);

        private readonly Dictionary<int, PlayerToken> _tokens = new Dictionary<int, PlayerToken>();
        public const int BallOrder = 70;   // 공중에 뜬 선수(PlayerToken.JumpRank, 최대 62층)보다 늘 위
        private readonly Dictionary<int, Vector2> _velocity = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, float> _pace = new Dictionary<int, float>();   // 선수마다 이동 배율 (스피드 능력치)
        private ReplayTimeline _timeline;
        private PlayScript _script;
        private Transform _ball;
        private int _lastPeriod;

        public ReplayTimeline Timeline => _timeline;
        public PlayScript Script => _script;   // 좌표 재생(TraceMode)이면 null
        public ShotClock ShotClock { get; private set; }
        private float _timeDs;
        public float TimeDs => _trace != null ? _trace.TimeDs : _timeDs;

        // 위치 기반 시뮬이 남긴 좌표로 재생하는 중 (없으면 이벤트로 대본을 짜서 재생한다)
        private TraceDriver _trace;
        public bool TraceMode => _trace != null;
        public TraceDriver Trace => _trace;

        // 작전 타임 벤치: 하프라인 왼쪽을 쓰는 팀 (육성 모드 경기 화면은 내 팀)
        private int _leftBenchSide = GameResult.HomeSide;
        public int LeftBenchSide
        {
            get => _leftBenchSide;
            set
            {
                _leftBenchSide = value;
                if (_trace != null) _trace.LeftBenchSide = value;
            }
        }

        // 좌표 재생: 작전 카드를 아직 띄우지 말 때 (작전 타임은 벤치에 닿은 뒤, 쿼터 작전은 새 쿼터 대형에서)
        public bool TacticCardsWaiting => _trace != null && _trace.CardsWaiting;

        // 좌표 재생: 작전 타임으로 선수들이 아래 사이드라인 밖 벤치에 오가는 중 (그 자리를 가리는 표시는 숨긴다)
        public bool InTimeout => _trace != null && _trace.InTimeout;

        // 점수판에서 아직 빼 둘 점수: 기록상 들어갔지만 공이 아직 날아가는 중. 좌표 재생은 공이 림에 닿을 때 기록이 보이므로 없다
        public (int home, int away) PendingPoints() => _trace != null ? (0, 0) : _script.PendingPoints(TimeDs);

        // 좌표 기록으로 재생할 수 있는 경기인가 (기록이 있고 타임라인이 이벤트마다 한 프레임)
        public static bool CanPlayTrace(ReplayTimeline timeline) =>
            timeline.Result.Trace != null && timeline.Result.Trace.FrameCount > 1 && timeline.Frames.Count == timeline.Result.Events.Count;
        private float? _speed;
        public float Speed   // 바꾸면 다음 경기에도 그대로 (SpeedSettings)
        {
            get => _speed ??= SpeedSettings.Get(SpeedSettings.ReplayKey, Speeds);
            set { _speed = value; SpeedSettings.Set(SpeedSettings.ReplayKey, value); }
        }
        public bool Playing { get; set; } = true;
        // 좌표 재생은 마지막 장면까지 다 보여 줘야 끝이다: 버저비터는 시계가 0이 된 뒤에도 공이 림에 닿을 때까지 날아간다
        // (슛 장면은 앞 0.5초만 시계가 가고 공이 나는 동안은 멈춘다, 2026-11-16 플레이 테스트)
        public bool Finished => _timeline != null && (_trace != null ? _trace.AtEnd : TimeDs >= _timeline.LengthDs);
        public int FrameIndex => _trace != null ? _trace.VisibleIndex : _timeline.IndexAt((int)TimeDs);
        public ReplayFrame Frame => _timeline.Frames[FrameIndex];
        public Vector2 BallPosition => _ball.localPosition;
        public IEnumerable<PlayerToken> Tokens => _tokens.Values;

        // 지금 공을 가진(드리블 중인) 선수. 패스·슛 중이면 0
        public int BallHolder { get; private set; }

        public void Init(ReplayTimeline timeline, Color homeColor, Color awayColor)
        {
            _timeline = timeline;
            _homeColor = homeColor;
            _awayColor = awayColor;
            BuildMotion(timeline);
            ShotClock = ShotClock.Build(timeline);
            // 팀 색이 있으면 홈 흰 유니폼 · 원정 팀 색 유니폼, 없으면 넘겨받은 색 (TeamUniforms)
            AddTeam(timeline.Result.Home, TeamUniforms.Game(timeline.Result.Home.Team.Identity, home: true, homeColor));
            AddTeam(timeline.Result.Away, TeamUniforms.Game(timeline.Result.Away.Team.Identity, home: false, awayColor));
            _ball = Shapes.Sprite(transform, "Ball", Shapes.Circle, new Color(1f, 0.5f, 0.1f), Vector2.zero, Vector2.one * BallDiameter, BallOrder).transform;
            ReplaySound.Attach(this);   // 효과음 (소리 끄기는 SoundSettings)
            Seek(0f);
        }

        // 좌표가 있으면 좌표 재생, 없으면 이벤트로 대본을 짠다
        private void BuildMotion(ReplayTimeline timeline)
        {
            if (CanPlayTrace(timeline))
            {
                _trace = new TraceDriver(timeline) { LeftBenchSide = _leftBenchSide };
                _script = null;
            }
            else
            {
                _trace = null;
                _script = PlayScript.Build(timeline);
            }
            BuildFx();
        }

        // ── 플레이 글자 (좌표 재생만): 고른 선수가 돌파·슛·스틸·파울 등을 하면 머리 위에 잠깐 뜬다 ──

        private PlayFxLayer _fx;
        private Color _homeColor = Color.white, _awayColor = Color.red;
        private Func<int, bool> _fxWho, _fxReceived;
        public PlayFxLayer PlayFx => _fx;

        // Step에 넘기는 경기 시간을 실제 시간으로 되돌리는 배속 (화면이 직접 시간을 진행하면 그 배속을 넣는다)
        public float FxTimeScale { get; set; } = 1f;

        // who(id) = 그 선수가 한 것, received(id) = 그 선수가 당한 것 (파울 얻음·블록 당함·스틸 당함. '나만' 보기)
        public void ShowPlayFx(Func<int, bool> who, Func<int, bool> received = null)
        {
            _fxWho = who;
            _fxReceived = received;
            BuildFx();
        }

        private void BuildFx()
        {
            _fx?.Destroy();
            _fx = null;
            if (_trace == null || _fxWho == null) return;
            GameResult r = _timeline.Result;
            (Color home, Color away) = PlayFxColors.For(r.Home.Team.Identity, r.Away.Team.Identity, _homeColor, _awayColor);
            var homeIds = new HashSet<int>(r.Home.Lines.Select(l => l.Player.Id));
            _fx = new PlayFxLayer(transform, PlayFxCues.Build(_trace.Playback, r.Events, _fxWho, _fxReceived), id => homeIds.Contains(id) ? home : away);
            _fx.Reset(_trace.Cursor);
        }

        private readonly List<Vector2> _crowd = new List<Vector2>();

        // 코트에 보이는 선수들의 자리 (글자가 이들을 덜 가리는 쪽에 뜬다)
        private List<Vector2> Crowd()
        {
            _crowd.Clear();
            foreach (PlayerToken t in _tokens.Values) if (t.Visible) _crowd.Add(t.Position);
            return _crowd;
        }

        private (bool shown, Vector2 at) TokenAt(int id) =>
            _tokens.TryGetValue(id, out PlayerToken t) && t.Visible ? (true, t.Position) : (false, Vector2.zero);

        private Func<int, (bool shown, Vector2 at)> _tokenAt;   // 메서드 그룹을 매 프레임 넘기면 대리자가 새로 생긴다: 한 번만 만든다

        public void Seek(float timeDs)
        {
            if (_trace != null)
            {
                _trace.Seek(Mathf.Clamp(timeDs, 0f, _timeline.LengthDs));
                ApplyTrace();
                _fx?.Reset(_trace.Cursor);   // 건너뛴 사이의 글자는 띄우지 않는다
                return;
            }
            _timeDs = Mathf.Clamp(timeDs, 0f, _timeline.LengthDs);
            _holding = false;
            _doneHoldDs = (int)TimeDs;   // 건너뛰어 온 자리에서는 선수들이 이미 제자리에 있다
            Apply(0f, snap: true);
        }

        public void SeekPeriod(int period) => Seek(_timeline.PeriodStartDs(period));

        // 같은 경기의 다른 타임라인으로 바꾼다 (경기 중 카드로 그 뒤가 달라진 경우). 지금 시각과 선수 위치는 그대로 이어진다
        public void Swap(ReplayTimeline timeline)
        {
            float now = TimeDs;
            _timeline = timeline;
            BuildMotion(timeline);
            ShotClock = ShotClock.Build(timeline);
            if (_trace != null)
            {
                Seek(now);
                return;
            }
            _timeDs = Mathf.Clamp(now, 0f, _timeline.LengthDs);
            Apply(0f, snap: false);
        }

        private void Update()
        {
            if (_timeline == null) return;
            Step(Playing && !Finished ? Time.deltaTime * Speed : 0f);
            if (Finished) Playing = false;
        }

        // 경기 시간 gameSeconds만큼 진행 (테스트는 이걸로 프레임을 돌린다)
        public void Step(float gameSeconds)
        {
            if (_trace != null)
            {
                _trace.Advance(gameSeconds);   // 좌표 재생: 실제 1초 = 1배속에서 재생 1초 (슛·자유투 장면은 그만큼 길다)
                ApplyTrace();
                if (_fx != null)
                {
                    _tokenAt ??= TokenAt;
                    _fx.Advance(_trace.Cursor, gameSeconds / Mathf.Max(1f, FxTimeScale), _tokenAt, Crowd());
                    int leg = Mathf.FloorToInt(_trace.Cursor);
                    _fx.ClearOnFreeThrow(leg, _trace.Playback.IsFreeThrowLeg(leg));
                    if (_trace.InBreak) _fx.Clear();   // 작전 타임·쿼터 사이: 멈춘 화면을 가리지 않게
                }
                return;
            }
            float next = Mathf.Min(TimeDs + gameSeconds * 10f, _timeline.LengthDs);
            if (!_holding && _script.NextHold(TimeDs, next, _doneHoldDs, out ReplayHold hold)) StartHold(hold);
            if (_holding) AdvanceHold(gameSeconds);
            else _timeDs = next;
            Apply(gameSeconds, snap: false);
            PlayerToken.RankJumpers(_tokens.Values);
        }

        // 좌표 재생: 기록된 자리와 연출을 그대로 그린다 (따라가기·비키기 없이)
        private readonly HashSet<int> _traceShown = new HashSet<int>();

        private void ApplyTrace()
        {
            _traceShown.Clear();
            IReadOnlyList<PlayerPose> poses = _trace.Players();
            for (int i = 0; i < poses.Count; i++)   // 인터페이스 foreach는 열거자를 상자에 담아 할당한다
            {
                PlayerPose pose = poses[i];
                if (!_tokens.TryGetValue(pose.Id, out PlayerToken token)) continue;
                token.Visible = true;
                token.Position = pose.Position;
                token.Lift = _trace.Lift(pose.Id);
                _traceShown.Add(pose.Id);
            }
            foreach (PlayerToken token in _tokens.Values)
            {
                if (!_traceShown.Contains(token.PlayerId)) token.Visible = false;
            }
            PlayerToken.RankJumpers(_tokens.Values);   // 높이 뜬 선수가 위에 (리바운드 다툼)
            ReplayFrame f = Frame;
            ShowPositions(f.OnCourt(GameResult.HomeSide));
            ShowPositions(f.OnCourt(GameResult.AwaySide));

            Vector2 ball = _trace.Ball();
            float scale = BallDiameter * _trace.BallScale;
            _ball.localPosition = new Vector3(ball.x, ball.y, 0f);
            _ball.localScale = new Vector3(scale, scale, 1f);
            BallHolder = _trace.Holder;
            BallInFlight = _trace.BallInFlight;

            bool shaking = _trace.RimShake(out Vector2 basket, out float shake);
            float size = CourtLayout.RimRadius * 2f;
            if (shaking && _rimShake == null) _rimShake = Shapes.Sprite(transform, "RimShake", Shapes.Circle, RimShakeColor, basket, Vector2.one * size, 6).transform;
            if (_rimShake != null)
            {
                _rimShake.gameObject.SetActive(shaking);
                _rimShake.localPosition = new Vector3(basket.x, basket.y, 0f);
                _rimShake.localScale = new Vector3(size * shake, size * shake, 1f);
            }
            ShowPaintCounts();
            RememberPositions();
            LayOutNames();
        }

        // ── 시계 멈춤: 자유투 자리로 가는 동안, 작전 타임 ──

        public const float HoldMaxSeconds = 1f;           // 자유투: 선수들이 빠르기와 상관없이 이 시간 동안 곧장 레인 자리로 간다
        public const float TimeoutHoldSeconds = 2f;       // 작전 타임으로 멈춰 있는 시간

        private bool _holding, _holdFreeThrow;
        private float _holdElapsed;
        private int _doneHoldDs = -1;
        private readonly Dictionary<int, Vector2> _holdFrom = new Dictionary<int, Vector2>();   // 자유투 대기를 시작한 자리

        public bool OuterHold { get; set; }   // 화면이 시간을 멈춰 둔 동안 (작전 타임 카드): 관중 소리는 이어진다
        public bool Holding => _holding || OuterHold || (_trace != null && _trace.InBreak);

        // 중계에 보일 마지막 기록 (던지지 않은 자유투의 결과는 아직 숨긴다). 좌표 재생은 화면에서 일어난 이벤트까지
        public int FeedIndex => _trace != null ? FrameIndex : _script.FeedIndexAt(FrameIndex, TimeDs);

        // 자유투 대기 중: 선수들이 시작 자리에서 레인 자리로 곧장 간다 (0~1)
        public bool LiningUp => _holding && _holdFreeThrow;

        private void StartHold(ReplayHold hold)
        {
            _timeDs = Mathf.Max(_timeDs, hold.Ds);
            _holding = true;
            _holdFreeThrow = hold.FreeThrow;
            _holdElapsed = 0f;
            _doneHoldDs = hold.Ds;
            _holdFrom.Clear();
            foreach (PlayerToken token in _tokens.Values)
            {
                if (token.Visible) _holdFrom[token.PlayerId] = token.Position;
            }
        }

        private void AdvanceHold(float gameSeconds)
        {
            _holdElapsed += gameSeconds;
            if (_holdElapsed >= (_holdFreeThrow ? HoldMaxSeconds : TimeoutHoldSeconds)) _holding = false;
        }

        private void AddTeam(TeamBox box, TeamUniform uniform)
        {
            var roster = new List<Player>();
            foreach (PlayerLine line in box.Lines) roster.Add(line.Player);
            Dictionary<int, int> numbers = JerseyNumbers.Assign(roster);
            foreach (Player p in roster)
            {
                _tokens[p.Id] = new PlayerToken(transform, p, numbers[p.Id], uniform, CourtRenderer.NeedsWhiteNames(_timeline.Result.Home.Team.Identity.Abbr));
                _pace[p.Id] = PaceOf(p);
            }
        }

        // 스피드 능력치 → 이동 배율 (최고 속도와 가속이 함께 바뀐다)
        public static float PaceOf(Player p) => Mathf.Clamp(1f + (p.Ratings[RatingId.Speed] - PaceBase) / 100f, MinPace, MaxPace);

        // 코트 위 자리(슬롯 0~4 = PG~C)를 토큰 위에 쓴다. 센터가 둘 나와도 오늘 맡은 자리로 보인다
        private void ShowPositions(IReadOnlyList<int> five)
        {
            for (int slot = 0; slot < five.Count; slot++) _tokens[five[slot]].ShowPosition(SlotLabel(slot));
        }

        // 자리 이름 (enum ToString은 부를 때마다 문자열을 만든다)
        private static readonly string[] SlotLabels = Enumerable.Range(0, 5).Select(i => ((Basketball.Sim.Model.Position)i).ToString()).ToArray();

        private static string SlotLabel(int slot) => slot < SlotLabels.Length ? SlotLabels[slot] : ((Basketball.Sim.Model.Position)slot).ToString();

        private static bool Has(IReadOnlyList<int> ids, int id)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == id) return true;
            }
            return false;
        }

        private void Apply(float gameSeconds, bool snap)
        {
            ReplayFrame f = Frame;
            Beat b = _script.At(TimeDs);
            float u = b.U(TimeDs);
            int offense = b.Side >= 0 ? b.Side : f.BallSide >= 0 ? f.BallSide : GameResult.HomeSide;
            int dir = b.Side >= 0 ? b.Dir : PlayScript.DirOf(offense, f.Period);

            // 쿼터가 바뀌면(공격 방향이 뒤집힘) 코트를 가로질러 미끄러지지 않게 바로 자리를 잡는다
            if (f.Period != _lastPeriod) snap = true;
            _lastPeriod = f.Period;

            // 슛·자유투 토막은 그 기록의 선수들로 (같은 시각에 교체가 있어도 던지는 선수가 사라지지 않게)
            ReplayFrame court = b.CourtFrame ?? f;
            IReadOnlyList<int> attackers = court.OnCourt(offense);
            IReadOnlyList<int> defenders = court.OnCourt(1 - offense);
            ShowPositions(attackers);
            ShowPositions(defenders);
            foreach (PlayerToken token in _tokens.Values)
            {
                if (!Has(attackers, token.PlayerId) && !Has(defenders, token.PlayerId)) token.Visible = false;
            }
            for (int slot = 0; slot < attackers.Count; slot++) Move(_tokens[attackers[slot]], StandsStill(b, attackers[slot], out Vector2 still) ? still : OffenseTarget(b, u, attackers[slot], slot, dir), gameSeconds, snap, OffenseSpeed(b, attackers[slot]), b.StepBack && b.Holder == attackers[slot] ? StepBackSmoothSeconds : SmoothSeconds);

            Vector2 ball = PlaceBall(b, u, gameSeconds, snap);
            Vector2 basket = CourtLayout.Basket(dir);
            // 지역 방어·박스앤원은 자리를 맡는다 (가드가 앞줄, 빅맨이 뒷줄). 박스앤원은 에이스를 맡은 수비수만 따라붙는다
            int chaser = b.Scheme == DefenseScheme.BoxAndOne ? DefenderOfAce(b, attackers, defenders) : 0;
            List<int> areaOrder = AreaOrder(defenders, chaser);
            bool ballFrontcourt = (dir >= 0 ? ball.x : -ball.x) > 0f;
            // 공 없는 수비수는 공의 작은 움직임(잽·제자리 드리블)에 따라 흔들리지 않고, 공이 크게 옮겨 갔을 때만 도움 자리를 바꾼다
            if (snap || Vector2.Distance(ball, _helpBall) > HelpRelocateFeet) _helpBall = ball;
            for (int slot = 0; slot < defenders.Count; slot++)
            {
                int id = defenders[slot];
                int man = slot < attackers.Count ? attackers[slot] : 0;
                Vector2 manPos = man != 0 ? _tokens[man].Position : CourtLayout.OffenseSpot(slot, dir, false);
                bool onBall = man != 0 && man == BallHolder;
                Vector2 target;
                if (b.DefSpots.TryGetValue(id, out Vector2 spot)) target = spot;   // 대본이 정한 자리 (스크린 대응·더블팀·자유투·프레스)
                else if (b.Sprint) target = snap ? ChaseSpot(ball, dir, slot) : BreakTarget(_tokens[id].Position, ball, basket, dir, slot);   // 되감기·건너뛰기 때는 지난 자리를 믿을 수 없다
                else if (b.Transition && onBall && Vector2.Distance(manPos, basket) < OpenRange) target = DefenseTarget(manPos, true, _helpBall, basket, dir, false);   // 슛 거리에 들어오면 비워 두지 않는다
                else if (b.Transition) target = Vector2.Lerp(DefenseTarget(manPos, onBall, _helpBall, basket, dir, false), basket, TransitionSag);
                else if (b.Scheme == DefenseScheme.Zone && ballFrontcourt) target = AreaSpot(ZoneSpots, areaOrder.IndexOf(id), ball, dir);
                else if (b.Scheme == DefenseScheme.BoxAndOne && ballFrontcourt && id != chaser) target = AreaSpot(BoxSpots, areaOrder.IndexOf(id), ball, dir);
                else if (b.Deny && !onBall && man != 0) target = DenySpot(manPos, ball, basket);
                else target = DefenseTarget(manPos, onBall || id == chaser, _helpBall, basket, dir, b.Press);
                Move(_tokens[id], target, gameSeconds, snap, b.Sprint && !b.DefSpots.ContainsKey(id) ? SprintChaseSpeed : b.Transition && !onBall ? TransitionDefenseSpeed : 1f);
            }
            foreach (PlayerToken token in _tokens.Values)
            {
                token.Lift = token.PlayerId == b.Jumper ? JumpCurve(u, JumpMoment(b))
                    : token.PlayerId == b.Blocker && b.Blocker != 0 ? JumpCurve(u, JumpMoment(b) + BlockLag) : 0f;   // 막는 선수는 조금 늦게 뛴다
            }
            KeepApart(attackers, b);
            KeepApart(defenders, b);
            if (!snap && !LiningUp) LimitToTopSpeed(attackers, gameSeconds);   // 자유투 대형은 빠르기와 상관없이 1초 안에 선다
            if (!snap && !LiningUp) LimitToTopSpeed(defenders, gameSeconds);
            if (!snap) PushBeyondLine(b, dir, gameSeconds);
            HangOnRim(b, u, gameSeconds, snap);
            RememberPositions();
            LayOutNames();
        }

        // ── 위치 기반 시뮬 경기만: 공격 3초 카운트 (디자인 P27PaintMarks). 노 차지 존은 코트 라인(CourtLines)에 늘 그려져 있다 ──

        public const float ThreeSecondsShownFrom = 1f;   // 이만큼 페인트에 머물면 카운트를 보인다

        private readonly Dictionary<int, (Transform root, SpriteRenderer back, TextMesh text)> _paintBadges = new Dictionary<int, (Transform, SpriteRenderer, TextMesh)>();
        private static readonly Color PaintOne = new Color(0.79f, 0.64f, 0.15f), PaintTwo = new Color(0.85f, 0.39f, 0.12f), PaintLate = new Color(0.75f, 0.16f, 0.11f);

        // 공격 선수가 페인트에 1초 넘게 머물면 그 선수 오른쪽 위에 "3초 1.5" (1초 노랑, 2초 주황, 2.5초부터 빨강)
        public float ThreeSecondsShown(int playerId) => _paintBadges.TryGetValue(playerId, out var b) && b.root.gameObject.activeSelf ? _paintShown[playerId] : 0f;
        private readonly Dictionary<int, float> _paintShown = new Dictionary<int, float>();

        private void ShowPaintCounts()
        {
            bool playing = _trace.Now == TraceDriver.Phase.Play;
            foreach (PlayerToken token in _tokens.Values)
            {
                float s = playing && token.Visible ? _trace.Playback.PaintSeconds(token.PlayerId, _trace.Cursor) : 0f;
                _paintShown[token.PlayerId] = s;
                bool show = s >= ThreeSecondsShownFrom;
                if (!_paintBadges.TryGetValue(token.PlayerId, out var badge))
                {
                    if (!show) continue;
                    var root = new GameObject($"PaintCount {token.PlayerId}").transform;
                    root.SetParent(transform, false);
                    badge = (root, Shapes.Sprite(root, "Back", Shapes.Square, PaintOne, Vector2.zero, new Vector2(4.4f, 1.6f), BallOrder + 2),
                        Shapes.Text(root, "Text", "", Vector2.zero, 1.1f, Color.white, BallOrder + 3));
                    _paintBadges[token.PlayerId] = badge;
                }
                badge.root.gameObject.SetActive(show);
                if (!show) continue;
                Vector2 at = token.Position + new Vector2(2.8f, 2.6f);   // 오른쪽 위 (자리 표시·이름표와 겹치지 않게)
                badge.root.localPosition = new Vector3(at.x, at.y, 0f);
                badge.back.color = s >= 2.5f ? PaintLate : s >= 2f ? PaintTwo : PaintOne;
                _paintTexts.TryGetValue(token.PlayerId, out string shownText);
                string next = PaintText(shownText, s);
                if (!ReferenceEquals(next, shownText))
                {
                    _paintTexts[token.PlayerId] = next;
                    badge.text.text = next;
                }
            }
        }

        private const string PaintPrefix = "3초 ";

        // 배지마다 지금 적힌 글 (TextMesh.text는 읽을 때마다 새 문자열을 만들어 비교에 쓰지 않는다)
        private readonly Dictionary<int, string> _paintTexts = new Dictionary<int, string>();

        // "3초 1.5": 같은 형식으로 버퍼에 적어 보고, 보이는 글이 바뀔 때만 새 문자열을 만든다 (같으면 shown을 그대로 돌려준다)
        private static string PaintText(string shown, float s)
        {
            Span<char> buffer = stackalloc char[32];
            PaintPrefix.AsSpan().CopyTo(buffer);
            if (!s.TryFormat(buffer.Slice(PaintPrefix.Length), out int written, "0.0")) return $"{PaintPrefix}{s:0.0}";
            ReadOnlySpan<char> text = buffer.Slice(0, PaintPrefix.Length + written);
            return shown != null && text.SequenceEqual(shown.AsSpan()) ? shown : text.ToString();
        }

        private const int HangDs = 8;             // 덩크 뒤 림에 매달려 있는 시간 (0.1초)
        private const float HangLift = 0.6f;      // 매달린 동안 떠 있는 높이 (점프 꼭대기 = 1)
        private const float HangReach = 1.2f;     // 림 중심에서 매달린 선수까지 거리
        private const float RimShake = 0.35f;     // 림이 흔들리는 폭
        private const float RimShakeRate = 3f;    // 흔들리는 빠르기 (0.1초당 rad)
        private static readonly Color RimShakeColor = new Color(0.95f, 0.45f, 0.1f, 0.55f);
        private Beat _hangBeat;
        private Transform _rimShake;

        // 덩크를 넣으면 넣은 선수가 잠시 림에 매달리고 림이 흔들린다
        private void HangOnRim(Beat b, float u, float gameSeconds, bool snap)
        {
            if (b.Dunk && b.Ball == BallAct.Shot) _hangBeat = b;
            Beat h = _hangBeat;
            bool over = h == null || TimeDs < h.StartDs || TimeDs > h.EndDs + HangDs;
            if (over) _hangBeat = null;
            bool hanging = !over && (!ReferenceEquals(b, h) || u >= h.JumpAt) && _tokens.TryGetValue(h.Holder, out PlayerToken dunker) && dunker.Visible;
            if (_rimShake != null) _rimShake.gameObject.SetActive(hanging);
            if (!hanging) return;

            PlayerToken token = _tokens[h.Holder];
            Vector2 basket = CourtLayout.Basket(h.Dir);
            Vector2 rim = basket + (h.From - basket).normalized * HangReach;
            float pace = _pace.TryGetValue(h.Holder, out float own) ? own : 1f;
            token.Position = snap ? rim : Vector2.MoveTowards(token.Position, rim, MaxSpeedFtPerSec * pace * gameSeconds);
            token.Lift = HangLift;

            float size = CourtLayout.RimRadius * 2f;
            if (_rimShake == null) _rimShake = Shapes.Sprite(transform, "RimShake", Shapes.Circle, RimShakeColor, basket, Vector2.one * size, 6).transform;
            _rimShake.localPosition = new Vector3(basket.x, basket.y, 0f);
            float decay = 1f - Mathf.Clamp01((TimeDs - h.EndDs) / HangDs);
            float shaken = size * (1f + RimShake * decay * Mathf.Abs(Mathf.Sin(TimeDs * RimShakeRate)));
            _rimShake.localScale = new Vector3(shaken, shaken, 1f);
        }

        // 지역 수비 자리 순서: 맡은 에이스 수비수를 빼고 포지션 → id 순 (매 프레임 LINQ 대신 같은 목록을 다시 쓴다)
        private readonly List<int> _areaOrder = new List<int>(5);

        private List<int> AreaOrder(IReadOnlyList<int> defenders, int chaser)
        {
            _areaOrder.Clear();
            for (int i = 0; i < defenders.Count; i++)
            {
                if (defenders[i] != chaser) _areaOrder.Add(defenders[i]);
            }
            // 삽입 정렬 (5명): 같은 포지션은 id 순이라 순서가 하나로 정해진다
            for (int i = 1; i < _areaOrder.Count; i++)
            {
                int id = _areaOrder[i], k = i - 1;
                while (k >= 0 && AreaBefore(id, _areaOrder[k]))
                {
                    _areaOrder[k + 1] = _areaOrder[k];
                    k--;
                }
                _areaOrder[k + 1] = id;
            }
            return _areaOrder;
        }

        private bool AreaBefore(int a, int b)
        {
            int pa = (int)_timeline.PlayerOf(a).Primary, pb = (int)_timeline.PlayerOf(b).Primary;
            return pa != pb ? pa < pb : a < b;
        }

        private readonly Dictionary<int, Vector2> _shownAt = new Dictionary<int, Vector2>();   // 지난 프레임에 그린 자리

        // 비키는 동작까지 합쳐도 선수는 자기 최고 속도를 넘지 않는다
        private void LimitToTopSpeed(IReadOnlyList<int> team, float gameSeconds)
        {
            for (int i = 0; i < team.Count; i++)
            {
                int id = team[i];
                if (!_shownAt.TryGetValue(id, out Vector2 before)) continue;
                PlayerToken token = _tokens[id];
                float pace = _pace.TryGetValue(id, out float own) ? own : 1f;
                token.Position = before + Vector2.ClampMagnitude(token.Position - before, MaxSpeedFtPerSec * pace * gameSeconds);
            }
        }

        // 토막이 아주 짧아 슈터가 늦으면, 속도 한도 안에서 선 밖으로 밀어 낸다 (3점슛이 선을 밟지 않게)
        private void PushBeyondLine(Beat b, int dir, float gameSeconds)
        {
            if (b.Ball != BallAct.Shot || !b.Three || !_tokens.TryGetValue(b.Holder, out PlayerToken shooter)) return;
            if (CourtLayout.ThreeGap(shooter.Position, dir) >= (PlayerToken.Diameter + PlayerToken.RingWidth) / 2f || !_shownAt.TryGetValue(b.Holder, out Vector2 before)) return;
            float pace = _pace.TryGetValue(b.Holder, out float own) ? own : 1f;
            float room = MaxSpeedFtPerSec * pace * gameSeconds - (shooter.Position - before).magnitude;
            if (room > 0f) shooter.Position = Vector2.MoveTowards(shooter.Position, CourtLayout.ShotWorld(shooter.Position, true, dir), room);
        }

        private void RememberPositions()
        {
            foreach (PlayerToken token in _tokens.Values)
            {
                if (token.Visible) _shownAt[token.PlayerId] = token.Position;
                else _shownAt.Remove(token.PlayerId);
            }
        }

        private const float TeammateGap = 3f;        // 같은 팀 선수는 이보다 가까이 겹치지 않는다
        private const int KeepApartPasses = 2;
        private const float SameSpotAngleStep = 2.4f;   // 완전히 같은 자리면 선수 Id로 정한 방향으로 비킨다

        // 같은 팀 선수끼리 서로 비킨다. 공과 직접 관련된 선수는 대본 자리를 지키고 다른 선수가 비킨다
        private void KeepApart(IReadOnlyList<int> team, Beat b)
        {
            for (int pass = 0; pass < KeepApartPasses; pass++)
            {
                for (int i = 0; i < team.Count; i++)
                {
                    for (int k = i + 1; k < team.Count; k++)
                    {
                        Separate(_tokens[team[i]], _tokens[team[k]], b);
                    }
                }
            }
        }

        private static void Separate(PlayerToken first, PlayerToken second, Beat b)
        {
            Vector2 apart = second.Position - first.Position;
            float distance = apart.magnitude;
            if (distance >= TeammateGap) return;
            float angle = second.PlayerId * SameSpotAngleStep;
            Vector2 away = distance > 0.01f ? apart / distance : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float push = TeammateGap - distance;
            bool firstHolds = HoldsSpot(first.PlayerId, b), secondHolds = HoldsSpot(second.PlayerId, b);
            if (firstHolds && secondHolds) return;
            if (firstHolds) second.Position += away * push;
            else if (secondHolds) first.Position -= away * push;
            else
            {
                first.Position -= away * (push / 2f);
                second.Position += away * (push / 2f);
            }
        }

        private static bool HoldsSpot(int id, Beat b) => id == b.Holder || id == b.Receiver || id == b.Jumper || id == b.Blocker || id == b.Rusher;

        private const float JumpHalf = 0.22f;   // 점프가 토막 진행에서 차지하는 반폭
        private const float BlockLag = 0.05f;   // 막는 선수가 슈터보다 늦게 뛰는 정도
        private const float BlockHit = 0.33f;   // 공이 막히는 토막 진행 (블록 소리와 같은 순간)
        private const float RattleShare = 0.6f; // 팁인 전 리바운드 토막에서 공이 림 위에 머무는 몫

        // 점프 높이: 꼭대기(at)에서 1, 앞뒤 JumpHalf만큼에서 0으로 부드럽게
        public static float JumpCurve(float u, float at)
        {
            float d = Mathf.Abs(u - at);
            return d >= JumpHalf ? 0f : 0.5f * (1f + Mathf.Cos(Mathf.PI * d / JumpHalf));
        }

        // 2-3 지역 방어 자리 (공격 좌표): 앞줄 둘, 뒷줄 셋 (가운데가 빅맨)
        private static readonly Vector2[] ZoneSpots =
        {
            new Vector2(22f, 7f), new Vector2(22f, -7f), new Vector2(33f, 15f), new Vector2(33f, -15f), new Vector2(37f, 0f),
        };

        // 박스앤원의 박스 (공격 좌표)
        private static readonly Vector2[] BoxSpots =
        {
            new Vector2(24f, 8f), new Vector2(24f, -8f), new Vector2(37f, 7f), new Vector2(37f, -7f),
        };

        private const float AreaShiftY = 0.3f;   // 지역 수비는 공 쪽으로 옆으로 이만큼 따라 움직인다
        private const float AreaShiftX = 0.15f;
        private const float DenyGap = 2.5f;      // 디나이: 맡은 선수에게서 공 쪽으로 이만큼

        // 지역 자리: 기본 자리에서 공 쪽으로 조금씩 따라 움직인다
        private static Vector2 AreaSpot(Vector2[] spots, int index, Vector2 ball, int dir)
        {
            Vector2 home = spots[Mathf.Clamp(index, 0, spots.Length - 1)];
            Vector2 ballA = CourtLayout.ToWorld(ball, dir);
            Vector2 shifted = new Vector2(home.x + (ballA.x - home.x) * AreaShiftX, home.y + (ballA.y - home.y) * AreaShiftY);
            return CourtLayout.ToWorld(shifted, dir);
        }

        // 디나이: 맡은 선수와 공 사이 패스 길에 서고, 골대 쪽으로 반 발 처진다
        private static Vector2 DenySpot(Vector2 man, Vector2 ball, Vector2 basket)
        {
            Vector2 toBall = ball - man;
            Vector2 spot = toBall.magnitude <= DenyGap ? man : man + toBall.normalized * DenyGap;
            return spot + (basket - man).normalized * 1f;
        }

        // 박스앤원에서 에이스를 맡는 수비수 (같은 슬롯)
        private static int DefenderOfAce(Beat b, IReadOnlyList<int> attackers, IReadOnlyList<int> defenders)
        {
            for (int k = 0; k < attackers.Count && k < defenders.Count; k++)
            {
                if (attackers[k] == b.Ace) return defenders[k];
            }
            return 0;
        }

        // 대본의 이 토막에서 공격수가 갈 자리: 공 가진 선수는 드리블 경로, 나머지는 대본 자리 (없으면 슬롯 기본 자리)
        private static Vector2 OffenseTarget(Beat b, float u, int id, int slot, int dir)
        {
            if (b.Holder == id && b.Ball == BallAct.Hold) return Vector2.Lerp(b.From, b.To, b.Sprint ? SprintCurve(u) : b.ArriveBy > 0f ? Mathf.Clamp01(u / b.ArriveBy) : u);
            if (b.Holder == id && b.Ball == BallAct.Shot) return b.Three ? InBounds(b.From + (b.From - CourtLayout.Basket(dir)).normalized * ThreeOvershoot) : b.From;
            return b.Spots.TryGetValue(id, out Vector2 spot) ? spot : CourtLayout.OffenseSpot(slot, dir, false);
        }

        // 맨투맨: 맡은 선수와 골대 사이. 공 가진 선수는 바짝, 공에서 멀수록 골밑과 공 사이로 도움 수비. 공이 백코트면 먼저 내려가 선다 (프레스면 물러나지 않는다)
        private static Vector2 DefenseTarget(Vector2 man, bool onBall, Vector2 ball, Vector2 basket, int dir, bool press)
        {
            Vector2 toBasket = basket - man;
            float gap = onBall ? OnBallGap : OffBallGap;
            Vector2 guard = toBasket.magnitude <= gap ? man : man + toBasket.normalized * gap;
            if (onBall) return guard;
            float help = Mathf.Clamp01((Vector2.Distance(man, ball) - 12f) / 30f) * MaxHelp;
            Vector2 helpSpot = basket + (ball - basket) * 0.35f;
            Vector2 spot = Vector2.Lerp(guard, helpSpot, help);
            float ballX = dir >= 0 ? ball.x : -ball.x;   // 공격 좌표의 공 위치
            if (ballX < 0f && !press) spot = Vector2.Lerp(spot, basket + (man - basket) * 0.5f, Mathf.Clamp01(-ballX / 30f) * 0.6f);
            return spot;
        }

        // 공격 선수의 속도 배율: 공과 관련된 선수와 전환 때만 전력으로 달리고, 자리를 잡을 때는 그보다 천천히 움직인다
        public static float OffenseSpeed(Beat b, int id) =>
            b.Transition || b.Sprint || b.Inbound || b.Ball == BallAct.Dead || id == b.Holder || id == b.Receiver || id == b.Rusher || id == b.Jumper ? 1f : RepositionSpeed;

        // 목표를 부드럽게 따라간다 (최고 속도 제한, 선수마다 자기 스피드대로). 처음 코트에 들어오거나 되감기·쿼터 시작이면 바로 그 자리
        private void Move(PlayerToken token, Vector2 target, float gameSeconds, bool snap, float speedScale = 1f, float smoothSeconds = SmoothSeconds)
        {
            bool justEntered = !token.Visible;
            token.Visible = true;
            _velocity.TryGetValue(token.PlayerId, out Vector2 v);
            if (snap || justEntered)
            {
                token.Position = target;
                v = Vector2.zero;
            }
            else if (LiningUp)
            {
                // 자유투 대형: 대기를 시작한 자리에서 레인 자리로 곧장, 1초에 닿는다
                Vector2 start = _holdFrom.TryGetValue(token.PlayerId, out Vector2 was) ? was : token.Position;
                token.Position = Vector2.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_holdElapsed / HoldMaxSeconds)));
                v = Vector2.zero;
            }
            else if (gameSeconds > 0f)
            {
                float pace = _pace.TryGetValue(token.PlayerId, out float own) ? own : 1f;
                token.Position = Vector2.SmoothDamp(token.Position, target, ref v, smoothSeconds / pace, MaxSpeedFtPerSec * pace * speedScale, gameSeconds);
            }
            _velocity[token.PlayerId] = v;
        }

        // 코트 위 선수 이름표가 겹치지 않게 자리를 고른다 (선수 Id 순으로 결정론적)
        // 매 프레임 부르므로 목록은 다시 쓴다 (예전에는 LINQ로 목록 4개와 배열을 새로 만들었다)
        private readonly List<PlayerToken> _visible = new List<PlayerToken>();
        private readonly NameLayout.Buffers _names = new NameLayout.Buffers();
        private static readonly Comparison<PlayerToken> ById = (a, b) => a.PlayerId.CompareTo(b.PlayerId);

        private void LayOutNames()
        {
            _visible.Clear();
            foreach (PlayerToken t in _tokens.Values)
            {
                if (t.Visible) _visible.Add(t);
            }
            _visible.Sort(ById);   // id가 겹치지 않아 OrderBy와 같은 순서
            _names.Clear();
            int me = -1;
            for (int i = 0; i < _visible.Count; i++)
            {
                PlayerToken t = _visible[i];
                _names.Centers.Add(t.Position);
                _names.Widths.Add(t.LabelWidth);
                _names.Previous.Add(t.NameSlot);
                if (me < 0 && t.IsMe) me = i;
            }
            List<int> slots = NameLayout.Place(_names, me);
            for (int i = 0; i < _visible.Count; i++) _visible[i].NameSlot = slots[i];
        }

        private float _dribblePhase;
        private int _dribbler;
        private Vector2 _dribblerAt;

        // 지금까지 공이 바닥에 닿은 횟수 (소리 박자). 공이 가장 작게 보이는 순간(|sin| = 1)이 바닥이다
        public int DribbleBounce => _trace != null ? _trace.DribbleBounce : ReplaySound.BounceAt(_dribblePhase);

        // 빠르기에 맞춰 드리블 진행을 쌓는다: 서 있으면 느리게, 달리면 빠르게
        private void AdvanceDribble(PlayerToken holder, float gameSeconds)
        {
            if (gameSeconds > 0f)
            {
                float speed = holder.PlayerId == _dribbler ? (holder.Position - _dribblerAt).magnitude / gameSeconds : 0f;
                _dribblePhase += DribbleRateAt(speed) * gameSeconds;
            }
            _dribbler = holder.PlayerId;
            _dribblerAt = holder.Position;
        }

        public static float DribbleRateAt(float feetPerSecond) => Mathf.Lerp(StandDribbleRate, DriveDribbleRate, feetPerSecond / DriveSpeedFtPerSec);

        private const float LatestThreeRelease = 0.9f;   // 슈터가 끝내 못 닿아도 이 진행까지는 공을 놓는다 (늦으면 림에 제때 닿지 못한다)
        private const float StopSpeedFtPerSec = 2f;      // 이보다 느리면 멈춘 것으로 본다 (점프슛은 멈춘 뒤 공을 놓는다)
        private const float JumpAfterRelease = 0.05f;    // 공을 놓는 순간에 맞춰 뛴다
        private const float BoundsInset = 0.5f;          // 슈터 중심이 줄에서 안쪽으로 남기는 거리

        private static Vector2 InBounds(Vector2 p) =>
            new Vector2(Mathf.Clamp(p.x, -CourtLayout.HalfLength + BoundsInset, CourtLayout.HalfLength - BoundsInset), Mathf.Clamp(p.y, -CourtLayout.HalfWidth + BoundsInset, CourtLayout.HalfWidth - BoundsInset));

        private const float ThreeOvershoot = 1.5f;       // 3점 슈터는 슛 자리보다 이만큼 바깥을 보고 움직인다 (선 앞에서 느려지지 않게)
        private Beat _flightBeat;
        private float _flightFrom;

        // 공을 놓은 점프슈터는 그 자리에 선다
        private bool StandsStill(Beat b, int id, out Vector2 spot)
        {
            spot = default;
            return b.PullUp && b.Holder == id && ReferenceEquals(_flightBeat, b) && _flightFrom >= 0f && _shownAt.TryGetValue(id, out spot);
        }

        // 점프슛은 공을 놓는 순간에 뛴다 (아직 안 놓았으면 뛰지 않는다)
        private float JumpMoment(Beat b)
        {
            if (!b.PullUp) return b.JumpAt;
            return ReferenceEquals(_flightBeat, b) && _flightFrom >= 0f ? _flightFrom + JumpAfterRelease : NotYet;
        }

        private const float NotYet = -1f;

        private float SpeedOf(PlayerToken token, float gameSeconds) =>
            gameSeconds > 0f && _shownAt.TryGetValue(token.PlayerId, out Vector2 before) ? (token.Position - before).magnitude / gameSeconds : 0f;

        // 슛 공이 손을 떠난 뒤의 진행 (0~1). 점프슛은 슈터가 멈춘 뒤, 3점슛은 선수 원이 선 밖으로 나간 뒤에야 공을 놓는다
        private float ShotFlight(Beat b, float u, PlayerToken shooter, float gameSeconds)
        {
            if (!b.PullUp)
            {
                BallInFlight = true;
                return u;
            }
            if (!ReferenceEquals(_flightBeat, b))
            {
                _flightBeat = b;
                _flightFrom = -1f;
            }
            if (_flightFrom < 0f)
            {
                bool beyond = !b.Three || CourtLayout.ThreeGap(shooter.Position, b.Dir) >= (PlayerToken.Diameter + PlayerToken.RingWidth) / 2f;
                bool stopped = SpeedOf(shooter, gameSeconds) <= StopSpeedFtPerSec;
                if (!(beyond && stopped) && u < LatestThreeRelease) return 0f;
                _flightFrom = u;
            }
            BallInFlight = true;
            return _flightFrom >= 1f ? 1f : Mathf.Clamp01((u - _flightFrom) / (1f - _flightFrom));
        }

        // 지금 슛 공이 손을 떠나 날아가는 중인가
        public bool BallInFlight { get; private set; }

        private Beat _passBeat;
        private Vector2 _passFrom, _passCatch;

        // 패스·리바운드를 받는 자리: 대본이 정한 자리 (없으면 지금 선수 자리)
        private Vector2 CatchPoint(Beat b) => (b.Spots.TryGetValue(b.Receiver, out Vector2 spot) ? spot : _tokens[b.Receiver].Position) + HoldOffset;

        // 공이 빈 자리에 먼저 닿지 않게: 받는 선수가 토막 안에 닿을 수 있는 곳까지만 던진다 (멀리 있으면 달려오는 앞으로)
        private Vector2 ReachableCatch(Beat b)
        {
            Vector2 target = CatchPoint(b);
            Vector2 now = _tokens[b.Receiver].Position + HoldOffset;
            float pace = _pace.TryGetValue(b.Receiver, out float own) ? own : 1f;
            float reach = MaxSpeedFtPerSec * pace * (b.EndDs - b.StartDs) / 10f * CatchReachShare;
            return Vector2.MoveTowards(now, target, reach);
        }

        // 대본대로 공 자리: 드리블(손 옆에서 튄다), 패스(주는 선수 → 받는 선수), 슛(손 → 림, 위에서 본 포물선), 멈춘 공
        private Vector2 PlaceBall(Beat b, float u, float gameSeconds, bool snap)
        {
            float scale = BallDiameter;
            float t = TimeDs / 10f;
            Vector2 pos;
            BallHolder = 0;
            BallInFlight = false;
            switch (b.Ball)
            {
                case BallAct.Hold when _tokens.TryGetValue(b.Holder, out PlayerToken holder):
                    AdvanceDribble(holder, gameSeconds);
                    pos = holder.Position + HoldOffset * (1f + 0.25f * Mathf.Sin(_dribblePhase));
                    scale *= 1f - 0.1f * Mathf.Abs(Mathf.Sin(_dribblePhase));
                    BallHolder = b.Holder;
                    break;
                case BallAct.Pass when b.Rattle && _tokens.ContainsKey(b.Receiver):
                {
                    // 팁인 전: 공이 림 위를 돌며 튀다가 뛰어오른 선수 손으로 들어간다
                    Vector2 rim = CourtLayout.Basket(b.Dir);
                    if (u < RattleShare)
                    {
                        float k = u / RattleShare;
                        float angle = k * Mathf.PI * 4f;
                        pos = rim + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * CourtLayout.RimRadius;
                        scale *= 1f + 0.4f * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f));
                    }
                    else
                    {
                        pos = Vector2.Lerp(rim, CatchPoint(b), (u - RattleShare) / (1f - RattleShare));
                        scale *= 1.3f;
                    }
                    break;
                }
                case BallAct.Pass when _tokens.ContainsKey(b.Receiver):
                {
                    // 일직선: 공을 놓은 자리에서 받는 선수가 도착할 자리로 (날아가는 중에 선수를 따라 휘지 않는다)
                    if (!ReferenceEquals(_passBeat, b))
                    {
                        _passBeat = b;
                        _passFrom = !b.Inbound && b.Holder != 0 && _tokens.TryGetValue(b.Holder, out PlayerToken passer) ? passer.Position + HoldOffset : b.From;
                        _passCatch = ReachableCatch(b);
                    }
                    pos = Vector2.Lerp(_passFrom, _passCatch, b.Inbound ? Mathf.Clamp01((u - InboundWait) / (1f - InboundWait)) : u);
                    scale *= 1f + 0.3f * Mathf.Sin(Mathf.PI * u);
                    break;
                }
                case BallAct.Shot when b.Blocker != 0 && _tokens.TryGetValue(b.Holder, out PlayerToken blocked):
                {
                    // 블록: 공은 골대를 향해 떠서 슈터와 골대 사이 막히는 자리까지 갔다가 옆으로 쳐 내진다 (막는 선수를 향해 날아가지 않는다)
                    Vector2 hand = (b.DefSpots.TryGetValue(b.Blocker, out Vector2 contact) ? contact : b.From) + HoldOffset;
                    float flight = ShotFlight(b, u, blocked, gameSeconds);
                    if (flight < BlockHit)
                    {
                        pos = Vector2.Lerp(blocked.Position + HoldOffset, hand, flight / BlockHit);
                        scale *= 1f + 0.3f * (flight / BlockHit);
                    }
                    else
                    {
                        float k = (flight - BlockHit) / (1f - BlockHit);
                        pos = Vector2.Lerp(hand, b.BlockTo, k);
                        scale *= 1f + 0.3f * (1f - k);
                    }
                    break;
                }
                case BallAct.Shot when _tokens.TryGetValue(b.Holder, out PlayerToken shooter):
                {
                    float flight = ShotFlight(b, u, shooter, gameSeconds);
                    pos = Vector2.Lerp(shooter.Position + HoldOffset, CourtLayout.Basket(b.Dir), flight);
                    scale *= 1f + 0.7f * Mathf.Sin(Mathf.PI * flight);
                    break;
                }
                default:
                    pos = b.From;
                    break;
            }

            // 대본상 공이 먼 곳에서 시작하면(데드볼 뒤 인바운드 등) 순간 이동하지 않고 그쪽으로 굴러간다
            Vector2 current = _ball.localPosition;
            if (!snap) pos = Vector2.MoveTowards(current, pos, (b.Ball == BallAct.Dead || b.Inbound ? LooseBallSpeed : BallFlightSpeed) * gameSeconds);
            _ball.localPosition = new Vector3(pos.x, pos.y, 0f);
            _ball.localScale = new Vector3(scale, scale, 1f);
            return pos;
        }
    }
}
