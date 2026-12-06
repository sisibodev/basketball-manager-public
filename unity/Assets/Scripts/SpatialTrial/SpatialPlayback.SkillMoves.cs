using Basketball.Sim.Game;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Replay;
using UnityEngine;

namespace Basketball.Unity.SpatialTrial
{
    // 규칙 판 36 기술 동작의 연출 (계산은 시뮬 그대로, 그리는 경로만 다르다).
    // 사이드스텝: 치고 들어간 자리에서 모았다가 옆으로 짧게 뛰어(살짝 뜬다) 내려서고 바로 점퍼.
    // 유로스텝: 밖에서 몰고 들어온 돌파의 마지막 틱부터 첫 걸음은 길목 수비를 피해 한쪽으로(수비가 따라 붙는다), 둘째 걸음은 반대쪽으로 건너 그 수비를 지나 레이업.
    // 스핀 무브: 바로 앞에 붙은 수비의 반대쪽(빈 쪽)으로 몸을 돌리며 그 옆으로 휘어 지나간다 (공이 몸 둘레를 돈다).
    // 드롭스텝: 포스트에서 수비 반대쪽으로 반원을 돌아 골대 쪽으로 들어가 올린다. 핸드오프: 공이 날지 않고 손에서 손으로.
    // 턴어라운드: 골대를 등지고 한 박자 버티며 밀고 들어갔다가, 공을 몸 둘레로 반 바퀴 돌려 골대 쪽으로 돌며 뛰어 쏜다 (살짝 뒤로 뜬다).
    // 뱅크샷(시험): 윙 30~60도의 중거리 성공 슛 일부는 백보드를 찍고 림으로 (보드 소리)
    public sealed partial class SpatialPlayback
    {
        public const float SideHopGather = 0.15f;     // 스텝백·사이드스텝: 이때까지 모으고 (조금만 움직인다)
        public const float SideHopLand = 0.8f;        // 이때 뛴 자리에 내려선다
        private const float SideHopGatherShare = 0.1f;   // 모으는 동안 가는 몫
        private const float SideHopHeight = 0.35f;    // 옆으로 뛰며 살짝 뜬다 (점프슛 1)

        public const float EuroSwing = 2.5f;          // 유로스텝: 옆으로 비키는 폭 (피트, 진행 방향 양쪽)
        public const float EuroDefLean = 1.5f;        // 첫 걸음 쪽으로 따라 붙는 길목 수비 (피트)
        private const float EuroFallbackZig = 0.5f;
        private const float EuroZagRoom = 6f, EuroMinZag = 0.6f;   // 레이업 프레임을 림에서 6ft 안에서 시작하면 둘째 걸음 폭을 그만큼 줄인다 (0.6배까지)   // 앞 돌파 틱이 없으면 레이업 프레임 안에서 첫 걸음을 도약 전 절반에

        public const float SpinBulge = 2f;            // 스핀으로 수비 옆을 도는 경로가 휘는 폭 (피트)
        private const float SpinDefReach = 6f;        // 이 안에 앞(진행 방향)에 있는 수비를 돌아 제친다

        public const float DropReleaseAt = 0.5f;      // 드롭스텝: 반원을 돈 뒤 놓는다
        public const float DropPivot = 1.25f;         // 반원의 반지름 (피트): 골대 쪽 2.5ft 자리로 돌아 들어간다
        public const float HandoffFrom = 0.15f, HandoffTo = 0.45f;   // 핸드오프: 이 사이에 공이 빅맨 손에서 가드 손으로 넘어간다
        public const float BankBoardShare = 0.8f;     // 뱅크샷: 날아간 몫의 80%에 보드에 닿는다
        public const float BankBoardDepth = 1.25f;    // 림 중심에서 보드까지 (피트, 베이스라인 쪽)
        public const float BankBoardSide = 0.9f;      // 보드에 닿는 자리: 림 중심에서 슈터 쪽으로
        public const int BankSharePct = 18;
        public const float BankMinDegrees = 30f, BankMaxDegrees = 60f;   // 베이스라인에서 잰 슛 각도

        public const float TurnReleaseAt = 0.5f;      // 턴어라운드: 버티고 돈 뒤 놓는다 (보통 슛 0.25)
        public const float TurnBackIn = 0.2f;         // 이때까지 등지고 수비 쪽(골대 쪽)으로 밀고 들어간다
        private const float TurnBackFeet = 0.8f;
        private const float TurnFadeFeet = 1.2f;      // 쏘며 골대 반대쪽으로 살짝 뜬다
        private const float TurnHoldReach = 1.4f;     // 몸 중심에서 공까지 (돌리는 반지름)
        private const float TurnLiftGrowth = 0.25f;   // 돌리며 들어 올린다
        public const float TurnContactFeet = 3f;      // 등 뒤(골대 쪽) 이 안에 붙은 수비만 등으로 민다
        private const float TurnContactCos = 0.5f;    // 골대 쪽 ±60도

        public const float LeadRunSpeed = 16f;        // 리드 패스 프레임: 받는 동료가 이 빠르기(ft/s)로 달려 들어가게 길이를 정한다

        private bool[] _euroLeg;      // 프레임 i → i+1 사이 유로스텝 레이업
        private bool[] _euroLeadLeg;  // 그 앞 돌파 틱 (첫 걸음)
        private Vector2[] _euroSide;  // 유로스텝 첫 걸음 쪽 (단위 벡터, 레이업 프레임 번호에)
        private int[] _euroDef;       // 첫 걸음에 따라 붙는 길목 수비 Id (레이업 프레임 번호에)
        private float[] _euroZag;     // 둘째 걸음 폭 배율 (림 바로 앞에서 시작하면 줄인다: 림을 끼고 크게 돌지 않게)
        private bool[] _dropLeg;      // 드롭스텝 골밑 슛
        private bool[] _handoffLeg;   // 핸드오프
        private bool[] _bankLeg;      // 뱅크샷
        private bool[] _turnLeg;      // 턴어라운드 점퍼
        private int[] _turnPush;      // 턴어라운드에서 등으로 밀어내는 수비 Id (등 뒤 3ft 안에 붙었을 때만, 아니면 0: 밀지 않고 바로 돈다)

        public bool IsEuroStep(int f) => InRange(f) && _euroLeg[f];
        public bool IsEuroLead(int f) => InRange(f) && _euroLeadLeg[f];
        public bool IsDropStep(int f) => InRange(f) && _dropLeg[f];
        public bool IsHandoff(int f) => InRange(f) && _handoffLeg[f];
        public bool IsBank(int f) => InRange(f) && _bankLeg[f];
        public bool IsTurnaround(int f) => InRange(f) && _turnLeg[f];

        // 프레임 f → f+1 사이 스핀 무브 (같은 선수가 공을 쥔 채)
        public bool IsSpin(int f) => f >= 0 && f < LastFrame && _trace.HandlerMove(f + 1) == SpatialTrace.MoveSpin && HeldLeg(f)
            && _trace.BallHolderId(f) == _trace.BallHolderId(f + 1);

        // 프레임 f → f+1 사이 사이드스텝으로 옆으로 뛴다 (같은 선수가 공을 쥔 채)
        public bool IsSideHop(int f) => IsHopMove(f, SpatialTrace.MoveSideStep);

        // 프레임 f → f+1 사이 스텝백으로 뒤로 뛴다 (2026-11-17 사용자: 사이드스텝으로 만든 모았다 짧게 뛰기가 스텝백에 어울린다)
        public bool IsStepBackHop(int f) => IsHopMove(f, SpatialTrace.MoveStepBack);

        // 스텝백·사이드스텝: 모았다가 짧게 뛰어(살짝 뜬다) 내려선다
        public bool IsHop(int f) => IsSideHop(f) || IsStepBackHop(f);

        private bool IsHopMove(int f, int move) => f >= 0 && f < LastFrame && _trace.HandlerMove(f + 1) == move && HeldLeg(f)
            && _trace.BallHolderId(f) == _trace.BallHolderId(f + 1);

        // 사이드스텝으로 뛴 프레임 f 바로 다음 프레임 사이에 그 선수의 사이드스텝 슛이 있다 (슛 글자가 뜬다)
        public bool SideStepShotAfter(int f)
        {
            if (f < 0 || f >= LastFrame) return false;
            int holder = _trace.BallHolderId(f);
            foreach (GameEvent e in EventsBefore(f + 1))
            {
                if (e.Type == GameEventType.Shot && e.PlayerId == holder && (e.Style == PlayStyle.SideStep || e.Style == PlayStyle.BuzzerBeater)) return true;
            }
            return false;
        }

        public int SwitchIdAt(int frame) => _trace.SwitchId(Mathf.Clamp(frame, 0, LastFrame));
        public int BackdoorIdAt(int frame) => _trace.BackdoorId(Mathf.Clamp(frame, 0, LastFrame));

        private bool InRange(int f) => f >= 0 && f <= LastFrame;

        private void AllocSkillMoves(int n)
        {
            _euroLeg = new bool[n];
            _euroLeadLeg = new bool[n];
            _euroSide = new Vector2[n];
            _euroDef = new int[n];
            _euroZag = new float[n];
            _dropLeg = new bool[n];
            _handoffLeg = new bool[n];
            _bankLeg = new bool[n];
            _turnLeg = new bool[n];
            _turnPush = new int[n];
        }

        // 슛 프레임의 기술 표시 (AddShotCue가 부른다): 유로스텝·드롭스텝·뱅크샷·턴어라운드
        private void MarkSkillShot(GameEvent e, int index, int from, bool release)
        {
            _euroLeg[from] = _layupLeg[from] && e.Style == PlayStyle.EuroStep;
            _dropLeg[from] = release && !_layupLeg[from] && e.Style == PlayStyle.DropStep;
            _turnLeg[from] = release && e.Shot == ShotKind.Mid && e.Style == PlayStyle.Turnaround && !_hookLeg[from] && !_floaterLeg[from];
            _bankLeg[from] = _standLeg[from] && e.Made && e.Shot == ShotKind.Mid && !_hookLeg[from] && !_turnLeg[from] && BankAngle(from, e)
                && (index * 31 + from * 7) % 100 < BankSharePct;
            if (_euroLeg[from]) MarkEuro(from, e.PlayerId);
            if (_turnLeg[from]) _turnPush[from] = BackedDefender(from, e.PlayerId);
        }

        // 윙 30~60도 (베이스라인에서 잰 각도)
        private bool BankAngle(int from, GameEvent e)
        {
            Vector2 d = ShotSpot(from, e) - CourtLayout.Basket(DirectionOf(e.Team));
            float degrees = Mathf.Atan2(Mathf.Abs(d.y), Mathf.Abs(d.x)) * Mathf.Rad2Deg;
            return degrees >= BankMinDegrees && degrees <= BankMaxDegrees;
        }

        // 뱅크샷 공이 보드에 닿는 재생 위치 (보드 소리)
        public float BankBoardAt(int from) => from + ReleaseAt(from) + BankBoardShare * (RimAt(from) - ReleaseAt(from));

        // ── 스텝백·사이드스텝 ──

        // 옆으로 뛰는 걸음: 모았다가 짧게 뛰어 내려선다 (0~1)
        private static float SideHopShare(float t)
        {
            if (t < SideHopGather) return SideHopGatherShare * t / SideHopGather;
            if (t < SideHopLand) return SideHopGatherShare + (1f - SideHopGatherShare) * Mathf.SmoothStep(0f, 1f, (t - SideHopGather) / (SideHopLand - SideHopGather));
            return 1f;
        }

        // 스텝백·사이드스텝으로 뛰며 살짝 뜬다 (BuildCues 끝에서)
        private void AddSideHops()
        {
            for (int f = 0; f < LastFrame; f++)
            {
                if (!IsHop(f)) continue;
                float peak = (SideHopGather + SideHopLand) / 2f, half = (SideHopLand - SideHopGather) / 2f;
                AddJump(_trace.BallHolderId(f), f + peak, half, half, SideHopHeight);
            }
        }

        // ── 유로스텝 ──

        // 첫 걸음 쪽과 따라 붙는 수비: 앞 돌파 틱 시작 자리에서 골대 쪽 길목에 있는 가장 가까운 수비의 반대쪽으로 (거의 정면이면 프레임 번호로).
        // 수비는 첫 걸음을 따라 그쪽으로 붙고, 둘째 걸음은 그 수비가 비운 쪽으로 건너 지나간다
        private void MarkEuro(int from, int shooter)
        {
            int lead = from - 1;
            bool hasLead = lead >= 0 && HeldLeg(lead) && _trace.BallHolderId(lead) == shooter && _trace.BallHolderId(from) == shooter && !_euroLeg[lead];
            if (lead >= 0) _euroLeadLeg[lead] = hasLead;
            int startFrame = hasLead ? lead : from;
            int off = _shotTeam[from], def = 1 - off;
            int slot = SlotOf(startFrame, off, shooter);
            Vector2 start = slot >= 0 ? PlayerAt(startFrame, off, slot) : _ball[startFrame];
            Vector2 toRim = CourtLayout.Basket(DirectionOf(off)) - start;
            Vector2 dir = toRim.sqrMagnitude > 0.01f ? toRim.normalized : Vector2.right;
            Vector2 left = new Vector2(-dir.y, dir.x);
            float best = float.MaxValue, lean = 0f;
            int defId = 0;
            for (int s = 0; s < 5; s++)
            {
                Vector2 d = PlayerAt(startFrame, def, s) - start;
                if (Vector2.Dot(d, dir) <= 0f || d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                lean = Vector2.Dot(d, left);
                defId = _trace.PlayerId(startFrame, def, s);
            }
            float sign = Mathf.Abs(lean) > 0.3f ? -Mathf.Sign(lean) : (from & 1) == 0 ? 1f : -1f;   // 첫 걸음은 수비 반대쪽으로 (부딪히지 않게)
            _euroSide[from] = left * sign;
            _euroDef[from] = defId;
            int shotSlot = SlotOf(from, off, shooter);
            float shotRim = Vector2.Distance(shotSlot >= 0 ? PlayerAt(from, off, shotSlot) : _ball[from], CourtLayout.Basket(DirectionOf(off)));
            _euroZag[from] = Mathf.Clamp(shotRim / EuroZagRoom, EuroMinZag, 1f);
        }

        // 앞 돌파 틱의 첫 걸음: 길목 수비 반대쪽으로 비켜 나가며 앞으로
        private Vector2 EuroLeadOffset(int lead, float t) => _euroSide[lead + 1] * (EuroSwing * Mathf.SmoothStep(0f, 1f, t));

        // 레이업 프레임: 첫 걸음 자리에서 반대쪽으로 크게 건너며(둘째 걸음) 도약하고, 내려설 때 기록된 자리로 돌아온다
        private Vector2 EuroOffset(int from, float t)
        {
            bool hasLead = from > 0 && _euroLeadLeg[from - 1];
            float zig = hasLead ? 0f : LayupTakeoffAt * EuroFallbackZig;
            float a;
            if (!hasLead && t < zig) a = Mathf.SmoothStep(0f, 1f, t / zig);
            else if (t < LayupTakeoffAt) a = Mathf.Lerp(1f, -_euroZag[from], Mathf.SmoothStep(0f, 1f, (t - zig) / (LayupTakeoffAt - zig)));
            else if (t < LayupLandAt) a = -_euroZag[from] * (1f - Mathf.SmoothStep(0f, 1f, (t - LayupTakeoffAt) / (LayupLandAt - LayupTakeoffAt)));
            else a = 0f;
            return _euroSide[from] * (EuroSwing * a);
        }

        // 길목 수비: 첫 걸음을 따라 그쪽으로 붙었다가 (속는다) 레이업이 끝나면 기록된 자리로
        private Vector2 EuroDefenderShift(int id, int from, float t)
        {
            if (id == 0) return Vector2.zero;
            if (_euroLeadLeg[from] && from + 1 <= LastFrame && _euroDef[from + 1] == id) return _euroSide[from + 1] * (EuroDefLean * Mathf.SmoothStep(0f, 1f, t));
            if (!_euroLeg[from] || _euroDef[from] != id) return Vector2.zero;
            bool hasLead = from > 0 && _euroLeadLeg[from - 1];
            float zig = hasLead ? 0f : LayupTakeoffAt * EuroFallbackZig;
            float s = !hasLead && t < zig ? Mathf.SmoothStep(0f, 1f, t / zig) : t < LayupLandAt ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - LayupLandAt) / (1f - LayupLandAt));
            return _euroSide[from] * (EuroDefLean * s);
        }

        // ── 스핀 무브 ──

        // 스핀 무브: 공 가진 선수의 경로가 앞의 수비 반대쪽(빈 쪽)으로 휜다
        private Vector2 SpinOffset(int from, int to, float t)
        {
            Vector2 move = _ball[to] - _ball[from];
            if (move.sqrMagnitude < 0.01f) return Vector2.zero;
            Vector2 side = new Vector2(-move.y, move.x).normalized;
            return side * (SpinSign(from) * SpinBulge * Mathf.Sin(Mathf.PI * t));
        }

        // 도는 쪽 (+1 = 진행 방향 왼쪽으로 휘며 반시계로 돈다, -1 = 오른쪽·시계): 돌기 시작할 때 6ft 안 가장 가까운 수비의 반대쪽
        // (2026-11-17 사용자: 수비 있는 쪽으로 돌았다. 진행 방향 앞쪽 수비만 찾다가 못 찾으면 늘 같은 쪽으로 돌던 것을 고침)
        public float SpinSign(int from)
        {
            int to = Mathf.Min(from + 1, LastFrame);
            int off = _trace.OffenseSide(from), def = 1 - off;
            Vector2 move = _ball[to] - _ball[from];
            float best = SpinDefReach * SpinDefReach, cross = 0f;
            for (int s = 0; s < 5; s++)
            {
                Vector2 d = PlayerAt(from, def, s) - _ball[from];
                if (d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                cross = move.x * d.y - move.y * d.x;
            }
            if (Mathf.Abs(cross) < 0.01f) cross = (from & 1) == 0 ? 1f : -1f;
            return cross > 0f ? -1f : 1f;
        }

        // 스핀 무브의 공: 손에 쥔 공이 몸 둘레를 한 바퀴 돈다. 경로는 빈 쪽으로 휘고, 몸은 수비에 등을 대며 그 반대 방향으로 돈다
        // (2026-11-17 사용자 그림: 수비가 오른쪽 아래면 왼쪽으로 크게 돌며 시계 방향으로 감아 나간다 — 휘는 쪽과 회전 방향이 반대)
        private Vector2 SpinBall(int from, int to, float t)
        {
            int holder = _trace.BallHolderId(from);
            float angle = -SpinSign(from) * 2f * Mathf.PI * Mathf.SmoothStep(0f, 1f, t);
            Vector2 hold = HoldOffset(from, to, t);
            Vector2 turned = new Vector2(hold.x * Mathf.Cos(angle) - hold.y * Mathf.Sin(angle), hold.x * Mathf.Sin(angle) + hold.y * Mathf.Cos(angle));
            return PoseOf(holder, from, to, t) + turned;
        }

        // ── 드롭스텝 ──

        // 드롭스텝: 수비 반대쪽으로 반원을 돌아 골대 쪽 2.5ft 자리에서 뛰어 올리고, 공이 림에 닿은 뒤 기록된 자리로
        private Vector2 DropPose(int from, float t, Vector2 start, Vector2 end)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));
            Vector2 toRim = rim - start;
            if (toRim.sqrMagnitude < 0.01f) return Vector2.Lerp(start, end, t);
            Vector2 dir = toRim.normalized;
            float pivot = Mathf.Min(DropPivot, toRim.magnitude * 0.4f);
            Vector2 center = start + dir * pivot;
            float rimAt = RimAt(from);
            if (t >= rimAt) return Vector2.Lerp(center + dir * pivot, end, (t - rimAt) / (1f - rimAt));
            float a = Mathf.PI * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / DropReleaseAt));   // 0 = 처음 자리, π = 골대 쪽 자리
            Vector2 side = new Vector2(-dir.y, dir.x) * (NearestDefenderCross(from, start, dir) > 0f ? -1f : 1f);   // 가장 가까운 수비의 반대쪽으로 돈다
            return center - dir * (pivot * Mathf.Cos(a)) + side * (pivot * Mathf.Sin(a));
        }

        // 프레임 from에서 start에 가장 가까운 수비가 dir의 왼쪽(+)·오른쪽(−) 어디에 있나
        private float NearestDefenderCross(int from, Vector2 start, Vector2 dir)
        {
            int def = 1 - _shotTeam[from];
            float best = float.MaxValue, cross = 1f;
            for (int s = 0; s < 5; s++)
            {
                Vector2 d = PlayerAt(from, def, s) - start;
                if (d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                cross = dir.x * d.y - dir.y * d.x;
            }
            return cross;
        }

        // ── 턴어라운드 ──

        // 등으로 밀어낼 수비: 슈터 3ft 안, 골대 쪽(±60도)에 붙은 가장 가까운 수비 (없으면 0)
        private int BackedDefender(int from, int shooter)
        {
            int off = _shotTeam[from], slot = SlotOf(from, off, shooter);
            if (slot < 0) return 0;
            Vector2 me = PlayerAt(from, off, slot), toRim = (CourtLayout.Basket(DirectionOf(off)) - me).normalized;
            float best = TurnContactFeet;
            int id = 0;
            for (int s = 0; s < 5; s++)
            {
                Vector2 d = PlayerAt(from, 1 - off, s) - me;
                if (d.magnitude > best || Vector2.Dot(d.normalized, toRim) < TurnContactCos) continue;
                best = d.magnitude;
                id = _trace.PlayerId(from, 1 - off, s);
            }
            return id;
        }

        public bool TurnBacksDown(int f) => InRange(f) && _turnLeg[f] && _turnPush[f] != 0;
        public int TurnPushedId(int f) => InRange(f) ? _turnPush[f] : 0;

        // 등으로 미는 몫 (0~1): 밀고 들어가 버티고, 놓은 뒤 공이 림에 닿을 때까지 풀린다. 붙은 수비가 없으면 0 (밀지 않는다)
        private float TurnBackShare(int from, float t)
        {
            if (_turnPush[from] == 0) return 0f;
            if (t < TurnBackIn) return Mathf.SmoothStep(0f, 1f, t / TurnBackIn);
            if (t < TurnReleaseAt) return 1f;
            float rimAt = RimAt(from);
            return t < rimAt ? 1f - Mathf.SmoothStep(0f, 1f, (t - TurnReleaseAt) / (rimAt - TurnReleaseAt)) : 0f;
        }

        // 슈터: 등에 붙은 수비가 있으면 골대 쪽으로 밀고 들어가 버티고(없으면 받은 자리에서 바로), 돌며 뛰어 쏜 뒤 골대 반대쪽으로 살짝 뜨고, 공이 림에 닿은 뒤 기록된 자리로
        private Vector2 TurnPose(int from, float t, Vector2 start, Vector2 end)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));
            Vector2 away = (start - rim).sqrMagnitude > 0.01f ? (start - rim).normalized : Vector2.right;
            float back = _turnPush[from] != 0 ? TurnBackFeet : 0f;
            Vector2 backed = start - away * back, fade = start + away * (TurnFadeFeet - back);
            float rimAt = RimAt(from);
            if (t < TurnBackIn) return Vector2.Lerp(start, backed, Mathf.SmoothStep(0f, 1f, t / TurnBackIn));
            if (t < TurnReleaseAt) return backed;
            if (t < rimAt) return Vector2.Lerp(backed, fade, Mathf.SmoothStep(0f, 1f, (t - TurnReleaseAt) / (rimAt - TurnReleaseAt)));
            return Vector2.Lerp(fade, end, (t - rimAt) / (1f - rimAt));
        }

        // 등으로 밀리는 수비: 슈터가 밀고 들어간 만큼 같이 밀려났다가 풀린다 (몸이 닿아 있는 것처럼)
        private Vector2 TurnDefenderShift(int id, int from, float t)
        {
            if (id == 0 || !_turnLeg[from] || _turnPush[from] != id) return Vector2.zero;
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));
            Vector2 away = (_ball[from] - rim).sqrMagnitude > 0.01f ? (_ball[from] - rim).normalized : Vector2.right;
            return -away * (TurnBackFeet * TurnBackShare(from, t));
        }

        // 공 (슈터 중심에서): 받은 손 자리(앞 프레임 사이 끝과 같은 자리)에서 시작해 버티는 동안 골대 반대쪽(수비에서 먼 쪽)으로 감싸 쥐고,
        // 빈 쪽으로 반 바퀴 돌려 놓을 때 골대 쪽에 (순간이동 없이 이어진다)
        private Vector2 TurnHold(int from, float t)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));
            Vector2 away = (_ball[from] - rim).sqrMagnitude > 0.01f ? (_ball[from] - rim).normalized : Vector2.right;
            Vector2 start = HoldOffset(from, from, 0f);
            if (start.sqrMagnitude < 0.0001f) start = away * TurnHoldReach;
            float a0 = Mathf.Atan2(start.y, start.x) * Mathf.Rad2Deg, a1 = Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg;
            float sign = TurnSign(from);
            float delta = Mathf.DeltaAngle(a0, a1);
            if (Mathf.Abs(delta) > 170f) delta = Mathf.Abs(delta) * -sign;   // 거의 반대면 수비 반대쪽으로 감싼다
            float gather = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / TurnBackIn));
            float turn = 180f * sign * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnBackIn, TurnReleaseAt, t));
            float angle = (a0 + delta * gather + turn) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(start.magnitude, TurnHoldReach, gather);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        // 도는 쪽 (+1 반시계): 붙은 수비의 반대쪽 어깨로 돈다
        public float TurnSign(int from)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));
            Vector2 toRim = rim - _ball[from];
            Vector2 dir = toRim.sqrMagnitude > 0.01f ? toRim.normalized : Vector2.left;
            return NearestDefenderCross(from, _ball[from], dir) > 0f ? 1f : -1f;   // 수비가 골대 쪽 방향의 왼쪽이면 공은 오른쪽으로 (반시계로 돌면 골대 반대쪽에서 오른쪽을 지나 골대 쪽)
        }

        // 공 크기: 돌리며 들어 올리고, 놓으면 점프슛처럼 떴다가 림으로
        private float TurnBallScale(float t, float flight)
        {
            float lift = TurnLiftGrowth * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnBackIn, TurnReleaseAt, t));
            if (t < TurnReleaseAt) return 1f + lift;
            return 1f + TurnLiftGrowth * (1f - flight) + ShotBallGrowth * Mathf.Sin(Mathf.PI * flight);
        }

        // ── 핸드오프·뱅크샷 ──

        // 핸드오프의 공: 빅맨 손에 있다가 스쳐 가는 가드 손으로 넘어간다 (뜨지 않는다)
        private Vector2 HandoffBall(int from, int to, float t)
        {
            int giver = _trace.BallHolderId(from), taker = _trace.BallHolderId(to);
            Vector2 give = PoseOf(giver, from, to, t) + HoldOffset(from, from, 0f);
            Vector2 take = PoseOf(taker, from, to, t) + HoldOffset(to, to, 0f);
            return Vector2.Lerp(give, take, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HandoffFrom, HandoffTo, t)));
        }

        // 뱅크샷의 공: 놓은 자리에서 림 뒤 보드(슈터 쪽)로, 보드에서 림으로
        private Vector2 BankBall(int from, int to, float t, Vector2 rim, float rimAt)
        {
            float release = ReleaseAt(from);
            if (t <= release) return ReleaseHand(from, to, t);
            Vector2 hand = ReleaseHand(from, to, release);
            Vector2 board = new Vector2(rim.x + DirectionOf(_shotTeam[from]) * BankBoardDepth, rim.y + Mathf.Sign(hand.y - rim.y) * BankBoardSide);
            float flight = Flight(from, t, rimAt);
            if (flight < BankBoardShare) return Vector2.Lerp(hand, board, flight / BankBoardShare);
            return Vector2.Lerp(board, rim, (flight - BankBoardShare) / (1f - BankBoardShare));
        }

        // ── 리드 패스 ──

        // 받는 동료가 달려 들어간 거리로 프레임 길이를 정한다 (느리게 늘리면 걷는 것처럼 보인다)
        private float LeadSeconds(int from, int receiver)
        {
            int to = Mathf.Min(from + 1, LastFrame), off = _trace.OffenseSide(from);
            int a = SlotOf(from, off, receiver), b = SlotOf(to, off, receiver);
            if (a < 0 || b < 0) return SecondsPerFrame;
            float run = Vector2.Distance(PlayerAt(from, off, a), PlayerAt(to, off, b));
            return Mathf.Clamp(run / LeadRunSpeed, SecondsPerFrame, LeadFrameSeconds);
        }
    }
}
