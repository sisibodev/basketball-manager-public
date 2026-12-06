namespace Basketball.Sim.Data
{
    // 팩 선수의 실제 등번호와 게임 시작 전까지의 업적 (2026-11-15). 등번호 명성(Records.Prestige)의 시작값이 된다.
    // 팩 JSON: "jersey"(0~99), "mvps", "titles", "finalsMvps", "allStars" (모두 생략 가능)
    public sealed class PlayerHonors
    {
        public const int MaxJersey = 99;
        public const int MaxCount = 30;

        public PlayerHonors(string player, int? jersey, int mvps, int titles, int finalsMvps, int allStars)
        {
            if (jersey is < 0 or > MaxJersey) throw new DataPackException($"player '{player}': jersey must be 0-{MaxJersey}, got {jersey}");
            Check(player, "mvps", mvps);
            Check(player, "titles", titles);
            Check(player, "finalsMvps", finalsMvps);
            Check(player, "allStars", allStars);
            Jersey = jersey;
            Mvps = mvps;
            Titles = titles;
            FinalsMvps = finalsMvps;
            AllStars = allStars;
        }

        public int? Jersey { get; }
        public int Mvps { get; }
        public int Titles { get; }
        public int FinalsMvps { get; }
        public int AllStars { get; }

        public bool IsEmpty => Jersey == null && Mvps == 0 && Titles == 0 && FinalsMvps == 0 && AllStars == 0;

        private static void Check(string player, string field, int value)
        {
            if (value < 0 || value > MaxCount) throw new DataPackException($"player '{player}': {field} must be 0-{MaxCount}, got {value}");
        }
    }
}
