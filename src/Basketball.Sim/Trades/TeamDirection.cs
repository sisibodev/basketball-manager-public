using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Trades
{
    // 팀 방향 (규칙 판 23). 오프시즌 시작에 정해 그 시즌 동안 리그에 저장한다
    public enum TeamDirection
    {
        WinNow,    // 지금 우승을 노린다 (FA 예산 사치세선까지, 트레이드에서 사는 쪽)
        Balanced,  // 균형 (FA 예산 캡과 사치세선의 가운데)
        Rebuild,   // 리빌딩 (젊음·잠재력 중시, 트레이드에서 파는 쪽)
    }

    public static class TeamDirections
    {
        private const int RotationSize = 8;
        private const int AgingStarAge = 30;      // 균형 팀의 프랜차이즈 스타가 이 나이 이상이면 윈나우
        private const int StarTenureSeasons = 2;  // 그 팀에서 이만큼 뛰었거나 루키 계약이면 프랜차이즈 스타 후보

        // 팀 프랜차이즈 스타: 그 팀에서 2시즌 이상 뛰었거나 루키 계약인 선수 중 가치(우승 경쟁 기준) 1위. 없으면 null.
        // excludedPlayerId: 스타로 보지 않을 선수 (육성 모드 내 선수)
        public static Player? FranchiseStar(League league, Team team, int excludedPlayerId = -1)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (team == null) throw new ArgumentNullException(nameof(team));
            if (league.Rules == null) return null;
            LeagueRules r = league.Rules;
            return team.Roster
                .Where(p => p.Id != excludedPlayerId && IsHomegrown(league, p))
                .OrderByDescending(p => TradeValue.PlayerValue(p, league.Contracts.Of(p.Id)!, r, TeamOutlook.Contending))
                .ThenBy(p => p.Id)
                .FirstOrDefault();
        }

        // 팀 중심 선수: 팀 종합 1위 (그 팀에서 뛴 기간과 관계없이). 리빌딩 팀은 이 선수도 FA 전에 먼저 붙잡는다
        public static Player? CorePlayer(League league, Team team, int excludedPlayerId = -1)
        {
            if (team == null) throw new ArgumentNullException(nameof(team));
            return team.Roster.Where(p => p.Id != excludedPlayerId).OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).FirstOrDefault();
        }

        private static bool IsHomegrown(League league, Player p)
        {
            Contract? c = league.Contracts.Of(p.Id);
            return c != null && (league.Contracts.SeasonsWithTeam(p.Id) >= StarTenureSeasons || c.Kind == ContractKind.Rookie);
        }

        // 주전 8명 종합 순위 상위 ⅓ 윈나우, 하위 ⅓ 리빌딩, 가운데 균형 (균형 팀인데 스타가 30세 이상이면 윈나우). 팀 Id 순
        public static IReadOnlyList<TeamDirection> Decide(League league, int excludedPlayerId = -1)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            int n = league.Teams.Count, third = n / 3;
            var ranked = league.Teams
                .OrderByDescending(t => t.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(RotationSize).Sum(p => (long)p.Ovr))
                .ThenBy(t => t.Id)
                .Select(t => t.Id)
                .ToList();
            var result = new TeamDirection[n];
            for (int rank = 0; rank < n; rank++)
            {
                Team team = league.Teams[ranked[rank]];
                TeamDirection d = rank < third ? TeamDirection.WinNow : rank >= n - third ? TeamDirection.Rebuild : TeamDirection.Balanced;
                if (d == TeamDirection.Balanced && FranchiseStar(league, team, excludedPlayerId)?.Age >= AgingStarAge) d = TeamDirection.WinNow;
                result[team.Id] = d;
            }
            return result;
        }

        public static void Refresh(League league, int excludedPlayerId = -1) => league.SetDirections(Decide(league, excludedPlayerId));

        // 선수 평가 기준: 리빌딩만 리빌딩 기준 (젊음 가산), 윈나우·균형은 우승 경쟁 기준
        public static TeamOutlook OutlookFor(TeamDirection direction) =>
            direction == TeamDirection.Rebuild ? TeamOutlook.Rebuilding : TeamOutlook.Contending;
    }
}
