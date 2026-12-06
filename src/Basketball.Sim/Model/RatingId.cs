namespace Basketball.Sim.Model
{
    // 브리프 4.1의 능력치 19종. 순서가 Ratings 배열 인덱스이자 데이터 팩의 키 순서다
    public enum RatingId
    {
        // 공격
        MidRange,
        Three,
        Inside, // 골밑 마무리
        FreeThrow,
        Dribble,
        Pass,
        OffReb,

        // 수비
        PerimeterD,
        InsideD,
        Block,
        Steal,
        DefReb,

        // 신체
        Speed,
        Jump,
        Strength,
        Stamina,

        // 정신
        IQ,
        Clutch,
        Mental, // AI 선수 성장 속도 보정, 규칙 판 9부터 야투 부진 때 슛 성공률 보정
    }

    public static class RatingIds
    {
        public const int Count = 19;
        public const int Min = 1;
        public const int Max = 99;

        // 데이터 팩 JSON 키. RatingId 순서와 같다
        private static readonly string[] Keys =
        {
            "midRange", "three", "inside", "freeThrow", "dribble", "pass", "offReb",
            "perimeterD", "insideD", "block", "steal", "defReb",
            "speed", "jump", "strength", "stamina",
            "iq", "clutch", "mental",
        };

        public static string ToKey(RatingId id) => Keys[(int)id];

        public static bool TryParse(string key, out RatingId id)
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                if (Keys[i] == key)
                {
                    id = (RatingId)i;
                    return true;
                }
            }
            id = default;
            return false;
        }

        public static bool IsPhysical(RatingId id) =>
            id == RatingId.Speed || id == RatingId.Jump || id == RatingId.Strength || id == RatingId.Stamina;
    }
}
