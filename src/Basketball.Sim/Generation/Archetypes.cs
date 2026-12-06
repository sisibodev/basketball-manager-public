using Basketball.Sim.Data;
using Basketball.Sim.Model;

namespace Basketball.Sim.Generation
{
    // 포지션별 능력치 원형 (브리프 4.4). 역할 선수(Role) 기준 평균이며 등급 보정·노이즈는 PlayerFactory에서 더한다
    internal static class Archetypes
    {
        // 행 = Position, 열 = RatingId
        private static readonly int[][] Means =
        {
            //       Mid 3PT Ins  FT Drb Pas ORb PrD InD Blk Stl DRb Spd Jmp Str Sta  IQ Clu Men
            new[] {  55, 55, 50, 72, 66, 64, 30, 55, 35, 30, 55, 38, 72, 55, 40, 60, 58, 55, 55 }, // PG
            new[] {  59, 61, 52, 74, 60, 50, 35, 57, 38, 33, 50, 42, 66, 58, 45, 60, 55, 55, 55 }, // SG
            new[] {  57, 56, 58, 70, 54, 49, 45, 58, 50, 42, 47, 52, 62, 60, 55, 60, 54, 52, 55 }, // SF
            new[] {  52, 44, 62, 66, 40, 40, 58, 47, 60, 52, 42, 62, 52, 58, 66, 60, 52, 50, 55 }, // PF
            new[] {  44, 30, 64, 60, 32, 36, 63, 38, 62, 60, 38, 64, 44, 56, 72, 60, 50, 48, 55 }, // C
        };

        private static readonly int[] HeightMeanCm = { 189, 195, 201, 206, 211 };
        private static readonly int[] WeightOffsetKg = { -8, -6, -3, 3, 10 };

        public const int RatingNoiseSd = 6;
        public const int HeightSdCm = 4;
        public const int StrengthBonus = 12;
        public const int SpecialtySd = 3;

        // 주특기 목표치 (리그 선수): 슈퍼스타 96 (커리 3점·SGA 미드레인지급), 스타 90, 주전 84, 롤 80, 벤치 74
        public static int SpecialtyTarget(PlayerTier tier)
        {
            switch (tier)
            {
                case PlayerTier.Superstar: return 96;
                case PlayerTier.Star: return 90;
                case PlayerTier.Starter: return 84;
                case PlayerTier.Role: return 80;
                default: return 74;
            }
        }

        public static int Mean(Position pos, RatingId id) => Means[(int)pos][(int)id];
        public static int HeightMean(Position pos) => HeightMeanCm[(int)pos];
        public static int WeightOffset(Position pos) => WeightOffsetKg[(int)pos];

        // 등급별 능력치 보정치
        public static int TierQuality(PlayerTier tier)
        {
            switch (tier)
            {
                case PlayerTier.Superstar: return 16;
                case PlayerTier.Star: return 11;
                case PlayerTier.Starter: return 5;
                case PlayerTier.Role: return 0;
                default: return -5;
            }
        }
    }
}
