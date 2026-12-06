using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    public enum BallAct
    {
        Hold,   // Holder가 From → To로 드리블
        Pass,   // Holder → Receiver (Holder 0 = From 자리에서: 리바운드·인바운드)
        Shot,   // Holder가 From에서 던진다
        Dead,   // 공이 From에 멈춰 있다 (점프볼 전·쿼터 끝)
    }

    // 수비 방식 (작전 카드): 맨투맨, 2-3 지역 방어, 박스앤원
    public enum DefenseScheme
    {
        Man,
        Zone,
        BoxAndOne,
    }

    // 대본의 한 토막: 이 시간 동안 공이 어떻게 움직이고 공격수가 어디로 가는지 (좌표는 월드)
    public sealed class Beat
    {
        public int StartDs, EndDs;
        public int Side = -1;     // 공격 팀 (0 홈, 1 원정, -1 = 없음)
        public int Dir = 1;       // 공격 방향 (+1 = 오른쪽 골대)
        public BallAct Ball;
        public int Holder, Receiver;
        public Vector2 From, To;
        public bool Made;
        public bool Three;        // 3점슛 토막: 슈터는 선 밖에서 공을 놓는다
        public bool PullUp;       // 점프슛·3점슛 토막: 슈터가 멈춘 뒤 공을 놓는다
        public bool Dunk;         // 들어간 덩크: 넣은 선수가 잠시 림에 매달린다
        public bool StepBack;     // 스텝백: 파고들다 급히 멈춰 뒤로 빠지는 토막들과 그 슛 토막. 슈터가 평소보다 날카롭게 방향을 바꾼다
        public int StepBackDefender;   // 스텝백 슛 토막에서 안쪽에 남겨진 수비수 (0 = 없음)
        public float ArriveBy;    // 드리블 토막: 이 진행까지 도착하고 남은 시간은 멈춰 선다 (0 = 토막 끝까지 움직인다)
        public int EventDs = -1;  // 기록된 슛·자유투 묶음의 시각 (점수는 이때 이미 올라가 있다)
        public int Points;        // 이 토막의 슛·자유투가 넣는 점수 (공이 림에 닿는 토막 끝까지 점수판에 늦춰 보인다)
        public bool Transition;   // 속공·빠른 전환: 수비수는 뒤늦게 돌아온다
        public bool Sprint;       // 속공 질주: 공 가진 선수가 처음에 전력으로 달리고, 수비는 공을 뒤쫓는다
        public bool Inbound;      // 인바운드 패스 (Holder = 줄 밖에서 넣는 선수, Receiver = 받는 선수)
        public bool Rattle;       // 팁인 전 리바운드: 공이 림 위에서 튀다가 뛰어오른 선수 손에 들어간다
        public ReplayFrame CourtFrame;   // 이 토막에서 코트 위 선수를 읽을 기록 (같은 시각의 교체보다 먼저인 슛·자유투는 그 기록 기준. 없으면 지금 기록)
        public bool WalkToLine;   // 묶음의 첫 자유투: 선수들이 자유투 자리에 설 때까지 시계를 멈춘다
        public bool FreeThrow;    // 자유투 토막
        public int Blocker;       // 슛을 막는 수비수 (0 = 없음): 슈터 앞에서 함께 뛰어 공을 쳐 낸다
        public Vector2 BlockTo;   // 쳐 낸 공이 떨어지는 자리 (코트 안, 리바운드 잡는 선수 쪽). 리바운드는 여기서 이어진다
        public int Rusher;        // 이 토막에서 전력으로 달려갈 선수 (리바운드를 잡으러 미리 움직인다)
        public int Jumper;        // 이 토막에서 점프하는 선수 (0 = 없음): 슈터는 공을 놓을 때, 리바운더는 공을 잡을 때
        public float JumpAt;      // 점프 꼭대기 (토막 진행 0~1)
        public DefenseScheme Scheme;   // 수비 팀 작전 카드에 따른 수비 방식
        public int Ace;                // 박스앤원이 따라붙는 공격 팀 에이스 (0 = 없음)
        public bool Deny;              // 클러치: 공 없는 선수에게 공이 가지 못하게 공과 그 선수 사이에 붙는다
        public bool Press;             // 풀코트 프레스: 백코트에서도 물러나지 않고 붙는다
        public readonly Dictionary<int, Vector2> Spots = new Dictionary<int, Vector2>();
        public readonly Dictionary<int, Vector2> DefSpots = new Dictionary<int, Vector2>();   // 이 토막에서 정해 둔 수비수 자리 (스크린 대응·더블팀·자유투)

        public float U(float ds) => EndDs <= StartDs ? 1f : Mathf.Clamp01((ds - StartDs) / (EndDs - StartDs));
    }

    // 시계를 멈추는 순간: 자유투 자리로 걸어가는 동안(FreeThrow) 또는 작전 타임
    public readonly struct ReplayHold
    {
        public ReplayHold(int ds, bool freeThrow)
        {
            Ds = ds;
            FreeThrow = freeThrow;
        }

        public int Ds { get; }
        public bool FreeThrow { get; }
    }

    // 이벤트 로그 → 공격 단위 플레이 대본. 시뮬 이벤트는 공격 끝(패스·슛·턴오버)에 몰려 있으므로 그 사이를 만들어 채운다:
    // 하프라인 넘기기(수비 리바운드·스틸 뒤에는 빠르게 밀고 올라가고, 기록된 속공이면 바로 골밑으로 달린다) →
    // 하프코트 공격(볼 돌리기·픽앤롤·돌파 후 빼주기·포스트 엔트리·다운 스크린·컷, 수비는 스크린에 대응하고 더블팀·도움 수비를 간다) →
    // 기록된 마무리(실제 패서가 실제 슈터에게, 기록된 구역·시각에 슛). 자유투는 레인에 공수가 번갈아 선다.
    // 같은 경기면 늘 같은 대본이 나온다 (경기 seed로 고른다)
    public sealed partial class PlayScript
    {
        private const int PassDs = 5, ShotDs = 10, ReboundDs = 6, InboundDs = 14, FreeThrowDs = 14, TipDs = 12;
        private const int MinActionDs = 24;
        private const int TipInMaxDs = 35;     // 공격 리바운드 뒤 이 안에 다시 쏘면 팁인으로 보여 준다
        private const int TipShotDs = 5;       // 팁인 슛이 림까지 가는 시간
        private const int MinRattleDs = 8;     // 팁인 전 공이 림에서 튀는 최소 시간
        private const int DunkDs = 6;          // 덩크: 뛰어올라 림에 내리꽂는 시간
        private const float DunkReach = 2.5f;  // 덩크 때 슈터가 뛰어오르는 자리 (림에서 피트)
        private const float RelocateDistance = 9f;
        private const int SettleDs = 30;           // 공 없는 선수가 자리를 옮기면 이만큼 머문다 (공이 가까워지면 먼저 비킨다)
        private const float SettleMinMove = 1f;    // 이보다 작은 자리 변화는 옮긴 것으로 치지 않는다
        private const int BigRestDs = 30;          // 스크린·포스트 작전이 끝난 뒤 다음 스크린·포스트까지 쉬는 시간
        private const int DeadBallDs = 10;     // 공이 나간 뒤 넣는 선수가 줄로 가는 시간
        private const float ReboundSpreadDeg = 70f;   // 리바운드가 슛 방향에서 벗어날 수 있는 각도
        private const float StealReach = 2.5f;        // 스틸하는 선수가 공 가진 선수 앞에 붙는 거리

        private const float OutPastLine = 1.5f;   // 라인 밖으로 나간 공이 멈추는 거리 (피트)
        private const float BlockDeflect = 11f;   // 쳐 낸 공이 날아가는 최대 거리 (피트)
        private const float BlockDeflectLoose = 6f;   // 잡을 선수가 정해지지 않은 공이 옆으로 튀는 거리 (피트)
        private const float BlockReach = 5f;      // 슈터에서 골대 쪽으로 공이 막히는 거리 (피트)
        private const float BlockReachShare = 0.6f;   // 골대가 가까우면 슈터와 골대 사이 이 지점에서 막는다
        private Vector2? _blockedTo;              // 방금 블록된 공이 떨어진 자리 (리바운드가 여기서 시작)

        private readonly List<Beat> _beats = new List<Beat>();
        private readonly Dictionary<int, Beat> _shotBeats = new Dictionary<int, Beat>();   // 슛·자유투 기록 번호 → 그 공을 던지는 토막
        private readonly ReplayTimeline _t;
        private readonly Dictionary<int, Vector2> _pos = new Dictionary<int, Vector2>();   // 대본상 공격수 위치 (월드)
        private readonly Dictionary<int, int> _movedAt = new Dictionary<int, int>();       // 이번 공격에서 공 없는 선수가 마지막으로 자리를 옮긴 시각
        private int _now;                // 지금 만드는 토막의 시작 시각
        private int _bigRestUntil;       // 이 시각까지는 스크린·포스트 작전을 고르지 않는다
        private Rng _rng;
        private int _shotDir = 1;
        private ShotKind _lastShot = ShotKind.None;          // 마지막 슛 종류 (자유투 = None): 리바운드가 튀는 거리
        private Vector2 _lastShotAt = new Vector2(28.5f, 0f);  // 마지막 슛 자리 (공격 좌표): 리바운드가 튀는 방향
        private IReadOnlyList<int> _offense = new int[0];   // 지금 공격의 공격·수비 5명 (같은 슬롯끼리 맨투맨)
        private IReadOnlyList<int> _defense = new int[0];
        private bool _transition;                          // 지금 만드는 토막이 전환(속공·빠른 공격)인지
        private int _tipShooter;                           // 공중에서 잡아 바로 넣을 선수 (다음 슛이 팁인)
        private readonly Dictionary<int, Vector2> _breakBack = new Dictionary<int, Vector2>();   // 이번 속공에서 먼저 돌아가 골밑을 지키는 수비수 자리

        // 작전 카드 (이벤트에서 읽는다): 하프 계획 카드, 경기 중 1회 카드(그 하프), 작전 타임 작전(그 쿼터)
        private readonly List<TacticCardId>[] _planCards = { new List<TacticCardId>(), new List<TacticCardId>() };
        private readonly int[] _planTime = { -1, -1 };
        private readonly (TacticCardId card, int half)?[] _liveCard = new (TacticCardId, int)?[2];
        private readonly (TacticCardId? card, int period)?[] _override = new (TacticCardId?, int)?[2];
        private int _cardFrame;

        // 지금 만드는 공격의 연출 조건 (Add가 이 공격의 토막에 찍는다)
        private bool _stamp;
        private DefenseScheme _scheme;
        private int _ace;
        private bool _deny, _press, _switch;
        private HashSet<TacticCardId> _offCards = new HashSet<TacticCardId>();

        private PlayScript(ReplayTimeline timeline) => _t = timeline;

        public IReadOnlyList<Beat> Beats => _beats;

        public static PlayScript Build(ReplayTimeline timeline)
        {
            var script = new PlayScript(timeline);
            script.Run();
            script.CollectHolds();
            return script;
        }

        private readonly List<ReplayHold> _holds = new List<ReplayHold>();

        private void CollectHolds()
        {
            foreach (Beat b in _beats)
            {
                if (b.WalkToLine && b.EndDs > b.StartDs) _holds.Add(new ReplayHold(b.StartDs, true));
            }
            foreach (ReplayFrame f in _t.Frames)
            {
                if (f.Event.Type == GameEventType.Timeout) _holds.Add(new ReplayHold(f.TimeDs, false));
            }
            _holds.Sort((x, y) => x.Ds.CompareTo(y.Ds));
        }

        // from~to 사이의 다음 멈춤. done 시각의 멈춤은 이미 끝났다
        public bool NextHold(float from, float to, int done, out ReplayHold hold)
        {
            int start = (int)from;
            foreach (ReplayHold h in _holds)
            {
                if (h.Ds < start || h.Ds == done) continue;
                if (h.Ds > to) break;
                hold = h;
                return true;
            }
            hold = default;
            return false;
        }

        // 중계에 보일 마지막 기록: 공을 아직 던지지 않은 자유투의 결과(와 그 뒤 리바운드)는 미리 보이지 않는다
        public int FeedIndexAt(int index, float ds)
        {
            int shown = index;
            for (int k = index; k >= 0 && _t.Frames[k].TimeDs == _t.Frames[index].TimeDs; k--)
            {
                if (_t.Frames[k].Event.Type == GameEventType.FreeThrow && _shotBeats.TryGetValue(k, out Beat b) && b.EndDs > ds) shown = k - 1;
            }
            return shown;
        }

        // ds 시각의 토막 (시작이 ds 이하인 마지막 토막)
        public Beat At(float ds) => _beats[IndexAt(ds)];

        // 점수판에서 아직 빼 둘 점수 (홈, 원정): 기록상 이미 들어갔지만 공이 아직 날아가는 중인 슛·자유투.
        // 자유투 2개가 같은 시각에 기록돼도 하나씩 들어갈 때 올라간다
        // 슛·자유투 기록의 공이 림에 닿는 시각 (토막 끝). 파울 슛과 자유투는 기록 시각이 같아도 화면에서는 차례로 날아간다. 토막이 없으면 fallback
        public float LandDs(int frameIndex, float fallback) =>
            _shotBeats.TryGetValue(frameIndex, out Beat b) && b.EndDs > b.StartDs ? b.EndDs : fallback;

        public (int home, int away) PendingPoints(float ds)
        {
            int home = 0, away = 0;
            for (int k = IndexAt(ds); k < _beats.Count; k++)
            {
                Beat b = _beats[k];
                if (b.EventDs < 0 || b.EventDs > ds) break;
                if (b.EndDs <= ds || b.Points == 0) continue;
                if (b.Side == GameResult.HomeSide) home += b.Points;
                else away += b.Points;
            }
            return (home, away);
        }

        private int IndexAt(float ds)
        {
            int lo = 0, hi = _beats.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_beats[mid].StartDs <= ds) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        public static int DirOf(int side, int period)
        {
            int home = period <= 2 ? 1 : -1;
            return side == GameResult.HomeSide ? home : -home;
        }

        // ── 공격 나누기 ──

        private static readonly HashSet<GameEventType> BoundaryTypes = new HashSet<GameEventType>
        {
            GameEventType.PeriodStart, GameEventType.PeriodEnd, GameEventType.Shot, GameEventType.Turnover, GameEventType.Steal,
            GameEventType.Rebound, GameEventType.FreeThrow, GameEventType.Foul, GameEventType.BlockedOut,
        };

        private void Run()
        {
            IReadOnlyList<ReplayFrame> frames = _t.Frames;
            var clusters = new List<(int start, int end)>();   // 같은 시각 이벤트 묶음 [start, end)
            for (int i = 0; i < frames.Count;)
            {
                int j = i;
                while (j < frames.Count && frames[j].TimeDs == frames[i].TimeDs) j++;
                clusters.Add((i, j));
                i = j;
            }
            var bounds = clusters.Where(c => Enumerable.Range(c.start, c.end - c.start).Any(k => BoundaryTypes.Contains(frames[k].Event.Type))).ToList();

            for (int j = 0; j < bounds.Count; j++)
            {
                int start = frames[bounds[j].start].TimeDs;
                int end = j + 1 < bounds.Count ? frames[bounds[j + 1].start].TimeDs : _t.LengthDs;
                _rng = new Rng(_t.Result.Seed ^ (ulong)(j * 7919 + 17));
                _stamp = false;
                CatchUpCards(start);
                (int, int)? next = j + 1 < bounds.Count ? bounds[j + 1] : ((int, int)?)null;
                int t = Prelude(bounds[j], next, start, end);
                Possession(bounds[j], next, t, end);
            }
            if (_beats.Count == 0 || _beats[0].StartDs > 0) _beats.Insert(0, new Beat { StartDs = 0, EndDs = 0, Ball = BallAct.Dead });
        }

        // 묶음의 이벤트를 보여 주는 토막들 (슛·자유투가 날아가고, 리바운드·스틸로 공이 넘어간다). 끝 시각을 돌려준다
        private int Prelude((int start, int end) cluster, (int start, int end)? next, int t, int end)
        {
            var specs = new List<(Beat beat, int ds)>();
            bool tipIn = false;
            for (int k = cluster.start; k < cluster.end; k++)
            {
                ReplayFrame f = _t.Frames[k];
                GameEvent e = f.Event;
                switch (e.Type)
                {
                    case GameEventType.PeriodStart:
                        // 점프볼은 1쿼터와 연장만. 2~4쿼터는 공격권 있는 팀이 자기 쪽에서 인바운드로 시작한다
                        if (e.Period == 1 || e.Period > RegulationQuarters) specs.Add((TipBeat(f), TipDs));
                        break;
                    case GameEventType.Shot:
                    {
                        int dir = DirOf(e.Team, e.Period);
                        _shotDir = dir;
                        var b = new Beat { Side = e.Team, Dir = dir, Ball = BallAct.Shot, Holder = e.PlayerId, From = Spot(e.PlayerId, ShotFrom(e.PlayerId, e.Zone, e.Shot, dir)), Made = e.Made,
                            EventDs = t, Points = e.Made ? (e.Shot == ShotKind.Three ? 3 : 2) : 0 };
                        // 공중에서 잡은 그 자리에서 바로 밀어 넣는다
                        bool tipShot = _tipShooter == e.PlayerId;
                        if (tipShot) b.From = Spot(e.PlayerId, Pos(e.PlayerId, b.From));
                        if (e.Dunk) b.From = Spot(e.PlayerId, CourtLayout.Basket(dir) + (b.From - CourtLayout.Basket(dir)).normalized * DunkReach);
                        ApplyStepBack(b, dir);
                        _tipShooter = 0;
                        _lastShot = e.Shot;
                        _lastShotAt = ToAttack(b.From, dir);
                        b.Jumper = e.PlayerId;
                        b.JumpAt = tipShot ? 0f : e.Dunk ? 0.6f : e.Shot == ShotKind.Rim ? 0.25f : 0.15f;
                        b.Three = e.Shot == ShotKind.Three;
                        b.PullUp = e.Shot != ShotKind.Rim && !tipShot;
                        b.Dunk = e.Dunk && e.Made;
                        if (b.PullUp) LeadShooter(b);
                        b.Sprint = e.FastBreak && _beats.Count > 0 && _beats[_beats.Count - 1].Sprint;   // 속공 마무리: 수비는 끝까지 뒤쫓는다
                        if (b.Sprint)
                        {
                            foreach (var kv in _breakBack) b.DefSpots[kv.Key] = kv.Value;
                        }
                        b.CourtFrame = f;
                        b.Blocker = BlockerOf(cluster, k);
                        if (b.Blocker != 0)
                        {
                            // 블록: 공은 골대로 날아가다 슈터와 골대 사이에서 막힌다. 수비수는 미리 그 자리로 간다
                            Vector2 toRim = CourtLayout.Basket(dir) - b.From;
                            Vector2 contact = OnCourt(b.From + toRim.normalized * Mathf.Min(BlockReach, toRim.magnitude * BlockReachShare));
                            b.DefSpots[b.Blocker] = contact;
                            LeadIntoBlock(b.Blocker, contact, e.Team);
                        }
                        CrashSpots(b, f.OnCourt(e.Team), e.PlayerId, dir, ActiveCards(e.Team, e.Period).Contains(TacticCardId.ReboundFocus));
                        PlanRebound(cluster, k, b, dir);
                        _blockedTo = b.Blocker != 0 ? (GoesOut(cluster, k) ? OutOfBounds(b) : BlockLanding(b)) : (Vector2?)null;
                        if (b.Blocker != 0) b.BlockTo = _blockedTo.Value;
                        _shotBeats[k] = b;
                        specs.Add((b, tipShot ? TipShotDs : e.Dunk ? DunkDs : ShotDs));
                        break;
                    }
                    case GameEventType.FreeThrow:
                    {
                        int dir = DirOf(e.Team, e.Period);
                        _shotDir = dir;
                        var b = new Beat { Side = e.Team, Dir = dir, Ball = BallAct.Shot, Holder = e.PlayerId, From = Attack(new Vector2(28.5f, 0f), dir), Made = e.Made,
                            EventDs = t, Points = e.Made ? 1 : 0, FreeThrow = true, WalkToLine = !specs.Any(s => s.beat.FreeThrow) };
                        _lastShot = ShotKind.None;
                        _lastShotAt = new Vector2(28.5f, 0f);
                        b.CourtFrame = f;
                        LaneSpots(b, f.OnCourt(e.Team), f.OnCourt(1 - e.Team), e.PlayerId, dir);
                        _pos[e.PlayerId] = b.From;
                        _shotBeats[k] = b;
                        specs.Add((b, FreeThrowDs));
                        break;
                    }
                    case GameEventType.Rebound:
                    {
                        var b = new Beat { Side = e.Team, Dir = DirOf(e.Team, e.Period), Ball = BallAct.Pass, Holder = 0, Receiver = e.PlayerId, From = _blockedTo ?? CourtLayout.Basket(_shotDir) };
                        int rattle = end - t - specs.Sum(s => s.ds);
                        bool tip = !_blockedTo.HasValue && e.Offensive && rattle >= MinRattleDs && end - t <= TipInMaxDs && IsTipIn(e.PlayerId, next);
                        _blockedTo = null;
                        Vector2 at = tip ? ReboundSpot(_shotDir, e.PlayerId, e.Offensive, true)
                            : _plannedRebounder == e.PlayerId ? _plannedLanding : ReboundSpot(_shotDir, e.PlayerId, e.Offensive);
                        _plannedRebounder = 0;
                        b.Jumper = e.PlayerId;
                        b.JumpAt = tip ? 1f : 0.8f;
                        b.CourtFrame = f;
                        if (tip)
                        {
                            // 다른 선수들은 그 자리에서 공을 바라본다
                            foreach (int id in f.OnCourt(e.Team)) b.Spots[id] = Pos(id, at);
                            b.Rattle = true;
                            _tipShooter = e.PlayerId;
                            tipIn = true;
                        }
                        b.Spots[e.PlayerId] = at;
                        _pos[e.PlayerId] = at;
                        specs.Add((b, tip ? rattle : ReboundDs));
                        break;
                    }
                    case GameEventType.Steal:
                    {
                        int loserDir = DirOf(1 - e.Team, e.Period);
                        var b = new Beat { Side = e.Team, Dir = DirOf(e.Team, e.Period), Ball = BallAct.Pass, Holder = e.OtherId, Receiver = e.PlayerId };
                        Vector2 zoneAt = OnCourt(CourtLayout.Zone(e.Zone == CourtZone.None ? CourtZone.TopOfKey : e.Zone, loserDir) + Jitter(2f));
                        // 공 가진 선수는 먼 곳으로 돌아가지 않고 지금 자리에서 골대 쪽으로 몰고 가다 뺏긴다
                        Vector2 now = Pos(e.OtherId, zoneAt);
                        Vector2 at = OnCourt(now + (CourtLayout.Basket(loserDir) - now).normalized * StealStep);
                        Vector2 grab = StealSpot(f, e, at);
                        LeadIntoSteal(e.OtherId, e.PlayerId, at, grab, 1 - e.Team, loserDir);
                        b.CourtFrame = f;
                        b.Spots[e.PlayerId] = grab;
                        b.Spots[e.OtherId] = Pos(e.OtherId, at);
                        _pos[e.PlayerId] = grab;
                        specs.Add((b, PassDs));
                        break;
                    }
                }
            }

            // 공격에 시간을 남기려고 묶음 연출은 구간의 60%까지만 쓴다
            int total = specs.Sum(s => s.ds);
            float scale = total == 0 || tipIn ? 1f : Mathf.Min(1f, (end - t) * 0.6f / total);
            foreach (var (beat, ds) in specs)
            {
                int len = Mathf.Max(1, Mathf.RoundToInt(ds * scale));
                if (t + len > end) len = Mathf.Max(0, end - t);
                Add(beat, t, t + len);
                t += len;
            }
            return t;
        }

        private int _plannedRebounder;
        private Vector2 _plannedLanding;

        // 빗나간 슛의 리바운드를 미리 정한다: 공은 잡을 선수 쪽으로 튀고, 그 선수는 슛이 떠 있는 동안 달려간다
        private void PlanRebound((int start, int end) cluster, int shotIndex, Beat shot, int dir)
        {
            _plannedRebounder = 0;
            if (shot.Made) return;
            for (int k = shotIndex + 1; k < cluster.end; k++)
            {
                GameEvent e = _t.Frames[k].Event;
                if (e.Type == GameEventType.Shot || e.Type == GameEventType.FreeThrow) return;
                if (e.Type != GameEventType.Rebound) continue;
                if (e.PlayerId == shot.Holder || e.PlayerId == shot.Blocker) return;
                Vector2 landing = ReboundSpot(dir, e.PlayerId, e.Offensive);
                if (e.Offensive)
                {
                    shot.Spots[e.PlayerId] = landing;
                    _pos[e.PlayerId] = landing;
                }
                else shot.DefSpots[e.PlayerId] = OnCourt(landing);
                shot.Rusher = e.PlayerId;
                _plannedRebounder = e.PlayerId;
                _plannedLanding = landing;
                return;
            }
        }

 private bool GoesOut((int start, int end) cluster, int shot)
        {
            for (int k = shot + 1; k < cluster.end; k++)
            {
                GameEventType type = _t.Frames[k].Event.Type;
                if (type == GameEventType.BlockedOut) return true;
                if (type == GameEventType.Shot || type == GameEventType.Rebound) return false;
            }
            return false;
        }

        // 라인 밖으로 쳐 낸 공: 가까운 옆줄 바깥에 떨어진다
        private static Vector2 OutOfBounds(Beat shot)
        {
            Vector2 hit = shot.DefSpots[shot.Blocker];
            float side = hit.y >= 0f ? 1f : -1f;
            return new Vector2(Mathf.Clamp(hit.x, -CourtLayout.HalfLength, CourtLayout.HalfLength), side * (CourtLayout.HalfWidth + OutPastLine));
        }

        // 쳐 낸 공: 막은 자리에서 리바운드 잡는 선수 쪽으로 (정해지지 않았으면 슈터 옆으로). 코트 밖으로 나가지 않는다
        private Vector2 BlockLanding(Beat shot)
        {
            Vector2 hit = shot.DefSpots[shot.Blocker];
            Vector2 way = _plannedRebounder != 0 ? _plannedLanding - hit : Vector2.zero;
            if (way.sqrMagnitude < 1f)
            {
                Vector2 toRim = (CourtLayout.Basket(shot.Dir) - hit).normalized;
                way = (new Vector2(-toRim.y, toRim.x) * (shot.Blocker % 2 == 0 ? 1f : -1f) - toRim * 0.6f).normalized * BlockDeflectLoose;
            }
            return OnCourt(hit + way.normalized * Mathf.Min(BlockDeflect, way.magnitude));
        }

        private const float StealStep = 2f;     // 뺏기기 전에 공을 몰고 가는 거리
        private const float LaneShare = 0.7f;   // 가로채기 자리: 공 가진 선수에서 스틸하는 선수가 맡던 공격수 쪽으로 이만큼

        // 담당 수비가 뺏으면 공 가진 선수 자리에서. 다른 수비수는 자기가 맡던 선수에게 가는 패스를 그 근처에서 가로챈다 (먼 곳에서 달려와 뺏지 않게)
        private Vector2 StealSpot(ReplayFrame f, GameEvent steal, Vector2 at)
        {
            IReadOnlyList<int> attackers = f.OnCourt(1 - steal.Team);
            int slot = IndexIn(f.OnCourt(steal.Team), steal.PlayerId);
            if (slot < 0 || slot >= attackers.Count || attackers[slot] == steal.OtherId) return at;
            return _pos.TryGetValue(attackers[slot], out Vector2 man) ? OnCourt(Vector2.Lerp(at, man, LaneShare)) : at;
        }

        // 스틸 직전: 공 가진 선수는 스틸 자리로 가고, 스틸하는 선수는 뺏을 자리로 붙는다 (멀리서 순간이동하지 않게)
        private void LeadIntoSteal(int victim, int thief, Vector2 at, Vector2 grab, int victimSide, int victimDir)
        {
            if (_beats.Count == 0) return;
            Beat last = _beats[_beats.Count - 1];
            if (last.Ball == BallAct.Hold && last.Holder == victim) last.To = at;
            else if (last.Ball == BallAct.Pass && last.Receiver == victim) last.Spots[victim] = at;
            _pos[victim] = at;
            Vector2 front = grab != at ? grab : OnCourt(at + (CourtLayout.Basket(victimDir) - at).normalized * StealReach);
            for (int i = _beats.Count - 1; i >= 0 && i >= _beats.Count - 2; i--)
            {
                if (_beats[i].Side == victimSide) _beats[i].DefSpots[thief] = front;
            }
        }

        // 블록 직전: 막을 선수가 슛 앞 토막부터 막을 자리로 움직인다 (먼 곳의 수비수 쪽으로 공이 날아가 보이지 않게)
        private void LeadIntoBlock(int blocker, Vector2 contact, int shooterSide)
        {
            for (int i = _beats.Count - 1; i >= 0 && i >= _beats.Count - 2; i--)
            {
                if (_beats[i].Side == shooterSide && !_beats[i].Sprint) _beats[i].DefSpots[blocker] = contact;   // 속공 질주 때는 뒤쫓는 그대로 둔다
            }
        }

        // 딥 쓰리 스킬이 있는 슈터의 3점은 더 바깥에서 (경기 결과와 상관없는 연출)
        private Vector2 DeepenThree(int shooter, Vector2 spot, ShotKind shot, int dir) =>
            shot == ShotKind.Three && _t.PlayerOf(shooter).Skills.Contains(SkillId.DeepThree) ? CourtLayout.DeepThreeWorld(spot, dir) : spot;

        // 리바운드를 잡을 선수가 지금 있을 만한 자리 (공격 쪽 좌표)
        private Vector2 ReboundEstimate(int id, bool offensive, int dir, Vector2 basket, Vector2 toShot)
        {
            if (offensive && _pos.TryGetValue(id, out Vector2 own)) return ToAttack(own, dir);
            int i = IndexIn(_defense, id);
            if (!offensive && i >= 0 && i < _offense.Count && _pos.TryGetValue(_offense[i], out Vector2 man))
                return Vector2.Lerp(ToAttack(man, dir), basket, 0.35f);
            return basket + toShot;
        }

        // 다음 묶음이 이 리바운더가 패스 없이 바로 올라가는 골밑 슛이면 팁인으로 보여 준다
        private bool IsTipIn(int rebounder, (int start, int end)? next)
        {
            if (!next.HasValue) return false;
            Finish f = FinishOf(next.Value);
            return f.Shooter == rebounder && f.Passer == 0 && f.Shot == ShotKind.Rim;
        }

        // ── 한 번의 공격 ──

        private void Possession((int start, int end) cluster, (int start, int end)? next, int t, int end)
        {
            ReplayFrame after = _t.Frames[cluster.end - 1];
            if (after.Event.Type == GameEventType.PeriodEnd || t >= end)
            {
                if (t < end) Add(new Beat { Ball = BallAct.Dead, From = Vector2.zero }, t, end);
                return;
            }

            // 공격 팀은 이 공격을 끝낸 팀(슛·턴오버·파울당함). 없으면 지금 공을 가진 팀
            Finish fin = next.HasValue ? FinishOf(next.Value) : new Finish { Side = -1 };
            int side = fin.Side >= 0 ? fin.Side : after.BallSide;
            if (side < 0)
            {
                Add(new Beat { Ball = BallAct.Dead, From = Vector2.zero }, t, end);
                return;
            }
            int dir = DirOf(side, after.Period);
            IReadOnlyList<int> court = after.OnCourt(side);
            _offense = court;
            _defense = after.OnCourt(1 - side);
            _transition = false;
            _movedAt.Clear();
            _bigRestUntil = 0;
            HashSet<TacticCardId> defCards = ActiveCards(1 - side, after.Period);
            _offCards = ActiveCards(side, after.Period);
            int myScore = side == GameResult.HomeSide ? after.HomeScore : after.AwayScore;
            int theirScore = side == GameResult.HomeSide ? after.AwayScore : after.HomeScore;
            bool clutch = IsClutch(after);
            bool protectLead = clutch && myScore > theirScore;
            _ace = court.OrderByDescending(id => _t.PlayerOf(id).Ovr).ThenBy(id => id).First();
            _scheme = defCards.Contains(TacticCardId.ZoneDefense) ? DefenseScheme.Zone
                : defCards.Contains(TacticCardId.BoxAndOne) ? DefenseScheme.BoxAndOne : DefenseScheme.Man;
            _switch = defCards.Contains(TacticCardId.SwitchDefense);
            _press = defCards.Contains(TacticCardId.FullCourtPress);
            _deny = clutch;
            _stamp = true;
            bool slow = _offCards.Contains(TacticCardId.TempoDown) || protectLead;
            bool fast = _offCards.Contains(TacticCardId.RunAndGun) && !protectLead;
            int holder = after.BallSide == side ? after.BallHolderId : 0;
            if (after.Event.Type == GameEventType.FreeThrow && after.Event.Made) holder = 0;   // 마지막 자유투가 들어가면 상대 인바운드
            Vector2? dead = DeadBallSpot(cluster, side, dir);
            if (dead.HasValue) holder = 0;   // 공이 나갔거나(턴오버) 자유투 없는 파울: 멈춘 자리에서 인바운드

            // 공이 죽었으면 인바운드: 득점 뒤에는 우리 베이스라인, 나간 공·파울 뒤에는 멈춘 자리 옆줄(골대 가까우면 베이스라인)
            if (holder == 0 || !court.Contains(holder))
            {
                holder = court[court.Count > 1 && _rng.NextInt(100) < 30 ? 1 : 0];   // 대개 포인트가드, 가끔 슈팅가드가 받는다
                if (clutch && !protectLead && court.Contains(_ace)) holder = _ace;    // 클러치: 에이스가 직접 받으러 나온다
                (Vector2 fromA, Vector2 atA) = dead.HasValue ? InboundAt(dead.Value) : (new Vector2(-46f, 6f), new Vector2(-40f, 0f));
                Vector2 from = Attack(fromA, dir);
                int inbounder = Inbounder(court, holder, from);
                var inbound = new Beat { Side = side, Dir = dir, Ball = BallAct.Pass, Holder = inbounder, Receiver = holder, From = from, Inbound = true };
                Vector2 at = Attack(atA, dir);
                SpotsFor(inbound, court, holder, at, dir, backcourt: atA.x < 0f, new Dictionary<int, Vector2> { [holder] = at });
                if (inbounder != 0)
                {
                    inbound.Spots[inbounder] = from;   // 넣는 선수는 줄 밖에 선다 (코트 안으로 당기지 않는다)
                    _pos[inbounder] = from;
                }
                if (_press)
                {
                    // 풀코트 프레스: 받는 선수에게 둘이 붙어 함정을 만들고, 나머지는 중앙선 앞을 막는다
                    int second = _defense.FirstOrDefault(id => id != DefenderOf(holder));
                    InboundPress(inbound, holder, second, dir);
                }
                else if (_deny)
                {
                    // 클러치: 받는 선수 앞을 수비가 가로막는다
                    int d = DefenderOf(holder);
                    if (d != 0) inbound.DefSpots[d] = OnCourt(Attack(new Vector2(-41.5f, 2.5f), dir));
                }
                // 나간 공: 공이 줄에 멈춰 있는 동안 넣는 선수가 그리로 간다
                if (dead.HasValue && end - t > DeadBallDs * 4)
                {
                    var fetch = new Beat { Side = side, Dir = dir, Ball = BallAct.Dead, From = from, Rusher = inbounder, CourtFrame = inbound.CourtFrame };
                    foreach (var kv in inbound.Spots) fetch.Spots[kv.Key] = kv.Value;
                    foreach (var kv in inbound.DefSpots) fetch.DefSpots[kv.Key] = kv.Value;
                    Add(fetch, t, t + DeadBallDs);
                    t += DeadBallDs;
                }
                int inboundDs = InboundDs + (_press || _deny ? 8 : 0);
                int len = Mathf.Min(inboundDs, (end - t) / 3);
                Add(inbound, t, t + len);
                t += len;
            }

            bool liveChange = after.Event.Type == GameEventType.Steal || (after.Event.Type == GameEventType.Rebound && !after.Event.Offensive);
            bool breakaway = fin.FastBreak && liveChange;
            bool stepBack = WantsStepBack(fin, court, breakaway, end, end - t);
            // 속공은 골밑에서 기다리지 않는다: 달려간 끝이 곧 슛 (패스가 있으면 그 시간만 남긴다)
            int finishDs = fin.Shooter == 0 ? 0 : breakaway ? (fin.Passer != 0 || !court.Contains(fin.Shooter) ? PassDs + 2 : 0) : stepBack ? StepBackSetupDs + StepBackRunDs : fin.Passer != 0 ? 18 : 14;
            finishDs = Mathf.Min(finishDs, Mathf.Max(0, end - t));
            int actionsEnd = end - finishDs;

            int finalHolder = fin.Passer != 0 ? fin.Passer : fin.Shooter != 0 ? fin.Shooter : fin.Holder != 0 ? fin.Holder : holder;
            if (!court.Contains(finalHolder)) finalHolder = holder;
            if (finalHolder == fin.OffBallFouled && fin.OffBallFouled != 0) finalHolder = court.First(id => id != fin.OffBallFouled);

            if (breakaway)
            {
                BreakDefense(after.Event, dir);
                t = FastBreak(side, dir, court, ref holder, finalHolder, fin, t, actionsEnd);
            }
            else if (ToAttack(Pos(holder, Attack(new Vector2(-30f, 0f), dir)), dir).x < 0f && actionsEnd - t > 8)
            {
                // 하프라인 넘기기: 수비 리바운드·스틸 뒤에는 가드에게 아웃렛 패스하고 빠르게 밀고 올라간다
                if ((liveChange || fast) && !slow)
                {
                    t = Push(side, dir, court, ref holder, t, actionsEnd);
                }
                else
                {
                    // 템포 다운·클러치 리드: 천천히 넘어간다. 프레스를 받으면 넘어가는 데 시간이 더 든다
                    float share = slow ? 0.6f : _press ? 0.55f : 0.45f;
                    int len = Mathf.Min(slow ? 70 : _press ? 55 : 45, Mathf.RoundToInt((actionsEnd - t) * share));
                    Vector2 top = Attack(new Vector2(13f, (_rng.NextInt(3) - 1) * 6f), dir);
                    Hold(side, dir, court, holder, top, t, t + len, false);
                    t += len;
                }
            }
            _transition = breakaway;   // 속공은 마무리까지 전환으로 보여 준다

            // 하프코트 공격
            while (actionsEnd - t >= MinActionDs + (finalHolder != holder ? PassDs + 4 : 0))
            {
                int budget = actionsEnd - t - (finalHolder != holder ? PassDs + 4 : 0);
                t = Action(side, dir, court, ref holder, t, budget);
            }
            if (finalHolder != holder && actionsEnd - t >= PassDs)
            {
                t = PassTo(side, dir, court, holder, finalHolder, t, Mathf.Min(PassDs + 6, actionsEnd - t));
                holder = finalHolder;
            }
            if (actionsEnd > t)
            {
                Vector2 probe = Pos(holder, Attack(new Vector2(18f, 0f), dir)) + Toward(dir) * 2f;
                Hold(side, dir, court, holder, probe, t, actionsEnd, false);
                t = actionsEnd;
            }

            // 기록된 마무리: 패서가 패스 자리로 → 슈터에게 패스 → 슈터가 슛 자리에서 받는다 (슛은 다음 묶음에서)
            int finishFrom = _beats.Count;
            // 공격 중에 교체로 들어온 선수가 쏘면 슛 때의 코트 기준으로 보여 주고, 나간 선수가 공을 갖고 있었으면 바뀐 선수가 받아서 쏜다
            IReadOnlyList<int> finishCourt = court;
            ReplayFrame swapped = null;
            if (fin.Shooter != 0 && next.HasValue && !court.Contains(fin.Shooter))
            {
                swapped = _t.Frames[next.Value.start];
                finishCourt = swapped.OnCourt(side);
                if (!finishCourt.Contains(holder)) holder = fin.Shooter;
            }
            if (fin.Shooter != 0 && t < end && finishCourt.Contains(fin.Shooter))
            {
                Vector2 shotSpot = CourtLayout.Zone(fin.ShotZone, dir) + Jitter(1.5f);
                if (fin.Shot != ShotKind.Rim) shotSpot = DeepenThree(fin.Shooter, CourtLayout.ShotWorld(shotSpot, fin.Shot == ShotKind.Three, dir), fin.Shot, dir);
                if (fin.Passer != 0 && holder == fin.Passer && end - t > PassDs + 4)
                {
                    int passAt = end - PassDs - 3;
                    var over = new Dictionary<int, Vector2> { [fin.Shooter] = shotSpot };
                    Hold(side, dir, finishCourt, holder, CourtLayout.Zone(fin.PassZone, dir) + Jitter(1.5f), t, passAt, false, over);
                    PassTo(side, dir, finishCourt, holder, fin.Shooter, passAt, PassDs, shotSpot);
                    Hold(side, dir, finishCourt, fin.Shooter, shotSpot, passAt + PassDs, end, false);
                }
                else if (holder != fin.Shooter)
                {
                    // 시간이 모자라도 패스는 보여 준다 (공이 슈터에게 건너뛰지 않게)
                    int passLen = Mathf.Min(PassDs, end - t);
                    int passAt = end - passLen - Mathf.Min(3, end - t - passLen);
                    if (passAt > t) Hold(side, dir, finishCourt, holder, Pos(holder, shotSpot), t, passAt, false, new Dictionary<int, Vector2> { [fin.Shooter] = shotSpot });
                    PassTo(side, dir, finishCourt, holder, fin.Shooter, passAt, passLen, shotSpot);
                    if (passAt + passLen < end) Hold(side, dir, finishCourt, fin.Shooter, shotSpot, passAt + passLen, end, false);
                }
                else if (stepBack && end - t >= StepBackRunDs && StepBackFits(shotSpot, dir))
                {
                    StepBackRun(side, dir, finishCourt, holder, shotSpot, t, end);
                }
                else
                {
                    Hold(side, dir, finishCourt, holder, shotSpot, t, end, false);
                }
                if (breakaway)
                {
                    for (int k = finishFrom; k < _beats.Count; k++)
                    {
                        _beats[k].Sprint = true;
                        foreach (var kv in _breakBack) _beats[k].DefSpots[kv.Key] = kv.Value;
                    }
                }
            }
            else if (t < end)
            {
                Hold(side, dir, finishCourt, holder, Pos(holder, Attack(new Vector2(18f, 0f), dir)), t, end, false);
            }
            if (swapped != null)
            {
                for (int k = finishFrom; k < _beats.Count; k++) _beats[k].CourtFrame = swapped;
            }
            _transition = false;
            _stamp = false;
        }

        // 풀코트 프레스 인바운드: 받는 선수 수비 + 한 명이 함정, 나머지 셋은 중앙선 쪽에서 패스 길을 막는다
        // 줄 밖에서 공을 넣는 선수: 받는 선수가 아닌 동료 중 그 자리에 가장 가까운 선수 (대본에 자리가 없으면 가장 큰 포지션)
        private int Inbounder(IReadOnlyList<int> court, int receiver, Vector2 from)
        {
            List<int> others = court.Where(id => id != receiver).ToList();
            if (others.Count == 0) return 0;
            List<int> placed = others.Where(id => _pos.ContainsKey(id)).ToList();
            if (placed.Count > 0) return placed.OrderBy(id => Vector2.Distance(_pos[id], from)).ThenBy(id => id).First();
            return others.OrderByDescending(id => (int)_t.PlayerOf(id).Primary).ThenBy(id => id).First();
        }

        // 공이 죽은 자리 (이번 공격 팀의 공격 좌표). 공격권이 넘어간 턴오버(공이 나감·트래블링·공격자 파울)면 실책한 선수 자리,
        // 자유투 없는 수비 파울이면 파울 당한 선수 자리. 스틸·자유투·슛 뒤는 null (스틸은 공이 살아 있고, 득점·자유투 뒤는 베이스라인)
        private Vector2? DeadBallSpot((int start, int end) cluster, int side, int dir)
        {
            IReadOnlyList<ReplayFrame> frames = _t.Frames;
            Vector2? spot = null;
            for (int k = cluster.start; k < cluster.end; k++)
            {
                GameEvent e = frames[k].Event;
                switch (e.Type)
                {
                    case GameEventType.Shot when GoesOut(cluster, k):
                        break;   // 블록된 공이 라인 밖으로 나갔다: 아래 BlockedOut이 자리를 정한다
                    case GameEventType.Steal:
                    case GameEventType.FreeThrow:
                    case GameEventType.Shot:
                        return null;
                    case GameEventType.Turnover when e.Team != side:
                        // 실책한 선수 자리 (대본에 없으면 그 직전 공이 있던 구역: 상대 공격 좌표를 뒤집는다)
                        spot = _pos.TryGetValue(e.PlayerId, out Vector2 lost) ? ToAttack(lost, dir)
                            : -CourtLayout.ZoneAttack(k > 0 ? frames[k - 1].BallZone : CourtZone.TopOfKey);
                        break;
                    case GameEventType.BlockedOut when e.Team == side && _blockedTo.HasValue:
                        spot = ToAttack(_blockedTo.Value, dir);   // 나간 자리 옆줄에서 공격 팀이 다시 넣는다
                        _blockedTo = null;
                        break;
                    // 차징은 턴오버 자리 그대로 (파울을 얻은 수비수의 대본 자리는 지난 공격 때 값이라 코트 반대쪽일 수 있다)
                    case GameEventType.Foul when e.Team != side && e.Style != PlayStyle.Charge && e.OtherId != 0 && _pos.TryGetValue(e.OtherId, out Vector2 fouled):
                        spot = ToAttack(fouled, dir);
                        break;
                }
            }
            return spot;
        }

        // 인바운드 자리 (공격 좌표): 넣는 선수는 줄 밖, 받는 선수는 줄 안쪽. 골대 가까우면 베이스라인, 아니면 가까운 옆줄
        private static (Vector2 from, Vector2 at) InboundAt(Vector2 spot)
        {
            float side = spot.y < 0f ? -1f : 1f;
            if (spot.x > CourtLayout.BasketX - 4f)
            {
                float y = Mathf.Clamp(spot.y, -14f, 14f);
                return (new Vector2(CourtLayout.HalfLength + 1f, y), new Vector2(CourtLayout.BasketX - 4f, y + side * 4f));
            }
            float x = Mathf.Clamp(spot.x, -CourtLayout.HalfLength + 4f, CourtLayout.BasketX - 4f);
            return (new Vector2(x, side * (CourtLayout.HalfWidth + 1f)), new Vector2(x, side * (CourtLayout.HalfWidth - 6f)));
        }

        // 이 슛을 막은 수비수 (같은 순간의 블록 이벤트. 없으면 0)
        private int BlockerOf((int start, int end) cluster, int shot)
        {
            for (int k = shot + 1; k < cluster.end; k++)
            {
                GameEvent e = _t.Frames[k].Event;
                if (e.Type == GameEventType.Block) return e.PlayerId;
                if (e.Type == GameEventType.Shot) break;
            }
            return 0;
        }

        private void InboundPress(Beat b, int receiver, int trapper, int dir)
        {
            Vector2[] mid = { new Vector2(-22f, 13f), new Vector2(-22f, -13f), new Vector2(-6f, 0f) };
            int d = DefenderOf(receiver);
            int k = 0;
            foreach (int id in _defense)
            {
                if (id == d) b.DefSpots[id] = OnCourt(Attack(new Vector2(-38f, 2.5f), dir));
                else if (id == trapper) b.DefSpots[id] = OnCourt(Attack(new Vector2(-38f, -3f), dir));
                else b.DefSpots[id] = OnCourt(Attack(mid[Mathf.Min(k++, mid.Length - 1)], dir));
            }
        }

        // ── 전환 ──

        // 기록된 속공: 공을 가진 선수(마무리할 선수가 따로 있으면 그에게 아웃렛)가 슛 자리까지 달리고, 양 윙이 앞서 달린다. 수비는 뒤쫓는다
        private int FastBreak(int side, int dir, IReadOnlyList<int> court, ref int holder, int finalHolder, Finish fin, int t, int actionsEnd)
        {
            _transition = true;
            if (finalHolder != holder && actionsEnd - t >= PassDs + 4)
            {
                Vector2 outlet = Pos(finalHolder, Attack(new Vector2(-10f, 12f), dir));
                t = PassTo(side, dir, court, holder, finalHolder, t, PassDs, outlet);
                holder = finalHolder;
            }
            if (actionsEnd > t)
            {
                // 슛 자리까지 질주해 도착하자마자 쏜다. 패스로 마무리하면 슈터가 슛 자리로 먼저 달리고, 공을 가진 선수는 3점 라인 안쪽까지 끌고 간다
                Vector2 h = ToAttack(Pos(holder, Vector2.zero), dir);
                Vector2 shotAt = CourtLayout.Zone(fin.ShotZone, dir);
                if (fin.Shot != ShotKind.Rim) shotAt = DeepenThree(fin.Shooter, CourtLayout.ShotWorld(shotAt, fin.Shot == ShotKind.Three, dir), fin.Shot, dir);
                bool finisher = holder == fin.Shooter;
                Vector2 runTo = finisher ? shotAt : Attack(new Vector2(28f, Mathf.Clamp(h.y * 0.3f, -5f, 5f)), dir);
                Dictionary<int, Vector2> ahead = finisher || !court.Contains(fin.Shooter) ? null : new Dictionary<int, Vector2> { [fin.Shooter] = shotAt };
                Hold(side, dir, court, holder, runTo, t, actionsEnd, false, ahead, _breakBack);
                _beats[_beats.Count - 1].Sprint = true;
                t = actionsEnd;
            }
            return t;
        }

        // 스틸 위치에 따른 복귀 수비: 공보다 뒤에 있던 상대가 먼저 골밑으로 돌아간다 (시뮬레이터와 같은 규칙. 수비 리바운드 뒤에는 없다)
        private void BreakDefense(GameEvent steal, int dir)
        {
            _breakBack.Clear();
            if (steal.Type != GameEventType.Steal) return;
            IReadOnlyList<int> slots = FastBreakRules.BackSlots(steal.Zone, IndexIn(_defense, steal.OtherId), _defense.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                float y = i == 0 ? 0f : (i % 2 == 0 ? -1f : 1f) * (4f + i * 2f);
                _breakBack[_defense[slots[i]]] = OnCourt(Attack(new Vector2(38f - i * 3f, y), dir));
            }
        }

        // 수비 리바운드·스틸 뒤 빠른 공격: 빅맨이 잡았으면 가드에게 아웃렛 패스, 가드가 드리블로 밀고 넘어간다 (윙이 앞서 달린다)
        private int Push(int side, int dir, IReadOnlyList<int> court, ref int holder, int t, int actionsEnd)
        {
            _transition = true;
            if (IsBig(holder) && actionsEnd - t > 30)
            {
                int guard = court.Where(id => !IsBig(id)).OrderBy(id => IndexIn(court, id)).FirstOrDefault();
                if (guard != 0)
                {
                    Vector2 back = ToAttack(Pos(holder, Vector2.zero), dir);
                    Vector2 outlet = Attack(new Vector2(Mathf.Min(back.x + 12f, -8f), back.y > 0f ? -14f : 14f), dir);
                    t = PassTo(side, dir, court, holder, guard, t, PassDs, outlet);
                    holder = guard;
                }
            }
            int len = Mathf.Min(26, Mathf.RoundToInt((actionsEnd - t) * 0.3f));
            if (len > 0)
            {
                Vector2 top = Attack(new Vector2(16f, (_rng.NextInt(3) - 1) * 7f), dir);
                Hold(side, dir, court, holder, top, t, t + len, false);
                t += len;
            }
            return t;
        }

        // 하프코트 공격 동작 하나를 고른다 (볼 돌리기·픽앤롤·돌파 후 빼주기·포스트 엔트리·컷)
        private int Action(int side, int dir, IReadOnlyList<int> court, ref int holder, int t, int budget)
        {
            int big = Big(court, holder);
            if (budget < 34) return Swing(side, dir, court, ref holder, t, budget);
            // 동작 비중 (볼 돌리기, 픽앤롤, 돌파 후 빼주기, 다운 스크린, 포스트 엔트리, 컷, 아이솔레이션)
            int[] w = { 28, 22, 18, 14, 11, 7, 0 };
            if (_offCards.Contains(TacticCardId.ThreePointFocus)) w = new[] { 34, 12, 28, 20, 0, 6, 0 };
            if (_offCards.Contains(TacticCardId.PostUpFocus)) w = new[] { 18, 18, 10, 10, 38, 6, 0 };
            if (_offCards.Contains(TacticCardId.AceIsolation)) w = new[] { 18, 14, 12, 8, 6, 2, 40 };
            if (_offCards.Contains(TacticCardId.TwoManGame)) w = new[] { 18, 40, 10, 10, 6, 6, 0 };   // 투맨 게임: 픽앤롤을 많이 한다
            if (holder == _t.Result.StyledPlayerId) w = StyleActions(_t.Result.StyledOffense) ?? w;
            if (_deny) w = new[] { 14, 20, 8, 10, 4, 4, 40 };   // 클러치: 에이스에게 맡긴다
            if (big == 0) w[1] = w[4] = 0;
            // 드리블이 약한 선수는 돌파·아이솔레이션을 덜 하고 공을 돌린다
            int drivePct = DriveWeightPct(_t.PlayerOf(holder).Ratings[RatingId.Dribble]);
            w[2] = w[2] * drivePct / 100;
            w[6] = w[6] * drivePct / 100;
            if (t < _bigRestUntil) w[1] = w[3] = w[4] = 0;   // 수비수가 자리를 잡기 전에 또 큰 작전을 하면 지그재그가 된다
            int roll = _rng.NextInt(w.Sum());
            int pick = 0;
            while (roll >= w[pick]) roll -= w[pick++];
            switch (pick)
            {
                case 0: return Swing(side, dir, court, ref holder, t, budget);
                case 1: return BigRest(PickAndRoll(side, dir, court, ref holder, big, t, budget));
                case 2: return DriveAndKick(side, dir, court, ref holder, t, budget);
                case 3: return BigRest(DownScreen(side, dir, court, ref holder, t, budget));
                case 4: return BigRest(PostEntry(side, dir, court, ref holder, big, t, budget));
                case 5: return Cut(side, dir, court, holder, t, budget);
                default: return Isolation(side, dir, court, ref holder, t, budget);
            }
        }

        // 내 선수가 공을 쥐었을 때 공격 스타일에 맞는 동작 비중 (순서는 Action과 같다). 기본은 작전을 따른다
        private static int[] StyleActions(OffenseStyle style)
        {
            switch (style)
            {
                case OffenseStyle.CatchAndShoot: return new[] { 44, 20, 4, 24, 0, 8, 0 };
                case OffenseStyle.Driver: return new[] { 14, 16, 50, 6, 0, 4, 10 };
                case OffenseStyle.PullUp: return new[] { 28, 26, 20, 14, 0, 6, 6 };
                case OffenseStyle.ThreeShooter: return new[] { 34, 20, 18, 20, 0, 8, 0 };
                case OffenseStyle.PostUp: return new[] { 18, 18, 8, 10, 40, 6, 0 };
                case OffenseStyle.Playmaker: return new[] { 42, 28, 18, 8, 0, 4, 0 };
                case OffenseStyle.Isolation: return new[] { 14, 10, 14, 6, 4, 2, 50 };
                case OffenseStyle.OffBallCut: return new[] { 20, 18, 6, 26, 0, 30, 0 };
                default: return null;
            }
        }

        private int BigRest(int end)
        {
            _bigRestUntil = end + BigRestDs;
            return end;
        }

        private const int DriveLowDribble = 45, DriveFullDribble = 70, DriveLowestPct = 20;
        private const int ShortHoldBelowDribble = 60, ShortHoldDs = 6, LongHoldDs = 16;

        // 돌파 비중 (%): 드리블 45 이하는 20%, 70 이상은 100%
        public static int DriveWeightPct(int dribble) =>
            Mathf.RoundToInt(Mathf.Lerp(DriveLowestPct, 100f, Mathf.InverseLerp(DriveLowDribble, DriveFullDribble, dribble)));

        private int Swing(int side, int dir, IReadOnlyList<int> court, ref int holder, int t, int budget)
        {
            int receiver = Perimeter(court, holder);
            int longest = _t.PlayerOf(holder).Ratings[RatingId.Dribble] < ShortHoldBelowDribble ? ShortHoldDs : LongHoldDs;
            int hold = Mathf.Clamp(budget - PassDs, 8, longest + _rng.NextInt(10));
            Vector2 a = ToAttack(Pos(holder, Attack(new Vector2(18f, 0f), dir)), dir);
            Hold(side, dir, court, holder, Attack(a + new Vector2(-1.5f, -Mathf.Sign(a.y + 0.01f) * 2f), dir), t, t + hold, false);
            t += hold;
            t = PassTo(side, dir, court, holder, receiver, t, PassDs);
            holder = receiver;
            return t;
        }

        private int PickAndRoll(int side, int dir, IReadOnlyList<int> court, ref int holder, int big, int t, int budget)
        {
            Vector2 h = ToAttack(Pos(holder, Attack(new Vector2(18f, 0f), dir)), dir);
            float s = Mathf.Abs(h.y) > 4f ? -Mathf.Sign(h.y) : (_rng.NextInt(2) == 0 ? 1f : -1f);   // 가운데 쪽으로 돈다
            // 스크린: 빅맨이 공 가진 선수 수비수 옆에 서고, 빅맨 수비수는 스크린 옆으로 튀어나와 돌파 길을 막는다 (헤지)
            var screen = new Dictionary<int, Vector2> { [big] = Attack(h + new Vector2(2f, s * 2.5f), dir) };
            Hold(side, dir, court, holder, Attack(h + new Vector2(0.5f, 0f), dir), t, t + 12, false, screen,
                _switch ? null : Defense((big, Attack(h + new Vector2(4f, s * 4.5f), dir))));
            t += 12;
            if (_switch)
            {
                // 스위치 디펜스: 두 수비수가 마크를 바꾼다 (빅맨 수비수가 공 가진 선수 앞으로, 가드 수비수가 롤하는 빅맨에게)
                var rollS = new Dictionary<int, Vector2> { [big] = Attack(new Vector2(37f, -s * 2f), dir) };
                Hold(side, dir, court, holder, Attack(new Vector2(28f, s * 7f), dir), t, t + 14, false, rollS,
                    Defense((big, Attack(new Vector2(31f, s * 6.5f), dir)), (holder, Attack(new Vector2(38.5f, -s * 1.5f), dir))));
                t += 14;
                return t;
            }
            // 롤: 공 가진 선수가 스크린을 타고 돌면 그 수비수는 스크린에 걸려 뒤따라오고, 빅맨 수비수는 골밑으로 물러난다
            var roll = new Dictionary<int, Vector2> { [big] = Attack(new Vector2(37f, -s * 2f), dir) };
            Hold(side, dir, court, holder, Attack(new Vector2(28f, s * 7f), dir), t, t + 14, false, roll,
                Defense((holder, Attack(h + new Vector2(3.5f, s * 3.5f), dir)), (big, Attack(new Vector2(36f, s * 1.5f), dir))));
            t += 14;
            if (budget - 26 >= PassDs + 4 && _rng.NextInt(2) == 0)
            {
                t = PassTo(side, dir, court, holder, big, t, PassDs, Attack(new Vector2(36f, -s * 3f), dir));
                holder = big;
            }
            return t;
        }

        private int DriveAndKick(int side, int dir, IReadOnlyList<int> court, ref int holder, int t, int budget)
        {
            Vector2 h = ToAttack(Pos(holder, Attack(new Vector2(18f, 0f), dir)), dir);
            int drive = Mathf.Min(14, budget - PassDs - 2);
            int receiver = Perimeter(court, holder);
            // 돌파: 빼줄 선수의 수비수가 도움 수비로 골밑을 막아서고, 그 사이 외곽이 빈다
            Hold(side, dir, court, holder, Attack(new Vector2(33f, h.y * 0.3f), dir), t, t + drive, false, null,
                Defense((receiver, Attack(new Vector2(34.5f, h.y * 0.3f - Mathf.Sign(h.y + 0.01f) * 2f), dir))));
            t += drive;
            t = PassTo(side, dir, court, holder, receiver, t, PassDs);
            holder = receiver;
            return t;
        }

        private int PostEntry(int side, int dir, IReadOnlyList<int> court, ref int holder, int big, int t, int budget)
        {
            Vector2 h = ToAttack(Pos(holder, Attack(new Vector2(18f, 0f), dir)), dir);
            float s = Mathf.Abs(h.y) > 3f ? Mathf.Sign(h.y) : 1f;
            Vector2 post = Attack(new Vector2(36f, s * 6f), dir);
            Hold(side, dir, court, holder, Attack(h, dir), t, t + 8, false, new Dictionary<int, Vector2> { [big] = post });
            t += 8;
            t = PassTo(side, dir, court, holder, big, t, PassDs, post);
            holder = big;
            int backDown = Mathf.Min(14, budget - 8 - PassDs * 2);
            if (backDown < 4) return t;
            // 포스트업: 외곽 수비수 하나가 내려와 더블팀, 공은 그 수비수가 맡던 빈 선수에게 빠진다
            int receiver = Perimeter(court, holder);
            Hold(side, dir, court, holder, Attack(new Vector2(38f, s * 4.5f), dir), t, t + backDown, false, null,
                Defense((receiver, Attack(new Vector2(35.5f, s * 7f), dir))));
            t += backDown;
            t = PassTo(side, dir, court, holder, receiver, t, PassDs);
            holder = receiver;
            return t;
        }

        // 다운 스크린: 공 반대쪽 외곽 선수에게 동료가 스크린을 걸고, 그 선수가 스크린을 돌아 나와 공을 받는다 (수비수는 스크린에 걸려 뒤따라온다)
        private int DownScreen(int side, int dir, IReadOnlyList<int> court, ref int holder, int t, int budget)
        {
            if (budget < 30 + PassDs) return Swing(side, dir, court, ref holder, t, budget);
            Vector2 ball = ToAttack(Pos(holder, Attack(new Vector2(18f, 0f), dir)), dir);
            float weak = ball.y >= 0f ? -1f : 1f;   // 공 반대쪽
            int handler = holder;
            int cutter = court.Where(id => id != handler && !IsBig(id))
                .OrderBy(id => Mathf.Abs(ToAttack(Pos(id, Vector2.zero), dir).y - weak * 18f)).ThenBy(id => id).FirstOrDefault();
            int screener = court.Where(id => id != handler && id != cutter)
                .OrderBy(id => Vector2.Distance(ToAttack(Pos(id, Vector2.zero), dir), new Vector2(36f, weak * 10f))).ThenBy(id => id).FirstOrDefault();
            if (cutter == 0 || screener == 0) return Swing(side, dir, court, ref holder, t, budget);

            // 1) 슈터가 베이스라인 쪽으로 내려가고 스크리너가 그 위에 벽을 세운다
            Vector2 low = new Vector2(40f, weak * 15f);
            Vector2 wall = new Vector2(33f, weak * 14f);
            Hold(side, dir, court, holder, Attack(ball + new Vector2(-1f, 0f), dir), t, t + 12, false,
                new Dictionary<int, Vector2> { [cutter] = Attack(low, dir), [screener] = Attack(wall, dir) });
            t += 12;
            // 2) 슈터가 스크린을 돌아 윙으로 나온다. 슈터 수비수는 스크린 뒤에 걸리고, 스크리너 수비수는 골밑 쪽에 남는다
            Vector2 pop = new Vector2(24f, weak * 15f);
            Hold(side, dir, court, holder, Attack(ball + new Vector2(-1f, 0f), dir), t, t + 14, false,
                new Dictionary<int, Vector2> { [cutter] = Attack(pop, dir), [screener] = Attack(wall + new Vector2(1f, -weak * 1f), dir) },
                _switch
                    ? Defense((screener, Attack(pop + new Vector2(2.5f, -weak * 1f), dir)), (cutter, Attack(wall + new Vector2(2f, -weak * 1f), dir)))
                    : Defense((cutter, Attack(wall + new Vector2(2.5f, weak * 2.5f), dir)), (screener, Attack(new Vector2(36f, weak * 7f), dir))));
            t += 14;
            t = PassTo(side, dir, court, holder, cutter, t, PassDs, Attack(pop, dir));
            holder = cutter;
            return t;
        }

        // 아이솔레이션: 공이 에이스에게 가고, 동료들은 반대쪽으로 비켜서 공간을 비운다. 에이스가 잽을 하다 돌파한다
        private int Isolation(int side, int dir, IReadOnlyList<int> court, ref int holder, int t, int budget)
        {
            if (!court.Contains(_ace) || budget < 30 + PassDs) return Swing(side, dir, court, ref holder, t, budget);
            float s = _rng.NextInt(2) == 0 ? 1f : -1f;   // 에이스가 설 쪽
            Vector2 wing = Attack(new Vector2(22f, s * 9f), dir);
            if (holder != _ace)
            {
                t = PassTo(side, dir, court, holder, _ace, t, PassDs, wing);
                holder = _ace;
            }
            // 비켜서기: 공 반대쪽 코너·윙·로우 포스트
            Vector2[] clear = { new Vector2(43f, -s * 21f), new Vector2(28f, -s * 20f), new Vector2(38f, -s * 9f), new Vector2(15f, -s * 12f) };
            var spread = new Dictionary<int, Vector2>();
            int k = 0;
            foreach (int id in court.Where(id => id != _ace)) spread[id] = Attack(clear[Mathf.Min(k++, clear.Length - 1)], dir);
            int jab = Mathf.Min(16, (budget - PassDs) / 2);
            Hold(side, dir, court, holder, Attack(new Vector2(21f, s * 8f), dir), t, t + jab, false, spread);
            t += jab;
            int drive = Mathf.Min(12, budget - PassDs - jab);
            if (drive > 4)
            {
                Hold(side, dir, court, holder, Attack(new Vector2(32f, s * 3f), dir), t, t + drive, false, spread);
                t += drive;
            }
            return t;
        }

        // 공 반대쪽 선수가 골밑으로 잘라 들어간다 (공은 그대로, 다음 토막에서 자리로 돌아간다)
        private int Cut(int side, int dir, IReadOnlyList<int> court, int holder, int t, int budget)
        {
            Vector2 ball = ToAttack(Pos(holder, Attack(new Vector2(18f, 0f), dir)), dir);
            int cutter = court.Where(id => id != holder)
                .OrderByDescending(id => Vector2.Distance(ToAttack(Pos(id, Vector2.zero), dir), ball)).ThenBy(id => id).First();
            int len = Mathf.Min(20, budget);
            Hold(side, dir, court, holder, Attack(ball + new Vector2(1f, 0f), dir), t, t + len, false,
                new Dictionary<int, Vector2> { [cutter] = Attack(new Vector2(38f, -Mathf.Sign(ball.y + 0.01f) * 2f), dir) });
            return t + len;
        }

        // ── 토막 만들기 ──

        private void Hold(int side, int dir, IReadOnlyList<int> court, int holder, Vector2 to, int t0, int t1, bool backcourt,
            Dictionary<int, Vector2> overrides = null, Dictionary<int, Vector2> defense = null)
        {
            Vector2 from = Pos(holder, to);
            var b = new Beat { Side = side, Dir = dir, Ball = BallAct.Hold, Holder = holder, From = from, To = OnCourt(to), Transition = _transition };
            _now = t0;
            SpotsFor(b, court, holder, b.To, dir, backcourt, overrides);
            if (defense != null)
            {
                foreach (var kv in defense) b.DefSpots[kv.Key] = OnCourt(kv.Value);
            }
            Add(b, t0, t1);
            _pos[holder] = b.To;
        }

        private int PassTo(int side, int dir, IReadOnlyList<int> court, int from, int to, int t, int len, Vector2? receiverSpot = null)
        {
            var b = new Beat { Side = side, Dir = dir, Ball = BallAct.Pass, Holder = from, Receiver = to, Transition = _transition };
            Vector2 at = OnCourt(receiverSpot ?? Pos(to, Attack(new Vector2(25f, 16f), dir)));
            _now = t;
            SpotsFor(b, court, to, at, dir, false, new Dictionary<int, Vector2> { [to] = at, [from] = Pos(from, at) });
            Add(b, t, t + len);
            return t + len;
        }

        // 공 없는 공격수 자리: 슬롯 기본 자리, 공과 너무 가까우면 코너·탑으로 비켜서고, 공 반대쪽은 조금 안으로 좁힌다
        private void SpotsFor(Beat b, IReadOnlyList<int> court, int holder, Vector2 ball, int dir, bool backcourt, Dictionary<int, Vector2> overrides = null)
        {
            Vector2 ballA = ToAttack(ball, dir);
            int lane = 0;
            for (int slot = 0; slot < court.Count; slot++)
            {
                int id = court[slot];
                if (id == holder && b.Ball == BallAct.Hold) continue;
                if (_transition)
                {
                    // 전환: 양 윙은 공보다 앞서 레인으로 달리고, 나머지는 뒤따른다 (트레일러·세이프티)
                    Vector2 run = TransitionLanes[Mathf.Min(lane++, TransitionLanes.Length - 1)];
                    b.Spots[id] = OnCourt(Attack(new Vector2(Mathf.Min(run.x, ballA.x + run.x - 14f), run.y), dir));
                    continue;
                }
                Vector2 home = ToAttack(CourtLayout.OffenseSpot(slot, dir, false), dir);
                if (backcourt) home.x -= CourtLayout.TransitionShift * 0.6f;
                if (Vector2.Distance(home, ballA) < RelocateDistance)
                {
                    home = Mathf.Abs(home.y) < 4f ? new Vector2(19f, ballA.y > 0f ? -12f : 12f) : new Vector2(41f, Mathf.Sign(home.y) * 21f);
                    if (Vector2.Distance(home, ballA) < RelocateDistance) home = new Vector2(19f, -Mathf.Sign(ballA.y + 0.01f) * 12f);
                }
                else if (Mathf.Abs(home.y) > 5f && Mathf.Abs(ballA.y) > 5f && Mathf.Sign(home.y) != Mathf.Sign(ballA.y))
                {
                    home = new Vector2(home.x + 2f, home.y * 0.8f);   // 공 반대쪽은 조금 좁혀 도움 수비를 끌어낸다
                }
                b.Spots[id] = Settled(id, OnCourt(Attack(home, dir)), ballA, dir, backcourt);
            }
            if (overrides != null)
            {
                foreach (var kv in overrides)
                {
                    Vector2 spot = OnCourt(kv.Value);
                    if (Vector2.Distance(Pos(kv.Key, spot), spot) >= SettleMinMove) _movedAt[kv.Key] = _now;
                    b.Spots[kv.Key] = spot;
                }
            }
            foreach (var kv in b.Spots)
            {
                if (kv.Key != holder || b.Ball != BallAct.Hold) _pos[kv.Key] = kv.Value;
            }
        }

        // 방금 자리를 옮긴 선수는 잠시 그 자리에 머문다. 프런트코트로 넘어갈 때나 공이 코앞에 오면 바로 움직인다
        private Vector2 Settled(int id, Vector2 spot, Vector2 ballA, int dir, bool backcourt)
        {
            if (backcourt || !_pos.TryGetValue(id, out Vector2 current) || Vector2.Distance(current, spot) < SettleMinMove) return spot;
            Vector2 currentA = ToAttack(current, dir);
            bool resting = currentA.x > 0f && _movedAt.TryGetValue(id, out int at) && _now - at < SettleDs;
            if (resting && Vector2.Distance(currentA, ballA) >= RelocateDistance) return current;
            _movedAt[id] = _now;
            return spot;
        }

        // 슛이 뜨면 빅맨은 골밑으로, 나머지는 자리를 지킨다. 리바운드 집중이면 포워드 하나가 더 들어간다
        private void CrashSpots(Beat b, IReadOnlyList<int> court, int shooter, int dir, bool crashMore)
        {
            int extra = crashMore ? court.Where(id => id != shooter && !IsBig(id)).OrderByDescending(id => _t.PlayerOf(id).Primary).ThenBy(id => id).FirstOrDefault() : 0;
            for (int slot = 0; slot < court.Count; slot++)
            {
                int id = court[slot];
                if (id == shooter) continue;
                Player p = _t.PlayerOf(id);
                bool big = p.Primary == Position.C || p.Primary == Position.PF;
                if (id == extra)
                {
                    b.Spots[id] = Attack(new Vector2(34f, 0f), dir);
                    _pos[id] = b.Spots[id];
                    continue;
                }
                Vector2 spot = big ? Attack(new Vector2(36f, slot % 2 == 0 ? 4f : -4f), dir) : Pos(id, CourtLayout.OffenseSpot(slot, dir, false));
                b.Spots[id] = spot;
                _pos[id] = spot;
            }
        }

        // 자유투: 슈터는 자유투 라인. 레인 양쪽 첫 칸(블록)은 수비, 둘째 칸은 공격, 셋째 칸 한쪽은 수비가 서고 (빅맨이 레인에),
        // 나머지는 3점 라인 밖에 선다
        private void LaneSpots(Beat b, IReadOnlyList<int> court, IReadOnlyList<int> defense, int shooter, int dir)
        {
            Vector2[] offenseLane = { new Vector2(37f, 9f), new Vector2(37f, -9f) };
            Vector2[] offenseOut = { new Vector2(17f, 15f), new Vector2(17f, -15f) };
            Vector2[] defenseLane = { new Vector2(40.5f, 9f), new Vector2(40.5f, -9f), new Vector2(33.5f, 9f) };
            Vector2[] defenseOut = { new Vector2(16f, 6f), new Vector2(16f, -6f) };
            int k = 0;
            foreach (int id in court.Where(id => id != shooter).OrderByDescending(id => _t.PlayerOf(id).Primary).ThenBy(id => id))
            {
                Vector2 spot = Attack(k < offenseLane.Length ? offenseLane[k] : offenseOut[Mathf.Min(k - offenseLane.Length, offenseOut.Length - 1)], dir);
                b.Spots[id] = spot;
                _pos[id] = spot;
                k++;
            }
            k = 0;
            foreach (int id in defense.OrderByDescending(id => _t.PlayerOf(id).Primary).ThenBy(id => id))
            {
                b.DefSpots[id] = Attack(k < defenseLane.Length ? defenseLane[k] : defenseOut[Mathf.Min(k - defenseLane.Length, defenseOut.Length - 1)], dir);
                k++;
            }
        }

        // 점프볼: 센터 서클 주변에 선다
        private Beat TipBeat(ReplayFrame f)
        {
            var b = new Beat { Side = GameResult.HomeSide, Dir = DirOf(GameResult.HomeSide, f.Period), Ball = BallAct.Dead, From = Vector2.zero };
            IReadOnlyList<int> court = f.OnCourt(GameResult.HomeSide);
            for (int slot = 0; slot < court.Count; slot++)
            {
                float angle = slot * Mathf.PI * 2f / 5f;
                Vector2 spot = slot == 0 ? Attack(new Vector2(-1.5f, 0f), b.Dir) : Attack(new Vector2(-8f - 4f * Mathf.Cos(angle), 10f * Mathf.Sin(angle)), b.Dir);
                b.Spots[court[slot]] = spot;
                _pos[court[slot]] = spot;
            }
            return b;
        }

        // 공은 슛 토막이 시작되자마자 떠난다: 슈터가 그 전에 슛 자리에 닿도록 바로 앞 토막들에서 미리 보낸다
        private void LeadShooter(Beat shot)
        {
            if (shot.StepBack) return;   // 스텝백은 파고들었다 물러나는 길을 이미 대본에 넣었다
            for (int k = _beats.Count - 1; k >= 0 && k >= _beats.Count - ShooterLeadBeats; k--)
            {
                Beat before = _beats[k];
                if (before.Side != shot.Side) return;
                if (before.Ball == BallAct.Hold && before.Holder == shot.Holder)
                {
                    before.To = shot.From;
                    before.ArriveBy = ShooterArriveBy;
                }
                else if (before.Ball == BallAct.Hold || before.Ball == BallAct.Pass)
                {
                    before.Spots[shot.Holder] = shot.From;
                    if (before.Rusher == 0) before.Rusher = shot.Holder;   // 자리 잡는 느린 걸음이 아니라 달려간다
                }
            }
        }

        private const int RegulationQuarters = 4;
        private const int ShooterLeadBeats = 3;
        private const float ShooterArriveBy = 0.75f;

        private void Add(Beat b, int t0, int t1)
        {
            if (_stamp)
            {
                b.Scheme = _scheme;
                b.Ace = _ace;
                b.Deny = _deny;
                b.Press = _press;
            }
            b.StartDs = t0;
            b.EndDs = Mathf.Max(t0, t1);
            Beat last = _beats.Count > 0 ? _beats[_beats.Count - 1] : null;
            if (last != null && last.StartDs == t0 && last.EndDs == t0) _beats.RemoveAt(_beats.Count - 1);   // 길이 0 토막은 덮어쓴다
            _beats.Add(b);
        }

        // ── 마무리 정보 (다음 묶음에서) ──

        private struct Finish
        {
            public int Side;
            public int Shooter, Passer, Holder, OffBallFouled;
            public CourtZone ShotZone, PassZone;
            public ShotKind Shot;
            public bool FastBreak;
            public bool Blocked, Fouled;   // 같은 순간에 블록·파울이 있다
        }

        private Finish FinishOf((int start, int end) cluster)
        {
            var f = new Finish { Side = -1 };
            for (int k = cluster.start; k < cluster.end; k++)
            {
                GameEvent e = _t.Frames[k].Event;
                if (e.Type == GameEventType.Block) f.Blocked = true;
                if (e.Type == GameEventType.Foul) f.Fouled = true;
                switch (e.Type)
                {
                    case GameEventType.Shot when f.Shooter == 0:
                        f.Side = e.Team;
                        f.Shooter = e.PlayerId;
                        f.ShotZone = e.Zone;
                        f.Shot = e.Shot;
                        f.FastBreak = e.FastBreak;
                        break;
                    case GameEventType.Pass when f.Shooter == 0:
                        f.Passer = e.PlayerId;
                        f.PassZone = e.Zone;
                        f.Side = e.Team;
                        break;
                    case GameEventType.Turnover when f.Side < 0:
                        f.Side = e.Team;
                        f.Holder = e.PlayerId;
                        break;
                    case GameEventType.Foul when f.Side < 0 && e.OtherId != 0:
                        f.Side = 1 - e.Team;
                        if (ReplayTimeline.IsOffBallFoul(e)) f.OffBallFouled = e.OtherId;   // 공은 다른 선수가 쥐고 있다
                        else f.Holder = e.OtherId;
                        break;
                }
            }
            if (f.Passer != 0 && f.Shooter == 0) f.Passer = 0;
            return f;
        }

        // ── 작전 카드·클러치 ──

        // timeDs까지의 작전 카드 이벤트를 반영한다 (같은 시각의 계획 카드 묶음이 그 하프의 계획)
        private void CatchUpCards(int timeDs)
        {
            IReadOnlyList<ReplayFrame> frames = _t.Frames;
            while (_cardFrame < frames.Count && frames[_cardFrame].TimeDs <= timeDs)
            {
                GameEvent e = frames[_cardFrame++].Event;
                if (e.Team < 0 || e.Team > 1) continue;
                if (e.Type == GameEventType.TacticCard && e.Card.HasValue)
                {
                    if (e.IsLive)
                    {
                        _liveCard[e.Team] = (e.Card.Value, TacticPlan.HalfOf(e.Period));
                        continue;
                    }
                    if (_planTime[e.Team] != e.TimeDs)
                    {
                        _planCards[e.Team].Clear();
                        _planTime[e.Team] = e.TimeDs;
                    }
                    _planCards[e.Team].Add(e.Card.Value);
                }
                else if (e.Type == GameEventType.Timeout)
                {
                    _override[e.Team] = (e.Card, e.Period);
                }
            }
        }

        // 이 쿼터에 켜져 있는 카드: 작전 타임 작전(없으면 하프 계획 카드) + 같은 하프의 경기 중 카드 (시뮬레이터와 같은 규칙)
        private HashSet<TacticCardId> ActiveCards(int side, int period)
        {
            var cards = new HashSet<TacticCardId>();
            var o = _override[side];
            if (o.HasValue && o.Value.period == period && o.Value.card.HasValue) cards.Add(o.Value.card.Value);
            else cards.UnionWith(_planCards[side]);
            var live = _liveCard[side];
            if (live.HasValue && live.Value.half == TacticPlan.HalfOf(period)) cards.Add(live.Value.card);
            return cards;
        }

        // 클러치: 4쿼터·연장 남은 2분, 5점 차 이내
        private static bool IsClutch(ReplayFrame f) =>
            f.Period >= 4 && f.ClockDs <= ClutchWindowDs && Mathf.Abs(f.HomeScore - f.AwayScore) <= ClutchMargin;

        private const int ClutchWindowDs = 1200;
        private const int ClutchMargin = 5;

        // ── 도우미 ──

        // 전환 때 공 없는 공격수 자리 (공격 좌표): 양 윙 레인 → 트레일러 → 세이프티
        private static readonly Vector2[] TransitionLanes =
        {
            new Vector2(34f, 17f), new Vector2(34f, -17f), new Vector2(16f, 5f), new Vector2(4f, -8f),
        };

        private bool IsBig(int id) => _t.PlayerOf(id).Primary == Position.C || _t.PlayerOf(id).Primary == Position.PF;

        private static int IndexIn(IReadOnlyList<int> list, int id)
        {
            for (int k = 0; k < list.Count; k++)
            {
                if (list[k] == id) return k;
            }
            return -1;
        }

        // 공격수를 맡은 수비수 (같은 슬롯). 없으면 0
        private int DefenderOf(int attacker)
        {
            int i = IndexIn(_offense, attacker);
            return i >= 0 && i < _defense.Count ? _defense[i] : 0;
        }

        // (공격수, 그 수비수가 설 자리) → 수비수 Id별 자리
        private Dictionary<int, Vector2> Defense(params (int attacker, Vector2 spot)[] spots)
        {
            var d = new Dictionary<int, Vector2>();
            foreach (var (attacker, spot) in spots)
            {
                int defender = DefenderOf(attacker);
                if (defender != 0) d[defender] = spot;
            }
            return d;
        }

        private int Big(IReadOnlyList<int> court, int holder) =>
            court.Where(id => id != holder && (_t.PlayerOf(id).Primary == Position.C || _t.PlayerOf(id).Primary == Position.PF))
                .OrderByDescending(id => _t.PlayerOf(id).Primary).ThenBy(id => id).FirstOrDefault();

        // 공 가진 선수에게서 먼 외곽 선수 둘 중 하나 (센터는 뒤로)
        private int Perimeter(IReadOnlyList<int> court, int holder)
        {
            Vector2 ball = Pos(holder, Vector2.zero);
            var options = court.Where(id => id != holder)
                .OrderBy(id => _t.PlayerOf(id).Primary == Position.C ? 1 : 0)
                .ThenByDescending(id => Vector2.Distance(Pos(id, Vector2.zero), ball)).ThenBy(id => id).Take(2).ToList();
            return options[_rng.NextInt(options.Count)];
        }

        private Vector2 Pos(int id, Vector2 fallback) => _pos.TryGetValue(id, out Vector2 p) ? p : fallback;

        // 리바운드가 떨어지는 자리: 슛을 쏜 쪽으로 튀되 잡을 선수 쪽으로 기운다. 3점은 멀리(긴 리바운드), 점프슛은 중간, 골밑·자유투는 림 근처
        private Vector2 ReboundSpot(int dir, int rebounder, bool offensive, bool atRim = false)
        {
            var basket = new Vector2(CourtLayout.BasketX, 0f);
            Vector2 toShot = _lastShotAt - basket;
            Vector2 toMan = ReboundEstimate(rebounder, offensive, dir, basket, toShot) - basket;
            float shotDeg = Mathf.Atan2(toShot.y, toShot.x) * Mathf.Rad2Deg;
            float lean = Mathf.Clamp(Mathf.DeltaAngle(shotDeg, Mathf.Atan2(toMan.y, toMan.x) * Mathf.Rad2Deg), -ReboundSpreadDeg, ReboundSpreadDeg);
            float angle = (shotDeg + lean + _rng.NextInt(21) - 10) * Mathf.Deg2Rad;
            (float near, float far) = atRim ? (3f, 4.5f) : _lastShot == ShotKind.Three ? (12f, 19f) : _lastShot == ShotKind.Mid ? (8f, 13f) : (4f, 8f);
            float r = Mathf.Clamp(toMan.magnitude, near, far);
            var at = new Vector2(basket.x + Mathf.Cos(angle) * r, basket.y + Mathf.Sin(angle) * r);
            at.x = Mathf.Min(at.x, CourtLayout.HalfLength - 2f);   // 베이스라인 밖으로 나가지 않게
            at.y = Mathf.Clamp(at.y, -CourtLayout.HalfWidth + 2f, CourtLayout.HalfWidth - 2f);
            return Attack(at, dir);
        }

        private Vector2 Jitter(float r) => new Vector2((_rng.NextInt(201) - 100) / 100f * r, (_rng.NextInt(201) - 100) / 100f * r);

        // 슛 자리: 세팅 때 잡은 자리가 구역 가까이면 그 자리에서, 아니면 구역에서. 3점은 선 바깥, 점프슛은 선 안쪽
        private Vector2 ShotFrom(int id, CourtZone zone, ShotKind shot, int dir)
        {
            Vector2 zoneAt = CourtLayout.Zone(zone, dir);
            Vector2 at = _pos.TryGetValue(id, out Vector2 p) && (p - zoneAt).magnitude <= 4f ? p : zoneAt;
            return shot == ShotKind.Rim ? zoneAt : DeepenThree(id, CourtLayout.ShotWorld(at, shot == ShotKind.Three, dir), shot, dir);
        }

        private Vector2 Spot(int id, Vector2 at)
        {
            _pos[id] = at;
            return at;
        }

        private static Vector2 Attack(Vector2 attack, int dir) => CourtLayout.ToWorld(attack, dir);

        private static Vector2 ToAttack(Vector2 world, int dir) => CourtLayout.ToWorld(world, dir);   // 180도 회전은 자기 역함수

        private static Vector2 Toward(int dir) => new Vector2(dir >= 0 ? 1f : -1f, 0f);

        private static Vector2 OnCourt(Vector2 p) =>
            new Vector2(Mathf.Clamp(p.x, -CourtLayout.HalfLength + 1.5f, CourtLayout.HalfLength - 1.5f),
                Mathf.Clamp(p.y, -CourtLayout.HalfWidth + 1.5f, CourtLayout.HalfWidth - 1.5f));
    }
}
