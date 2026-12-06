namespace Basketball.Sim.Model
{
    // 종합 능력치 = 포지션별 가중 평균 (브리프 4.1). 가중치 합은 포지션마다 100
    public static class Ovr
    {
        // 행 = Position, 열 = RatingId
        private static readonly int[][] Weights =
        {
            //       Mid 3PT Ins  FT Drb Pas ORb PrD InD Blk Stl DRb Spd Jmp Str Sta  IQ Clu Men
            new[] {   8, 12,  6,  3, 14, 16,  1, 10,  2,  1,  6,  2,  8,  3,  1,  2,  5,  0,  0 }, // PG
            new[] {  12, 16,  8,  4, 10,  8,  1, 11,  2,  1,  6,  3,  7,  4,  2,  2,  3,  0,  0 }, // SG
            new[] {  10, 12, 10,  3,  7,  6,  3, 11,  6,  3,  5,  6,  6,  5,  3,  2,  2,  0,  0 }, // SF
            new[] {   5,  7, 13,  2,  3,  3,  6,  5, 13,  8,  2, 12,  3,  6,  8,  2,  2,  0,  0 }, // PF
            new[] {   2,  3, 16,  2,  1,  3,  9,  2, 16, 13,  1, 15,  2,  5,  9,  1,  0,  0,  0 }, // C
        };

        public static int At(Ratings ratings, Position position)
        {
            int[] w = Weights[(int)position];
            long sum = 0;
            long total = 0;
            for (int i = 0; i < RatingIds.Count; i++)
            {
                sum += (long)ratings[(RatingId)i] * w[i];
                total += w[i];
            }
            // 반올림 정수 나눗셈
            return (int)((sum * 2 + total) / (total * 2));
        }

        // 화면에 보이는 종합 척도. 계산·판단은 모두 At()의 원래 값으로 하고, 표시만 50 위쪽을 조금 늘린다.
        // 약한 능력치가 많은 선수가 높게 보이지 않게 중간은 조금만 늘린다: 리그 1위(원래 82)가 96, 10위(75)가 87, 중앙값(59)이 60
        private static readonly int[] RawPoints = { 50, 59, 65, 71, 75, 80, 85 };
        private static readonly int[] ShownPoints = { 50, 60, 70, 80, 87, 94, 99 };

        // 옛 척도. 스킬 수와 명예의 전당 판단에 쓰므로 바꾸면 옛 세이브의 결과가 달라진다
        private static readonly int[] RulesPoints = { 50, 64, 76, 87, 92, 96, 99 };

        public static int Scale(int raw) => Stretch(raw, ShownPoints);

        public static int RulesScale(int raw) => Stretch(raw, RulesPoints);

        // 옛 척도로 저장된 값(명예의 전당 최고 종합)을 지금 화면 척도로 바꾼다
        public static int ShownFromRules(int rulesValue)
        {
            for (int raw = 0; raw <= RatingIds.Max; raw++)
            {
                if (RulesScale(raw) >= rulesValue) return Scale(raw);
            }
            return RatingIds.Max;
        }

        private static int Stretch(int raw, int[] points)
        {
            if (raw <= RawPoints[0]) return raw;
            for (int i = 1; i < RawPoints.Length; i++)
            {
                if (raw > RawPoints[i]) continue;
                int span = RawPoints[i] - RawPoints[i - 1];
                return points[i - 1] + ((points[i] - points[i - 1]) * (raw - RawPoints[i - 1]) * 2 + span) / (span * 2);
            }
            return RatingIds.Max;
        }

        internal static int WeightOf(Position position, RatingId id) => Weights[(int)position][(int)id];
    }
}
