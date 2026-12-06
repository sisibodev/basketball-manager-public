namespace Basketball.Sim.SpatialSim
{
    // 규칙 판 36 기술 동작 (사이드스텝·핸드오프·유로스텝·드롭스텝·스핀 무브)의 값
    internal static class SkillMoveTuning
    {
        // ── 사이드스텝 ──
        public const int SideStepDist = 40;          // 치고 들어간 자리에서 옆으로 4ft (수비를 잇는 선에 수직)
        public const int SideStepRangeMargin = 10;   // 뛴 자리가 슛 거리 끝에서 1ft 안쪽 (몸 밀림 여유)
        public const int SideStepFrontCosPct = 70;   // 수비가 골대 쪽 ±45도 안(정면)이면 스텝백, 비스듬하면 사이드스텝

        // ── 핸드오프: 밖에서 공을 쥔 빅맨에게 가드가 스쳐 지나가며 손에서 손으로 받고, 빅맨은 그 가드의 수비에 스크린을 건다 ──
        public const int HandoffBp = 250;            // 조건이 맞는 틱마다
        public const int HandoffDeniedBp = 600;      // 가드의 패스 길목이 막혔으면 (수비가 4.5ft 안에 붙었다)
        public const int HandoffMinRimDist = 190;    // 빅맨이 19ft 밖 (3점 선 근처·윙)
        public const int HandoffMinGuardDist = 50;   // 가드가 5~22ft 떨어져 있을 때 부른다
        public const int HandoffMaxGuardDist = 220;
        public const int HandoffReach = 30;          // 3ft 안에 오면 손에서 손으로 건넨다 (몸 간격 1.8ft)
        public const int HandoffWaitTicks = 4;       // 2초 안에 못 오면 접는다
        public const int HandoffPast = 20;           // 가드가 빅맨을 2ft 지나치는 자리로 뛴다 (골대 쪽으로 스쳐 간다)
        public const int HandoffMinClockDs = 80;
        public const int HandoffScreenReach = 70;    // 받은 동료의 수비가 빅맨 7ft 안에 따라와 있으면 건네는 그 자리에서 스크린     // 공격 시간이 8초 넘게 남았을 때만

        // ── 유로스텝: 골대로 몰고 가는 레이업에서 길목에 수비가 있으면 (연출 표시, 성공률 그대로) ──
        public const int EuroLaneWidth = 40;         // 슈터 → 골대 길목 4ft 안의 수비
        public const int EuroMinDribble = 50;
        public const int EuroSharePct = 100;         // 조건이 맞는 레이업 중 (결정적으로 고른다)
        public const int EuroMinStartDist = 110;     // 한 틱(0.5초) 전 자리가 골대에서 11ft 밖 (밖에서 몰고 들어온 돌파)
        public const int EuroMinProgress = 30;       // 그 틱에 골대 쪽으로 3ft 넘게 나아갔다
        public const int EuroDefReach = 70;          // 길목의 수비가 그 자리에서 7ft 안
        public const int EuroAheadReach = 70;        // 유로스텝을 시작하는 자리(한 틱 전) 바로 앞 7ft 안에 뚫을 수비가 있다
        public const int EuroAheadCosPct = 87;       // 골대로 가는 선에서 ±30도 안

        // ── 스핀 무브: 정면을 막은 수비를 제치고 지나갈 때 (연출 표시) ──
        public const int SpinFrontCosPct = 80;       // 수비가 골대 쪽 ±37도 안
        public const int SpinMinDribble = 55;
        public const int SpinSharePct = 100;
        public const int SpinMaxDefDist = 40;        // 앞을 막은 수비가 4ft 안에 붙었을 때만
        public const int SpinMinRun = 20;            // 직전 틱에 2ft 넘게 움직였으면 그 방향도 본다
        public const int SpinHeadingCosPct = 70;     // 그 방향과 가려는 방향이 골대 쪽 ±45도 안

        // ── 리드 패스 (판 36): 실제로 달리는 동료 앞 빈 공간으로 ──
        public const int LeadMinRun = 50;            // 직전 틱에 5ft 넘게 (초당 10ft) 달린 동료만
        public const int LeadDist = 80;              // 달리는 방향 앞 8ft

        // ── 턴어라운드 (연출 표시): 포스트·엘보에서 등지고 받아 돌며 쏜 중거리 ──
        public const int TurnMinCatchDist = 60;      // 받은 자리가 골대에서 6~18ft
        public const int TurnMaxCatchDist = 180;
        public const int TurnMaxDrift = 50;          // 받은 자리에서 5ft 안에서 쏜다
        public const int TurnMaxDs = 30;             // 받고 3초 안
        public const int TurnDefReach = 40;          // 골대 쪽에 4ft 안으로 붙은 수비 (등지고 있다. 6ft는 화면에서 혼자 도는 것처럼 보였다 — 2026-11-17 사용자)
        public const int TurnBehindCosPct = 70;      // 수비가 골대 쪽 ±45도 안
        public const int TurnSharePct = 100;         // 조건(4ft 안 등 뒤 수비)을 좁힌 대신 맞으면 늘 (경기당 약 0.6회)
    }
}
