using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Replay;
using UnityEngine;

namespace Basketball.Unity.SpatialTrial
{
    public readonly struct PlayerPose
    {
        public PlayerPose(int id, Vector2 position)
        {
            Id = id;
            Position = position;
        }

        public int Id { get; }
        public Vector2 Position { get; }
    }

    public enum PlayCueKind
    {
        SwishNear,
        SwishFar,
        Rim,
        Dunk,
        Block,
        FreeThrowMade,
        FreeThrowMissed,
        Whistle,
        Buzzer,
        Cheer,
        BigCheer,
        Board,     // 뱅크샷 공이 백보드에 닿는다
    }

    // 시험 화면에서 찾아가 볼 장면
    public enum SceneKind
    {
        FastBreak,   // 속공 슛
        DoubleTeam,  // 공 가진 선수에게 수비 둘이 1초 넘게 붙음
        ChaseBlock,  // 뒤에서 따라와 블록
        FreeThrow,
        Crossover,   // 공을 모는 손이 바뀜
        ThreeSeconds, // 공격 3초 바이올레이션 (수비에 막힌 것 포함)
        NoCharge,     // 노 차지 존 안의 수비자 파울
        Dunk,         // 덩크 (앨리웁 제외)
        AlleyOop,     // 공중 패스를 받아 덩크
        Putback,      // 공격 리바운드 뒤 바로 슛
        StepBack,     // 한 걸음 뒤로 빠져 점퍼
        JumpBall,     // 1쿼터·연장 시작 점프볼
        Fadeaway,     // 뒤로 뛰며 쏘는 점퍼
        PaceChange,   // 느리게 끌다 치고 나가는 드리블
        LeadPass,     // 뛰어드는 동료 앞 빈 공간으로 찔러 넣는 패스
        Layup,        // 덩크가 아닌 골밑 슛: 달려가 골대 쪽으로 날며 올려 놓는다
        Rebound,      // 빗나간 슛이 림 가장자리에 맞고 튀어 리바운드
        NoLaneFreeThrow, // 테크니컬·플래그런트 자유투 (아무도 레인에 서지 않는다)
        Substitution, // 경기 중 교체 (기록석으로 걸어 나가고 들어온다)
        SideStep,     // 규칙 판 36: 옆으로 빠져 점퍼
        EuroStep,     // 판 36: 지그재그 레이업
        Spin,         // 판 36: 스핀 무브 돌파
        DropStep,     // 판 36: 포스트 드롭스텝
        Handoff,      // 판 36: 핸드오프
        Bank,         // 뱅크샷 (연출 시험)
        Turnaround,   // 판 36: 등지고 받아 돌며 쏘는 턴어라운드 점퍼
    }

    // 소리를 내는 시점 (프레임 번호 + 소수)
    public readonly struct PlayCue
    {
        public PlayCue(float at, PlayCueKind kind)
        {
            At = at;
            Kind = kind;
        }

        public float At { get; }
        public PlayCueKind Kind { get; }
    }

    // 신규 시뮬의 좌표 기록을 코트 위치로 푼다. 선수는 기록을 직선으로 잇기만 하고, 위치에 연출을 더하지 않는다 (점프는 제자리에서 뜨는 모양뿐).
    // 공: 가지고 있으면 그 선수 위치, 떠 있으면 림을 거쳐 떨어질 곳으로. 기록에는 슛의 비행 시간이 없어 이 경로만 화면용으로 그린다.
    // 코트는 경기 내내 고정이고 홈 팀이 오른쪽 골대를 공격한다 (시뮬에 전후반 공격 방향 교대가 없다)
    public sealed partial class SpatialPlayback
    {
        public const float SecondsPerFrame = 0.5f;
        public const float RimLegShare = 0.6f;   // 득점 프레임 사이에서 공이 림에 닿는 시점 (이후 다음 공격수에게)
        private const float BlockFlightFrames = 2f;  // 블록된 공이 떨어질 곳까지 가는 프레임 수
        private const int RegulationPeriods = 4;
        private const float TenthsPerFoot = 10f;
        public const float JumpHalfFrames = 0.8f;    // 점프가 꼭대기 앞뒤로 차지하는 프레임 (0.4초씩: 본 경기와 비슷한 길이)
        private const float BlockHitAt = 0.3f;       // 슛한 프레임에서 손에 맞는 시점
        private const float ReboundJumpAt = 0.2f;
        private const float WhistleAt = 0.1f;
        private const float FreeThrowGap = 0.5f;     // 자유투는 같은 프레임에 몰려 기록되어 소리 간격을 벌린다
        private const float ShotBallGrowth = 0.7f;   // 본 경기와 같다: 슛은 크게, 패스는 작게 커졌다 작아진다
        private const float PassBallGrowth = 0.3f;
        private const float DribbleShrink = 0.1f;
        // 기록에는 슛의 비행 시간이 없어 슛·자유투 프레임을 본 경기 길이만큼 늘여 재생한다 (본 경기: 슛 1.0초, 자유투 1.4초)
        public const float RimFrameSeconds = 0.8f;
        public const float MidFrameSeconds = 1.0f;
        public const float ThreeFrameSeconds = 1.2f;
        public const float FreeThrowFrameSeconds = 1.4f;
        public const float DunkFrameSeconds = 1.4f;   // 뛰어올라 내리꽂고 림에 잠시 매달린다
        public const float LobFrameSeconds = 1.2f;    // 앨리웁 패스는 높이 띄운다
        public const float DunkRimAt = 0.4f;          // 덩크 프레임에서 림에 꽂는 시점 (프레임 진행 비율). 그때까지 림 앞으로 달려들어 뛴다 (본 경기와 같다)
        public const float HangUntil = 0.85f;         // 그때까지 림에 매달린다
        public const float HangLift = 0.6f;           // 본 경기와 같다: 매달린 높이, 림에서 거리, 림 흔들림
        public const float HangReach = 1.2f;
        public const float RimShake = 0.35f;
        public const float DunkReach = 2.2f;          // 덩크하는 선수가 뛰어오르는 자리 (림에서 피트, 본 경기 2.5)
        private const float HangSettle = 0.1f;        // 꽂은 뒤 매달리는 자리(1.2ft)까지 당겨지는 시간 (프레임 비율)
        public const float LobReach = 2.2f;           // 앨리웁 공이 림 옆 어디까지 가나: 받는 선수가 거기로 와 공중에서 잡는다
        public const float LobArriveAt = 0.6f;        // 받는 선수는 로브 프레임의 이 시점까지 림 옆에 가 서서 공을 기다렸다 뛴다
        public const float LobDunkRimAt = 0.25f;      // 공중에서 받은 덩크는 바로 꽂는다
        public const float FadeRimAt = 0.7f;          // 그 프레임에서 공이 림에 닿는 시점
        // 점프슛·레이업: 들어가든 안 들어가든 같은 시점에 림에 닿고, 공이 날아가는 시간은 거리에 비례한다 (프레임 길이로 맞춘다)
        public const float ShotRimAt = 0.75f;
        public const float ShotFlightBaseSeconds = 0.25f;   // 골대 바로 앞에서 놓은 공
        public const float ShotFlightPerFoot = 0.015f;      // 1ft마다 더 (15ft 0.48초, 24ft 0.61초)
        public const float TipFrameSeconds = 2.2f;    // 점프볼 프레임: 센터 서클로 모여 공이 올라가고 받는 선수에게 떨어진다
        public const float TipGather = 0.3f;          // 그때까지 서클 자리로 모인다
        public const float TipToss = 0.45f;           // 공이 올라가는 시점
        public const float TipJumpAt = 0.55f;         // 두 선수가 뛰는 시점 (공의 꼭대기)
        public const float TipBreak = 0.65f;          // 그 뒤 기록된 자리로 흩어지고 공은 받는 선수에게
        public const float TipPassAt = 0.85f;         // 받은 선수가 같은 프레임에 패스했으면 이때 넘긴다
        public const float TipJumperGap = 1.5f;       // 뛰는 두 선수가 서클 중심에서 서는 거리 (본 경기와 같다)
        public const float TipCircleRadius = 7.5f;    // 나머지 여덟이 서는 서클 둘레 (서클 반지름 6ft 바로 밖)
        public const float FadeReleaseAt = 0.35f;     // 페이더어웨이: 뒤로 뛰어 이 시점에 공을 놓는다
        public const float FadeDrift = 2f;            // 뒤로 뜨는 거리 (피트)
        public const float LeadFrameSeconds = 1.0f;   // 리드 패스: 공이 빈 공간으로 날아가고, 뛰어 들어간 동료가 그 자리에 닿는 순간 함께 닿는다
        private const float LeadBallGrowth = 0.45f;
        private const float MinMoveFeet = 0.8f;       // 한 프레임에 이만큼은 움직여야 드리블을 진행 방향으로 한다 (제자리면 골대 쪽)
        private const int ClutchDs = 1200;           // 본 경기와 같다: 4쿼터·연장 남은 2분, 5점 차 이내
        private const int ClutchMargin = 5;

        private readonly GameResult _result;
        private readonly SpatialTrace _trace;
        private readonly Vector2[] _ball;
        private readonly int[] _rimSide;       // 프레임 i → i+1 사이 공이 림을 거치면 그 공격 팀, 아니면 -1
        private readonly int[] _home;
        private readonly int[] _away;
        private readonly int[] _period;
        private readonly int[] _clockDs;
        private readonly int[] _lineCount;
        private readonly bool[] _shotLeg;      // 프레임 i → i+1 사이 공이 슛으로 날아간다
        private readonly bool[] _passLeg;      // 프레임 i → i+1 사이 공이 패스로 날아간다
        private readonly bool[] _blockLeg;     // 프레임 i → i+1 사이 슛이 블록된다: 림 쪽으로 오르다 손에 맞고 튄다
        private readonly int[] _dunker;        // 프레임 i → i+1 사이 덩크: 넣는 선수 Id (없으면 0)
        private readonly bool[] _lobLeg;       // 프레임 i → i+1 사이 앨리웁 패스: 림 옆으로 높이 띄운다
        private readonly bool[] _fadeLeg;      // 프레임 i → i+1 사이 페이더어웨이: 슈터가 뒤로 뛰며 놓는다
        private readonly bool[] _leadLeg;      // 프레임 i → i+1 사이 리드 패스
        private readonly bool[] _tipLeg;       // 프레임 i → i+1 사이 점프볼
        private readonly int[] _shooter;       // 프레임 i → i+1 사이 슛을 쏜 선수 Id (없으면 0). 인바운드를 받자마자 쏘면 프레임 i에 공을 가진 선수와 다르다
        private readonly float[] _frameSeconds; // 프레임 i → i+1을 재생하는 데 걸리는 시간
        private readonly Vector2[] _forward;   // 프레임 i에서 공을 모는 선수의 진행 방향 (제자리면 골대 쪽)
        private readonly int[] _side;          // 프레임 i에서 공을 모는 손 (코트 y 방향 +1/-1, 안 몰면 지난 값)
        private readonly float[] _phase;       // 프레임 i 시작까지 쌓인 드리블 위상 (튀는 박자)
        private readonly bool[] _ftLeg;        // 프레임 i → i+1 사이 자유투 하나를 던진다
        private readonly bool[] _releaseLeg;   // 프레임 i → i+1 사이 공을 잡고 모았다가 뛰어 놓는 슛 (덩크·페이더어웨이·블록 제외)
        private readonly bool[] _standLeg;     // 그중 점프슛(중거리·3점): 슈터는 공이 림에 닿을 때까지 제자리에 선다
        public const float ShotReleaseAt = 0.25f;   // 슛 프레임에서 공을 놓는 시점: 받자마자 공중에서 쏘지 않고 모았다가 뛴다
        // 레이업 (덩크가 아닌 골밑 슛): 달려가 도약 자리에서 뛰어 골대 쪽으로 날며 꼭대기에서 공을 높이 올려 놓는다 (공이 림에 닿는 시점은 ShotRimAt 그대로)
        public const float LayupFrameSeconds = 1.2f;
        public const float LayupTakeoffAt = 0.3f;   // 그때까지 도약 자리로 달려간다
        public const float LayupReleaseAt = 0.45f;  // 점프 꼭대기에서 놓는다
        public const float LayupLandAt = 0.7f;      // 골대 앞에 내려선다
        public const float LayupTakeoffMinFeet = 3.5f, LayupTakeoffMaxFeet = 8f;   // 도약 자리: 점프력 40 이하 3.5ft ~ 90 이상 8ft (높이 뛰는 선수는 멀리서 날아든다)
        private const int LayupJumpLow = 40, LayupJumpHigh = 90;
        private const float LayupPastRimFeet = 1f;     // 날아서 내려서는 자리: 림을 지나 골대 밑
        // 도약 자리의 림까지 거리
        public float LayupTakeoffDistance(int playerId, float startDist)
        {
            // 멀면 점프력만큼 떨어진 자리까지 달려가 뛴다. 이미 그보다 가까우면 받은 자리에서 멈추지 않고 같은 걸음으로 골대 밑까지 가는 길의 도약 시점 자리
            float reach = LayupTakeoffFeet(playerId);
            if (startDist > reach) return reach;
            return startDist - (startDist + LayupPastRimFeet) * (LayupTakeoffAt / LayupLandAt);
        }
        private const float LayupCarryGrowth = 0.3f;   // 들고 뛰어오르는 동안 공도 함께 뜬다
        private const float LayupBallGrowth = 1.0f;    // 놓은 공이 덩크·점프슛보다 높이 떴다가 림으로 (슛 0.7)
        private readonly bool[] _layupLeg;            // 프레임 i → i+1 사이 레이업
        private readonly int[] _shotTeam;             // 그 슛을 쏜 팀
        private readonly Dictionary<int, float> _layupReach = new Dictionary<int, float>();

        // 그 슛 프레임에서 공을 놓는 시점 (레이업은 점프 꼭대기)
        public float ReleaseAt(int f)
        {
            f = Mathf.Clamp(f, 0, LastFrame);
            if (_layupLeg[f]) return LayupReleaseAt;
            if (_hookLeg[f]) return HookReleaseAt;
            if (_dropLeg[f]) return DropReleaseAt;
            if (_turnLeg[f]) return TurnReleaseAt;
            return _floaterLeg[f] ? FloaterReleaseAt : ShotReleaseAt;
        }

        public bool IsLayup(int f) => f >= 0 && f <= LastFrame && _layupLeg[f];

        // 도약 자리까지 거리 (피트): 점프력에 비례
        public float LayupTakeoffFeet(int playerId)
        {
            if (_layupReach.TryGetValue(playerId, out float cached)) return cached;
            Player p = HomeTeam.Roster.Concat(AwayTeam.Roster).FirstOrDefault(r => r.Id == playerId);
            float jump = p == null ? LayupJumpLow : p.Ratings[RatingId.Jump];
            float reach = Mathf.Lerp(LayupTakeoffMinFeet, LayupTakeoffMaxFeet, Mathf.InverseLerp(LayupJumpLow, LayupJumpHigh, jump));
            _layupReach[playerId] = reach;
            return reach;
        }

        // 레이업 슈터: 도약 자리(멀면 달려가고, 이미 가까우면 그 자리)에서 골대 쪽으로 날아 림 앞에 내려선 뒤 기록된 자리로
        private Vector2 LayupPose(int id, int from, float t, Vector2 start, Vector2 end)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));   // 공격권이 같은 프레임 사이에 바뀐 슛(스틸 뒤 바로 레이업 등)도 슈터 팀 골대로
            Vector2 away = start - rim;
            float dist = away.magnitude;
            Vector2 dir = dist > 0.01f ? away / dist : Vector2.right;
            Vector2 finish = rim - dir * LayupPastRimFeet;   // 골대 밑을 살짝 지나 내려선다
            // 드리블하며 들어오던 걸음을 끊지 않는다: 가까이서 받았으면 받은 자리부터 내려설 자리까지 한 걸음 속도로 (그 사이 뛰어오른다)
            if (dist <= LayupTakeoffFeet(id))
            {
                if (t < LayupLandAt) return Vector2.Lerp(start, finish, t / LayupLandAt);
                return Vector2.Lerp(finish, end, (t - LayupLandAt) / (1f - LayupLandAt));
            }
            // 멀리서 받았으면 도약 자리까지 달려가(감속 없이) 그 자리에서 골대 쪽으로 날아든다
            Vector2 takeoff = rim + dir * LayupTakeoffDistance(id, dist);
            if (t < LayupTakeoffAt) return Vector2.Lerp(start, takeoff, t / LayupTakeoffAt);
            if (t < LayupLandAt) return Vector2.Lerp(takeoff, finish, (t - LayupTakeoffAt) / (LayupLandAt - LayupTakeoffAt));
            return Vector2.Lerp(finish, end, (t - LayupLandAt) / (1f - LayupLandAt));
        }
        private const float ShotRise = 0.2f;        // 그 앞 이만큼 동안 뛰어오른다 (앞 프레임에서 미리 뜨지 않게)
        private const float ShotFall = 0.4f;
        private readonly int[] _eventLeg;      // 이벤트 e가 일어나는 프레임 사이 (그 앞 프레임 번호)
        private readonly float[] _eventAt;     // 이벤트 e가 화면에서 일어나는 재생 위치 (프레임 번호 + 소수): 슛은 공이 림에 닿을 때, 파울은 휘슬
        private readonly List<string> _lines = new List<string>();
        private readonly List<PlayCue> _cues = new List<PlayCue>();
        private readonly Dictionary<int, List<Vector4>> _jumps = new Dictionary<int, List<Vector4>>();   // 선수마다 점프 (꼭대기, 오르는 폭, 내려오는 폭 프레임 단위, 높이 0~1)
        private readonly Vector2[] _rimEdge;     // 프레임 i → i+1 빗나간 슛·자유투가 맞는 림 가장자리 (떨어질 곳 쪽)
        private readonly bool[] _hasRimEdge;
        private readonly bool[] _missToHand;     // 프레임 i → i+1 빗나간 슛·자유투를 다음 프레임에 바로 잡는다 (떠 있는 프레임 없음)
        private readonly bool[] _deadAfterFt;    // 프레임 i → i+1 레인 없는 마지막 자유투: 공은 죽은 공 (리바운드 없이 골대 밑에 떨어지고, 인바운드할 선수에게 건네진다)
        private readonly int[] _caromStart;      // 림에 맞고 튄 공의 묶음: 프레임 i가 속한 묶음의 첫 프레임, 끝(공을 잡는 프레임). 아니면 끝이 0
        private readonly int[] _caromEnd;
        private readonly Dictionary<int, Dictionary<int, Vector2>> _standSpots = new Dictionary<int, Dictionary<int, Vector2>>();   // 레인 없는 자유투 프레임 → 선수 → 서 있는 자리

        public SpatialPlayback(GameResult result, Team home, Team away)
        {
            _result = result;
            _trace = result.Trace ?? throw new System.ArgumentException("the game has no recorded positions", nameof(result));
            if (_trace.FrameCount == 0) throw new System.ArgumentException("the game has no frames", nameof(result));
            HomeTeam = home;
            AwayTeam = away;

            int n = _trace.FrameCount;
            _ball = new Vector2[n];
            _rimSide = new int[n];
            _home = new int[n];
            _away = new int[n];
            _period = new int[n];
            _clockDs = new int[n];
            _lineCount = new int[n];
            _shotLeg = new bool[n];
            _passLeg = new bool[n];
            _blockLeg = new bool[n];
            _dunker = new int[n];
            _lobLeg = new bool[n];
            _fadeLeg = new bool[n];
            _leadLeg = new bool[n];
            _tipLeg = new bool[n];
            _shooter = new int[n];
            _forward = new Vector2[n];
            _frameSeconds = new float[n];
            _side = new int[n];
            _phase = new float[n];
            _ftLeg = new bool[n];
            _releaseLeg = new bool[n];
            _standLeg = new bool[n];
            _layupLeg = new bool[n];
            _hookLeg = new bool[n];
            _floaterLeg = new bool[n];
            AllocSkillMoves(n);
            _shotTeam = new int[n];
            _rimEdge = new Vector2[n];
            _hasRimEdge = new bool[n];
            _missToHand = new bool[n];
            _deadAfterFt = new bool[n];
            _caromStart = new int[n];
            _caromRunOfShot = new int[n];
            _caromEnd = new int[n];
            _eventLeg = new int[result.Events.Count];
            _eventAt = new float[result.Events.Count];
            for (int f = 0; f < n; f++) _frameSeconds[f] = SecondsPerFrame;
            BuildThreeSpots();
            BuildBallPath();
            BuildScoreAndFeed();
            BuildClock();
            BuildCues();
            BuildFreeThrowStands();
            BuildDribble();
            BuildPaint();
            BuildDeadBallTails();
        }

        // 프레임 f → f+1을 재생하는 데 걸리는 실제 시간 (슛·자유투·점프볼 프레임은 길다). 뒷부분을 늘린 프레임(DeadBallTail)은 그 앞부분의 빠르기다
        public float FrameSeconds(int frame) => _frameSeconds[Mathf.Clamp(frame, 0, LastFrame)];

        // 커서 from에서 to까지 재생하는 데 걸리는 실제 시간 (1배속)
        public float PlaySeconds(float from, float to)
        {
            float seconds = 0f;
            for (float at = from; at < to;)
            {
                int frame = Mathf.FloorToInt(at);
                float end = Mathf.Min(frame + 1f, to);
                seconds += SecondsIn(frame, at - frame, end - frame);
                at = end;
            }
            return seconds;
        }

        // ── 공이 죽은 장면을 천천히: 교체·턴오버·일반 파울·자유투 대형·슈팅 파울 뒤 레인으로 가는 걸음 ──
        // 기록은 0.5초 한 틱 만에 다음 대형으로 넘어가서, 그대로 재생하면 선수가 초속 60~120ft로 미끄러진다.
        // 그런 프레임 사이는 뒷부분(슛이면 공이 림에 닿은 뒤, 아니면 처음부터)을 늘려 선수가 ResetSpeed를 넘지 않게 한다.
        // 앞부분(슛 비행 등)의 빠르기와 기록·이벤트 자리는 그대로다
        public const float ResetSpeed = 28f;        // 멈춘 공에서 자리 잡는 빠르기 (ft/s). 18이면 자유투·교체가 늘어져 보였다 (순간 이동처럼 보이지 않을 만큼만)
        public const float MaxTailSeconds = 1.5f;   // 한 프레임 사이를 이보다 길게 늘리지 않는다 (자유투 대형 원래 1초와 비슷하게)
        private float[] _tailFrom;                  // 이 비율부터 뒷부분 (1 = 늘리지 않음)
        private float[] _tailSeconds;               // 뒷부분을 재생하는 시간

        public float TailFrom(int f) => _tailFrom[Mathf.Clamp(f, 0, LastFrame)];
        public float TailSeconds(int f) => _tailSeconds[Mathf.Clamp(f, 0, LastFrame)];

        // 프레임 사이 f에서 비율 t0 → t1을 재생하는 시간
        public float SecondsIn(int f, float t0, float t1)
        {
            f = Mathf.Clamp(f, 0, LastFrame);
            float a = _tailFrom[f], head = _frameSeconds[f];
            float tailRate = a < 1f ? _tailSeconds[f] / (1f - a) : head;
            return (Mathf.Min(t1, a) - Mathf.Min(t0, a)) * head + (Mathf.Max(t1, a) - Mathf.Max(t0, a)) * tailRate;
        }

        // 프레임 사이 f의 비율 t0에서 seconds만큼 재생한 뒤의 비율 (1을 넘지 않는다)
        public float FractionAfter(int f, float t0, float seconds)
        {
            f = Mathf.Clamp(f, 0, LastFrame);
            float a = _tailFrom[f], head = _frameSeconds[f];
            if (t0 < a)
            {
                float need = (a - t0) * head;
                if (seconds < need) return t0 + seconds / head;
                seconds -= need;
                t0 = a;
            }
            float tailRate = a < 1f ? _tailSeconds[f] / (1f - a) : head;
            return Mathf.Min(1f, t0 + seconds / tailRate);
        }

        // 커서를 실제 시간 seconds만큼 (1배속) 나아간 자리 (마지막 프레임을 넘지 않는다)
        public float AdvanceCursor(float cursor, float seconds)
        {
            for (int guard = 0; seconds > 0f && cursor < LastFrame && guard < 100000; guard++)
            {
                int f = Mathf.FloorToInt(cursor);
                float t = cursor - f, need = SecondsIn(f, t, 1f);
                if (seconds < need) return f + FractionAfter(f, t, seconds);
                seconds -= need;
                cursor = f + 1;
            }
            return Mathf.Min(cursor, LastFrame);
        }

        private void BuildDeadBallTails()
        {
            int n = FrameCount;
            _tailFrom = new float[n];
            _tailSeconds = new float[n];
            var legEvents = new List<GameEvent>[n];
            for (int e = 0; e < _eventLeg.Length; e++) (legEvents[_eventLeg[e]] ??= new List<GameEvent>()).Add(_result.Events[e]);
            for (int f = 0; f < n; f++)
            {
                _tailFrom[f] = 1f;
                if (f >= LastFrame || CrossesPeriod(f) || HasTimeout(f) || _tipLeg[f]) continue;   // 쿼터 사이·작전 타임은 재생 화면이 따로 그린다
                if (!DeadBallTail(f, legEvents[f], out float from, out float feet)) continue;
                float now = (1f - from) * _frameSeconds[f];
                // 레인 없는 자유투 뒤 죽은 공: 3점 선 밖에서 인바운드 자리로 걸어간다 (전력으로 달려들지 않게 더 느리고 길게)
                float need = _deadAfterFt[f] ? Mathf.Min(feet / DeadWalkSpeed, DeadMaxTailSeconds) : Mathf.Min(feet / ResetSpeed, MaxTailSeconds);
                if (need <= now) continue;
                _tailFrom[f] = from;
                _tailSeconds[f] = need;
            }
        }

        // 프레임 사이 f가 공이 죽은 장면인가, 늘릴 구간의 시작(from)과 그 구간에 선수가 걷는 가장 먼 거리(feet)
        private bool DeadBallTail(int f, List<GameEvent> events, out float from, out float feet)
        {
            from = 0f;
            feet = 0f;
            if (_deadAfterFt[f])
            {
                // 레인 없는 마지막 자유투 뒤: 공이 림에 닿은 뒤부터, 3점 선 밖 자리(슈터는 자유투 라인)에서 인바운드 자리까지 걷는다
                from = RimAt(f);
                for (int side = 0; side < 2; side++)
                {
                    for (int slot = 0; slot < 5; slot++)
                    {
                        int id = _trace.PlayerId(f + 1, side, slot);
                        int was = SlotOf(f, side, id);
                        // 이때 교체로 들어오는 선수도 기록석에서 걸어 들어온다 (그 거리도 늘릴 길이에 넣는다: 뛰어 들어오지 않게)
                        Vector2 start = was < 0 ? ScorersTable : StandSpot(f, id, out Vector2 stand) ? stand : PlayerAt(f, side, was);
                        feet = Mathf.Max(feet, Vector2.Distance(start, PlayerAt(f + 1, side, slot)));
                    }
                }
                return feet > 0f;
            }
            bool sub = events != null && events.Any(e => e.Type == GameEventType.Substitution);
            bool shootingFoul = _shotLeg[f] && !_ftLeg[f] && _ftLeg[f + 1];   // 슛하다 파울: 공이 림에 닿은 뒤 레인으로 선다
            bool dead = !_shotLeg[f] && events != null && (sub || _ftLeg[f + 1]
                || events.Any(e => e.Type == GameEventType.Foul)
                || (events.Any(e => e.Type == GameEventType.Turnover) && !events.Any(e => e.Type == GameEventType.Steal)));
            if (!shootingFoul && !sub && !dead) return false;
            if (_shotLeg[f]) from = shootingFoul ? RimAt(f) : SubWalkStart(f);
            bool everyone = shootingFoul || dead;   // 슛 프레임의 교체는 교체 걸음만 본다
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = _trace.PlayerId(f + 1, side, slot);
                    Vector2 end = PlayerAt(f + 1, side, slot);
                    int was = SlotOf(f, side, id);
                    if (was < 0)
                    {
                        Vector2 spot = StandSpot(f + 1, id, out Vector2 stand) ? stand : end;
                        feet = Mathf.Max(feet, Vector2.Distance(ScorersTable, spot));
                    }
                    else if (everyone && id != ShooterOf(f))
                    {
                        feet = Mathf.Max(feet, Vector2.Distance(PlayerAt(f, side, was), end));
                    }
                    int left = _trace.PlayerId(f, side, slot);
                    if (left != 0 && SlotOf(f + 1, side, left) < 0) feet = Mathf.Max(feet, Vector2.Distance(PlayerAt(f, side, slot), ScorersTable));
                }
            }
            return feet > 0f;
        }

        public const int SceneLeadFrames = 5;   // 장면 2.5초 전부터 보여준다
        private const int DoubleRangeTenths = 70;   // 시뮬의 SpatialTuning.DoubleRange와 같다 (7ft, 시뮬 내부 상수라 여기 적는다)

        // after 다음 프레임부터 kind 장면을 찾아 그 2.5초 전 프레임을 돌려준다. 없으면 -1
        public int FindScene(SceneKind kind, int after)
        {
            for (int f = Mathf.Max(after + 1, 1); f <= LastFrame; f++)
            {
                if (!IsScene(kind, f)) continue;
                int start = Mathf.Max(0, f - 1 - SceneLeadFrames);
                if (start > after) return start;
            }
            return -1;
        }

        // 프레임 f-1 → f 사이(이벤트) 또는 프레임 f(좌표)에 장면이 있나
        private bool IsScene(SceneKind kind, int f)
        {
            switch (kind)
            {
                case SceneKind.FastBreak: return EventsBefore(f).Any(e => e.Type == GameEventType.Shot && e.FastBreak);
                case SceneKind.ChaseBlock: return EventsBefore(f).Any(e => e.Type == GameEventType.Block && e.Style == PlayStyle.ChaseBlock);
                case SceneKind.FreeThrow: return EventsBefore(f).Any(e => e.Type == GameEventType.FreeThrow);
                case SceneKind.Crossover: return _trace.HandlerMove(f) == SpatialTrace.MoveCross;   // 페이크 돌파에서 꺾는 틱
                case SceneKind.ThreeSeconds: return EventsBefore(f).Any(e => e.Type == GameEventType.Turnover && (e.Style == PlayStyle.ThreeSeconds || e.Style == PlayStyle.ThreeSecondsJammed));
                case SceneKind.NoCharge: return EventsBefore(f).Any(e => e.Type == GameEventType.Foul && e.Style == PlayStyle.NoCharge);
                case SceneKind.Dunk: return EventsBefore(f).Any(e => e.Type == GameEventType.Shot && e.Dunk && e.Made && e.Style != PlayStyle.AlleyOop);
                case SceneKind.AlleyOop: return EventsBefore(f).Any(e => e.Type == GameEventType.Shot && e.Style == PlayStyle.AlleyOop);
                case SceneKind.Putback: return IsPutback(f);
                case SceneKind.StepBack: return _trace.HandlerMove(f) == SpatialTrace.MoveStepBack;
                case SceneKind.JumpBall: return f >= 1 && _tipLeg[f - 1];
                case SceneKind.Fadeaway: return EventsBefore(f).Any(e => e.Type == GameEventType.Shot && e.Style == PlayStyle.Fadeaway);
                case SceneKind.PaceChange: return _trace.HandlerMove(f) == SpatialTrace.MoveBurst;   // 끌다 치고 나가는 틱
                case SceneKind.LeadPass: return EventsBefore(f).Any(e => e.Type == GameEventType.Pass && e.Style == PlayStyle.LeadPass);
                case SceneKind.Layup: return f >= 1 && _layupLeg[f - 1];
                case SceneKind.Rebound: return f >= 1 && _caromRunOfShot[f - 1] > 0;
                case SceneKind.NoLaneFreeThrow: return f >= 1 && _noLaneFt.Contains(f - 1);
                case SceneKind.SideStep: return _trace.HandlerMove(f) == SpatialTrace.MoveSideStep && SideStepShotAfter(f);   // 옆으로 뛰고 바로 쏜 것
                case SceneKind.EuroStep: return f >= 1 && _euroLeg[f - 1];
                case SceneKind.Spin: return f >= 1 && IsSpin(f - 1);
                case SceneKind.DropStep: return f >= 1 && _dropLeg[f - 1];
                case SceneKind.Handoff: return f >= 1 && _handoffLeg[f - 1];
                case SceneKind.Bank: return f >= 1 && _bankLeg[f - 1];
                case SceneKind.Turnaround: return f >= 1 && _turnLeg[f - 1];
                case SceneKind.Substitution: return f >= 1 && EventsBefore(f).Any(e => e.Type == GameEventType.Substitution) && !CrossesPeriod(f - 1) && !HasTimeout(f - 1);
                default: return IsTrapped(f) && !IsTrapped(f - 1);
            }
        }

        // 풋백: 공격 리바운드를 잡은 선수가 바로 그 프레임에 쏜다
        private bool IsPutback(int f)
        {
            int start = f == 0 ? 0 : _trace.EventCount(f - 1);
            for (int e = start; e < _trace.EventCount(f); e++)
            {
                GameEvent shot = _result.Events[e];
                if (shot.Type != GameEventType.Shot || e <= start) continue;   // 리바운드도 같은 프레임이어야 "바로" 쏜 것이다
                GameEvent before = _result.Events[e - 1];
                if (before.Type == GameEventType.Rebound && before.Offensive && before.PlayerId == shot.PlayerId) return true;
            }
            return false;
        }

        // 트랩을 간 수비가 공 가진 선수 5ft 안에 붙어 있다 (기록된 트랩만 센다: 페인트에서 스치는 도움 수비는 아니다)
        private bool IsTrapped(int f)
        {
            if (f < 0 || _trace.BallHolderId(f) == 0 || _trace.TrapSlot(f) < 0) return false;
            int def = 1 - _trace.OffenseSide(f), s = _trace.TrapSlot(f);
            int dx = _trace.X(f, def, s) - _trace.BallX(f), dy = _trace.Y(f, def, s) - _trace.BallY(f);
            return dx * dx + dy * dy <= DoubleRangeTenths * DoubleRangeTenths;
        }

        // 지금 공을 모는 선수의 자리 (없으면 공 자리)
        public Vector2 PlayersAtHolder(float cursor)
        {
            Locate(cursor, out int from, out int to, out float t);
            int holder = _trace.BallHolderId(from);
            int off = _trace.OffenseSide(from);
            int slot = SlotOf(from, off, holder), next = SlotOf(to, off, holder);
            if (holder == 0 || slot < 0 || next < 0) return BallAt(cursor);
            return Vector2.Lerp(PlayerAt(from, off, slot), PlayerAt(to, off, next), t);
        }

        public IReadOnlyList<PlayCue> Cues => _cues;

        public Team HomeTeam { get; }
        public Team AwayTeam { get; }
        public GameResult Result => _result;
        public int FrameCount => _trace.FrameCount;
        public int LastFrame => FrameCount - 1;

        public int HomeScore(int frame) => _home[frame];
        public int AwayScore(int frame) => _away[frame];
        public int Period(int frame) => _period[frame];
        public int ClockDs(int frame) => _clockDs[frame];
        public int OffenseSide(int frame) => _trace.OffenseSide(frame);

        public static string PeriodLabel(int period) => period <= RegulationPeriods ? $"{period}쿼터" : $"연장 {period - RegulationPeriods}";

        // 공격 팀 기준 기록 좌표(골대 원점, 0.1피트) → 고정 코트 좌표 (피트). 공격 팀이 바뀌면 180도 돌아간다
        public static Vector2 World(int offenseSide, int x, int y)
        {
            var attack = new Vector2(CourtLayout.BasketX - y / TenthsPerFoot, x / TenthsPerFoot);
            return offenseSide == GameResult.HomeSide ? attack : -attack;
        }

        public Vector2 PlayerAt(int frame, int side, int slot)
        {
            Vector2 at = RawPlayerAt(frame, side, slot);
            return _threeSpot.TryGetValue(frame, out (int Id, Vector2 Shift) three) && three.Id == _trace.PlayerId(frame, side, slot) ? at + three.Shift : at;
        }

        private Vector2 RawPlayerAt(int frame, int side, int slot) => World(_trace.OffenseSide(frame), _trace.X(frame, side, slot), _trace.Y(frame, side, slot));

        // 3점 슛을 쏘는 프레임: 슈터(와 든 공)를 화면에서 선 밖으로 옮기는 만큼. 판정은 시뮬 좌표 그대로다
        private readonly Dictionary<int, (int Id, Vector2 Shift)> _threeSpot = new Dictionary<int, (int, Vector2)>();

        private void BuildThreeSpots()
        {
            for (int f = 1; f < FrameCount; f++)
            {
                int from = f - 1;
                foreach (GameEvent e in EventsBefore(f))
                {
                    if (e.Type != GameEventType.Shot || e.Shot != ShotKind.Three) continue;
                    int slot = SlotOf(from, e.Team, e.PlayerId);
                    if (slot < 0) continue;
                    Vector2 at = RawPlayerAt(from, e.Team, slot);
                    Vector2 outside = CourtLayout.OutsideThree(at, DirectionOf(_trace.OffenseSide(from)));
                    if (outside != at) _threeSpot[from] = (e.PlayerId, outside - at);
                }
            }
        }

        private Vector2 ThreeShift(int frame) =>
            _threeSpot.TryGetValue(frame, out (int Id, Vector2 Shift) three) && three.Id == _trace.BallHolderId(frame) ? three.Shift : Vector2.zero;

        // cursor = 프레임 번호 + 소수. 다음 프레임의 코트 위 10명을 직선으로 잇는다. 이전 프레임에 없던 선수(교체)는 그 자리에 바로 나타난다.
        // 연출이 있는 프레임(점프볼·덩크·앨리웁·페이더어웨이)에서는 그 선수만 연출 경로를 간다
        public void PlayersAt(float cursor, List<PlayerPose> into)
        {
            into.Clear();
            Locate(cursor, out int from, out int to, out float t);
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = _trace.PlayerId(to, side, slot);
                    Vector2 end = PlayerAt(to, side, slot);
                    int was = SlotOf(from, side, id);
                    if (was < 0 && from != to)
                    {
                        // 교체로 들어온 선수는 기록석(하프라인 사이드라인 밖)에서 걸어 들어온다. 슛·자유투가 떠 있으면 림에 닿은 뒤에
                        // (작전 타임·쿼터 사이 교체는 재생 화면이 벤치 걸음으로 따로 그린다)
                        Vector2 spot = StandSpot(to, id, out Vector2 stand) ? stand : end;
                        float go = SubWalkStart(from);
                        into.Add(new PlayerPose(id, t <= go ? ScorersTable : Vector2.Lerp(ScorersTable, spot, Mathf.SmoothStep(0f, 1f, (t - go) / (1f - go)))));
                        continue;
                    }
                    Vector2 start = was < 0 ? end : PlayerAt(from, side, was);
                    into.Add(new PlayerPose(id, PoseAt(id, side, slot, from, to, t, start, end)));
                }
                // 교체로 나가는 선수는 사라지지 않고 기록석으로 걸어 나간다 (슛·자유투가 떠 있는 동안은 그 장면 그대로, 림에 닿은 뒤에)
                if (from == to) continue;
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = _trace.PlayerId(from, side, slot);
                    if (id == 0 || SlotOf(to, side, id) >= 0) continue;
                    Vector2 at = PlayerAt(from, side, slot);
                    float go = SubWalkStart(from);
                    Vector2 stay = PoseAt(id, side, slot, from, to, Mathf.Min(t, go), at, at);
                    into.Add(new PlayerPose(id, t <= go ? stay : Vector2.Lerp(stay, ScorersTable, Mathf.SmoothStep(0f, 1f, (t - go) / (1f - go)))));
                }
            }
        }

        // 교체 걸음을 시작하는 시점: 슛·자유투가 있는 프레임 사이는 공이 림에 닿은 뒤, 아니면 바로
        private float SubWalkStart(int from) => _shotLeg[from] ? Mathf.Min(RimAt(from), 0.9f) : 0f;

        // 교체하는 선수가 오가는 기록석 자리: 하프라인, 아래 사이드라인 바로 밖
        public static readonly Vector2 ScorersTable = new Vector2(0f, -(CourtLayout.HalfWidth + 1.5f));

        // 판 36: 유로스텝 길목 수비는 첫 걸음을 따라 붙는다 (경로 위에 더한다)
        private Vector2 PoseAt(int id, int side, int slot, int from, int to, float t, Vector2 start, Vector2 end, bool read = true) =>
            PoseCore(id, side, slot, from, to, t, start, end, read) + EuroDefenderShift(id, from, t) + TurnDefenderShift(id, from, t);

        private Vector2 PoseCore(int id, int side, int slot, int from, int to, float t, Vector2 start, Vector2 end, bool read)
        {
            if (read && ReadPose(id, from, t, end, out Vector2 reading)) return reading;
            if (_tipLeg[from]) return TipPose(id, side, slot, from, to, t, start, end);
            if (StandPose(id, side, from, to, t, start, end, out Vector2 stand)) return stand;
            if (_dunker[from] == id) return DunkPose(from, to, t, start, end);
            if (_lobLeg[from] && id == _trace.BallHolderId(to)) return Vector2.Lerp(start, LobPoint(from), Mathf.Clamp01(t / LobArriveAt));   // 받는 선수는 림 옆에 먼저 가 서서 뛰어 공중에서 잡는다
            if (_fadeLeg[from] && id == ShooterOf(from)) return FadePose(from, t, start, end);
            if (_layupLeg[from] && id == ShooterOf(from)) return LayupPose(id, from, t, start, end) + (_euroLeg[from] ? EuroOffset(from, t) : Vector2.zero);
            if (_dropLeg[from] && id == ShooterOf(from)) return DropPose(from, t, start, end);
            if (_floaterLeg[from] && id == ShooterOf(from)) return FloaterPose(from, t, start, end);
            if (_turnLeg[from] && id == ShooterOf(from)) return TurnPose(from, t, start, end);   // 판 36 턴어라운드
            if (_standLeg[from] && id == ShooterOf(from))
            {
                // 점프슛: 제자리에서 뛰어 쏘고, 공이 림에 닿은 뒤에 다음 자리로 간다
                float rimAt = RimAt(from);
                return t < rimAt ? start : Vector2.Lerp(start, end, (t - rimAt) / (1f - rimAt));
            }
            if (WaitsForRim(from) && id != ShooterOf(from)) return RimWaitPose(id, side, from, t, start, end);
            if (id == _trace.BallHolderId(from) && IsSpin(from)) return Vector2.Lerp(start, end, t) + SpinOffset(from, to, t);   // 판 36 스핀 무브
            if (id == _trace.BallHolderId(from) && IsHop(from)) return Vector2.Lerp(start, end, SideHopShare(t));   // 스텝백·사이드스텝: 모았다 짧게 뛴다
            if (id == _trace.BallHolderId(from) && _euroLeadLeg[from]) return Vector2.Lerp(start, end, t) + EuroLeadOffset(from, t);   // 판 36 유로스텝 첫 걸음
            return Vector2.Lerp(start, end, t);
        }

        public const float BoxOutStep = 2.5f;   // 슛이 떠 있는 동안 림 가까운 선수가 림 쪽으로 몸을 넣는 거리 (피트)
        private const float LaneReach = 16f;    // 림에서 이 안에 선 선수만 몸을 넣는다
        private const float MinRimGap = 4f;     // 림 바로 밑까지는 들어가지 않는다
        private const float DriftShare = 0.5f, DriftMax = 4f;   // 먼 선수: 앞 프레임에 가던 방향으로 그 절반만큼 (최대 4ft) 더 간다

        // 연속 자유투의 마지막 하나
        public bool IsFreeThrowLeg(int f) => f >= 0 && f <= LastFrame && _ftLeg[f];
        public bool IsLastFreeThrowLeg(int from) => _ftLeg[from] && (from >= LastFrame || !_ftLeg[from + 1]);

        // 이 프레임 동안 다른 선수들이 슛 결과를 기다리는가: 보통 슛(블록 제외)과 연속 자유투의 마지막 하나
        public bool WaitsForRim(int from) => _ftLeg[from] ? IsLastFreeThrowLeg(from) : _shotLeg[from] && !_blockLeg[from] && !_tipLeg[from];

        // 슛이 떠 있는 동안은 아무도 결과를 모른다: 림 가까운 선수는 공을 놓으면 림 쪽으로 몸을 넣어 자리를 다투고,
        // 먼 선수는 가던 방향으로 조금 더 간다. 공이 림에 닿은 뒤에야 들어갔으면 공격·수비 대형으로, 안 들어갔으면 리바운드 다툼으로 간다
        private Vector2 RimWaitPose(int id, int side, int from, float t, Vector2 start, Vector2 end)
        {
            float rimAt = RimAt(from), releaseAt = Mathf.Min(ReleaseAt(from), rimAt * 0.5f);
            Vector2 rim = CourtLayout.Basket(DirectionOf(_rimSide[from] >= 0 ? _rimSide[from] : _trace.OffenseSide(from)));
            float dist = (start - rim).magnitude;
            bool near = dist <= LaneReach;
            Vector2 wait = near ? start + (rim - start).normalized * Mathf.Min(BoxOutStep, Mathf.Max(0f, dist - MinRimGap)) : DriftSpot(id, side, from, start);
            if (t >= rimAt) return Vector2.Lerp(wait, end, (t - rimAt) / (1f - rimAt));
            if (!near) return Vector2.Lerp(start, wait, t / rimAt);
            if (t <= releaseAt) return start;
            return Vector2.Lerp(start, wait, Mathf.SmoothStep(0f, 1f, (t - releaseAt) / (rimAt - releaseAt)));
        }

        // 앞 프레임에서 가던 방향으로 조금 더 간 자리 (자유투처럼 서 있었으면 그 자리)
        private Vector2 DriftSpot(int id, int side, int from, Vector2 start)
        {
            if (from == 0 || _ftLeg[from]) return start;
            int was = SlotOf(from - 1, side, id);
            if (was < 0) return start;
            return start + Vector2.ClampMagnitude((start - PlayerAt(from - 1, side, was)) * DriftShare, DriftMax);
        }

        // 점프볼: 모두 센터 서클로 모였다가(기록된 자리에서 걸어와), 뛰는 두 선수는 가운데 서고, 공이 오르면 기록된 자리로 흩어진다
        private Vector2 TipPose(int id, int side, int slot, int from, int to, float t, Vector2 start, Vector2 end)
        {
            Vector2 spot = TipSpot(id, side, slot, to);
            if (t < TipGather) return Vector2.Lerp(start, spot, t / TipGather);
            if (t < TipBreak) return spot;
            return Vector2.Lerp(spot, end, (t - TipBreak) / (1f - TipBreak));
        }

        // 서클 자리: 뛰는 선수는 중심에서 1.5ft 제 진영 쪽, 나머지 여덟은 서클 둘레(7.5ft)에 양 팀이 번갈아 선다 (실제 점프볼 배치)
        private Vector2 TipSpot(int id, int side, int slot, int frame)
        {
            int dir = DirectionOf(side);
            if (id == TipJumper(frame, side)) return new Vector2(-dir * TipJumperGap, 0f);
            int k = 0;
            for (int s = 0; s < slot; s++) if (_trace.PlayerId(frame, side, s) != TipJumper(frame, side)) k++;
            // 홈은 짝수 칸, 원정은 홀수 칸: 45도 간격, 뛰는 축(0도·180도)은 비운다
            int cell = k * 2 + (side == GameResult.HomeSide ? 0 : 1);
            float angle = (cell + 0.5f) * Mathf.PI / 4f;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * TipCircleRadius;
        }

        // 점프볼에 나서는 선수: 그때 코트에 있는 다섯 중 키 + 점프가 가장 큰 선수 (시뮬과 같은 기준. 프레임마다 열 번 묻는 값이라 외워 둔다)
        public int TipJumper(int frame, int side)
        {
            long key = ((long)frame << 1) | (side & 1);
            if (_tipJumpers.TryGetValue(key, out int cached)) return cached;
            int found = FindTipJumper(frame, side);
            _tipJumpers[key] = found;
            return found;
        }

        private readonly Dictionary<long, int> _tipJumpers = new Dictionary<long, int>();

        private int FindTipJumper(int frame, int side)
        {
            Team team = side == GameResult.HomeSide ? HomeTeam : AwayTeam;
            int bestId = 0, best = -1;
            for (int slot = 0; slot < 5; slot++)
            {
                int id = _trace.PlayerId(frame, side, slot);
                Player p = team.Roster.FirstOrDefault(r => r.Id == id);
                int score = p != null ? SpatialSimulator.TipScore(p) : 0;
                if (score > best) { best = score; bestId = id; }
            }
            return bestId;
        }

        // 덩크: 림 앞 2.2ft로 달려들어(앨리웁이면 이미 거기서 공중에) 뛰고, 매달렸다가 기록된 자리로 내려온다
        private Vector2 DunkPose(int from, int to, float t, Vector2 start, Vector2 end)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_rimSide[from] >= 0 ? _rimSide[from] : _trace.OffenseSide(from)));
            if (from > 0 && _lobLeg[from - 1]) start = LobPoint(from - 1);
            Vector2 approach = start - rim;
            Vector2 toward = approach.sqrMagnitude > 0.01f ? approach.normalized : Vector2.right;
            Vector2 reach = rim + toward * DunkReach;
            Vector2 hang = rim + toward * HangReach;
            float rimAt = RimAt(from);
            if (t < rimAt) return Vector2.Lerp(start, reach, t / rimAt);
            if (t < HangUntil) return Vector2.Lerp(reach, hang, Mathf.Clamp01((t - rimAt) / HangSettle));   // 꽂으며 림 쪽으로 당겨져 매달린다
            return Vector2.Lerp(hang, end, (t - HangUntil) / (1f - HangUntil));
        }

        // 페이더어웨이: 골대 반대쪽으로 2ft 뜨며 공을 놓고, 그 자리에서 기록된 자리로
        private Vector2 FadePose(int from, float t, Vector2 start, Vector2 end)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_trace.OffenseSide(from)));
            Vector2 away = (start - rim).sqrMagnitude > 0.01f ? (start - rim).normalized : Vector2.right;
            Vector2 release = start + away * FadeDrift;
            if (t < FadeReleaseAt) return Vector2.Lerp(start, release, t / FadeReleaseAt);
            return Vector2.Lerp(release, end, (t - FadeReleaseAt) / (1f - FadeReleaseAt));
        }

        // 프레임 f에서 f+1로 가는 동안 선수 id가 어디 있나 (연출 포함)
        private Vector2 PoseOf(int id, int from, int to, float t, bool read = true)
        {
            for (int side = 0; side < 2; side++)
            {
                int slot = SlotOf(to, side, id);
                if (slot < 0) continue;
                int was = SlotOf(from, side, id);
                Vector2 end = PlayerAt(to, side, slot);
                return PoseAt(id, side, slot, from, to, t, was < 0 ? end : PlayerAt(from, side, was), end, read);
            }
            return _ball[from];
        }

        // ── 리바운드 자리 읽기 ──
        // 시뮬은 공이 떨어지는 동안 양 팀을 움직인 뒤 잡은 선수를 떨어질 곳에 바로 옮긴다. 그대로 그리면 잡는 선수가 마지막 순간 멀리서 달려와 낚아채는 것처럼 보인다.
        // 재생에서는 공이 림에 맞는 순간부터 잡을 선수가 떨어질 곳으로 가서 자리를 잡고, 공이 내려오면 제자리에서 뛰어 잡는다.
        // 농구 지능·리바운드가 좋을수록 일찍 자리를 잡는다 (림에서 잡는 순간까지의 45%, 낮으면 80%). 연출만 바꾸고 경기 결과는 그대로다
        private readonly struct ReboundRead
        {
            public ReboundRead(int id, int shotLeg, float start, float arrive, float catchAt, Vector2 landing)
            {
                Id = id;
                ShotLeg = shotLeg;
                Start = start;
                Arrive = arrive;
                Catch = catchAt;
                Landing = landing;
            }

            public int Id { get; }
            public int ShotLeg { get; }
            public float Start { get; }    // 공이 림에 닿는 순간 (재생 커서)
            public float Arrive { get; }   // 떨어질 곳에 자리를 잡는 순간
            public float Catch { get; }    // 뛰어 잡는 순간
            public Vector2 Landing { get; }
        }

        private readonly Dictionary<int, ReboundRead> _reads = new Dictionary<int, ReboundRead>();   // 프레임 → 그 프레임 사이에 진행 중인 리바운드 읽기
        private readonly Dictionary<int, Vector2> _readOrigin = new Dictionary<int, Vector2>();      // 슛 프레임 → 림에 닿는 순간 잡을 선수의 자리 (처음 쓸 때 구한다)
        private readonly Dictionary<int, Vector2> _readSpot = new Dictionary<int, Vector2>();        // 슛 프레임 → 잡을 선수가 서서 기다리는 자리 (잡는 순간 공이 오는 곳)
        private const float ReadShareBest = 0.45f, ReadShareWorst = 0.8f;   // 림에서 잡는 순간까지 중 자리를 잡는 데 쓰는 몫
        private const float ReadRatingLow = 40f, ReadRatingHigh = 95f;      // (농구 지능 + 리바운드) / 2
        private const float ReadSettle = 0.35f;                             // 뛰기 전 이만큼(프레임) 먼저 서 있는다

        private void AddReboundRead(int id, bool offensive, int from, float catchAt)
        {
            int shotLeg = _caromStart[from] - 1;
            if (shotLeg < 0 || shotLeg > from) return;
            float start = shotLeg + RimAt(shotLeg);
            if (catchAt - start < 0.2f) return;
            float share = Mathf.Lerp(ReadShareWorst, ReadShareBest, Mathf.InverseLerp(ReadRatingLow, ReadRatingHigh, ReadRating(id, offensive)));
            float arrive = Mathf.Min(start + (catchAt - start) * share, catchAt - ReadSettle);
            if (arrive <= start + 0.05f) arrive = start + (catchAt - start) * 0.5f;
            var r = new ReboundRead(id, shotLeg, start, arrive, catchAt, _ball[from]);
            for (int f = shotLeg; f <= from; f++) _reads[f] = r;
        }

        private float ReadRating(int playerId, bool offensive)
        {
            Player p = HomeTeam.Roster.Concat(AwayTeam.Roster).FirstOrDefault(x => x.Id == playerId);
            if (p == null) return (ReadRatingLow + ReadRatingHigh) / 2f;
            return (p.Ratings[RatingId.IQ] + p.Ratings[offensive ? RatingId.OffReb : RatingId.DefReb]) / 2f;
        }

        private bool ReadPose(int id, int from, float t, Vector2 end, out Vector2 pos)
        {
            pos = default;
            if (!_reads.TryGetValue(from, out ReboundRead r) || r.Id != id) return false;
            float cursor = from + t;
            if (cursor < r.Start) return false;   // 공이 림에 닿기 전에는 아무도 결과를 모른다
            // 자리 = 잡는 순간 공이 오는 곳 (마지막 프레임 사이에 공은 떨어질 곳에서 잡은 선수의 다음 자리 쪽으로 간다)
            if (!_readSpot.TryGetValue(r.ShotLeg, out Vector2 spot))
            {
                spot = BallAt(r.Catch);
                _readSpot[r.ShotLeg] = spot;
            }
            if (cursor >= r.Catch)
            {
                // 잡은 뒤에는 기록된 다음 자리로
                pos = Vector2.Lerp(spot, end, (cursor - r.Catch) / Mathf.Max(0.01f, from + 1 - r.Catch));
                return true;
            }
            if (cursor >= r.Arrive)
            {
                pos = spot;
                return true;
            }
            if (!_readOrigin.TryGetValue(r.ShotLeg, out Vector2 origin))
            {
                float rimT = r.Start - r.ShotLeg;
                origin = PoseOf(id, r.ShotLeg, Mathf.Min(r.ShotLeg + 1, LastFrame), rimT, read: false);
                _readOrigin[r.ShotLeg] = origin;
            }
            pos = Vector2.Lerp(origin, spot, Mathf.SmoothStep(0f, 1f, (cursor - r.Start) / (r.Arrive - r.Start)));
            return true;
        }

        public Vector2 BallAt(float cursor)
        {
            Locate(cursor, out int from, out int to, out float t);
            if (_tipLeg[from]) return TipBall(from, to, t);
            if (_rimSide[from] < 0)
            {
                // 림에 맞고 튄 공: 떨어질 곳까지는 림에 맞은 순간부터 한 번에 이어 간다 (림 옆에 떠 있다가 갑자기 날아가지 않게)
                if (_caromEnd[from] > 0 && from < _caromEnd[from] - 1 && CaromAt(_caromStart[from] - 1, cursor, out Vector2 bounced)) return bounced;
                if (_blockLeg[from]) return BlockedBallAt(from, to, t);
                if (_releaseLeg[from] || _fadeLeg[from]) return MissedBallAt(from, to, t);   // 빗나간 슛: 들어간 슛과 같은 시점에 림에 닿고, 림에서 떨어질 곳 쪽으로
                if (_ftLeg[from] && _hasRimEdge[from])
                {
                    // 빗나간 마지막 자유투: 들어간 자유투와 같은 시점에 떨어질 곳 쪽 림 가장자리에 맞고 튄다
                    Vector2 edge = _rimEdge[from];
                    if (t >= RimLegShare && CaromAt(from, cursor, out Vector2 off)) return off;
                    return t < RimLegShare ? Vector2.Lerp(HeldBall(from), edge, t / RimLegShare) : Vector2.Lerp(edge, HeldBall(to), (t - RimLegShare) / (1f - RimLegShare));
                }
                if (_lobLeg[from]) return Vector2.Lerp(HeldBall(from), LobPoint(from), t);   // 앨리웁: 받는 선수가 기다리는 림 옆으로 띄운다
                if (_leadLeg[from]) return Vector2.Lerp(HeldBall(from), HeldBall(to), t);   // 리드 패스: 동료가 뛰어 들어갈 자리로 날아가 같은 순간에 닿는다
                if (IsSpin(from)) return SpinBall(from, to, t);           // 판 36: 공이 몸 둘레를 돈다
                if (_handoffLeg[from]) return HandoffBall(from, to, t);   // 판 36: 손에서 손으로
                if (IsHop(from) || _euroLeadLeg[from]) return PoseOf(_trace.BallHolderId(from), from, to, t) + HoldOffset(from, to, t);   // 판 36: 뛰는 몸을 따라간다
                if (HeldLeg(from) && _trace.BallHolderId(to) == _trace.BallHolderId(from)) return Vector2.Lerp(_ball[from], _ball[to], t) + HoldOffset(from, to, t);
                // 패스·떠 있는 공·공이 넘어간 틱: 손에 있던 자리에서 받는 손으로
                return Vector2.Lerp(HeldBall(from), HeldBall(to), t);
            }
            Vector2 rim = CourtLayout.Basket(DirectionOf(_rimSide[from]));
            if (_missToHand[from]) rim = EdgeToward(rim, HeldBall(to));
            float rimAt = RimAt(from);
            if (_dunker[from] != 0)
            {
                // 덩크: 손에 든 채 림 앞으로 달려들어 꽂고, 림에 머물다 다음 선수에게. 공중에서 받은 앨리웁은 바로 꽂는다
                if (t < rimAt)
                {
                    float u = t / rimAt;
                    Vector2 hand = PoseOf(_dunker[from], from, to, t) + (from > 0 && _lobLeg[from - 1] ? Vector2.zero : HoldOffset(from, from, 0f) * (1f - u));
                    return Vector2.Lerp(hand, rim, u * u);   // 손에 든 채 달려들다 마지막에 뻗어 꽂는다
                }
                if (t < HangUntil) return rim;
                return Vector2.Lerp(rim, HeldBall(to), (t - HangUntil) / (1f - HangUntil));
            }
            if (_fadeLeg[from] && t < rimAt) return FadeBall(from, to, t, rim, rimAt);
            if (_bankLeg[from] && t < rimAt) return BankBall(from, to, t, rim, rimAt);   // 뱅크샷: 보드를 찍고 림으로
            if (_releaseLeg[from] && t < rimAt) return Vector2.Lerp(ReleaseHand(from, to, t), rim, Flight(from, t, rimAt));
            if (_deadAfterFt[from] && t >= rimAt) return DeadBallAfterFreeThrow(from, to, t, rim, rimAt);
            return t < rimAt ? Vector2.Lerp(HeldBall(from), rim, t / rimAt) : Vector2.Lerp(rim, HeldBall(to), (t - rimAt) / (1f - rimAt));
        }

        // 레인 없는 마지막 자유투 뒤 (NBA: 테크니컬·플래그런트·수비 3초 자유투는 들어가든 빗나가든 죽은 공, 리바운드가 없다):
        // 림에서 골대 밑 바닥으로 떨어져 그대로 있다가, 선수들이 인바운드 자리로 걸어간 뒤 넣을 선수 손에 건네진다
        private const float DeadDropShare = 0.12f, DeadHandAt = 0.92f, DeadUnderFeet = 1.5f;
        public const float DeadWalkSpeed = 16f;          // 죽은 공 뒤 인바운드 자리로 걷는 빠르기 (ft/s, 가볍게 뛰는 정도)
        public const float DeadMaxTailSeconds = 5f;      // 코트 반대편까지 가도 이보다 길게 늘리지 않는다 (교체로 들어오는 걸음까지 넣어 4초에서 늘림)

        private Vector2 DeadBallAfterFreeThrow(int from, int to, float t, Vector2 rim, float rimAt)
        {
            if (t >= DeadHandAt) return HeldBall(to);
            Vector2 basket = CourtLayout.Basket(DirectionOf(_rimSide[from]));
            Vector2 under = basket - basket.normalized * DeadUnderFeet;   // 골대 바로 앞 바닥
            float u = Mathf.Clamp01((t - rimAt) / DeadDropShare);
            return Vector2.Lerp(rim, under, u);
        }

        // 프레임 f → f+1이 레인 없는 마지막 자유투 뒤의 죽은 공인가 (테스트용)
        public bool IsDeadBallAfterFreeThrow(int f) => f >= 0 && f <= LastFrame && _deadAfterFt[f];

        // 빗나간 슛의 공: 놓은 뒤 RimAt에 림에 닿고, 그다음 기록된 자리(림 또는 떨어질 곳)로 간다
        private Vector2 MissedBallAt(int from, int to, float t)
        {
            Vector2 rim = _hasRimEdge[from] ? _rimEdge[from] : EdgeToward(CourtLayout.Basket(DirectionOf(_trace.OffenseSide(from))), HeldBall(to));
            float rimAt = RimAt(from);
            if (t >= rimAt && CaromAt(from, from + t, out Vector2 bounced)) return bounced;
            if (t >= rimAt) return Vector2.Lerp(rim, HeldBall(to), (t - rimAt) / (1f - rimAt));
            return _fadeLeg[from] ? FadeBall(from, to, t, rim, rimAt) : Vector2.Lerp(ReleaseHand(from, to, t), rim, Flight(from, t, rimAt));
        }

        // 프레임 f → f+1 슛에서 공이 림에 닿는 시점 (프레임 진행 비율): 덩크·앨리웁 덩크·페이더어웨이·보통 슛이 다르다
        public float RimAt(int f)
        {
            f = Mathf.Clamp(f, 0, LastFrame);
            if (_dunker[f] != 0) return f > 0 && _lobLeg[f - 1] ? LobDunkRimAt : DunkRimAt;
            if (_fadeLeg[f]) return FadeRimAt;
            return _releaseLeg[f] ? ShotRimAt : RimLegShare;
        }

        // 놓은 공이 림까지 날아가는 시간 (초): 거리에만 달렸다
        public static float ShotFlightSeconds(float feet) => ShotFlightBaseSeconds + Mathf.Max(0f, feet) * ShotFlightPerFoot;

        // 그 비행 시간이 나오도록 슛 프레임을 재생하는 길이: 놓는 시점부터 림에 닿는 시점까지가 비행 시간이다
        public static float ShotFrameSeconds(float feet, bool fade) =>
            Mathf.Max(SecondsPerFrame, ShotFlightSeconds(feet) / (fade ? FadeRimAt - FadeReleaseAt : ShotRimAt - ShotReleaseAt));

        // 놓은 공이 림을 거치는 슛 프레임 (들어갔든 안 들어갔든): 모았다 놓는 보통 슛과 페이더어웨이
        private bool ViaRim(int f) => _rimSide[f] >= 0 || _releaseLeg[f] || _fadeLeg[f];

        // 슛 공이 손을 떠나 날아간 몫 (0~1): 모았다 놓는 슛은 놓는 시점부터 until까지
        private float Flight(int from, float t, float until) =>
            _releaseLeg[from] ? Mathf.Clamp01((t - ReleaseAt(from)) / Mathf.Max(0.01f, until - ReleaseAt(from))) : Mathf.Clamp01(t / until);

        // 모았다 놓는 슛의 손 (놓기 전에는 슈터를 따라가고, 놓은 뒤에는 놓은 자리)
        // 인바운드를 받자마자 쏜 슛이면 놓기 전까지 공이 넣은 선수 손에서 슈터 손으로 먼저 간다
        private Vector2 ReleaseHand(int from, int to, float t)
        {
            float release = ReleaseAt(from);
            float u = Mathf.Min(t, release);
            int shooter = ShooterOf(from);
            Vector2 hold = _hookLeg[from] ? HookHold(from, u / release) : _turnLeg[from] ? TurnHold(from, u) : HoldOffset(from, from, 0f);   // 훅슛: 공이 몸 뒤로 돌아간다. 턴어라운드: 몸 둘레로 반 바퀴
            Vector2 hand = PoseOf(shooter, from, to, u) + hold;
            return shooter == _trace.BallHolderId(from) ? hand : Vector2.Lerp(HeldBall(from), hand, u / release);
        }

        // 프레임 from → from+1 슛을 쏜 선수 (슛이 아니면 그때 공을 가진 선수)
        private int ShooterOf(int from) => _shooter[from] != 0 ? _shooter[from] : _trace.BallHolderId(from);

        // 페이더어웨이의 공: 뒤로 뜨는 동안 손에 있다가, 놓은 자리에서 target으로 (until 시점에 닿는다)
        private Vector2 FadeBall(int from, int to, float t, Vector2 target, float until)
        {
            int shooter = ShooterOf(from);
            Vector2 hold = HoldOffset(from, from, 0f);
            if (t < FadeReleaseAt)
            {
                Vector2 hand = PoseOf(shooter, from, to, t) + hold;
                return shooter == _trace.BallHolderId(from) ? hand : Vector2.Lerp(HeldBall(from), hand, t / FadeReleaseAt);   // 받자마자 쏜 슛: 공이 먼저 슈터 손으로
            }
            Vector2 release = PoseOf(shooter, from, to, FadeReleaseAt) + hold;
            return Vector2.Lerp(release, target, (t - FadeReleaseAt) / (until - FadeReleaseAt));
        }

        // 점프볼의 공: 손에서 서클 중심으로 모였다가 올라가고, 쳐낸 공을 받는 선수(첫 프레임의 공 가진 선수)에게 떨어진다.
        // 그 선수가 이 프레임 안에 바로 패스했으면 받고 나서 마지막 15%에 넘긴다 (중심에서 멀리 있는 선수에게 바로 날아가지 않게)
        private Vector2 TipBall(int from, int to, float t)
        {
            if (t < TipGather) return Vector2.Lerp(HeldBall(from), Vector2.zero, t / TipGather);
            if (t < TipBreak) return Vector2.zero;
            int catcher = _trace.BallHolderId(from);
            if (catcher == 0 || catcher == _trace.BallHolderId(to)) return Vector2.Lerp(Vector2.zero, HeldBall(to), (t - TipBreak) / (1f - TipBreak));
            Vector2 hand = PoseOf(catcher, from, to, Mathf.Min(t, TipPassAt)) + HoldOffset(from, from, 0f);
            if (t < TipPassAt) return Vector2.Lerp(Vector2.zero, hand, (t - TipBreak) / (TipPassAt - TipBreak));
            return Vector2.Lerp(hand, HeldBall(to), (t - TipPassAt) / (1f - TipPassAt));
        }

        // 앨리웁 공이 오는 자리: 받는 선수 쪽 림 옆 2.2ft. 받는 선수가 거기로 달려와 공중에서 잡는다
        private Vector2 LobPoint(int passFrame)
        {
            int to = Mathf.Min(passFrame + 1, LastFrame);
            int off = _trace.OffenseSide(to);
            Vector2 rim = CourtLayout.Basket(DirectionOf(off));
            int slot = SlotOf(to, off, _trace.BallHolderId(to));
            Vector2 toward = (slot >= 0 ? PlayerAt(to, off, slot) : _ball[to]) - rim;
            return rim + (toward.sqrMagnitude > 0.01f ? toward.normalized : Vector2.right) * LobReach;
        }

        // 덩크한 선수가 림에 매달린 동안 서는 자리 (없으면 false)
        public bool HangAt(int playerId, float cursor, out Vector2 at)
        {
            at = default;
            Locate(cursor, out int from, out int to, out float t);
            if (_dunker[from] != playerId || t < RimAt(from) || t >= HangUntil) return false;
            at = PoseOf(playerId, from, to, t);
            return true;
        }

        // 림이 흔들리는 중이면 true: 배율은 매달리는 동안 줄어든다
        public bool RimShakeAt(float cursor, out Vector2 basket, out float scale)
        {
            basket = default;
            scale = 1f;
            Locate(cursor, out int from, out _, out float t);
            float rimAt = RimAt(from);
            if (_dunker[from] == 0 || t < rimAt || t >= HangUntil) return false;
            basket = CourtLayout.Basket(DirectionOf(_rimSide[from]));
            float decay = 1f - (t - rimAt) / (HangUntil - rimAt);
            scale = 1f + RimShake * decay * Mathf.Abs(Mathf.Sin(t * 60f));
            return true;
        }

        private const float BlockReachFeet = 2.5f;   // 블록된 슛이 손에 맞기 전까지 림 쪽으로 오르는 거리

        // 블록된 슛: 손을 떠나 림 쪽으로 오르다(BlockHitAt) 손에 맞고 떨어질 곳으로 튄다
        private Vector2 BlockedBallAt(int from, int to, float t)
        {
            Vector2 release = HeldBall(from);
            Vector2 rim = CourtLayout.Basket(DirectionOf(_trace.OffenseSide(from)));
            Vector2 hit = release + Vector2.ClampMagnitude(rim - release, BlockReachFeet);
            return t < BlockHitAt ? Vector2.Lerp(release, hit, t / BlockHitAt) : Vector2.Lerp(hit, _ball[to], (t - BlockHitAt) / (1f - BlockHitAt));
        }

        // 프레임 from → to 동안 같은 선수가 공을 몰고 있다
        private bool HeldLeg(int from) => _trace.BallHolderId(from) != 0 && !_shotLeg[from] && !_passLeg[from];

        // 프레임 f에서 공이 있는 자리: 누가 쥐고 있으면 그 손, 아니면 기록된 자리
        private Vector2 HeldBall(int f) => _ball[f] + (_trace.BallHolderId(f) != 0 ? HoldOffset(f, f, 0f) : Vector2.zero);

        // 공을 모는 선수 중심에서 공까지: 진행 방향 앞에, 손이 바뀌면(크로스오버) 프레임 앞부분에서 넘어간다
        private Vector2 HoldOffset(int from, int to, float t)
        {
            if (_trace.BallHolderId(from) == 0) return Vector2.zero;
            int direction = DirectionOf(_trace.OffenseSide(from));
            Vector2 forward = Vector2.Lerp(_forward[from], _forward[to], t);
            if (forward.sqrMagnitude < 0.01f) forward = _forward[from];   // 정반대로 꺾는 사이에는 앞 방향을 쓴다
            return SpatialDribble.Offset(forward.normalized, direction, _side[from], _side[to], t, DribblePhase(from + t));
        }

        // 프레임마다 공을 모는 손·진행 방향·튀는 박자: 옆으로 움직이는 쪽 손, 가는 쪽 앞에 공, 빨리 달리면 빨리 튄다 (본 경기와 같은 빠르기)
        private void BuildDribble()
        {
            int side = 0;
            float phase = 0f;
            for (int f = 0; f < FrameCount; f++)
            {
                _phase[f] = phase;
                int holder = _trace.BallHolderId(f);
                int direction = DirectionOf(_trace.OffenseSide(f));
                _forward[f] = new Vector2(direction, 0f);
                if (holder == 0 || f == LastFrame)
                {
                    _side[f] = side != 0 ? side : -direction;
                    continue;
                }
                int offense = _trace.OffenseSide(f);
                int slot = SlotOf(f, offense, holder), next = SlotOf(f + 1, offense, holder);
                Vector2 move = slot >= 0 && next >= 0 ? PlayerAt(f + 1, offense, next) - PlayerAt(f, offense, slot) : Vector2.zero;
                int moveKind = f + 1 <= LastFrame ? _trace.HandlerMove(f + 1) : SpatialTrace.MoveNone;
                // 스텝백으로 빠지는 동안은 수비(골대 쪽)를 정면으로 보며 물러선다: 공은 뒤로 돌지 않고 앞에 둔다
                if (HeldLeg(f) && move.magnitude >= MinMoveFeet && moveKind != SpatialTrace.MoveStepBack && moveKind != SpatialTrace.MoveSideStep) _forward[f] = move.normalized;
                // 사이드스텝: 골대를 보고 공을 앞(골대 쪽)에 둔 채 그 옆으로 뛴다 (스텝백은 원래대로 골대 방향)
                else if (IsSideHop(f) && slot >= 0) _forward[f] = (CourtLayout.Basket(direction) - PlayerAt(f, offense, slot)).normalized;
                // 페이크 돌파의 치고 나가는 틱과 꺾는 틱은 작은 옆 걸음이라도 그쪽 손으로 간다 (크로스오버가 보이게)
                bool feinting = moveKind == SpatialTrace.MoveFeint || moveKind == SpatialTrace.MoveCross;
                side = SpatialDribble.SideOf(move.y, side, direction, feinting);
                _side[f] = side;
                if (HeldLeg(f) && !IsInboundLeg(f)) phase += SecondsPerFrame * ReplayView.DribbleRateAt(move.magnitude / SecondsPerFrame);   // 라인 밖 인바운드는 들고 서 있다
            }
        }

        // ── 공격 3초: 공이 프런트코트에 있는 동안 공격 선수가 페인트에 머문 틱 수 (시뮬 SpatialWorld.CountPaintTime과 같은 규칙) ──
        // 페인트 크기와 하프라인은 시뮬 Court와 같은 값 (시뮬 쪽이 internal이라 여기 적는다)
        private const int PaintHalfWidthTenths = 80, PaintTopTenths = 137, BaselineTenths = -52, HalfLineTenths = 417;
        private int[] _paint;   // 프레임 f의 공격 팀 slot → 그때까지 페인트에 머문 틱 수

        private void BuildPaint()
        {
            _paint = new int[FrameCount * 5];
            for (int f = 0; f < FrameCount; f++)
            {
                int off = _trace.OffenseSide(f);
                // 공격권이 바뀌거나 슛·자유투·턴오버·파울·쿼터 시작이 있으면 다시 센다
                bool reset = f == 0 || _trace.OffenseSide(f - 1) != off || EventsBefore(f).Any(e => e.Type == GameEventType.Shot || e.Type == GameEventType.FreeThrow
                    || e.Type == GameEventType.Turnover || e.Type == GameEventType.Foul || e.Type == GameEventType.PeriodStart);
                bool frontcourt = _trace.BallY(f) <= HalfLineTenths;
                for (int slot = 0; slot < 5; slot++)
                {
                    int x = _trace.X(f, off, slot), y = _trace.Y(f, off, slot);
                    bool inPaint = x >= -PaintHalfWidthTenths && x <= PaintHalfWidthTenths && y >= BaselineTenths && y <= PaintTopTenths;
                    int was = reset ? -1 : SlotOf(f - 1, off, _trace.PlayerId(f, off, slot));
                    int before = was >= 0 ? _paint[(f - 1) * 5 + was] : 0;
                    _paint[f * 5 + slot] = frontcourt && inPaint ? before + 1 : 0;
                }
            }
        }

        // 공격 선수가 지금 페인트에 머문 시간 (초). 공격 팀이 아니거나 페인트 밖이면 0
        public float PaintSeconds(int playerId, float cursor)
        {
            Locate(cursor, out int from, out int to, out float t);
            int off = _trace.OffenseSide(from), slot = SlotOf(from, off, playerId);
            if (slot < 0) return 0f;
            int a = _paint[from * 5 + slot];
            int next = _trace.OffenseSide(to) == off ? SlotOf(to, off, playerId) : -1;
            int b = next >= 0 ? _paint[to * 5 + next] : 0;
            if (b == 0) return t < 0.5f ? a * SecondsPerFrame : 0f;   // 나가는 중: 반쯤에서 사라진다
            return Mathf.Lerp(a, b, t) * SecondsPerFrame;
        }

        // 프레임 f → f+1 동안 라인 밖에서 공을 들고 인바운드 패스를 기다린다 (드리블하지 않는다)
        public bool IsInboundLeg(int f) => f >= 0 && f < LastFrame && (_trace.HandlerMove(f) == SpatialTrace.MoveInbound || _trace.HandlerMove(f + 1) == SpatialTrace.MoveInbound);

        // 프레임 f에서 공을 모는 선수의 진행 방향 (제자리면 골대 쪽)
        public Vector2 ForwardAt(int f) => _forward[Mathf.Clamp(f, 0, LastFrame)];

        // 점프 높이 0~1: 슈터는 공을 놓을 때, 블록은 손에 맞을 때, 리바운드는 공을 잡을 때 뛴다
        public float LiftAt(int playerId, float cursor)
        {
            if (HangAt(playerId, cursor, out _)) return HangLift;
            if (!_jumps.TryGetValue(playerId, out List<Vector4> jumps)) return 0f;
            float lift = 0f;
            foreach (Vector4 j in jumps)
            {
                float d = cursor - j.x, half = d < 0f ? j.y : j.z;
                if (Mathf.Abs(d) < half) lift = Mathf.Max(lift, j.w * 0.5f * (1f + Mathf.Cos(Mathf.PI * Mathf.Abs(d) / half)));
            }
            return lift;
        }

        // 공 크기 배율 (본 경기와 같은 모양): 슛은 크게 떠올랐다 내려오고, 패스는 살짝, 드리블은 바닥에 닿을 때 작아진다
        public float BallScaleAt(float cursor)
        {
            Locate(cursor, out int from, out _, out float t);
            // 림에 맞고 튄 공: 맞은 순간부터 잡는 순간까지 한 번 떠올랐다 내려온다 (슛 프레임 뒷부분과 뜬 프레임을 한 곡선으로)
            int bounceShot = _shotLeg[from] ? from : _caromEnd[from] > 0 ? _caromStart[from] - 1 : -1;
            if (CaromScale(bounceShot, cursor, out float bounce)) return bounce;
            if (_shotLeg[from])
            {
                float flight = Flight(from, t, ViaRim(from) ? RimAt(from) : 1f);
                if (_layupLeg[from])
                {
                    // 레이업: 들고 뛰어오르며 공도 뜨고, 놓으면 덩크·점프슛보다 높이 떴다가 림으로 내려온다
                    if (t < LayupReleaseAt) return 1f + LayupCarryGrowth * LiftAt(ShooterOf(from), cursor);
                    return 1f + LayupCarryGrowth * (1f - flight) + LayupBallGrowth * Mathf.Sin(Mathf.PI * flight);
                }
                if (_hookLeg[from]) return HookBallScale(t, flight);
                if (_turnLeg[from]) return TurnBallScale(t, flight);
                if (_floaterLeg[from]) return 1f + FloaterBallGrowth * Mathf.Sin(Mathf.PI * flight);
                return 1f + ShotBallGrowth * Mathf.Sin(Mathf.PI * flight);
            }
            if (_tipLeg[from]) return t < TipToss ? 1f : 1f + ShotBallGrowth * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - TipToss) / (1f - TipToss)));   // 점프볼: 올라갔다 내려온다
            if (_lobLeg[from]) return 1f + ShotBallGrowth * Mathf.Sin(Mathf.PI * t);   // 앨리웁은 높이 띄운다
            if (_leadLeg[from]) return 1f + LeadBallGrowth * Mathf.Sin(Mathf.PI * t);
            if (_handoffLeg[from]) return 1f;   // 핸드오프: 공이 뜨지 않는다
            if (_passLeg[from]) return 1f + PassBallGrowth * Mathf.Sin(Mathf.PI * t);
            return HasBall(cursor) ? 1f - DribbleShrink * Mathf.Abs(Mathf.Sin(DribblePhase(cursor))) : 1f;
        }

        // 프레임 f에서 f+1로 가는 패스가 앨리웁 로브인가
        public bool IsLob(int f) => f >= 0 && f <= LastFrame && _lobLeg[f];
        public bool IsTip(int f) => f >= 0 && f <= LastFrame && _tipLeg[f];
        public bool IsLead(int f) => f >= 0 && f <= LastFrame && _leadLeg[f];
        public bool IsFade(int f) => f >= 0 && f <= LastFrame && _fadeLeg[f];
        public bool IsReleaseLeg(int f) => f >= 0 && f <= LastFrame && _releaseLeg[f];   // 공을 모았다 ShotReleaseAt에 놓는 슛

        // 지금 선수가 공을 몰고 있는가 (슛·패스로 날아가는 중이면 아니다)
        public bool HasBall(float cursor)
        {
            Locate(cursor, out int from, out _, out _);
            return _trace.BallHolderId(from) != 0 && !_shotLeg[from] && !_passLeg[from];
        }

        // 지금 공을 몰고 있는 선수 Id (슛·패스로 날아가는 중이거나 공이 떠 있으면 0)
        public int HolderAt(float cursor)
        {
            Locate(cursor, out int from, out _, out _);
            return HasBall(cursor) ? _trace.BallHolderId(from) : 0;
        }

        // 지금까지 공이 바닥에 닿은 횟수 (소리 박자)
        public int DribbleBounce(float cursor) => ReplaySound.BounceAt(DribblePhase(cursor));

        private float DribblePhase(float cursor)
        {
            Locate(cursor, out int from, out int to, out float t);
            return Mathf.Lerp(_phase[from], _phase[to], t);
        }

        // 이 프레임까지 일어난 일의 마지막 count줄 (패스는 뺀다)
        public IEnumerable<string> FeedAt(int frame, int count)
        {
            int end = _lineCount[frame];
            for (int i = Mathf.Max(0, end - count); i < end; i++) yield return _lines[i];
        }

        // 한 프레임(0.5초)에 feet 넘게 움직인 횟수. 시뮬이 선수를 옮겨 놓는 곳(앞질러 받는 패스, 리바운드, 자유투 대형)이 여기서 드러난다
        public int CountJumps(float feet)
        {
            int jumps = 0;
            for (int f = 1; f < FrameCount; f++)
            {
                for (int side = 0; side < 2; side++)
                {
                    for (int slot = 0; slot < 5; slot++)
                    {
                        int was = SlotOf(f - 1, side, _trace.PlayerId(f, side, slot));
                        if (was >= 0 && Vector2.Distance(PlayerAt(f - 1, side, was), PlayerAt(f, side, slot)) > feet) jumps++;
                    }
                }
            }
            return jumps;
        }

        private void Locate(float cursor, out int from, out int to, out float t)
        {
            float clamped = Mathf.Clamp(cursor, 0f, LastFrame);
            from = Mathf.FloorToInt(clamped);
            to = Mathf.Min(from + 1, LastFrame);
            t = clamped - from;
        }

        private int SlotOf(int frame, int side, int id)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                if (_trace.PlayerId(frame, side, slot) == id) return slot;
            }
            return -1;
        }

        private static int DirectionOf(int side) => side == GameResult.HomeSide ? 1 : -1;

        private IEnumerable<GameEvent> EventsBefore(int frame)
        {
            int from = frame == 0 ? 0 : _trace.EventCount(frame - 1);
            for (int e = from; e < _trace.EventCount(frame); e++) yield return _result.Events[e];
        }

        private static bool IsAttempt(GameEvent e) => e.Type == GameEventType.Shot || e.Type == GameEventType.FreeThrow;

        private void BuildBallPath()
        {
            int f = 0;
            while (f < FrameCount)
            {
                _rimSide[f] = -1;
                if (_trace.BallHolderId(f) != 0)
                {
                    _ball[f] = World(_trace.OffenseSide(f), _trace.BallX(f), _trace.BallY(f)) + ThreeShift(f);
                    MarkMadeShot(f);
                    f++;
                    continue;
                }
                f = BuildAirRun(f);
            }
        }

        // 프레임 f로 넘어오는 사이에 슛·자유투가 있었고 공이 이미 다음 공격수에게 있으면 림을 거쳐 온 것이다
        private void MarkMadeShot(int f)
        {
            if (f == 0) return;
            foreach (GameEvent e in EventsBefore(f))
            {
                if (!IsAttempt(e)) continue;
                _rimSide[f - 1] = e.Team;
                _missToHand[f - 1] = !e.Made;   // 빗나갔는데 다음 프레임에 바로 잡혔다: 잡는 쪽 림 가장자리에 맞는다
            }
        }

        // 공이 뜬 프레임 묶음: 림에서 떨어질 곳으로. 다음 슛이 나오면 묶음이 끝난다. 돌려주는 값은 묶음 다음 프레임
        private int BuildAirRun(int start)
        {
            int end = start + 1;
            while (end < FrameCount && _trace.BallHolderId(end) == 0 && !EventsBefore(end).Any(IsAttempt)) end++;
            Vector2 rim = CourtLayout.Basket(DirectionOf(_trace.OffenseSide(start)));
            Vector2 landing = World(_trace.OffenseSide(start), _trace.BallX(start), _trace.BallY(start));
            // 블록된 공은 림까지 못 간다: 슛한 자리에서 바로 떨어질 곳으로 튄다
            bool blocked = start > 0 && EventsBefore(start).Any(e => e.Type == GameEventType.Block);
            // 빗나간 슛·자유투: 떨어질 곳 쪽 림 가장자리에 맞고 그쪽으로 튀어 나간다 (림 한가운데로 들어갔다 나오지 않게)
            bool carom = !blocked && start > 0 && EventsBefore(start).Any(IsAttempt);
            Vector2 away = landing - rim;
            Vector2 toward = away.sqrMagnitude > 0.01f ? away.normalized : Vector2.zero;
            Vector2 pop = rim + toward * (CourtLayout.RimRadius + CaromPop);
            if (carom)
            {
                _rimEdge[start - 1] = rim + toward * CourtLayout.RimRadius;
                _hasRimEdge[start - 1] = true;
                _caromRunOfShot[start - 1] = start;
            }
            int steps = end - start - 1;
            for (int f = start; f < end; f++)
            {
                _rimSide[f] = -1;
                if (blocked) _ball[f] = Vector2.Lerp(_ball[start - 1], landing, Mathf.Min(1f, (f - start + 1) / BlockFlightFrames));
                else if (steps == 0) _ball[f] = landing;
                else _ball[f] = Vector2.Lerp(carom ? pop : rim, landing, (f - start) / (float)steps);
                if (!carom) continue;
                _caromStart[f] = start;
                _caromEnd[f] = end;
            }
            return end;
        }

        // 떠 있는 프레임 없이 바로 잡힌 리바운드: 잡는 선수 쪽 림 가장자리
        private static Vector2 EdgeToward(Vector2 rim, Vector2 target)
        {
            Vector2 away = target - rim;
            return away.sqrMagnitude > 0.01f ? rim + away.normalized * CourtLayout.RimRadius : rim;
        }

        // 슛 프레임 → 그 슛이 림에 맞고 튄 공의 첫 뜬 프레임 (없으면 0)
        private int[] _caromRunOfShot;

        // 림에 맞은 순간(슛 프레임 + RimAt)부터 마지막 뜬 프레임(떨어질 곳)까지 공이 가는 자리. 처음엔 빠르게 튀어 나가고 조금씩 느려진다
        private bool CaromAt(int shotLeg, float cursor, out Vector2 pos)
        {
            pos = default;
            if (shotLeg < 0 || shotLeg > LastFrame) return false;
            int start = _caromRunOfShot[shotLeg];
            if (start <= 0) return false;
            int land = _caromEnd[start] - 1;
            float c0 = shotLeg + RimAt(shotLeg);
            float u = Mathf.Clamp01((cursor - c0) / Mathf.Max(0.01f, land - c0));
            pos = Vector2.Lerp(_rimEdge[shotLeg], _ball[land], Mathf.Lerp(u, 1f - (1f - u) * (1f - u), CaromEase));
            return true;
        }

        // 튄 공 크기: 림에 맞은 순간부터 잡는 순간까지 한 번 떠올랐다 내려온다
        private bool CaromScale(int shotLeg, float cursor, out float scale)
        {
            scale = 1f;
            if (shotLeg < 0 || shotLeg > LastFrame) return false;
            int start = _caromRunOfShot[shotLeg];
            if (start <= 0) return false;
            float c0 = shotLeg + RimAt(shotLeg);
            if (cursor < c0) return false;
            float u = Mathf.Clamp01((cursor - c0) / Mathf.Max(0.01f, _caromEnd[start] - c0));
            scale = 1f + CaromGrowth * Mathf.Sin(Mathf.PI * u);
            return true;
        }

        private const float CaromEase = 0.5f;      // 튀어 나가는 속도가 줄어드는 정도 (0 = 일정, 1 = 크게 줄어듦)
        private const float CaromPop = 1f;       // 림 가장자리에 맞은 공이 그 프레임 끝에 림 밖으로 나가 있는 거리 (피트)
        private const float CaromGrowth = 0.45f;   // 튄 공이 떠올랐다 리바운드하는 선수 손으로 내려오는 크기

        private void BuildScoreAndFeed()
        {
            var names = new Dictionary<int, string>();
            foreach (Player p in HomeTeam.Roster.Concat(AwayTeam.Roster)) names[p.Id] = p.ShortKoreanName;
            int home = 0, away = 0, next = 0;
            for (int f = 0; f < FrameCount; f++)
            {
                int upTo = f == LastFrame ? _result.Events.Count : _trace.EventCount(f);
                for (; next < upTo; next++)
                {
                    GameEvent e = _result.Events[next];
                    int points = PointsOf(e);
                    if (e.Team == GameResult.HomeSide) home += points;
                    else if (e.Team == GameResult.AwaySide) away += points;
                    string line = LineOf(e, next, names);
                    if (line != null) _lines.Add(line);
                }
                _home[f] = home;
                _away[f] = away;
                _lineCount[f] = _lines.Count;
            }
        }

        private static int PointsOf(GameEvent e)
        {
            if (!e.Made) return 0;
            if (e.Type == GameEventType.FreeThrow) return 1;
            if (e.Type != GameEventType.Shot) return 0;
            return e.Shot == ShotKind.Three ? 3 : 2;
        }

        private string LineOf(GameEvent e, int index, Dictionary<int, string> names)
        {
            string who = names.TryGetValue(e.PlayerId, out string n) ? n : "";
            switch (e.Type)
            {
                case GameEventType.PeriodStart: return $"{PeriodLabel(e.Period)} 시작";
                case GameEventType.PeriodEnd: return $"{PeriodLabel(e.Period)} 종료";
                case GameEventType.Shot: return $"{who} {ShotLabel(e, index)} {(e.Made ? "성공" : "실패")}";
                case GameEventType.Block: return e.Style == PlayStyle.BlockedOut ? $"{who} 블록, 공이 라인 밖으로" : e.Style == PlayStyle.ChaseBlock ? $"{who} 뒤에서 따라와 블록" : $"{who} 블록";
                case GameEventType.Rebound: return $"{who} {(e.Offensive ? "공격" : "수비")} 리바운드";
                case GameEventType.Turnover: return TurnoverLine(e, who);
                case GameEventType.Steal: return $"{who} 스틸";
                case GameEventType.Pass when e.Style == PlayStyle.Handoff: return $"{who} 핸드오프";
                case GameEventType.Foul: return FoulLine(e, who, names.TryGetValue(e.OtherId, out string other) ? other : "");
                case GameEventType.FreeThrow: return $"{who} 자유투 {(e.Made ? "성공" : "실패")}";
                case GameEventType.Substitution: return $"{who} 교체 투입";
                case GameEventType.Injury: return $"{who} 부상";
                case GameEventType.Timeout: return $"{(e.Team == GameResult.HomeSide ? HomeTeam : AwayTeam).Identity.KoreanName} 작전 타임";
                default: return null;
            }
        }

        private static string TurnoverLine(GameEvent e, string who)
        {
            if (e.Style == PlayStyle.ThreeSeconds) return $"{who} 3초 바이올레이션";
            if (e.Style == PlayStyle.ThreeSecondsJammed) return $"{who} 3초 바이올레이션 (수비에 막혀 못 나옴)";
            if (e.Style == PlayStyle.Backcourt) return $"{who} 백코트 바이올레이션";
            return $"{who} 턴오버";
        }

        // 테크니컬·플래그런트 자유투는 NBA처럼 레인에 서지 않고, 던진 뒤 공격권이 정해져 있다 (중계에 적는다)
        private static string FoulLine(GameEvent e, string who, string other)
        {
            switch (e.Style)
            {
                case PlayStyle.Charge: return $"{who} 공격자 파울";
                case PlayStyle.NoCharge: return $"{who} 수비자 파울 (노 차지 존)";
                case PlayStyle.DefensiveThreeSeconds: return $"{who} 수비 3초 · 테크니컬 ({other} 자유투 1개 · 공격권 유지)";
                case PlayStyle.Technical: return $"{who} 테크니컬 파울 ({other} 자유투 1개 · 공격권은 그대로)";
                case PlayStyle.Flagrant: return $"{who} 플래그런트 파울 ({other} 자유투 2개 · 공격권은 파울당한 팀)";
                default: return $"{who} 파울";
            }
        }

        // 골밑 슛은 마무리 종류로 (레이업·골밑슛·풋백슛·덩크·풋백 덩크): 중계·연출과 같은 기준이다 (RimFinishes)
        private string ShotLabel(GameEvent e, int index)
        {
            if (e.Style == PlayStyle.AlleyOop) return e.Dunk ? "앨리웁 덩크" : "앨리웁 골밑슛";
            if (e.Style == PlayStyle.EuroStep || e.Style == PlayStyle.DropStep)   // 판 36: 기술 이름 + 마무리
                return $"{(e.Style == PlayStyle.EuroStep ? "유로스텝" : "드롭스텝")} {RimFinishes.Name(RimFinishes.Of(_result.Events, index), e.Dunk)}";
            if (e.Shot == ShotKind.Rim) return RimFinishes.Name(RimFinishes.Of(_result.Events, index), e.Dunk);
            if (e.Dunk) return "덩크";
            if (e.Style == PlayStyle.StepBack) return "스텝백 점퍼";
            if (e.Style == PlayStyle.SideStep) return "사이드스텝 점퍼";
            if (e.Style == PlayStyle.Turnaround) return "턴어라운드 점퍼";
            if (e.Style == PlayStyle.Fadeaway) return "페이더어웨이";
            return e.Shot == ShotKind.Three ? "3점슛" : RimFinishes.PaintName(e) ?? "중거리슛";
        }

        // 소리 시점과 점프: 이벤트는 프레임 사이에 기록되므로, 앞 프레임에서 다음 프레임으로 가는 동안 일어난 것으로 푼다
        private void BuildCues()
        {
            int next = 0;
            for (int f = 0; f < FrameCount; f++)
            {
                int upTo = f == LastFrame ? _result.Events.Count : _trace.EventCount(f);
                int from = Mathf.Max(0, f - 1);
                bool whistled = false;
                int freeThrows = 0;
                for (; next < upTo; next++)
                {
                    _eventLeg[next] = from;
                    _eventAt[next] = from + EventShare;
                    AddCue(next, from, ref whistled, ref freeThrows);
                }
                if (_tipLeg[from]) _frameSeconds[from] = TipFrameSeconds;   // 같은 프레임의 패스·슛이 길이를 덮어쓰지 않게
            }
            // 자유투 대형: 슛 없이 레인으로 서는 프레임은 1초 동안 (선수 빠르기와 상관없이 제자리로 곧장 간다)
            for (int f = 1; f < FrameCount; f++)
            {
                if (_ftLeg[f] && !_ftLeg[f - 1] && !_shotLeg[f - 1] && !_tipLeg[f - 1]) _frameSeconds[f - 1] = FreeThrowLineUpSeconds;
            }
            AddSideHops();   // 스텝백·사이드스텝: 뛰며 살짝 뜬다
            _cues.Sort((a, b) => a.At.CompareTo(b.At));
        }

        public const float FreeThrowLineUpSeconds = 1.0f;   // 자유투 레인으로 서는 데 걸리는 시간
        private const float EventShare = 0.5f;              // 따로 정하지 않은 이벤트(패스·스틸 등)는 프레임 사이 가운데에서 일어난다
        private const float TimeoutAfterShot = 0.15f;       // 작전 타임: 공이 림에 닿고 이만큼 뒤 (아니면 휘슬 뒤)에 선수들이 벤치로 간다

        // 이벤트 e가 일어나는 프레임 사이 (앞 프레임 번호)와 화면에서 일어나는 재생 위치
        public int EventLeg(int e) => _eventLeg[e];
        public float EventAt(int e) => _eventAt[e];
        public int EventCount => _eventAt.Length;

        public int PlayerId(int frame, int side, int slot) => _trace.PlayerId(frame, side, slot);

        // 앞 프레임에서 frame으로 오는 동안 공 가진 선수가 한 돌파 동작 (SpatialTrace.Move*)과 그 선수 (공이 떠 있으면 0)
        public int HandlerMoveAt(int frame) => _trace.HandlerMove(Mathf.Clamp(frame, 0, LastFrame));
        public int HolderIdAt(int frame) => _trace.BallHolderId(Mathf.Clamp(frame, 0, LastFrame));

        // 앞 프레임에서 이 프레임으로 오는 동안 스크린을 걸어 수비를 막은 선수 (없으면 0)
        public int ScreenerIdAt(int frame) => _trace.ScreenerId(Mathf.Clamp(frame, 0, LastFrame));
        public int TimeDsAt(int frame) => _trace.TimeDs(Mathf.Clamp(frame, 0, LastFrame));
        public bool IsShotLeg(int f) => f >= 0 && f <= LastFrame && _shotLeg[f];

        // 프레임 f → f+1 사이에 쿼터가 바뀐다 (점프볼로 시작하는 연장은 점프볼 연출로 이어진다)
        public bool CrossesPeriod(int f) => f >= 0 && f < LastFrame && _period[f] != _period[f + 1];

        // 프레임 f → f+1 사이에 작전 타임이 있다
        public bool HasTimeout(int f)
        {
            if (f < 0 || f > LastFrame) return false;
            foreach (GameEvent e in EventsBefore(Mathf.Min(f + 1, LastFrame))) if (e.Type == GameEventType.Timeout) return true;
            return false;
        }

        // 작전 타임으로 선수들이 벤치로 가기 시작하는 재생 위치 (그 프레임 사이의 비율): 슛이 있으면 공이 림에 닿은 뒤, 아니면 휘슬 뒤.
        // 같은 프레임 사이의 앞 이벤트(리바운드·스틸 등)가 더 늦게 보이면 그 뒤에 간다 (벤치에 닿았을 때 작전 타임이 이미 보이게)
        public float TimeoutAt(int f) => _timeoutAt.TryGetValue(f, out float at) ? at : BaseTimeoutAt(f);

        private float BaseTimeoutAt(int f) => IsShotLeg(f) ? Mathf.Min(MaxTimeoutAt, RimAt(f) + TimeoutAfterShot) : WhistleAt + 0.05f;

        private const float MaxTimeoutAt = 0.95f;
        private readonly Dictionary<int, float> _timeoutAt = new Dictionary<int, float>();

        // 같은 프레임 사이에서 이 이벤트보다 앞에 기록된 이벤트가 화면에 보이는 가장 늦은 비율
        private float LatestBefore(int index, int from)
        {
            float latest = 0f;
            for (int k = index - 1; k >= 0 && _eventLeg[k] == from; k--) latest = Mathf.Max(latest, _eventAt[k] - from);
            return latest;
        }

        private void AddCue(int index, int from, ref bool whistled, ref int freeThrows)
        {
            GameEvent e = _result.Events[index];
            switch (e.Type)
            {
                case GameEventType.Shot:
                    AddShotCue(e, index, from);
                    break;
                case GameEventType.Block:
                    AddJump(e.PlayerId, from + BlockHitAt);
                    _eventAt[index] = from + BlockHitAt;
                    break;
                case GameEventType.Rebound:
                    _eventAt[index] = AddReboundJumps(e, index, from);
                    break;
                case GameEventType.Substitution:
                    _eventAt[index] = from;   // 들어오는 선수는 그 프레임 사이 처음부터 코트에 있다
                    break;
                case GameEventType.TacticCard when !e.IsLive:
                    _eventAt[index] = CrossesPeriod(from) ? from + 1 : from;   // 쿼터 작전은 새 쿼터 대형에서 보인다
                    break;
                case GameEventType.Pass:
                    _passLeg[from] = !_shotLeg[from];
                    _handoffLeg[from] = _passLeg[from] && e.Style == PlayStyle.Handoff && !_tipLeg[from];   // 판 36
                    if (_passLeg[from] && e.Style == PlayStyle.LeadPass && !_tipLeg[from])   // 점프볼 프레임에 바로 준 패스는 점프볼 연출이 우선
                    {
                        _leadLeg[from] = true;   // 빈 공간으로 찔러 넣는 공, 뛰어 들어가 받는 동료
                        _frameSeconds[from] = LeadSeconds(from, e.OtherId);   // 달려 들어가는 빠르기 그대로 (늘리면 걷는 것처럼 보인다)
                    }
                    break;
                case GameEventType.PeriodStart when e.Period == 1 || e.Period > RegulationPeriods:
                    // 점프볼 (2~4쿼터는 인바운드로 시작)
                    _eventAt[index] = CrossesPeriod(from) ? from + 1 : from;
                    _tipLeg[from] = true;
                    _frameSeconds[from] = TipFrameSeconds;
                    AddJump(TipJumper(Mathf.Min(from + 1, LastFrame), GameResult.HomeSide), from + TipJumpAt);
                    AddJump(TipJumper(Mathf.Min(from + 1, LastFrame), GameResult.AwaySide), from + TipJumpAt);
                    break;
                case GameEventType.PeriodStart:
                    _eventAt[index] = CrossesPeriod(from) ? from + 1 : from;
                    break;
                case GameEventType.FreeThrow:
                {
                    _shotLeg[from] = true;
                    _ftLeg[from] = true;
                    _passLeg[from] = false;
                    _frameSeconds[from] = FreeThrowFrameSeconds;   // 자유투는 하나마다 제 프레임이 있다
                    float land = Mathf.Min(from + RimLegShare + freeThrows * FreeThrowGap, LastFrame);
                    _cues.Add(new PlayCue(land, e.Made ? PlayCueKind.FreeThrowMade : PlayCueKind.FreeThrowMissed));
                    _eventAt[index] = land;
                    freeThrows++;
                    break;
                }
                case GameEventType.Timeout:
                    // 작전 타임: 휘슬 대신 버저, 선수들이 벤치로 가기 시작할 때 (재생 화면이 그 자리에서 벤치로 보낸다)
                    _timeoutAt[from] = Mathf.Min(MaxTimeoutAt, Mathf.Max(BaseTimeoutAt(from), LatestBefore(index, from)));
                    _eventAt[index] = from + _timeoutAt[from];
                    _cues.Add(new PlayCue(_eventAt[index], PlayCueKind.Buzzer));
                    break;
                case GameEventType.Foul:
                case GameEventType.Turnover when !IsSteal(index):
                    _eventAt[index] = from + WhistleAt;
                    if (!whistled) _cues.Add(new PlayCue(from + WhistleAt, PlayCueKind.Whistle));
                    whistled = true;
                    break;
                case GameEventType.PeriodEnd:
                    // 쿼터 마지막 프레임에 울린다 (다음 쿼터로 넘어가는 동안이 아니라)
                    _eventAt[index] = from;
                    _cues.Add(new PlayCue(from, PlayCueKind.Buzzer));
                    break;
            }
        }

        private void AddShotCue(GameEvent e, int index, int from)
        {
            _shotLeg[from] = true;
            _passLeg[from] = false;
            _leadLeg[from] = false;   // 같은 프레임 사이에 슛까지 했으면 슛 연출이 우선
            _shooter[from] = e.PlayerId;
            _shotTeam[from] = e.Team;
            _frameSeconds[from] = e.Shot == ShotKind.Three ? ThreeFrameSeconds : e.Shot == ShotKind.Mid ? MidFrameSeconds : RimFrameSeconds;
            if (e.Dunk && e.Made)
            {
                _dunker[from] = e.PlayerId;
                _frameSeconds[from] = DunkFrameSeconds;
                if (e.Style == PlayStyle.AlleyOop && from > 0 && _passLeg[from - 1])
                {
                    // 앨리웁: 앞 프레임의 패스를 림 옆으로 띄운다. 받는 선수의 점프는 꽂는 시점(RimAt) 하나뿐: 받을 때 오르는 중이고 바로 꽂는다 (따로 뛰면 공중에 너무 오래 있다)
                    _lobLeg[from - 1] = true;
                    _leadLeg[from - 1] = false;   // 리드 패스가 앨리웁이 되면 로브 연출이 우선
                    _frameSeconds[from - 1] = LobFrameSeconds;
                }
            }
            bool blocked = index + 1 < _result.Events.Count && _result.Events[index + 1].Type == GameEventType.Block;
            bool fade = e.Style == PlayStyle.Fadeaway && !blocked && !(e.Dunk && e.Made);
            _fadeLeg[from] = fade;
            // 보통 슛은 공을 잡고 모았다가 뛰어 놓는다 (앞 프레임에서 미리 떠 있으면 공중에서 받아 공중에서 쏘는 것처럼 보인다). 점프슛은 그 자리에 선다
            bool release = !blocked && !fade && !(e.Dunk && e.Made) && !_tipLeg[from];
            _releaseLeg[from] = release;
            // 훅슛은 공을 몸 뒤로 돌렸다 머리 위로 늦게 놓고, 플로터는 골대로 가며 일찍 띄운다 (계산은 그대로, 화면 연출만)
            _hookLeg[from] = release && e.Style == PlayStyle.Hook;
            _floaterLeg[from] = release && e.Style == PlayStyle.Floater;
            _standLeg[from] = release && e.Shot != ShotKind.Rim && !_floaterLeg[from];
            // 레이업: 골대로 달려가 뛰어올라 공을 높이 올려 놓는다. 제자리 골밑슛·풋백·앨리웁은 그 자리에서 뛰어 바로 올린다 (중계와 같은 기준: RimFinishes)
            _layupLeg[from] = release && e.Shot == ShotKind.Rim && e.Style != PlayStyle.AlleyOop
                && RimFinishes.Of(_result.Events, index) == RimFinish.Layup;
            MarkSkillShot(e, index, from, release);   // 판 36: 유로스텝·드롭스텝·뱅크샷
            float shotFeet = Vector2.Distance(ShotSpot(from, e), CourtLayout.Basket(DirectionOf(e.Team)));
            if (release || fade) _frameSeconds[from] = ShotFrameSeconds(shotFeet, fade);
            if (_hookLeg[from] || _floaterLeg[from]) _frameSeconds[from] = ShotFrameSeconds(shotFeet, ReleaseAt(from));
            if (_layupLeg[from]) _frameSeconds[from] = LayupFrameSeconds;
            if (_turnLeg[from]) _frameSeconds[from] = ShotFrameSeconds(shotFeet, TurnReleaseAt);
            if (_dropLeg[from]) _frameSeconds[from] = ShotFrameSeconds(shotFeet, DropReleaseAt);
            if (_layupLeg[from]) AddJump(e.PlayerId, from + LayupReleaseAt, LayupReleaseAt - LayupTakeoffAt, LayupLandAt - LayupReleaseAt);
            else if (_hookLeg[from]) AddJump(e.PlayerId, from + HookReleaseAt, ShotRise, ShotFall, HookJumpHeight);
            else if (_floaterLeg[from]) AddJump(e.PlayerId, from + FloaterReleaseAt, FloaterReleaseAt, ShotFall, FloaterJumpHeight);
            else if (_dropLeg[from]) AddJump(e.PlayerId, from + DropReleaseAt, ShotRise, ShotFall);
            else if (_turnLeg[from]) AddJump(e.PlayerId, from + TurnReleaseAt, ShotRise, ShotFall);
            else if (release) AddJump(e.PlayerId, from + ShotReleaseAt, ShotRise, ShotFall);
            else AddJump(e.PlayerId, e.Dunk && e.Made ? from + RimAt(from) : fade ? from + FadeReleaseAt : from);
            if (blocked)
            {
                _blockLeg[from] = true;
                _cues.Add(new PlayCue(from + BlockHitAt, PlayCueKind.Block));
                _eventAt[index] = from + BlockHitAt;
                return;
            }
            float land = ViaRim(from) ? from + RimAt(from) : from + 1f;   // 빗나간 슛도 림에 닿는 그때 소리가 난다
            _eventAt[index] = e.Dunk && e.Made ? from + RimAt(from) : land;   // 점수·중계는 공이 림에 닿을 때
            if (e.Dunk)
            {
                _cues.Add(new PlayCue(e.Made ? from + RimAt(from) : land, PlayCueKind.Dunk));
                return;
            }
            if (_bankLeg[from]) _cues.Add(new PlayCue(BankBoardAt(from), PlayCueKind.Board));   // 뱅크샷: 보드에 닿는 소리, 그다음 림·그물
            PlayCueKind sound = !e.Made ? PlayCueKind.Rim : e.Shot == ShotKind.Rim ? PlayCueKind.SwishNear : PlayCueKind.SwishFar;
            _cues.Add(new PlayCue(land, sound));
            if (!e.Made) return;
            bool big = e.Style == PlayStyle.BuzzerBeater || e.Style == PlayStyle.AlleyOop || IsClutch(from);
            if (big) _cues.Add(new PlayCue(land, PlayCueKind.BigCheer));
            else if (e.Shot == ShotKind.Three) _cues.Add(new PlayCue(land, PlayCueKind.Cheer));
        }

        // 슛을 쏜 자리: 슈터의 그 프레임 자리 (코트에 없으면 공 자리)
        private Vector2 ShotSpot(int from, GameEvent e)
        {
            int slot = SlotOf(from, e.Team, e.PlayerId);
            return slot >= 0 ? PlayerAt(from, e.Team, slot) : _ball[from];
        }

        private void AddJump(int playerId, float peak, float rise = JumpHalfFrames, float fall = JumpHalfFrames, float height = 1f)
        {
            if (!_jumps.TryGetValue(playerId, out List<Vector4> jumps)) _jumps[playerId] = jumps = new List<Vector4>();
            jumps.Add(new Vector4(peak, rise, fall, height));
        }

        // 리바운드: 튄 공이 내려와 손에 닿는 순간(그 프레임 사이 끝 무렵) 뛰어 잡는다. 떨어질 곳 가까이 있던 선수들도 함께 뛰어 다툰다.
        // 같은 프레임 사이에 뒤이은 일(풋백·패스 등)이 있으면 예전처럼 앞쪽에서 잡는다 (중계 순서가 바뀌지 않게)
        private const float ReboundCatchAt = 0.9f;
        private const float ReboundRise = 0.7f, ReboundFall = 0.5f;
        private const float ContestReach = 8f;      // 떨어질 곳에서 이 안에 있던 선수가 함께 뛴다 (피트)
        private const int ContestJumpers = 3;
        private const float ContestLead = 0.08f;    // 다투는 선수는 조금 먼저 뛴다
        private const float ContestHeight = 0.8f;

        private float AddReboundJumps(GameEvent e, int index, int from)
        {
            int to = Mathf.Min(from + 1, LastFrame);
            bool last = index + 1 >= (to == LastFrame ? _result.Events.Count : _trace.EventCount(to));
            float at = from + (last && _caromEnd[from] > 0 ? ReboundCatchAt : ReboundJumpAt);
            AddJump(e.PlayerId, at, ReboundRise, ReboundFall);
            if (last && _caromEnd[from] > 0) AddReboundRead(e.PlayerId, e.Offensive, from, at);   // 떨어질 곳에 먼저 가서 제자리에서 뛴다
            Vector2 spot = _ball[from];
            var near = new List<(float d, int id)>();
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = _trace.PlayerId(to, side, slot);
                    if (id == 0 || id == e.PlayerId) continue;
                    float d = (PlayerAt(to, side, slot) - spot).magnitude;
                    if (d <= ContestReach) near.Add((d, id));
                }
            }
            foreach ((float _, int id) in near.OrderBy(x => x.d).Take(ContestJumpers)) AddJump(id, at - ContestLead, ReboundRise, ReboundFall, ContestHeight);
            return at;
        }

        // ── 레인 없는 자유투 (테크니컬·플래그런트·수비 3초) ──
        // 실제 경기처럼 아무도 레인에 서지 않고, 나머지 선수들은 슈터 뒤 3점 선 밖에 반원으로 늘어선다. 끝나면 원래 자리로 돌아간다
        public const float NoLaneLineUpSeconds = 1.6f;   // 3점 선 밖으로 걸어가는 데 걸리는 시간
        private const float StandRadius = 28f;           // 림에서 피트 (3점 선 23.75ft 바로 밖)
        private const float StandSpanDegrees = 55f;      // 코트 가운데 쪽 축에서 좌우로 (사이드라인 안쪽에 남게)
        private const float StandReturnAt = 0.35f;       // 마지막 자유투를 놓은 뒤 이때부터 돌아간다

        // 프레임 f → f+1 자유투가 레인 없이 던지는 자유투인가
        public bool IsNoLaneFreeThrow(int f) => _noLaneFt.Contains(f);

        // 그 자유투 프레임에 선수 id가 서는 자리 (슈터·없는 선수면 false)
        public bool StandSpot(int f, int id, out Vector2 spot)
        {
            spot = default;
            return _standSpots.TryGetValue(f, out Dictionary<int, Vector2> spots) && spots.TryGetValue(id, out spot);
        }

        // 자유투 동안 레인 밖 선수가 서는 자리. 레인 없는 자유투는 슈터 말고 모두, 보통 자유투는 레인 네 자리에 선 선수 말고 나머지
        // (시뮬은 레인 밖 둘을 골대 정면 22·24ft에 겹쳐 세워 한 명이 가려 보였다: 화면에서는 3점 선 밖 반원에 벌려 세운다)
        private void BuildFreeThrowStands()
        {
            var noLane = new HashSet<int>();
            var lane = new HashSet<int>();
            for (int i = 0; i < _result.Events.Count; i++)
            {
                if (_result.Events[i].Type != GameEventType.FreeThrow || !_ftLeg[_eventLeg[i]]) continue;
                if (AfterNoLaneFoul(i)) noLane.Add(_eventLeg[i]);
                else lane.Add(_eventLeg[i]);
            }
            Dictionary<int, Vector2> spots = null;
            for (int f = 0; f < FrameCount; f++)
            {
                bool isNoLane = noLane.Contains(f);
                if (!isNoLane && !lane.Contains(f)) continue;
                bool first = f == 0 || (isNoLane ? !noLane.Contains(f - 1) : !lane.Contains(f - 1));
                if (first)
                {
                    spots = StandSpotsAt(f, keepLane: !isNoLane);
                    if (isNoLane && f > 0 && !_shotLeg[f - 1] && !_tipLeg[f - 1]) _frameSeconds[f - 1] = NoLaneLineUpSeconds;
                }
                _standSpots[f] = spots;
                if (isNoLane) _noLaneFt.Add(f);
                // 마지막 레인 없는 자유투: 리바운드 없는 죽은 공. 그 프레임을 늘려 선수들이 인바운드 자리로 걸어가게 한다
                // (그 사이에 슛이 같이 기록된 프레임은 빼고: 자유투 뒤 바로 이어진 슛은 평소대로 보여 준다)
                if (isNoLane && !noLane.Contains(f + 1) && _rimSide[f] >= 0 && _dunker[f] == 0 && f + 1 < FrameCount
                    && !EventsBefore(f + 1).Any(e => e.Type == GameEventType.Shot))
                {
                    _deadAfterFt[f] = true;   // 선수들이 걷는 시간은 BuildDeadBallTails가 이 프레임 뒷부분을 늘려 준다
                }
            }
        }

        private readonly HashSet<int> _noLaneFt = new HashSet<int>();

        // 레인 자리 (공격 좌표, 0.1ft): 시뮬의 LineUpForFreeThrow가 세우는 칸.
        // 옛 대형 x ±7ft · y 2 / 5.5 / 9ft, 규칙 판 36 NBA 대형 x ±9ft · y 4.3 / 7.3 / 10.3ft (SpatialTuning.LaneSpaceX · LaneLowY · LaneSecondY · LaneThirdY).
        // (2026-11-18 사용자: 판 36 대형을 몰라 레인 선수까지 모두 3점 선 밖으로 옮겨 슈팅 파울 자유투가 테크니컬처럼 보였다)
        private static readonly int[] OldLaneY = { 20, 55, 90 }, NbaLaneY = { 43, 73, 103 };
        private const int OldLaneX = 70, NbaLaneX = 90;

        private bool OnLaneSpot(int f, int side, int slot)
        {
            int x = Mathf.Abs(_trace.X(f, side, slot)), y = _trace.Y(f, side, slot);
            return (x == OldLaneX && System.Array.IndexOf(OldLaneY, y) >= 0) || (x == NbaLaneX && System.Array.IndexOf(NbaLaneY, y) >= 0);
        }

        // 바로 앞 파울이 레인을 쓰지 않는 파울인가 (사이의 자유투·교체·작전 타임은 건너뛴다)
        private bool AfterNoLaneFoul(int index)
        {
            for (int k = index - 1; k >= 0; k--)
            {
                GameEvent e = _result.Events[k];
                if (e.Type == GameEventType.FreeThrow || e.Type == GameEventType.Substitution || e.Type == GameEventType.Timeout) continue;
                return e.Type == GameEventType.Foul && (e.Style == PlayStyle.Technical || e.Style == PlayStyle.Flagrant || e.Style == PlayStyle.DefensiveThreeSeconds);
            }
            return false;
        }

        // 슈터가 쏘는 림 기준으로 3점 선 밖 반원에 나머지 선수를 원래 좌우 순서대로 늘어세운다 (서로 엇갈려 지나가지 않게)
        private Dictionary<int, Vector2> StandSpotsAt(int f, bool keepLane)
        {
            int shooter = _trace.BallHolderId(f);
            Vector2 shooterAt = _ball[f];
            var others = new List<(int id, Vector2 at)>();
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = _trace.PlayerId(f, side, slot);
                    Vector2 at = PlayerAt(f, side, slot);
                    if (id == shooter) shooterAt = at;
                    else if (id != 0 && !(keepLane && OnLaneSpot(f, side, slot))) others.Add((id, at));
                }
            }
            Vector2 rim = CourtLayout.Basket(shooterAt.x >= 0f ? 1 : -1);
            Vector2 axis = -rim.normalized;                   // 림에서 코트 가운데 쪽
            var perp = new Vector2(-axis.y, axis.x);
            var spots = new Dictionary<int, Vector2>();
            List<(int id, Vector2 at)> ordered = others.OrderBy(o => Vector2.Dot(o.at, perp)).ToList();
            for (int i = 0; i < ordered.Count; i++)
            {
                float angle = Mathf.Lerp(-StandSpanDegrees, StandSpanDegrees, (i + 0.5f) / ordered.Count) * Mathf.Deg2Rad;
                var dir = new Vector2(axis.x * Mathf.Cos(angle) - axis.y * Mathf.Sin(angle), axis.x * Mathf.Sin(angle) + axis.y * Mathf.Cos(angle));
                spots[ordered[i].id] = rim + dir * StandRadius;
            }
            return spots;
        }

        // 레인 없는 자유투 동안의 자리: 들어갈 때 걸어가 서고, 자유투 사이에는 그대로, 마지막 자유투를 놓으면 원래 자리로
        private bool StandPose(int id, int side, int from, int to, float t, Vector2 start, Vector2 end, out Vector2 pose)
        {
            pose = default;
            if (_deadAfterFt[from] && id == ShooterOf(from))
            {
                // 레인 없는 마지막 자유투의 슈터: 공이 림에 닿을 때까지 라인에 있다가, 다른 선수들과 같이 인바운드 자리로 걷는다
                float rimAt = RimAt(from);
                pose = t < rimAt ? start : Vector2.Lerp(start, end, Mathf.SmoothStep(0f, 1f, (t - rimAt) / (1f - rimAt)));
                return true;
            }
            bool atFrom = StandSpot(from, id, out Vector2 fromSpot);
            bool atTo = StandSpot(to, id, out Vector2 toSpot) && to != from;
            if (!atFrom && !atTo) return false;
            if (atFrom && atTo) pose = fromSpot;
            else if (atTo && WaitsForRim(from))
            {
                // 슛하다 파울을 얻어 자유투로 이어진다: 슛이 떠 있는 동안은 결과를 모르고(평소 슛과 같다), 림에 닿은 뒤 자유투 자리로
                float rimAt = RimAt(from);
                Vector2 waited = RimWaitPose(id, side, from, Mathf.Min(t, rimAt), start, end);
                pose = t < rimAt ? waited : Vector2.Lerp(waited, toSpot, Mathf.SmoothStep(0f, 1f, (t - rimAt) / (1f - rimAt)));
            }
            else if (atTo) pose = Vector2.Lerp(start, toSpot, Mathf.SmoothStep(0f, 1f, t));
            else
            {
                // 마지막 자유투: 공이 림에 닿을 때까지는 그 자리 (결과를 보고 움직인다)
                float back = Mathf.Max(StandReturnAt, RimAt(from));
                pose = t < back ? fromSpot : Vector2.Lerp(fromSpot, end, Mathf.SmoothStep(0f, 1f, (t - back) / (1f - back)));
            }
            return true;
        }

        private bool IsSteal(int index) => index + 1 < _result.Events.Count && _result.Events[index + 1].Type == GameEventType.Steal;

        private bool IsClutch(int frame) => _period[frame] >= RegulationPeriods && _clockDs[frame] <= ClutchDs && Mathf.Abs(_home[frame] - _away[frame]) <= ClutchMargin;

        // 프레임이 속한 쿼터와 남은 시간: 쿼터 끝 이벤트의 시각에서 거꾸로 잰다
        private void BuildClock()
        {
            List<GameEvent> ends = _result.Events.Where(e => e.Type == GameEventType.PeriodEnd).ToList();
            int index = 0;
            for (int f = 0; f < FrameCount; f++)
            {
                int time = _trace.TimeDs(f);
                while (index < ends.Count - 1 && time > ends[index].TimeDs) index++;
                _period[f] = ends.Count == 0 ? 1 : ends[index].Period;
                _clockDs[f] = ends.Count == 0 ? 0 : Mathf.Max(0, ends[index].TimeDs - time);
            }
        }
    }
}
