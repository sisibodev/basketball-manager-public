namespace Basketball.Sim.SpatialSim
{
    // 위치 기반 시험판 전용 상수. 기존 SimTuning은 건드리지 않는다. 거리는 0.1ft, 시간은 ds, 확률은 bp
    internal static class SpatialTuning
    {
        // ── 시간 ──
        public const int TickDs = 5;
        public const int ShotClockDs = 240;
        public const int OffRebClockDs = 140;
        public const int InboundTicks = 3;
        public const int ReboundAirTicks = 2;
        public const int AssistWindowDs = 20;
        public const int BreakWindowDs = 80;

        // ── 이동 (속도 % ) ──
        public const int SprintPct = 100;
        public const int WalkUpPct = 55;
        public const int JogPct = 65;
        public const int DribblePct = 88;
        public const int StalledPct = 25;
        public const int AccelUnits = 60;          // 규칙 판 16 관성: 한 틱(0.5초)에 더할 수 있는 속도. 서 있다 출발하면 첫 0.5초에 4.5ft, 정반대로 꺾어도 4.5ft
        public const int DefenseSettledPct = 90;

        // ── 공 가진 선수의 판단 (점수 = 기대 득점 × 1000) ──
        public const int ShotBar = 1115;           // 이 기대 득점이면 쏠 만하다 (빈 골밑 바로 쏘기·세트 플레이로 공격이 빨라져 1080 → 1115)
        public const int PaceBarDivisor = 40;      // 페이스 카드 → 기준 변화
        public const int PatienceDs = 180;         // 공격 시작 뒤 이 시간까지는 슛 기준을 높게 둔다 (175 → 180)
        public const int PatiencePerDs = 6;
        public const int ThreeTaste = -38;   // 슛 고르는 성향: 같은 기대 득점이면 3점보다 안쪽을 좋아한다 (돌파 비용을 올리며 -16 → -38)
        public const int MidTaste = -42;     // (-50 → -42)
        public const int RimTaste = 15;
        public const int PressureStartDs = 110;    // 공격 시간이 이만큼 남으면 기준을 낮추기 시작
        public const int BreakFinishDist = 80;     // 속공 보너스를 받는 마무리 거리
        public const int PressurePerDs = 6;
        public const int DecisionSpread = 150;     // 기준 근처 선택지의 폭 (좁을수록 항상 최선만 고른다)
        public const int ForceShotDs = 5;
        public const int MaxShotRange = 280;
        public const int WideOpenDist = 80;        // 8ft: 진단 기준
        public const int WideOpenBonus = 150;      // 활짝 비면 망설임을 줄인다
        public const int WideOpenGoodShotBonus = 500; // 활짝 비었고 쏠 만한 슛이면 거의 바로 쏜다
        public const int GoodShotPoints = 1000;
        // 규칙 판 16: 슛 판단의 농구 IQ. IQ 60 이상은 붙은 수비의 영향을 다 보고, 1 낮을 때마다 1%씩 덜 본다 (IQ 40이면 80%).
        // 판단마다 기대 득점이 ±(100 - IQ) × 2만큼 흔들린다 (IQ 50이면 ±0.1점)
        public const int ShotSenseFullIq = 60;
        public const int ShotSenseContestPerIq = 1;
        public const int ShotSenseNoisePerIq = 2;    // 기대 득점 1.0점 (진단의 "쏠 만한 슛" 기준)

        public const int NonPrimaryShotPenalty = 170;
        public const int PassCost = 190;
        public const int PassBackPenalty = 110;
        public const int LeadPassDist = 60;        // 뛰어드는 동료 앞 6ft로 찔러 넣는다
        public const int OutletBonus = 90;
        public const int CardShotRateDivisor = 20000;   // 작전 카드의 슛 비중(3점·골밑) → 그 슛을 좋게 보는 정도 (클수록 약하다)
        public const int AceCardDivisor = 60;            // 에이스 사용 가산(카드·팀 성향) → 에이스 슛·패스 받기 점수
        public const int DeepThreeStep = 25;        // 규칙 판 13: 딥 쓰리 스킬은 3점 자리에서 이만큼(2.5ft) 더 바깥에 선다
        public const int DeepThreeDist = 270;       // 규칙 판 13: 이보다 먼 3점(27ft)은 딥 쓰리로 기록한다
        public const int HeaveMinDist = 360;        // 규칙 판 33: NBA 헤이브 거리. 림에서 36ft (센터 서클 바깥 연장선) 밖
        public const int HeaveLastDs = 30;          // 규칙 판 33: 쿼터 남은 3초 안에 던진 슛
        public const int LastShotKeepMinDs = 10;    // 규칙 판 13: 버저 전에 쏘는 마지막 슛은 1~2.5초 남기고 (0.5초 안은 버저비터)
        public const int ShotShareAllowance = 0;   // 한 경기에서 코트 위 동료 평균보다 이만큼 더 쏜 뒤부터
        public const int ShotSharePenalty = 0;     // 더 쏜 슛 하나마다 슛·패스 받기 점수를 깎는다 (0 = 쓰지 않음)
        public const int PrimaryBonus = 220;       // 이번 공격의 주 공격수 (사용률 비례로 뽑는다). 슛 분배를 맞추는 핵심 값
        public const int UsageDivisor = 200;
        public const int UsageReference = 5600;
        public const int DriveCost = 225;          // 빈 골밑 바로 올라가기·세트 플레이 스페이싱으로 돌파가 늘어 올렸다 (170 → 225)
        public const int DriveEdgeWeight = 3;
        public const int DriveCrowdPenalty = 50;
        public const int DriveLaneWidth = 60;
        public const int DriveMinRimDist = 80;
        public const int DriveTicks = 4;
        public const int DrivePullUpPenalty = 100;
        // 규칙 판 28: 빈 길 마무리
        public const int OpenLaneWidthBase = 40;      // 드리블·스피드 평균 50일 때 길목 폭 4ft (이 안의 앞쪽 수비가 길을 막는다)
        public const int OpenLaneRatingBase = 50;     // 길목 폭 기준 드리블·스피드 평균
        public const int OpenLaneWidthPer10 = 4;      // 평균 10점마다 0.4ft 좁게 (99 → 약 2ft, 30 → 4.8ft)
        public const int OpenLaneWidthMin = 20, OpenLaneWidthMax = 60;
        public const int OpenLaneFinishDist = 90;     // 빈 길이면 골대 9ft 안에서는 인내·2옵션 감점 없이 마무리한다
        public const int DriveExtraTicksMax = 2;      // 빈 길이면 돌파를 이만큼 더 이어 간다 (1초)
        public const int LayupMoveUnits = 20;         // 직전 틱에 골대 쪽으로 2ft 넘게 움직였으면 레이업
        public const int LayupMakeBp = 400;           // 레이업 +4%p
        public const int CloseShotMakeBp = 400;       // 제자리 골밑슛 -4%p
        // 규칙 판 29: 골밑 마무리를 NBA 쪽으로 (판 28 측정: 레이업 54.8%, 골밑슛 42.5%, 풋백 47.3%, NBA 림 4ft 안 약 65%)
        public const int LayupMakeBpV29 = 1100;       // 레이업 +11%p
        public const int CloseShotMakeBpV29 = 150;    // 제자리 골밑슛 +1.5%p
        public const int PutbackMakeBpV29 = 700;      // 풋백 +7%p
        public const int HelpBlockReachPct = 60;      // 레이업: 달려오는 수비는 직전 틱 속도의 60%(0.3초)만큼 더 멀리서 블록
        public const int HelpBlockReachMax = 30;      // 최대 3ft
        public const int PutbackBonus = 250;

        // ── 슛: 가장 가까운 수비까지 거리별 가감 ──
        public const int ThreeContestTight = -1100, ThreeContestNear = -480, ThreeContestOpen = -50, ThreeContestWide = 100;
        public const int MidContestTight = -900, MidContestNear = -500, MidContestOpen = -100, MidContestWide = 100;
        public const int RimContestTight = -1280, RimContestNear = -830, RimContestOpen = -310, RimContestWide = 200;
        public const int ThreeDeepPenaltyPerUnit = 7;

        // ── 규칙 판 31: 3점 밸런스 ──
        public const int ThreeBalanceSlopeBp = 14;          // 3점 능력치 기준(55) 위 1점마다 성공률에서 뺀다 (원래 1점마다 +32 → 실제 +18)
        public const int ThreeBalanceEliteRating = 80;      // 이 위로는
        public const int ThreeBalanceEliteBp = 50;          // 1점마다 더 뺀다 (능력치 90이면 모두 -9.9%p)
        public const int ThreeBalanceFreeAttempts = 6;      // 한 경기 3점 시도 이만큼까지는 그대로
        public const int ThreeBalanceExtraAttemptCost = 80; // 넘은 시도 하나마다 3점 기대 득점(×1000)에서 뺀다
        public const int ThreeBalanceTaste = 90;            // 3점 선호를 되돌린다 (성공률이 내려가 리그 3점 시도가 너무 줄지 않게)

        // ── 규칙 판 32: 포지션 역할 (PG, SG, SF, PF, C 순서, %) ──
        public static readonly int[] RolePrimaryPct = { 120, 110, 100, 85, 70 };   // 공격 중심으로 뽑힐 가중
        public const int RoleHandlerRating = 75;                                     // 핸들링이 이 이상이면 공격 중심 가중을 100% 밑으로 내리지 않는다
        public static readonly int[] RoleDriveBias = { 40, 30, 10, -30, -60 };     // 15ft 밖에서 돌파 점수 가감 (기대 득점 ×1000)
        public const int RoleDriveBiasMinDist = 150;                                 // 이보다 먼 곳에서만 (포스트·롤 돌파는 그대로)
        public static readonly int[] RoleHoldPct = { 100, 90, 75, 55, 40 };        // 공을 들고 버틸(드리블로 틈을 볼) 가중
        public const int RoleBigOutletBonus = 150;                                   // 백코트의 PF·C가 가드에게 아웃렛하면 더한다
        public const int RoleBigOutletMinDist = 30;                                  // 그때 아웃렛 최소 거리 3ft (원래 6ft)
        public const int CloseShotMakeBpV32 = 400;                                   // 제자리 골밑슛 +4%p (판 29~31은 +1.5%p)

        // ── 규칙 판 32: 클러치 (4쿼터·연장) ──
        public const int ClutchWindowDs = 1800;          // 마지막 3분
        public const int ClutchChaseMargin = 4;          // 이만큼 이상 지면 서두른다
        public const int ClutchLastMinuteDs = 600;       // 마지막 1분은 1점만 져도 서두른다
        public const int ClutchBarBase = 120;            // 서두를 때 슛 기준을 내린다: 120 + 30 × 점수 차 (최대 300)
        public const int ClutchBarPerPoint = 30;
        public const int ClutchBarMax = 300;
        public const int ClutchPushBp = 3000;            // 서두를 때 속공 확률 가산
        public const int ClutchThreeLastDs = 300;        // 마지막 30초에 정확히 3점 지면
        public const int ClutchThreeDown = 3;
        public const int ClutchThreeTaste = 150;         // 3점 선호를 더한다
        public const int ClutchMilkUntilDs = 60;         // 이기는 팀은 공격 시간이 6초 남을 때까지
        public const int ClutchMilkShotBar = 400;        // 슛 기준을 올리고
        public const int ClutchMilkDriveBar = 200;       // 돌파 기준도 올린다 (속공·빈 골밑은 예외)

        // ── 규칙 판 32: NBA식 어시스트 ──
        public const int AssistCapDs = 80;               // 받은 뒤 스스로 수비를 제치지 않았어도 8초가 넘으면 어시스트가 아니다
        public const int UnassistedShotId = -1;          // 판 32 성공 슛 이벤트의 OtherId: 어시스트 없음 (0은 옛 경기 = 재생이 2초 규칙으로 다시 센다)
        public const int OpenDefenseDist = 60;     // 이보다 멀면 수비 능력치가 성공률에 안 들어간다

        // ── 슈팅 파울 배율 (거리 %). 수비가 반 박자 늦게 따라가며 접촉이 줄어 올렸다 (152/80/20 → 190/120/40) ──
        public const int FoulTightPct = 190, FoulNearPct = 120, FoulOpenPct = 40;

        // ── 블록 ──
        public const int BlockRangeRim = 55, BlockRangeMid = 30, BlockRangeThree = 20;   // 골밑 50 → 55: 수비가 반 박자 늦어 블록이 6개까지 줄었다
        public const int BlockTightPct = 260, BlockNearPct = 200;                      // 2~4ft 160 → 200
        public const int BehindMargin = 20;        // 골밑 슛: 슈터보다 골대에서 이만큼 더 먼 수비는 "뒤"다. 손이 닿는 거리라도 체이스 블록으로 친다
        public const int ChaseBlockRange = 50;     // 골밑 슛을 뒤에서 따라와 쳐낼 수 있는 거리
        public const int ChaseBlockPct = 25;       // 스피드·점프 평균 60일 때 보통 블록 확률의 비율. 1점마다 1%p
        public const int ChaseBlockMinPct = 10, ChaseBlockMaxPct = 80;
        public const int OpenLaneDriveBonus = 100; // 골대까지 수비가 없으면 서서 쏘지 않고 들어간다
        public const int DefenseReactPct = 70;    // 규칙 판 16: 공격수가 직전 0.5초에 움직인 만큼의 이 비율을 이어 간다고 보고 따라간다 (방향을 바꾸면 한 틱 늦는다)
        public const int DefenseReadPct = 70;
        // 규칙 판 16 반응형 수비의 밸런스: 한 박자 늦는 만큼 공을 막는 수비가 더 붙고 빨리 따라붙는다
        public const int BallGapV16 = 30;          // 공 가진 선수와의 간격 (3ft → 2.2ft)
        public const int BallSettledPctV16 = 100;  // 자리 잡은 뒤 따라가는 속도 (90% → 100%)
        public const int StripBpV16 = 40;
        public const int ShotBarV16 = 1175;        // 슛 기준 (1115 → 1150): 수비가 늦어 생긴 틈마다 서두르지 않는다
        public const int DriveCostV16 = 275;       // 돌파 비용 (225 → 255)
        public const int ThreeTasteV16Extra = -25; // 3점 선호를 더 낮춘다 (-60 → -85): 늦은 수비로 생긴 외곽 틈을 모두 3점으로 쓰지 않는다          // 붙어 있을 때 공을 쳐내는 확률 (29 → 34)      // 공을 막는 수비가 드리블 방향을 읽는 정도 (100이면 딱 붙어 다니고, 0이면 한 틱 늦다)

        // ── 턴오버 ──
        public const int LaneRadius = 30;
        public const int LaneRadiusPassingSkill = 40;
        public const int InterceptBp = 430;        // 빈 골밑을 바로 쏘고 돌파가 줄어 스틸이 11개로 떨어져 올렸다 (380 → 430)
        public const int InterceptBpV16 = 720;     // 규칙 판 16: 길목이 넓게 보여 위험한 패스를 덜 하니, 같은 길목 거리에서 조금 더 잘 걷어 낸다 (스틸 수를 판 15만큼)
        public const int BadPassBp = 60;
        public const int StripBp = 29;             // (25 → 29)
        public const int LooseBallBp = 16;
        public const int ChargeBp = 300;
        public const int HandlingReference = 65;
        public const int LongPassDist = 400;
        public const int ReferenceSteal = 3600;    // 스틸 가중치 60²
        // 규칙 판 16: 패스를 고를 때 보는 긴 패스 위험 (SpatialPassRisk, 판단만). 15ft까지는 그대로, 그 뒤 1ft마다
        public const int PassRiskFreeDist = 150;
        public const int PassRiskRadiusDivisor = 10;     // 길목을 살피는 폭 +0.1ft (30ft 패스 +1.5ft)
        public const int PassRiskRadiusMax = 25;         // 최대 +2.5ft
        public const int PassRiskChoicePerFoot = 1;      // 하프코트 패스를 고를 때 점수 -1 (30ft 패스 -15)

        // ── 일반 파울 (수비가 3ft 안에 붙은 틱마다) ──
        public const int ReachFoulBp = 115;        // (78 → 115, 같은 이유)
        public const int FoulWeightReference = 4500;
        public const int ReachRange = 30;
        // 규칙 판 16: 몸 간격. 움직인 뒤 두 선수 중심이 이보다 가까우면 떼어 놓는다 (1.8ft: 어깨를 맞댄 거리)
        public const int BodyGap = 18;
        public const int BodyPasses = 2;
        public const int ChargeContactMargin = 5;  // 차징은 몸 간격 + 0.5ft 안에서 부딪힌 것으로 본다

        // ── 속공 전개: 공을 잡은 순간 "앞선 동료 수 + 1 − 공과 골대 사이의 수비 수"를 읽고 뛸지 정한다 ──
        public const int PushStealBaseBp = 4500;   // 스틸 뒤, 수가 같을 때 뛸 확률
        public const int PushDrebBaseBp = 2500;    // 수비 리바운드 뒤, 수가 같을 때
        public const int PushPerNumberBp = 3500;   // 한 명 우위(열세)마다 더하고(빼고)
        public const int PushMinBp = 300;
        public const int PushMaxBp = 9700;
        public const int AheadMargin = 30;         // 공보다 이만큼 골대 쪽이어야 "앞선" 선수다
        public const int PushCallOffNumbers = -1;  // 프런트코트에서 이만큼 열세가 되면 속공을 접고 세트 오펜스로
        public const int BreakAheadBonus = 250;    // 속공 중 앞선 동료에게 주는 패스 가산
        public const int BreakOpenBonus = 300;     // 그 동료와 골대 사이에 수비가 없을 때
        public const int BreakBackPassPenalty = 300; // 속공 중 뒤로 돌리는 패스 감점
        public const int LaneX = 170;              // 공 없는 선수가 달리는 양쪽 레인
        public const int LaneY = 40;
        public const int LaneTrailIn = 60;         // 같은 쪽 두 번째 주자는 안쪽·뒤쪽으로 비킨다
        public const int LaneTrailBack = 110;

        // ── 팀 성향 (기준값은 패러디 리그 30팀 프로필 평균: 리그 전체가 한쪽으로 쏠리지 않게) ──
        public const int StyleSpeedReference = 62, StyleThreeReference = 58, StyleRimReference = 60, StyleHandlingReference = 71, StyleAceGapReference = 9;
        public const int StylePushPerPoint = 150, StylePushMax = 1500;      // 스피드 1점마다 속공 +1.5%p
        public const int StyleTrapPerPoint = 4, StyleTrapMinPct = 60, StyleTrapMaxPct = 140;
        public const int StyleTastePerPoint = 4, StyleTasteMax = 40;        // 3점·골밑 능력 1점마다 기대 득점 ±4
        public const int StyleScreenPerPoint = 100, StyleScreenMax = 1500;  // 핸들링 1점마다 픽앤롤 +1%p
        public const int StyleCrashPerPoint = 6, StyleCrashMax = 60;        // 골밑 능력 1점마다 크래시 거리 +0.6ft
        public const int StyleAcePerPoint = 150, StyleAceMax = 1500;        // 에이스 격차 1점마다 에이스 사용 +1.5%p

        // ── 세트 플레이 (공격마다 고르는 가중치) ──
        public const int PlayMotionWeight = 60;
        public const int PlayPickAndRollWeight = 18;
        public const int PlayIsolationWeight = 6;
        public const int PlayPostUpWeight = 6;
        public const int PlayStyleDivisor = 100;   // 성향 bp → 가중치 (1500bp = 15)
        public const int PlayTicks = 6;            // 대본이 자리를 정해 주는 시간 (3초), 그 뒤는 상황 판단
        public const int PlayEntryBonus = 80;      // 스타에게 주는 패스 가산
        public const int PostEntryRimDist = 120;   // 포스트업: 스타가 골대 12ft 안에 자리 잡았을 때만

        // ── 더블팀 ──
        public const int DoubleRange = 70;         // 7ft 안에 수비가 둘이면 둘러싸인 것이다 (3점이 약한 선수의 수비는 5.5ft까지 처진다)
        public const int TrapTicks = 4;            // 2초 동안 둘러싼다
        public const int TrapCooldownTicks = 10;   // 푼 뒤 5초는 다시 안 간다
        public const int TrapMinTouchTicks = 1;    // 공을 잡고 0.5초면 간다 (늦게 가면 도착 전에 공이 떠난다)
        public const int TrapRange = 110;          // 이 안에 있는 공 없는 수비만 갈 수 있다 (한 틱에 닿는 거리)
        public const int PostTrapRimDist = 120;    // 골대 12ft 안의 공: 포스트 트랩
        public const int PostTrapBp = 450;         // 틱마다
        public const int SidelineTrapX = 190;      // 사이드라인 6ft 안, 베이스라인 22ft 안: 코너 트랩
        public const int SidelineTrapY = 220;
        public const int SidelineTrapBp = 300;
        public const int AceTrapBp = 200;          // 에이스가 공을 쥐면
        public const int TrapWeakShooterBonus = 60; // 3점이 약한 선수를 맡은 수비가 먼저 간다
        public const int DoubledShotPenalty = 250; // 둘러싸인 공 가진 선수의 판단
        public const int DoubledDrivePenalty = 250;
        public const int DoubledPassBonus = 250;
        public const int TrapRotateShare = 50;     // 로테이션: 맡은 선수와 비운 선수 사이 어디에 서나 (% , 50이면 중간)
        public const int DoubledStripPct = 160;    // 둘러싸이면 스트립·배드 패스가 는다
        public const int DoubledBadPassPct = 140;

        // ── 스텝백 점퍼 ──
        public const int StepBackBp = 50;          // 조건이 맞는 틱마다 (드리블 60 기준). 220이면 경기당 14번, 3점 시도 +9가 된다
        public const int StepBackReferenceDribble = 60;
        public const int StepBackPerPointBp = 10;
        public const int StepBackMinContest = 15;  // 수비가 1.5~5ft에 붙어 있을 때
        public const int StepBackMaxContest = 50;
        public const int StepBackDist = 35;        // 3.5ft 뒤로 (원래 자리 기준)
        public const int StepBackInStep = 25;      // 먼저 수비 쪽으로 2.5ft 치고 들어가 수비를 물러서게 한다
        public const int StepBackMinGain = 250;    // 뒤로 빠진 자리의 기대 득점이 이만큼은 좋아야 한다 (3점)
        public const int StepBackMinGainMid = 80;  // 중거리는 2점이라 이득이 작다
        public const int StepBackShotBonus = 450;  // 빠진 다음 틱의 슛 가산 (공간을 만들었으니 쏜다)

        // ── 페이더어웨이: 수비가 붙은 점퍼를 뒤로 뛰며 쏜다. 수비 손이 못 닿아 콘테스트가 2.5ft 열린 셈이지만 몸이 뒤로 가는 만큼 성공률을 깎는다.
        //    수비보다 키·점프가 낮을수록(막힐 것 같을수록) 피해서 쏜다. 2점에서 주로, 3점은 드물게 ──
        public const int FadeBpMid = 800;          // 정면 수비, 키·점프가 같고 중거리 60일 때
        public const int FadeBpThree = 300;        // 3점 60일 때 (상황 가산까지 더한 뒤 아래 비율을 곱한다)
        public const int FadeThreePct = 35;
        public const int FadeReferenceRating = 60;
        public const int FadePerShotPointBp = 30;  // 슛 능력치 1점당
        public const int FadePerEdgeBp = 60;       // 수비 (키cm + 점프/2) − 슈터 (키cm + 점프/2) 1점당 (수비가 크면 자주, 작으면 그냥 쏜다)
        public const int FadeMinContest = 10;      // 수비가 1~3.5ft에 있을 때만
        public const int FadeMaxContest = 35;
        public const int FadeFrontCosPct = 70;     // 수비가 골대 쪽 ±45도 안(정면)에 서 있어야 한다
        public const int FadePostUpBp = 1500;      // 포스트업의 주인공이 등지고 돌아 쏠 때 가산
        public const int FadeLateClockBp = 800;    // 공격 시간 5초 이하에 정면이 막혔을 때 가산
        public const int FadeLateClockDs = 50;
        public const int FadeGap = 25;             // 뒤로 뛰어 벌어지는 거리 (콘테스트 계산에 더한다)
        public const int FadeCostBp = 350;         // 밸런스 잃는 만큼의 성공률 감점

        // ── 페이스 체인지: 돌파 첫 틱을 느리게 끌다 다음 틱에 치고 나간다. 수비는 느린 걸음을 따라 서다 늦는다 ──
        public const int HesitateBaseBp = 1500;    // 드리블 60일 때 (페이크를 안 쓴 돌파에서). 2000이면 경기당 20번
        public const int HesitatePerPointBp = 100;
        public const int HesitateMinBp = 300;
        public const int HesitateMaxBp = 6000;
        public const int HesitatePct = 30;         // 끄는 틱의 속도
        public const int HesitateStep = 30;        // 끄는 틱에 가는 거리
        public const int BurstForward = 70;        // 치고 나가는 거리
        public const int ShakeBp = 4500;           // 스피드 차 0일 때 수비가 늦는 확률
        public const int ShakePerSpeedPointBp = 90; // 스피드 차 1점당
        public const int ShakeStunTicks = 2;

        // ── 리드 패스: 뛰어드는 동료 앞으로 찔러 넣으려면 패스 감각이 있어야 한다 (없으면 지금 자리로 준다) ──
        public const int LeadPassMinSense = 120;   // 패스 + 농구 IQ 합

        // ── 점프볼: 양 팀에서 키(cm) + 점프 합이 가장 큰 선수끼리. 합의 차 1점당 (키 10cm ≈ 점프 10점). 작아도 이길 수 있다 ──
        public const int JumpBallPerPointBp = 60;

        // ── 앨리웁: 바로 앞 틱의 패스를 골대 10ft 안에서 받아 바로 꽂은 덩크만 (멀리서 받아 몰고 들어간 것은 아니다) ──
        public const int AlleyOopCatchDist = 100;

        // ── 돌파·스크린·컷 ──
        public const int BlowByBaseBp = 3800;
        public const int BlowByPerPointBp = 70;
        public const int BlowByStunTicks = 2;
        public const int AroundSide = 35;          // 제친 수비를 스쳐 지나갈 때 옆으로 비키는 거리
        public const int AroundForward = 60;
        public const int DriveSideMargin = 10;
        public const int FeintBaseBp = 3000;       // 드리블 60일 때 돌파 중 페이크를 쓰는 비율
        public const int FeintReferenceDribble = 60;
        public const int FeintPerPointBp = 120;
        public const int FeintMinBp = 500;
        public const int FeintMaxBp = 7000;
        public const int FeintStep = 50;           // 가는 척하는 거리 (0.5초)
        public const int CrossSide = 40;           // 반대쪽으로 꺾어 들어가는 거리
        public const int CrossForward = 55;
        public const int FeintReach = 70;          // 이 안에 붙은 수비만 페이크에 속는다
        public const int FeintBiteBp = 5000;       // 돌파 우위 0일 때 속는 확률
        public const int FeintBitePerPointBp = 80;
        public const int FeintStunTicks = 2;
        public const int ScreenBp = 4500;
        public const int ScreenRange = 35;
        public const int ScreenStrengthStun = 70;
        public const int SwitchPositionGap = 1;    // 규칙 판 16: 두 수비의 주 포지션이 이 칸 안이면 스크린에 바꿔 막는다 (가드끼리·포워드끼리)
        public const int RollTicks = 5;
        public const int CutTicks = 4;
        public const int CutOpenGap = 90;
        public const int GiveAndGoBp = 1000;

        // ── 공 없는 선수의 움직임 ──
        public const int SettleWeight = 30;        // 다음 움직임 고르기 (가중치). 잠깐 자리 잡기
        public const int SettleMaxTicks = 2;
        public const int RelocateWeight = 40;      // 빈 공간으로 옮기기
        public const int RelocateCrowdedWeight = 120;
        public const int VCutWeight = 30;
        public const int BackdoorWeight = 10;      // 수비가 바짝 붙었을 때
        public const int OpenCutWeight = 15;       // 수비가 떨어졌을 때 뛰어들기
        public const int ScreenAwayWeight = 6;
        public const int DenyGap = 45;
        public const int CutMinRimDist = 100;
        public const int ClearRimDist = 70;
        public const int SpacingDist = 100;
        public const int RelocatePct = 75;
        public const int VCutInPct = 70;
        public const int VCutInTicks = 2;
        public const int VCutDepth = 70;
        public const int RunMaxTicks = 6;
        public const int SpotMinTravel = 40;
        public const int SpotSpacingCap = 200;
        public const int SpotDefenderCap = 120;
        public const int SpotNoise = 60;
        public const int ScreenAwayTicks = 5;
        public const int ScreenAwayRange = 220;

        // ── 공 가진 선수의 움직임과 판단 속도 ──
        public const int ProbePct = 45;
        public const int ProbeCandidates = 8;
        public const int ProbeMinY = 5;
        public const int ProbeMaxY = 280;          // 이보다 뒤로는 공을 몰지 않는다 (하프라인에 붙으면 슛도 패스도 안 나온다)
        public const int ProbeAdvanceY = 250;      // 그보다 뒤에서 공을 잡으면 여기까지 올라온다
        public const int ProbeDefenderCap = 100;
        public const int ProbeSideStep = 40;
        public const int JabRange = 40;
        public const int JabStunBp = 600;
        public const int JabPerPointBp = 30;
        public const int TouchGraceTicks = 5;      // 공을 잡고 2.5초까지는 서두르지 않는다
        public const int TouchUrgencyPerTick = 25; // 그 뒤 틱마다 패스·돌파 기준을 이만큼 낮춘다
        public const int HoldDecayPct = 50;

        // ── 공격 3초 (실제 페인트 체류 시간) ──
        public const int ThreeSecondTicks = 6;     // 3초. 이 틱을 넘기면 바이올레이션
        public const int PaintLeaveTicks = 4;
        public const int PaintLeaveTicksV16 = 3;   // 규칙 판 16 관성: 서 있다 출발하면 느리니 1.5초에 나가기 시작한다 (공격·수비 3초 모두)      // 2초가 되면 나가기 시작한다 (전력으로 뛰면 1초 안에 벗어난다)
        public const int PaintLeaveBp = 8800;      // 틱마다 시간을 의식할 확률. 놓치면 진짜 바이올레이션이 된다
        public const int PaintShotUrgency = 300;   // 공을 쥐고 2초가 넘으면 슛 기준을 이만큼 낮춘다
        public const int PaintLateTicks = 8;       // 패스·돌파는 공을 이만큼 더 오래 쥔 것처럼 서두른다
        public const int PaintSealTicks = 3;       // 1.5초가 되면 수비가 나가는 길목으로 먼저 움직인다
        public const int PaintSealRange = 70;      // 이 안의 수비만 길목을 막을 수 있다
        public const int PaintSealGap = 20;        // 막는 수비가 서는 거리
        public const int PaintJamRange = 35;       // 이 안에서 길목을 막으면 부딪힌다
        public const int PaintJamBp = 1100;        // 힘이 같을 때 막힐 확률 (틱마다)
        public const int PaintJamPerPointBp = 30;  // 수비 힘 - 공격 힘 1점마다
        public const int PaintJamCallDist = 50;    // 휘슬이 울릴 때 수비가 이 안에 있어야 "수비에 막힌 3초"다
        public const int PaintJammedPct = 10;      // 막히면 이 속도로 밀고 나간다
        public const int PinnedContestDist = 20;   // 공을 쥔 채 이만큼 붙으면 슛도 못 하고 묶일 수 있다
        public const int PinnedHesitateBp = 800;

        // ── 수비 3초 (NBA 규칙: 맡은 선수 없이 페인트에 3초 넘게 서 있으면 테크니컬 자유투 1개, 공격권 유지) ──
        public const int DefGuardDist = 35;        // 공격수가 이 안에 있으면 "수비 중"이라 세지 않는다 (팔 하나 거리)
        public const int DefPaintLeaveTicks = 4;   // 2초가 되면 나간다
        public const int DefPaintLeaveBp = 8500;   // 틱마다 시간을 의식할 확률
        public const int TechnicalClockDs = 140;   // 테크니컬 뒤 공격 시간은 14초 이상

        // ── 데드볼 인바운드 ──
        public const int EndlineInboundDepth = 40; // 득점 뒤: 자기 골대 선에서 4ft 뒤(엔드라인 1.2ft 앞)에서 넣는다 (코트 안에 그린다)
        public const int EndlineInboundX = 30;
        public const int NoChargeShootingDist = 45; // 노 차지 존 블로킹: 골대 4.5ft 안에서 부딪히면 올라가는 중 → 자유투 2개 (그 밖 5.5ft까지는 비슈팅)

        // ── 백코트 (압박받고 뒤로 물러서다 하프라인을 넘는다) ──
        public const int BackOffZone = 50;         // 하프라인 앞 5ft 안에서
        public const int BackOffPressure = 35;     // 수비가 이만큼 붙으면
        public const int BackOffBp = 1200;         // 틱마다 뒤로 물러설 확률 (핸들링 기준값일 때)
        public const int BackOffStep = 45;
        public const int LineAwareBp = 8500;       // 대부분은 라인을 보고 앞에서 멈춘다
        public const int LineStopGap = 3;

        // ── 블록된 공 ──
        public const int BlockFlyMin = 40;         // 4~22ft 날아간다
        public const int BlockFlyMax = 220;
        public const int BlockOutMargin = 15;      // 라인 밖으로 나간 공을 그리는 위치 (라인에서 1.5ft)
        public const int BlockMinClockDs = 20;     // 림에 안 닿아 공격 시간이 안 돌아간다. 인바운드할 최소 시간만 준다

        // ── 수비 간격 ──
        public const int BallGap = 30;
        public const int OffBallGapBase = 30;
        public const int OffBallGapMax = 60;
        public const int BallDistanceDivisor = 5;
        public const int ZoneExtraGap = 30;
        public const int LowThreeSag = 25;
        public const int LowThreeRating = 50;
        public const int HelpRimDist = 200;
        public const int HelpGap = 30;
        public const int TransitionHoldY = 330;

        // ── 리바운드 ──
        // 규칙 판 16: 빗나간 슛이 튀는 방향의 가중치 (방향마다 기본 + 반대편 쪽일수록 + 쏜 쪽일수록, cos² 비례). 옆에서 쏜 슛은 반대편 약 63%, 쏜 쪽 약 21%, 가운데 약 16%
        public const int CaromBase = 6;
        public const int CaromWeak = 100;
        public const int CaromSame = 20;
        public const int RebRadius = 160;
        public const int CrashRange = 200;
        public const int BoxOutRange = 200;        // 맡은 선수가 공 떨어질 곳에서 이 안이면 그 선수를 등진다
        public const int BoxOutGap = 25;           // 떨어질 곳에서 맡은 선수 쪽으로 이만큼 (2.5ft) 떨어져 선다
        public const int BoxOutHold = 60;          // 수비가 6ft 안에서 등을 대고 있으면 공격수는 그 뒤에 막힌다
        public const int BoxOutSpread = 30;        // 맡은 선수가 먼 수비들은 골대 앞에 3ft 간격으로 선다
        public const int BoxedOutPct = 70;         // 막힌 공격수의 리바운드 가중치
        public const int OffTeamWeightBp = 3300;   // 박스아웃이 공격 쪽을 깎는 만큼 올렸다 (2800 → 3300)
        public const int OffRebScaleBase = 2150;   // 카드의 공격 리바운드 가산을 배율로 바꾸는 기준

        // 규칙 판 36: 리바운드를 잡는 선수는 떨어질 곳 4ft 안이면 그 자리에서 잡고, 밖이면 자기 속도로 뛰어간다 (한 틱씩, 최대 이만큼)
        public const int ReboundReach = 40;
        public const int ReboundFetchTicks = 4;

        // 규칙 판 36 NBA 자유투 대형 (좌표 0.1ft, 골대 중심이 원점이고 엔드라인은 y=-52). 레인 폭 16ft (±80) 바로 바깥에 선다.
        // 칸 가운데: 첫 칸 엔드라인에서 약 9.5ft, 그다음 3ft씩
        public const int LaneSpaceX = 90;
        public const int LaneLowY = 43;      // 첫 칸 (수비)
        public const int LaneSecondY = 73;   // 둘째 칸 (슈터 팀)
        public const int LaneThirdY = 103;   // 셋째 칸 (수비 한 명)
        // 3점선 밖에서 기다리는 자리: 공격 둘은 양 윙, 수비 둘은 슈터 앞(꼭대기)과 오른쪽 윙 위
        public const int FtOutOffX = 180, FtOutOffY = 190;
        public const int FtTopDefY = 255;
        public const int FtOutDefX = 110, FtOutDefY = 240;
    }

    // 규칙 판에 따라 달라지는 신규 시뮬 조정 값. 판 10·11은 Initial(위 상수), 판 12부터 V12 (같은 세이브가 같은 경기를 내도록 판마다 고정한다)
    internal sealed class SpatialBalance
    {
        public SpatialBalance(int patienceDs, int threeTaste, int usageDivisor, int shotShareAllowance, int shotSharePenalty,
            int cardShotRateDivisor, int aceCardDivisor, int zoneExtraGap,
            int offRebScaleBase = SpatialTuning.OffRebScaleBase, int pressCardTurnoverPct = 100, int switchCardPositionGap = int.MaxValue,
            int zoneCardShotRateDivisor = 0, int switchCardRimMakePct = 100)
        {
            SwitchCardRimMakePct = switchCardRimMakePct;
            OffRebScaleBase = offRebScaleBase;
            PressCardTurnoverPct = pressCardTurnoverPct;
            SwitchCardPositionGap = switchCardPositionGap;
            ZoneCardShotRateDivisor = zoneCardShotRateDivisor > 0 ? zoneCardShotRateDivisor : cardShotRateDivisor;
            PatienceDs = patienceDs;
            ThreeTaste = threeTaste;
            UsageDivisor = usageDivisor;
            ShotShareAllowance = shotShareAllowance;
            ShotSharePenalty = shotSharePenalty;
            CardShotRateDivisor = cardShotRateDivisor;
            AceCardDivisor = aceCardDivisor;
            ZoneExtraGap = zoneExtraGap;
        }

        public int PatienceDs { get; }           // 공격 시작 뒤 이 시간까지는 슛 기준을 높게 둔다
        public int ThreeTaste { get; }           // 같은 기대 득점이면 3점보다 안쪽을 좋아하는 정도
        public int UsageDivisor { get; }         // 사용률 가산 = (사용률 - 기준) / 이 값
        public int ShotShareAllowance { get; }   // 한 경기에서 코트 위 동료 평균보다 이만큼 더 쏜 뒤부터
        public int ShotSharePenalty { get; }     // 더 쏜 슛 하나마다 슛·패스 받기 점수를 깎는다 (0 = 쓰지 않음)
        public int CardShotRateDivisor { get; }  // 작전 카드의 슛 비중 → 그 슛을 좋게 보는 정도 (클수록 약하다)
        public int AceCardDivisor { get; }       // 에이스 사용 가산(카드·팀 성향) → 에이스 슛·패스 받기 점수
        public int ZoneExtraGap { get; }         // 존 디펜스가 더 벌리는 간격 (0.1ft)
        public int OffRebScaleBase { get; }      // 카드의 공격 리바운드 가산을 배율로 바꾸는 기준 (클수록 약하다)
        public int PressCardTurnoverPct { get; } // 풀코트 프레스 카드의 턴오버 가산 중 스틸·가로채기·루즈볼에 쓰는 비율 (%)
        public int SwitchCardPositionGap { get; } // 스위치 디펜스 카드면 두 수비의 포지션이 이 칸 안일 때 바꿔 막는다 (int.MaxValue = 체격과 상관없이)
        public int SwitchCardRimMakePct { get; }  // 스위치 디펜스 카드가 상대에게 주는 골밑 성공률 가산 중 쓰는 비율 (%)
        public int ZoneCardShotRateDivisor { get; } // 존 디펜스가 상대에게 주는 3점 비중의 나눗수 (기본 = CardShotRateDivisor)

        public static readonly SpatialBalance Initial = new SpatialBalance(SpatialTuning.PatienceDs, SpatialTuning.ThreeTaste, SpatialTuning.UsageDivisor,
            SpatialTuning.ShotShareAllowance, SpatialTuning.ShotSharePenalty, SpatialTuning.CardShotRateDivisor, SpatialTuning.AceCardDivisor, SpatialTuning.ZoneExtraGap);

        // 규칙 판 12 (2026-11-08 득점 밸런스): 규칙 판 11 시즌 조건 1000경기에서 득점 239.9 → 219.1 (기존 시뮬 223.5),
        // 공격 횟수 213.9 → 199.7, 3점 시도 80.1 → 67.0, 경기 최다 득점 선수 46.9 → 30.5
        public static readonly SpatialBalance V12 = new SpatialBalance(
            patienceDs: 185, threeTaste: -60, usageDivisor: 600, shotShareAllowance: 2, shotSharePenalty: 35,
            cardShotRateDivisor: 60000, aceCardDivisor: 120, zoneExtraGap: 15);

        // 규칙 판 19 (2026-11-10 작전 카드 밸런스): 신규 시뮬 카드당 600경기에서 3점 집중 승률 -8.8, 스위치 디펜스 -10.2,
        // 풀코트 프레스 +7.5, 리바운드 집중 공격 리바운드 효과가 기존 시뮬의 2배라서 넷을 줄였다.
        // 2단계: 나눗수 110000·리바운드 기준 4500, 존이 주는 3점 비중은 판 18 나눗수 60000 그대로, 스위치 카드는 카드 없을 때와 같은 한 칸·상대 골밑 성공 가산 150 → 0, 프레스 45%
        public static readonly SpatialBalance V19 = new SpatialBalance(
            patienceDs: 185, threeTaste: -60, usageDivisor: 600, shotShareAllowance: 2, shotSharePenalty: 35,
            cardShotRateDivisor: 110000, aceCardDivisor: 120, zoneExtraGap: 15,
            offRebScaleBase: 4500, pressCardTurnoverPct: 45, switchCardPositionGap: SpatialTuning.SwitchPositionGap, zoneCardShotRateDivisor: 60000,
            switchCardRimMakePct: 0);
    }
}
