using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.PlayerMode
{
    // 내 선수의 올루키 팀 선정 (작업 목록 68 · 시안 P68Career): 커리어 수상 글 "시즌 1 올루키 1군" / "시즌 1 올루키 2군"으로 남긴다.
    // 예전 세이브는 이 글이 없어 아무것도 그리지 않는다. 명예의 전당에는 넣지 않는다 (사용자 2026-11-20)
    public static class AllRookieMarks
    {
        private static readonly string First = " " + SeasonAwards.AllRookieLabel(1), Second = " " + SeasonAwards.AllRookieLabel(2);

        // 커리어 수상 글 ("시즌 1 올루키 1군")
        public static string Label(int team, int season) => $"시즌 {season} {SeasonAwards.AllRookieLabel(team)}";

        public static bool IsAllRookie(string award) =>
            award != null && (award.EndsWith(First, StringComparison.Ordinal) || award.EndsWith(Second, StringComparison.Ordinal));

        // 그 시즌에 뽑힌 군 (1 · 2, 아니면 0)
        public static int TeamOf(IEnumerable<string> awards, int season)
        {
            if (awards == null) return 0;
            if (awards.Contains(Label(1, season))) return 1;
            return awards.Contains(Label(2, season)) ? 2 : 0;
        }

        // 뽑힌 (시즌, 군). 신인 시즌은 한 번뿐이라 보통 하나
        public static IReadOnlyList<(int season, int team)> Picks(IEnumerable<string> awards) =>
            (awards ?? Enumerable.Empty<string>()).Where(IsAllRookie)
                .Select(a => (season: SeasonOf(a), team: a.EndsWith(First, StringComparison.Ordinal) ? 1 : 2))
                .Where(x => x.season > 0).OrderBy(x => x.season).ToList();

        // 은퇴 화면 · 기록 목록에 넣는 줄 ("올루키 1군 (시즌 1)")
        public static IEnumerable<string> Lines(IEnumerable<string> awards) =>
            Picks(awards).Select(x => $"{SeasonAwards.AllRookieLabel(x.team)} (시즌 {x.season})");

        private static int SeasonOf(string award)
        {
            string[] parts = award.Split(' ');
            return parts.Length >= 2 && int.TryParse(parts[1], out int n) ? n : 0;
        }
    }
}
