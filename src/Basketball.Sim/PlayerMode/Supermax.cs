using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.PlayerMode
{
    // 육성 모드 슈퍼맥스 (지정 베테랑 연장): 소속 팀 재계약에만, 프로 DesignatedVeteranMinYears년 이상이고
    // 최근 AwardWindow시즌(이번 시즌 포함) 안에 MVP·올해의 수비수·파이널 MVP를 받았으면 연봉 상한이 캡의 DesignatedVeteranPctBp가 된다.
    // 다른 팀 오퍼는 그대로 연차 구간 상한
    public static class Supermax
    {
        public const int AwardWindow = 3;
        public const string Label = "슈퍼맥스";

        public static IReadOnlyList<AwardKind> QualifyingAwards { get; } = new[] { AwardKind.Mvp, AwardKind.DefensivePlayer, AwardKind.PlayoffMvp };

        public static bool Qualifies(AwardKind kind) => QualifyingAwards.Contains(kind);

        // seasonsPro = 이번 시즌까지 뛴 프로 시즌 수, awardSeasons = 주요 상을 받은 시즌 번호들, currentSeason = 이번 시즌 번호 (1부터)
        public static bool Eligible(LeagueRules rules, int seasonsPro, IEnumerable<int> awardSeasons, int currentSeason)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (awardSeasons == null) throw new ArgumentNullException(nameof(awardSeasons));
            if (seasonsPro < rules.DesignatedVeteranMinYears) return false;
            return awardSeasons.Any(y => y <= currentSeason && y > currentSeason - AwardWindow);
        }

        // 이번 시즌(끝난 시즌) 내 선수가 주요 상을 받았나
        public static bool WonThisSeason(Season season, int myId, Func<Player, bool>? isRookie = null)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            if (season.Phase < SeasonPhase.Playoffs) return false;
            if (SeasonAwards.Regular(season, isRookie).Any(a => a.Winner?.Player.Id == myId && Qualifies(a.Kind))) return true;
            return SeasonAwards.PlayoffMvp(season)?.Winner?.Player.Id == myId;
        }

        // 커리어 수상 기록 ("시즌 3 MVP" 같은 글)에서 주요 상을 받은 시즌 번호를 뽑는다. 다른 상·모양이 다른 글은 건너뛴다
        public static IReadOnlyList<int> SeasonsFromLabels(IEnumerable<string> labels)
        {
            if (labels == null) throw new ArgumentNullException(nameof(labels));
            var names = new HashSet<string>(QualifyingAwards.Select(SeasonAwards.Name));
            var seasons = new List<int>();
            foreach (string label in labels)
            {
                if (label == null || !label.StartsWith(SeasonPrefix, StringComparison.Ordinal)) continue;
                string rest = label.Substring(SeasonPrefix.Length);
                int space = rest.IndexOf(' ');
                if (space <= 0) continue;
                if (!int.TryParse(rest.Substring(0, space), NumberStyles.None, CultureInfo.InvariantCulture, out int year)) continue;
                if (names.Contains(rest.Substring(space + 1))) seasons.Add(year);
            }
            return seasons;
        }

        // 커리어 수상 기록 한 줄 (SeasonsFromLabels가 다시 읽는 모양)
        public static string AwardLabel(int season, AwardKind kind) => $"{SeasonPrefix}{season} {SeasonAwards.Name(kind)}";

        private const string SeasonPrefix = "시즌 ";
    }
}
