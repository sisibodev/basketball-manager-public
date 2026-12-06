using System;

namespace Basketball.Unity.Data
{
    // 새 커리어에서 고르는 리그 데이터 팩. 내 빌드 · 지인 빌드: 실제 리그 · 가상 리그, 공개판: 가상 리그만 (BuildEdition).
    // 패러디 리그는 새로 고를 수 없지만 예전 세이브를 불러올 수 있게 데이터는 남겨 둔다
    public static class LeaguePacks
    {
        public const string Real = "real";
        public const string Parody = "parody";
        public const string Fictional = "fictional";

        // 실제 리그가 기본 (공개판은 실제 리그 데이터가 없어 가상 리그). 내 빌드에서 실행 인자 -pack fictional 을 주면 가상 리그로 시작한다 (캡처 도구용)
        public static string Default
        {
            get
            {
                if (BuildEdition.IsPublic) return Fictional;
                if (BuildEdition.IsFriends) return Real;
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-pack");
                return i >= 0 && i + 1 < args.Length && args[i + 1] == Fictional ? Fictional : Real;
            }
        }

        private static readonly string[] BothShown = { Real, Fictional };
        private static readonly string[] PublicShown = { Fictional };

        // 내 빌드 · 지인 빌드: 실제 리그 · 가상 리그를 고른다. 공개판: 가상 리그만 (작업 76, 2026-11-21 사용자)
        public static string[] Shown => (string[])(BuildEdition.IsPublic ? PublicShown : BothShown).Clone();

        public static string Label(string packId) =>
            packId == Fictional ? "가상 리그" : packId == Real ? "실제 리그" : YearOf(packId) is int y ? $"실제 리그 {y}-{(y + 1) % 100:00}" : "패러디 리그";

        // ── 시작 연도 (실제 리그만, 2026-11-15) ──
        // "real" = 2026 시작 (data/packs/real.json), "real-1996" = 1996 시작 (data/history/season-1996.json)
        public const int FirstYear = Basketball.Sim.Data.HistoryData.FirstYear;
        public const int LastYear = Basketball.Sim.Data.HistoryData.LastYear;
        private const string YearPrefix = Real + "-";

        public static bool IsReal(string packId) => packId == Real || YearOf(packId) != null;

        public static string ForYear(int year) => year >= LastYear ? Real : YearPrefix + year;

        // 시작 연도 팩이면 그 해, 아니면 null ("real"은 2026이지만 지금 리그 팩이라 null)
        public static int? YearOf(string packId) =>
            packId != null && packId.StartsWith(YearPrefix, StringComparison.Ordinal) && int.TryParse(packId.Substring(YearPrefix.Length), out int y)
            && y >= FirstYear && y < LastYear ? y : (int?)null;

        public static int StartYearOf(string packId) => YearOf(packId) ?? LastYear;
    }
}
