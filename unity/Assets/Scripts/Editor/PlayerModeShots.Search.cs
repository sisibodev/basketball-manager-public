using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;

namespace Basketball.Unity.Editor
{
    // 선수 검색 화면 캡처 (작업 목록 73, 시안 P73): -player Search | SearchName | SearchFilter | SearchBoth | SearchEmpty | SearchMany
    //   Search = 처음 연 모습(안내 카드) · SearchName = 이름 두 글자 + 은퇴 선수도 보기 켬(명예의 전당 · 은퇴 기록 · 이름 장부 한 명씩)
    //   SearchFilter = 이름 없이 PG + 80 이상 · SearchBoth = 이름 한 글자 + SG + 70 이상 · SearchEmpty = 0명 · SearchMany = 내 이름 한 글자(길어 스크롤)
    public static partial class PlayerModeShots
    {
        private static void SearchShot(Shell shell, PlayerCareerSession p, string kind)
        {
            shell.Navigate(Page.PlayerSearch);
            var page = (PlayerSearchPage)shell.PageOf(Page.PlayerSearch);
            List<Player> everyone = p.League.Teams.SelectMany(t => t.Roster).Concat(p.League.FreeAgents).ToList();
            switch (kind)
            {
                case "searchname":
                {
                    string part = CommonPart(everyone, 2, 3, 8);
                    List<Player> named = everyone.Where(x => x.KoreanName.Contains(part)).ToList();
                    Player a = named[0], b = named[named.Count - 1];
                    p.League.HallOfFame.Add(new HallEntry
                    {
                        PlayerId = 880_001, FirstName = a.FirstName, LastName = a.LastName, Primary = a.Primary, PeakOvr = 93, RetiredSeason = 3,
                        LastTeam = p.League.Teams[2].Identity.KoreanName,
                    });
                    p.Data.Retirements.Add(new RetiredPlayer { PlayerId = 880_002, Name = b.Name, Position = b.Primary, Age = 36, PeakOvr = 74, LastTeam = p.League.Teams[5].Identity.KoreanName });
                    p.League.FormerNames[880_003] = a.Name;
                    page.SetQuery(part);
                    page.ToggleRetired();
                    break;
                }
                case "searchfilter":
                    page.PickPosition(Position.PG);
                    page.PickOvr(80);
                    break;
                case "searchboth":
                    page.SetQuery(CommonPart(everyone, 1, 6, 40));
                    page.PickPosition(Position.SG);
                    page.PickOvr(70);
                    break;
                case "searchempty":
                    page.SetQuery("조단");
                    break;
                case "searchmany":
                {
                    string me = p.League.FindPlayer(p.MyId)?.KoreanName ?? "도";
                    page.SetQuery(me.Length > 1 ? me.Substring(1, 1) : me);
                    break;
                }
            }
        }

        // 이름 속 len글자 조각 가운데 min~max명에게 들어 있는 것 (없으면 가장 흔한 조각)
        private static string CommonPart(List<Player> players, int len, int min, int max)
        {
            var counts = new Dictionary<string, int>();
            foreach (Player pl in players)
            {
                string name = pl.KoreanName;
                var seen = new HashSet<string>();
                for (int i = 0; i + len <= name.Length; i++)
                {
                    string part = name.Substring(i, len);
                    if (part.Contains(' ') || !seen.Add(part)) continue;
                    counts[part] = counts.TryGetValue(part, out int n) ? n + 1 : 1;
                }
            }
            var fit = counts.Where(kv => kv.Value >= min && kv.Value <= max).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).ToList();
            return fit.Count > 0 ? fit[0].Key : counts.OrderByDescending(kv => kv.Value).First().Key;
        }
    }
}
