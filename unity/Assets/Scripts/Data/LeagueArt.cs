using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;

namespace Basketball.Unity.Data
{
    // 지금 리그의 그림 선택. 구단 약칭이 리그끼리 겹치므로 실제 리그 그림은 Resources/RealLeague,
    // 가상 리그 그림은 Resources/VirtualLeague 아래에 따로 둔다. 그 폴더에 그림이 없으면 기존 그림을 쓴다
    public static class LeagueArt
    {
        private const string RealFolder = "RealLeague/";
        private const string VirtualFolder = "VirtualLeague/";

        public static string Current { get; set; } = LeaguePacks.Default;

        // 약칭 → 지금 그 구단 이름 (세션이 정한다. 없으면 약칭 그대로 그림을 찾는다).
        // 시작 연도 실제 리그에서는 같은 약칭이 시대마다 다른 구단이라 (2004~2013 샬럿 밥캐츠 = CHA) 이름으로 그림을 고른다
        public static Func<string, string> NicknameOf { get; set; }

        // 세션이 리그를 정할 때: 그 리그 그림 폴더 + 지금 구단 이름 (오프시즌에 이름이 바뀌어도 league()가 지금 리그를 돌려준다)
        public static void UseLeague(string packId, Func<League> league)
        {
            Current = packId;
            NicknameOf = abbr => league()?.Teams.FirstOrDefault(t => t.Identity.Abbr == abbr)?.Identity.Nickname;
        }

        // (약칭, 구단 이름) → 그림 파일 이름. 여기 없으면 약칭이 파일 이름
        private static readonly Dictionary<(string Abbr, string Nickname), string> EraArt = new Dictionary<(string, string), string>
        {
            [("CHA", "Bobcats")] = "CHA_2004",
        };

        // 지금 리그의 전용 그림 폴더. 전용 그림이 없는 리그(패러디)는 null
        private static string Folder =>
            LeaguePacks.IsReal(Current) ? RealFolder : Current == LeaguePacks.Fictional ? VirtualFolder : null;

        // 지금 리그에서 먼저 찾을 Resources 경로. 전용 그림이 없는 리그면 null
        public static string LeagueMarkPath(string abbr) => Folder == null ? null : $"{Folder}TeamMarks/{FileName(abbr)}";

        public static string LeagueCourtPath(string abbr) => Folder == null ? null : $"{Folder}Courts/{FileName(abbr)}";

        private static string FileName(string abbr)
        {
            if (Folder != RealFolder || NicknameOf == null) return abbr;
            string nickname = NicknameOf(abbr);
            return nickname != null && EraArt.TryGetValue((abbr, nickname), out string file) ? file : abbr;
        }
    }
}
