using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Offseasons
{
    // 시즌 전 로스터 정리: 15명 초과면 가치가 가장 낮은 선수 웨이브(남은 연봉은 데드 머니), 13명 미만이면 최소 연봉으로 보충
    internal static class RosterCuts
    {
        // protectedId: 웨이브하지 않을 선수 (육성 모드 내 선수, -1 = 없음)
        public static void Fix(League league, Team team, DataPack names, Rng rng, List<string> news, int protectedId = -1)
        {
            LeagueRules r = league.Rules!;
            // 판 23부터는 팀 방향 기준으로 가치를 매긴다 (리빌딩 팀은 노장부터 정리). 그 전은 늘 우승 경쟁 기준
            TeamOutlook outlook = league.DirectionOf(team.Id).HasValue ? TradeValue.OutlookOf(league, team) : TeamOutlook.Contending;
            while (team.Roster.Count > r.MaxRoster)
            {
                Player cut = team.Roster
                    .Where(p => p.Id != protectedId)
                    .OrderBy(p => TradeValue.PlayerValue(p, league.Contracts.Of(p.Id)!, r, outlook))
                    .ThenBy(p => league.Contracts.Of(p.Id)!.TotalRemaining)
                    .ThenBy(p => p.Id)
                    .First();
                Waive(league, team, cut.Id, news);
            }
            while (team.Roster.Count < r.MinRoster)
            {
                Player? best = league.FreeAgents.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).FirstOrDefault();
                Player signing = best != null ? league.RemoveFreeAgent(best.Id) : DraftClass.Filler(league, names, rng);
                team.Add(signing);
                league.Contracts.Set(signing.Id, new Contract(new[] { CapMath.MinSalary(r, signing.YearsPro) }, ContractKind.Minimum), 0);
                news.Add($"{team.Identity.Abbr} signed {signing.Name} (OVR {signing.DisplayOvr}) to a 1-year minimum to fill the roster");
            }
        }

        // 웨이브: 선수는 FA 풀로, 남은 계약은 팀의 데드 머니로 남는다
        public static Player Waive(League league, Team team, int playerId, List<string> news)
        {
            Contract? contract = league.Contracts.Remove(playerId);
            Player p = team.Remove(playerId);
            if (contract != null) league.Contracts.AddDeadMoney(team.Id, contract);
            league.AddFreeAgent(p);
            string dead = contract == null ? "" : $" ({ContractRollover.Money(contract.TotalRemaining)} dead money)";
            news.Add($"{team.Identity.Abbr} waived {p.Name}{dead}");
            return p;
        }
    }
}
