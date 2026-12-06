using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Unity.SpatialTrial;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 위치 기반 시뮬이 남긴 좌표로 경기를 재생한다 (ReplayView가 좌표가 있는 경기에 쓴다). 선수는 기록된 자리를 잇고, 연출은 SpatialPlayback이 맡는다.
    // 재생 위치(커서) = 프레임 번호 + 소수. 경기 시계·중계·점수는 커서에서 나온다: 이벤트는 화면에서 일어나는 순간(슛은 공이 림에 닿을 때)에 보인다.
    // 경기 흐름: 쿼터가 끝나면 잠깐 멈췄다 다음 쿼터 대형으로 바로 바뀌고 (거기서 멈춰 쿼터 작전 카드를 보인다),
    // 작전 타임이면 양 팀이 아래 사이드라인 밖 제 벤치로 걸어 들어갔다가 (거기서 멈춰 작전 카드를 보인다) 다음 공격 대형으로 걸어 나온다.
    // 기록 좌표는 홈이 늘 오른쪽을 공격하므로 후반·연장은 코트를 뒤집어 기존 화면처럼 진영을 바꾼다
    public sealed class TraceDriver
    {
        public const float QuarterBreakSeconds = 1.2f;   // 쿼터 끝 버저 뒤 멈춰 있는 시간
        public const float PeriodOpenSeconds = 0.8f;     // 새 쿼터 대형에서 시작 전에 서 있는 시간 (시계는 쿼터 시작, 작전 카드는 이때 뜬다)
        public const float BenchWalkSeconds = 2f;        // 작전 타임: 벤치까지 걸어가는 시간 (나올 때도 같다)
        public const float BenchSeconds = 1.5f;          // 벤치에 머무는 최소 시간 (작전 카드가 떠 있으면 그동안 더)
        public const float BenchNear = 7f;               // 하프라인에서 첫 선수까지 (피트)
        public const float BenchGap = 4.5f;              // 벤치 선수 사이
        public const float BenchOut = 1.8f;              // 사이드라인 밖으로 나가 서는 거리 (경기 화면 코트 바깥 여백 안에 이름까지 들어오게)
        private const float SecondsPerTick = 0.5f;       // 기록 한 프레임의 경기 시간
        private const float Epsilon = 2e-3f;             // 프레임 번호가 수천이라 float 커서의 소수 정밀도가 0.0005 안팎이다 (이보다 넉넉히)

        public enum Phase { Play, QuarterBreak, PeriodOpen, ToBench, Bench, FromBench }

        private readonly SpatialPlayback _p;
        private readonly ReplayTimeline _timeline;
        private readonly float[] _visibleAt;      // 이벤트 e까지 모두 보이는 재생 위치 (앞 이벤트보다 먼저 보이지 않게 누적 최대)
        private readonly bool[] _timeoutLeg;
        private readonly Dictionary<int, int> _timeoutEvent = new Dictionary<int, int>();   // 프레임 사이 → 그 안의 마지막 작전 타임 이벤트
        private readonly List<PlayerPose> _poses = new List<PlayerPose>();
        private readonly List<PlayerPose> _raw = new List<PlayerPose>();
        private float _phaseSeconds;
        private int _phaseFrom = -1;              // 쿼터 끝·작전 타임이 일어난 프레임 사이
        private bool _seekedPastStart;            // 0보다 뒤 시각으로 건너뛰어 왔다

        public TraceDriver(ReplayTimeline timeline)
        {
            _timeline = timeline;
            GameResult r = timeline.Result;
            _p = new SpatialPlayback(r, r.Home.Team, r.Away.Team);
            _visibleAt = new float[_p.EventCount];
            float latest = 0f;
            for (int e = 0; e < _visibleAt.Length; e++)
            {
                latest = Mathf.Max(latest, _p.EventAt(e));
                _visibleAt[e] = latest;
            }
            _timeoutLeg = new bool[_p.FrameCount];
            for (int f = 0; f < _p.FrameCount; f++) _timeoutLeg[f] = _p.HasTimeout(f);
            for (int e = 0; e < _p.EventCount; e++)
            {
                if (timeline.Frames[e].Event.Type == GameEventType.Timeout) _timeoutEvent[_p.EventLeg(e)] = e;
            }
            Seek(0f);
        }

        public SpatialPlayback Playback => _p;
        public float Cursor { get; private set; }
        public Phase Now { get; private set; }
        public float PlayedSeconds { get; private set; }   // 지금까지 진행한 재생 시간 (소리: 멈췄는지 본다)
        public int Seeks { get; private set; }             // 건너뛴 횟수 (소리: 건너뛴 구간은 조용히)
        public int LeftBenchSide { get; set; } = GameResult.HomeSide;   // 하프라인 왼쪽 벤치를 쓰는 팀

        public bool AtEnd => Cursor >= _p.LastFrame;
        private int From => Mathf.Clamp(Mathf.FloorToInt(Cursor), 0, _p.LastFrame);
        private int To => Mathf.Min(From + 1, _p.LastFrame);

        // 쿼터 끝·작전 타임 연출 중 (경기 시계는 멈춰 있다)
        public bool InBreak => Now != Phase.Play;

        // 작전 타임으로 선수들이 벤치에 오가는 중
        public bool InTimeout => Now == Phase.ToBench || Now == Phase.Bench || Now == Phase.FromBench;

        // 이 프레임 사이의 작전 타임을 아직 벤치에서 보이지 않았다 (작전 카드는 벤치에 닿은 뒤에 띄운다)
        public bool TimeoutPending => !AtEnd && _timeoutLeg[From] && (Now == Phase.Play || Now == Phase.ToBench);

        // 작전 카드를 아직 띄우지 말 때: 작전 타임이 벤치에 닿기 전, 쿼터 끝에서 다음 쿼터 대형이 나오기 전
        // (다음 쿼터 작전은 쿼터 끝과 같은 시각에 기록되어 시계로는 구분되지 않는다)
        public bool CardsWaiting => TimeoutPending || Now == Phase.QuarterBreak || (Now == Phase.Play && !AtEnd && _p.CrossesPeriod(From) && Cursor - From <= Epsilon);

        // 새 쿼터 대형에서 시작을 기다리는 중 (시계는 쿼터 시작 시각)
        public bool PeriodOpening => Now == Phase.PeriodOpen;

        // ── 시계·이벤트 ──

        // 경기 시각 (0.1초): 프레임의 기록 시각을 잇는다. 길게 늘인 프레임(슛·자유투)은 앞 0.5초 동안 시계가 가고 나머지는 멈춘다
        public float TimeDs
        {
            get
            {
                if (AtEnd) return _timeline.LengthDs;
                // 경기 시작 (첫 기록 프레임은 첫 0.5초 뒤 자리다). 시작 뒤로 건너뛰어 왔으면 그 프레임 시각이다 (아니면 조금씩 넘기는 화면이 0에 묶인다)
                if (Cursor <= Epsilon && Now == Phase.Play && !_seekedPastStart) return 0f;
                if (Now == Phase.PeriodOpen) return _timeline.PeriodStartDs(_p.Period(From));   // 쿼터 시작 전: 시계는 12:00
                int from = From;
                if (_p.CrossesPeriod(from)) return _p.TimeDsAt(from);   // 쿼터 사이는 다음 쿼터 대형이 나올 때 넘어간다
                float clock = Mathf.Clamp01((Cursor - from) * _p.FrameSeconds(from) / SecondsPerTick);
                return Mathf.Lerp(_p.TimeDsAt(from), _p.TimeDsAt(To), clock);
            }
        }

        // 화면에 보인 마지막 이벤트 (타임라인 프레임 번호와 같다). 작전 타임은 벤치에 닿아야 보인다
        public int VisibleIndex
        {
            get
            {
                if (_visibleAt.Length == 0) return 0;
                if (AtEnd) return _visibleAt.Length - 1;
                int lo = 0, hi = _visibleAt.Length - 1, found = -1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    if (_visibleAt[mid] <= Cursor + Epsilon) { found = mid; lo = mid + 1; }
                    else hi = mid - 1;
                }
                // 벤치에 닿은 뒤: 이번 작전 타임까지는 보인다 (작전 카드를 벤치에서 띄운다)
                if ((Now == Phase.Bench || Now == Phase.FromBench) && _timeoutEvent.TryGetValue(_phaseFrom, out int timeout)) found = Mathf.Max(found, timeout);
                if (TimeoutPending)
                {
                    // 벤치에 닿기 전: 이번 작전 타임과 그 뒤는 아직 안 보인다
                    for (int e = Mathf.Max(0, found); e >= 0 && e <= found; e--)
                    {
                        if (_p.EventLeg(e) < From) break;
                        if (_timeline.Frames[e].Event.Type == GameEventType.Timeout) found = e - 1;
                    }
                }
                return Mathf.Max(0, found);
            }
        }

        // ── 진행 ──

        // 재생 시간 seconds만큼 (배속 포함). 쿼터 작전·작전 타임 카드를 띄울 자리(새 쿼터 대형, 벤치 도착)에서는 남은 시간을 버리고 멈춘다
        public void Advance(float seconds)
        {
            if (seconds <= 0f) return;
            PlayedSeconds += seconds;
            int guard = 0;
            while (seconds > Epsilon && !AtEnd && guard++ < 10000)
            {
                if (Now != Phase.Play)
                {
                    if (AdvancePhase(ref seconds)) return;
                    continue;
                }
                int from = From;
                float t = Cursor - from;
                if (t <= Epsilon && _p.CrossesPeriod(from) && _phaseFrom != from)
                {
                    Begin(Phase.QuarterBreak, from);
                    continue;
                }
                float limit = 1f;
                if (_timeoutLeg[from] && _phaseFrom != from)
                {
                    float at = _p.TimeoutAt(from);
                    if (t >= at - Epsilon)
                    {
                        Cursor = from + at;
                        Begin(Phase.ToBench, from);
                        continue;
                    }
                    limit = at;
                }
                float need = _p.SecondsIn(from, t, limit);   // 공이 죽은 장면은 뒷부분이 늘어나 있다 (SpatialPlayback.DeadBallTail)
                if (seconds < need)
                {
                    Cursor = from + Mathf.Min(limit, _p.FractionAfter(from, t, seconds));
                    return;
                }
                seconds -= need;
                Cursor = from + limit;
            }
        }

        private void Begin(Phase phase, int from)
        {
            Now = phase;
            _phaseSeconds = 0f;
            _phaseFrom = from;
        }

        private float PhaseLength => Now == Phase.QuarterBreak ? QuarterBreakSeconds : Now == Phase.PeriodOpen ? PeriodOpenSeconds : Now == Phase.Bench ? BenchSeconds : BenchWalkSeconds;

        // 쿼터 끝·작전 타임 연출을 진행한다. 카드를 띄울 자리에 닿으면 true (이번 진행은 거기서 멈춘다)
        private bool AdvancePhase(ref float seconds)
        {
            float use = Mathf.Min(seconds, PhaseLength - _phaseSeconds);
            _phaseSeconds += use;
            seconds -= use;
            if (_phaseSeconds < PhaseLength - Epsilon) return false;
            _phaseSeconds = 0f;
            switch (Now)
            {
                case Phase.QuarterBreak:
                    Now = Phase.Play;
                    if (_p.IsTip(_phaseFrom)) return false;   // 연장 점프볼은 연출로 이어 간다
                    Cursor = _phaseFrom + 1;                  // 새 쿼터 대형으로 바로: 시작 전에 작전 카드를 먼저 보인다
                    Now = Phase.PeriodOpen;
                    return true;
                case Phase.PeriodOpen:
                    Now = Phase.Play;
                    return false;
                case Phase.ToBench:
                    Now = Phase.Bench;
                    return true;
                case Phase.Bench:
                    Now = Phase.FromBench;
                    return false;
                default:
                    Now = Phase.Play;
                    Cursor = _phaseFrom + 1;   // 다음 공격 대형에서 이어 간다
                    return false;
            }
        }

        // 경기 시각 timeDs 이후 첫 프레임으로 건너뛴다 (연출은 처음부터)
        public void Seek(float timeDs)
        {
            Seeks++;
            _seekedPastStart = timeDs > 0f;
            Now = Phase.Play;
            _phaseSeconds = 0f;
            _phaseFrom = -1;
            if (timeDs >= _timeline.LengthDs)
            {
                Cursor = _p.LastFrame;
                return;
            }
            int lo = 0, hi = _p.LastFrame, found = _p.LastFrame;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_p.TimeDsAt(mid) >= timeDs) { found = mid; hi = mid - 1; }
                else lo = mid + 1;
            }
            Cursor = found;
        }

        // ── 화면 ──

        // 후반·연장은 코트를 뒤집는다 (홈이 왼쪽을 공격)
        private bool Mirrored(int frame) => _p.Period(Mathf.Clamp(frame, 0, _p.LastFrame)) >= 3;

        public Vector2 Court(Vector2 recorded, int frame) => Mirrored(frame) ? -recorded : recorded;

        private float TimeoutCursor => _phaseFrom + _p.TimeoutAt(_phaseFrom);

        // 지금 코트(또는 벤치)에 보일 선수와 자리
        public IReadOnlyList<PlayerPose> Players()
        {
            _poses.Clear();
            int from = From;
            switch (Now)
            {
                case Phase.ToBench:
                    AddBenchWalk(Ease(_phaseSeconds / BenchWalkSeconds), outbound: true);
                    break;
                case Phase.Bench:
                    AddBenchWalk(1f, outbound: true);
                    break;
                case Phase.FromBench:
                    AddBenchWalk(Ease(_phaseSeconds / BenchWalkSeconds), outbound: false);
                    break;
                default:
                    _p.PlayersAt(Now == Phase.QuarterBreak ? from : Cursor, _raw);
                    foreach (PlayerPose pose in _raw) _poses.Add(new PlayerPose(pose.Id, Court(pose.Position, from)));
                    break;
            }
            return _poses;
        }

        private static float Ease(float u) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));

        // 작전 타임 걸음: 나갈 때는 휘슬 순간 코트에 있던 열 명이 그 자리에서 벤치로, 들어올 때는 다음 프레임의 열 명이 벤치에서 대형 자리로
        // (교체로 들어오는 선수는 나간 선수의 벤치 자리에서 나온다)
        private void AddBenchWalk(float u, bool outbound)
        {
            int frame = outbound ? _phaseFrom : Mathf.Min(_phaseFrom + 1, _p.LastFrame);
            if (outbound) _p.PlayersAt(TimeoutCursor, _raw);
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    int id = _p.PlayerId(frame, side, slot);
                    Vector2 recorded = _p.PlayerAt(frame, side, slot);
                    Vector2 court = Court(outbound ? PoseOf(_raw, id, recorded) : recorded, frame);
                    Vector2 bench = BenchSpot(side, slot);
                    _poses.Add(new PlayerPose(id, outbound ? Vector2.Lerp(court, bench, u) : Vector2.Lerp(bench, court, u)));
                }
            }
        }

        private static Vector2 PoseOf(List<PlayerPose> poses, int id, Vector2 fallback)
        {
            foreach (PlayerPose p in poses) if (p.Id == id) return p.Position;
            return fallback;
        }

        // 벤치 자리: 아래 사이드라인 밖, 하프라인 기준으로 한 팀은 왼쪽, 한 팀은 오른쪽
        public Vector2 BenchSpot(int side, int slot)
        {
            float dir = side == LeftBenchSide ? -1f : 1f;
            return new Vector2(dir * (BenchNear + slot * BenchGap), -(CourtLayout.HalfWidth + BenchOut));
        }

        public Vector2 Ball()
        {
            int from = From;
            switch (Now)
            {
                case Phase.QuarterBreak: return Court(_p.BallAt(from), from);
                case Phase.ToBench:
                case Phase.Bench: return Court(_p.BallAt(TimeoutCursor), _phaseFrom);
                case Phase.FromBench:
                    int to = Mathf.Min(_phaseFrom + 1, _p.LastFrame);
                    return Vector2.Lerp(Court(_p.BallAt(TimeoutCursor), _phaseFrom), Court(_p.BallAt(to), to), Ease(_phaseSeconds / BenchWalkSeconds));
                default: return Court(_p.BallAt(Cursor), from);
            }
        }

        public float BallScale => Now == Phase.Play ? _p.BallScaleAt(Cursor) : 1f;

        public float Lift(int playerId) => Now == Phase.Play ? _p.LiftAt(playerId, Cursor) : 0f;

        // 공을 몰고 있는 선수 (없으면 0)
        public int Holder => Now == Phase.Play ? _p.HolderAt(Cursor) : 0;

        // 드리블 소리를 낼 선수: 라인 밖에서 공을 들고 선 인바운드 선수는 드리블하지 않는다
        public int Dribbler
        {
            get
            {
                int holder = Holder;
                if (holder == 0 || _p.IsInboundLeg(From)) return 0;
                Vector2 at = _p.PlayersAtHolder(Cursor);
                bool inside = Mathf.Abs(at.x) <= CourtLayout.HalfLength && Mathf.Abs(at.y) <= CourtLayout.HalfWidth;
                return inside ? holder : 0;
            }
        }

        // 지금 슛 공이 날아가는 중인가
        public bool BallInFlight => Now == Phase.Play && _p.IsShotLeg(From) && !_p.HasBall(Cursor);

        public int DribbleBounce => _p.DribbleBounce(Cursor);

        public bool RimShake(out Vector2 basket, out float scale)
        {
            if (Now == Phase.Play && _p.RimShakeAt(Cursor, out basket, out scale))
            {
                basket = Court(basket, From);
                return true;
            }
            basket = default;
            scale = 1f;
            return false;
        }
    }
}
