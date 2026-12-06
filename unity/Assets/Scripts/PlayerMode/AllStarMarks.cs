using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.PlayerMode
{
    // 올스타 선정 표시 (인계 문서 allstar-ui-handover 4장 · 시안 P60Marks): 표시는 금색 별 ★ 하나, 횟수는 "올스타 N회".
    // 내 선수는 커리어 수상 글("시즌 N 올스타" · "시즌 N 올스타 MVP")로, 다른 선수는 리그 커리어 기록(CareerPeak.AllStars)으로 센다
    public static class AllStarMarks
    {
        private static readonly string Suffix = " " + PlayerCareerSession.AllStarLabel;
        private static readonly string MvpSuffix = " " + PlayerCareerSession.AllStarMvpLabel;

        // 올스타 선정 글인가 ("시즌 3 올스타") · 올스타 MVP 글인가 ("시즌 3 올스타 MVP")
        public static bool IsSelection(string award) => award != null && award.EndsWith(Suffix, StringComparison.Ordinal);
        public static bool IsMvp(string award) => award != null && award.EndsWith(MvpSuffix, StringComparison.Ordinal);
        public static bool IsAllStarAward(string award) => IsSelection(award) || IsMvp(award);

        public static int Count(IEnumerable<string> awards) => awards?.Count(IsSelection) ?? 0;
        public static int MvpCount(IEnumerable<string> awards) => awards?.Count(IsMvp) ?? 0;

        // 그 시즌에 뽑혔나 · 올스타 MVP였나
        public static bool Selected(IEnumerable<string> awards, int season) => awards?.Contains($"시즌 {season}{Suffix}") == true;
        public static bool Mvp(IEnumerable<string> awards, int season) => awards?.Contains($"시즌 {season}{MvpSuffix}") == true;

        // 뽑힌 시즌 번호 (오래된 순)
        public static IReadOnlyList<int> Seasons(IEnumerable<string> awards) =>
            (awards ?? Enumerable.Empty<string>()).Where(IsSelection).Select(SeasonOf).Where(n => n > 0).OrderBy(n => n).ToList();

        // 리그 선수의 올스타 횟수: 지난 시즌까지(CareerPeak, 시즌이 끝날 때 센다) + 이번 시즌에 뽑혔으면 1 (아직 시즌 끝 기록 전이라 겹치지 않는다)
        public static int CareerCount(League league, int playerId, AllStarSelection thisSeason)
        {
            int past = league != null && league.Careers.TryGetValue(playerId, out CareerPeak c) ? c.AllStars : 0;
            return past + (thisSeason?.Contains(playerId) == true ? 1 : 0);
        }

        // 은퇴 화면 기록 목록에 넣는 줄 ("올스타 3회 (시즌 2, 3, 5)", "올스타 MVP 1회"). 없으면 빈 목록
        public static IEnumerable<string> Lines(IEnumerable<string> awards)
        {
            IReadOnlyList<int> seasons = Seasons(awards);
            if (seasons.Count > 0) yield return $"올스타 {seasons.Count}회 (시즌 {string.Join(", ", seasons)})";
            int mvps = MvpCount(awards);
            if (mvps > 0) yield return $"올스타 MVP {mvps}회";
        }

        private static int SeasonOf(string award)
        {
            string[] parts = award.Split(' ');
            return parts.Length >= 2 && int.TryParse(parts[1], out int n) ? n : 0;
        }
    }
}
