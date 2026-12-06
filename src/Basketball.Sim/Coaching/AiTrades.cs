using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Coaching
{
    // AI 팀끼리의 트레이드: 리빌딩 팀이 베테랑을 우승 경쟁 팀의 젊은 선수와 바꾼다. 양쪽 AI가 모두 받아들일 때만 성사
    internal static class AiTrades
    {
        private const int VeteranAge = 28;
        private const int YoungAge = 26;
        private const int VeteransConsidered = 3;
        private const int YoungConsidered = 6;
        private const int KeepTopPlayers = 3; // 우승 경쟁 팀은 상위 3명은 내주지 않는다

        // 성사되면 리그 소식(news)에 day 날짜로 남긴다
        // teamFit: 판 24부터 사는 팀에 맞는 베테랑부터 제안한다 (트레이드 수락 판단은 그대로)
        public static string? TryOne(League league, Rng rng, int humanTeamId, int day, List<Seasons.LeagueNewsItem> news, bool teamFit = false, int myPlayerId = -1)
        {
            if (league.Rules == null) return null;
            LeagueRules r = league.Rules;

            var ai = league.Teams.Where(t => t.Id != humanTeamId).ToList();
            var sellers = ai.Where(t => TradeValue.OutlookOf(league, t) == TeamOutlook.Rebuilding).ToList();
            // 판 23부터는 윈나우 팀만 산다 (균형 팀은 사지도 팔지도 않는다)
            var buyers = ai.Where(t => league.DirectionOf(t.Id) is TeamDirection d ? d == TeamDirection.WinNow : TradeValue.OutlookOf(league, t) == TeamOutlook.Contending).ToList();
            if (sellers.Count == 0 || buyers.Count == 0) return null;

            Team seller = sellers[rng.NextInt(sellers.Count)];
            Team buyer = buyers[rng.NextInt(buyers.Count)];

            TeamFitContext? fit = teamFit ? TeamFit.For(league, myPlayerId) : null;
            foreach (Player vet in Veterans(league, seller, buyer, r, fit))
            {
                foreach (int[] package in Packages(league, buyer, r))
                {
                    var proposal = new TradeProposal(seller.Id, new[] { vet.Id }, buyer.Id, package);
                    TradeEvaluation e = TradeEngine.Evaluate(league, proposal);
                    if (!e.AiAccepts(seller.Id) || !e.AiAccepts(buyer.Id)) continue;

                    news.Add(Seasons.LeagueNews.Trade(league, proposal, day));
                    TradeEngine.Execute(league, proposal);
                    string got = string.Join(", ", package.Select(id => league.FindPlayer(id)!.Name));
                    return $"Trade: {buyer.Identity.Abbr} acquires {vet.Name} from {seller.Identity.Abbr} for {got}";
                }
            }
            return null;
        }

        private static IEnumerable<Player> Veterans(League league, Team seller, Team buyer, LeagueRules r, TeamFitContext? fit) =>
            seller.Roster
                .Where(p => p.Age >= VeteranAge)
                .OrderByDescending(p =>
                {
                    long value = TradeValue.PlayerValue(p, league.Contracts.Of(p.Id)!, r, TeamOutlook.Contending);
                    return fit?.Apply(buyer, p, value) ?? value;
                })
                .ThenBy(p => p.Id)
                .Take(VeteransConsidered)
                .ToList();

        // 젊은 선수 1명 또는 2명 묶음
        private static IEnumerable<int[]> Packages(League league, Team buyer, LeagueRules r)
        {
            var keep = buyer.Roster
                .OrderByDescending(p => TradeValue.PlayerValue(p, league.Contracts.Of(p.Id)!, r, TeamOutlook.Contending))
                .ThenBy(p => p.Id)
                .Take(KeepTopPlayers)
                .Select(p => p.Id)
                .ToHashSet();
            var young = buyer.Roster
                .Where(p => p.Age <= YoungAge && !keep.Contains(p.Id))
                .OrderByDescending(p => p.Potential).ThenBy(p => p.Id)
                .Take(YoungConsidered)
                .ToList();

            foreach (Player a in young) yield return new[] { a.Id };
            for (int i = 0; i < young.Count; i++)
            {
                for (int j = i + 1; j < young.Count; j++) yield return new[] { young[i].Id, young[j].Id };
            }
        }
    }
}
