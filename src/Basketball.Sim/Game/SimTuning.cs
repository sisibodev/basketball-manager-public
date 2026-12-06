namespace Basketball.Sim.Game
{
    // 경기 시뮬 튜닝 상수 (TeamDefence.Sim.Core.SimConfig와 같은 역할).
    // 확률·배율은 bp(1/10000), 시간은 ds(0.1초). 목표 통계는 브리프 5.2, 검증은 CalibrationTests
    internal static class SimTuning
    {
        // ── 시간 ──
        public const int QuarterDs = 7200;
        public const int OvertimeDs = 3000;
        public const int RegulationPeriods = 4;
        public const int MaxPeriods = 20;

        public const int PossessionMinDs = 58;
        public const int PossessionMaxDs = 251;
        public const int FastBreakMinDs = 30;
        public const int FastBreakMaxDs = 70;
        public const int PutbackMinDs = 20;
        public const int PutbackMaxDs = 90;
        public const int MaxShotsPerPossession = 5;

        // ── 체력 (0 ~ MaxEnergy) ──
        public const int MaxEnergy = 100_000;
        public const int DrainPerDsAtStamina60 = 7;
        public const int RecoverPerDs = 12;
        public const int QuarterBreakRecovery = 12_000;
        public const int HalftimeRecovery = 35_000;
        public const int TimeoutRestEnergy = 3_000;     // 작전 타임마다 코트 위 선수 체력 +3%
        public const int FatigueMakePenaltyMaxBp = 500; // 체력 0일 때 슛 성공률 감소

        // ── 로테이션 (OVR 점수 단위) ──
        public const int SubMargin = 7;
        public const int OutOfPositionPenalty = 6;
        public const int FatigueFreeEnergy = 80_000; // 이 위로는 피로 감점 없음
        public const int FatigueDivisor = 1_800;     // 그 아래로 체력 1800 감소마다 가치 -1
        public const int MinStintDs = 2_400;         // 들어간 뒤 최소 4분은 뛴다 (퇴장·파울 트러블·가비지 타임 제외)
        public const int MinRestDs = 1_200;          // 나온 뒤 최소 2분은 쉰다
        public const int FoulTroublePenalty = 30;
        public const int GarbageTimePenalty = 30;
        public const int GarbageTimeMargin = 20;
        public const int GarbageTimeRemainingDs = 3600;
        public const int GarbageTimeCoreRoster = 7;
        public const int FoulOutLimit = 6;

        // 로스터 OVR 상위 5명의 목표 출전 시간(분)과, 목표 페이스를 넘긴 1분당 가치 감점
        public static readonly int[] TargetMinutesByRank = { 36, 35, 34, 33, 32 };
        public const int OverPacePenaltyPerMinute = 6;
        public const int LateGameFoulTroubleIgnoreDs = 3600;
        public const int ManagedFoulTroubleIgnoreDs = 1800;   // 규칙 판 8: 4쿼터 남은 3분부터 파울 트러블을 신경 쓰지 않는다

        // ── 포제션 분기 ──
        public const int CommonFoulBp = 1350;
        public const int BonusFoulCount = 5;
        public const int OvertimeBonusFoulCount = 4;

        public const int TurnoverBaseBp = 1480;
        public const int TurnoverPerHandlingPointBp = 22;
        public const int TurnoverPerStealPointBp = 15;
        public const int StealShareBaseBp = 5500;
        public const int StealSharePerPointBp = 60;
        public const int FastBreakAfterDrebBp = 600;

        // 턴오버하는 선수: 사용률 × (이 값 − 핸들링). 핸들링이 낮을수록 공을 잃는다
        public const int TurnoverProneCeiling = 130;

        // ── 공격자 파울·테크니컬·플래그런트 ──
        public const int BlockOutOfBoundsBp = 3000;   // 규칙 판 5: 블록된 공이 라인 밖으로 나갈 확률 (공격 팀이 공을 그대로 갖는다)
        public const int ChargeShareBp = 2000;   // 스틸 없는 턴오버 중 공격자 파울
        public const int TechnicalBp = 35;       // 포제션당 (경기당 약 0.7개)
        public const int FlagrantBp = 4;         // 포제션당 (10경기에 한 번꼴)
        public const int FlagrantFreeThrows = 2;

        // ── 원맨 속공·앨리웁 ──
        public const int AlleyOopBp = 2500;      // 어시스트 골밑 성공 중 (점프·패스 조건을 채우면)
        public const int AlleyOopMinJump = 70;
        public const int AlleyOopMinPass = 65;

        // ── 쿼터 막판 슛 (공격 시간보다 쿼터가 먼저 끝날 때) ──
        public const int BuzzerShotBp = 800;      // 1~3쿼터: 버저와 함께 쏘는 비율 (나머지는 남은 시간에 쏜다)
        public const int BuzzerTieMargin = 3;     // 4쿼터·연장: 이만큼 지고 있거나 동점이면 버저와 함께 마지막 슛
        public const int LastShotMinLeftDs = 5;   // 버저 전에 쏘면 남은 0.5~2.5초
        public const int LastShotMaxLeftDs = 25;
        public const int BuzzerMakePenaltyBp = 1000;

        // ── 슛 선택 (가중치, 능력치 60 기준) ──
        public const int ThreeWeight = 4750;
        public const int MidWeight = 2700;
        public const int RimWeight = 3600;
        public const int ReferenceRating = 60;
        public const int FoulDefenseBaseline = 60;      // 규칙 판 4: 이 수비 능력이면 슈팅 파울 확률 그대로 (매치업 수비)
        public const int FoulRimDefenseBaseline = 70;   // 골밑은 팀에서 가장 잘 막는 선수가 맡으므로 기준이 높다
        public const int FoulPerDefenseTenthPct = 15;   // 수비 1점마다 슈팅 파울 1.5% (0.1% 단위)
        public const int FoulDefenseMaxPct = 30;        // 위아래 최대 30%
        public const int FastBreakRimMultiplier = 5;

        // ── 슛 성공률 ──
        public const int RimMakeBp = 5820;
        public const int MidMakeBp = 4020;
        public const int ThreeMakeBp = 3450;
        public const int OffensePerPointBp = 32;
        public const int DefensePerPointBp = 40;
        public const int RatingBaseline = 55;
        public const int EliteRating = 85;          // 이 위로는
        public const int EliteSlopePct = 50;        // 슛 성공률에 50%만 반영
        public const int EliteUsageSlopePct = 50;   // 공을 잡는 빈도·슛 종류 고르기에는 50%만
        public const int UsageFloor = 2000;         // 사용률 가중치 바닥값 (능력치 제곱에 더한다)
        public const int HomeMakeBonusBp = 160;
        public const int FastBreakMakeBonusBp = 900;
        public const int ClutchPerPointBp = 20;
        public const int ClutchWindowDs = 1200;
        public const int ClutchMargin = 5;
        public const int SlumpReliefGap = 3;         // 규칙 판 9: 이번 경기 야투 실패 수 - 성공 수가 이 이상이면
        public const int SlumpReliefPerMentalBp = 4; // 멘탈 1점마다 슛 성공률 +0.04%
        public const int MinMakeBp = 300;
        public const int MaxMakeBp = 9300;

        // ── 어시스트 (패스 후 슛 비율) ──
        public const int RimAssistedBp = 5800;
        public const int MidAssistedBp = 4800;
        public const int ThreeAssistedBp = 8000;

        // ── 슈팅 파울 ──
        public const int RimFoulBp = 1450;
        public const int MidFoulBp = 450;
        public const int ThreeFoulBp = 140;
        public const int AndOneMakeFactorBp = 5000;

        // ── 블록 (빗나간 슛 중 블록 비율, 블록 60 기준) ──
        public const int RimBlockBp = 1900;
        public const int MidBlockBp = 800;
        public const int ThreeBlockBp = 150;

        // ── 리바운드 ──
        // 놓친 슛의 슈터 본인이 공격 리바운드를 잡는 가중치 배율 (%): 3점은 멀리 튀어 거의 못 잡고, 골밑은 풋백이 흔하다
        public const int ShooterReboundThreePct = 20;
        public const int ShooterReboundMidPct = 50;
        public const int ShooterReboundRimPct = 150;

        public const int OffRebBaseBp = 2150;
        public const int OffRebAfterFreeThrowBp = 1400;
        public const int OffRebPerPointBp = 30;
        public const int MinOffRebBp = 800;
        public const int MaxOffRebBp = 4500;
        public const int PutbackBp = 4500;

        // ── 자유투 ──
        public const int FreeThrowBaseBp = 7720;
        public const int FreeThrowPerPointBp = 60;
        public const int FreeThrowReference = 70;
        public const int MinFreeThrowBp = 3000;
        public const int MaxFreeThrowBp = 9600;
        public const int FreeThrowTouchPerPointBp = 75;    // 판 41: 70 위쪽 1점당
        public const int MaxFreeThrowTouchBp = 9900;       // 판 41 상한

        public static int PeriodLengthDs(int period) => period <= RegulationPeriods ? QuarterDs : OvertimeDs;

        public static int GameLengthDs(int periods)
        {
            int ot = periods > RegulationPeriods ? periods - RegulationPeriods : 0;
            return RegulationPeriods * QuarterDs + ot * OvertimeDs;
        }
    }
}
