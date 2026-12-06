using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;

namespace Basketball.Unity.PlayerMode
{
    // 리그 소식 문구 (디자인 LeagueNews · FreeAgencyDays): "토론토, 시카고에서 대리어스 게인스 영입"
    public static class NewsText
    {
        public static string City(League league, int teamId)
        {
            if (teamId < 0 || teamId >= league.Teams.Count) return "무소속";
            TeamIdentity id = league.Teams[teamId].Identity;
            return id.CityKo.Length > 0 ? id.CityKo : id.KoreanName;
        }

        public static string Name(NewsPlayer p) => KoreanNames.Of(p.Name);

        public static string Kind(NewsKind k) => k switch
        {
            NewsKind.Trade => "트레이드",
            NewsKind.Signing => "FA 계약",
            NewsKind.ReSign => "재계약",
            _ => "방출",
        };

        public static string Title(League league, LeagueNewsItem n) => string.Concat(TitleParts(league, n).Select(part => part.text));

        // 제목을 팀마다 끊은 조각: 조각 앞에 붙일 팀 마크(teamId, 없으면 -1)와 글.
        // 큰 소식은 두 구단 모두 마크, 작은 소식은 첫 조각(선수를 받는 구단)만 마크를 붙인다 (확정 시안 D04-06)
        public static IReadOnlyList<(int teamId, string text)> TitleParts(League league, LeagueNewsItem n)
        {
            NewsPlayer star = n.ToTeam.OrderByDescending(p => p.Ovr).FirstOrDefault();
            string team = City(league, n.TeamId);
            string who = star == null ? "" : Name(star);
            return n.Kind switch
            {
                NewsKind.Trade => new[] { (n.TeamId, $"{team}, "), (n.OtherTeamId, $"{City(league, n.OtherTeamId)}에서 {who} 영입") },
                NewsKind.Signing => star != null && star.FromTeamId >= 0
                    ? new[] { (n.TeamId, $"{team}, "), (star.FromTeamId, $"{City(league, star.FromTeamId)}의 {who} 영입") }
                    : new[] { (n.TeamId, $"{team}, FA {who} 영입") },
                NewsKind.ReSign => new[] { (n.TeamId, $"{team}, {who} 재계약") },
                _ => new[] { (n.TeamId, $"{team}, {who} 방출") },
            };
        }

        // 계약 줄: "3년 · 첫해 $24.0M"
        public static string Contract(LeagueNewsItem n) => n.Years <= 0 ? "" : $"{n.Years}년 · 첫해 {Labels.Money(n.FirstYear)}";

        // 선수 한 줄: "SF · 29세"
        public static string Info(NewsPlayer p) => $"{p.Position} · {p.Age}세";

        // 작은 소식 한 줄
        public static string Short(League league, LeagueNewsItem n)
        {
            string contract = Contract(n);
            return contract.Length == 0 ? Title(league, n) : $"{Title(league, n)} ({contract})";
        }

        // 작업 84 감독 소식 작은 소식 두 줄: "새크라멘토, 감독 교체" / "새 감독 레지 보먼 · 런 앤 건",
        // 기조만 바꿨으면 "피닉스, 감독이 기조 변경" / "템포 다운 → 3점 집중"
        public static (string head, string detail) Coach(League league, Basketball.Sim.Coaching.CoachChange c)
        {
            string team = City(league, c.TeamId);
            return c.Kind == Basketball.Sim.Coaching.CoachChangeKind.Fired
                ? ($"{team}, 감독 교체", $"새 감독 {KoreanNames.Of(c.NewCoach)} · {PlayerLabels.StyleName(c.NewStyle)}")
                : ($"{team}, 감독이 기조 변경", $"{PlayerLabels.StyleName(c.OldStyle)} → {PlayerLabels.StyleName(c.NewStyle)}");
        }
    }
}
