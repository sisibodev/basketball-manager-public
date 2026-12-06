using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Trades
{
    public enum TeamOutlook
    {
        Contending, // 지금 실력 중시
        Rebuilding, // 젊음·잠재력·싼 계약 중시
    }

    // AI가 선수를 평가하는 "트레이드 가치" (점수). 실력 곡선 + 나이·잠재력 + 계약 대비 가치
    public static class TradeValue
    {
        private const int CurveBase = 40;
        private const int CurveDivisor = 20;
        private const int PeakAge = 25;
        private const int YouthYearsDivisor = 6;
        private const int DeclineAge = 30;
        private const int DeclinePerYearPct = 10;
        private const int MinAgedValuePct = 30;
        private const int SurplusPointsPerMillion = 20;
        private const int RebuildYouthBoostPct = 150;
        private const int RebuildVeteranPct = 60;
        private const int RotationSize = 8;

        // OVR 40 이하는 0, 65는 약 780, 75는 약 2140 (스타일수록 가파르게)
        public static long Talent(int ovr)
        {
            long d = Math.Max(0, ovr - CurveBase);
            return d * d * d / CurveDivisor;
        }

        public static long PlayerValue(Player p, Contract c, LeagueRules r, TeamOutlook outlook)
        {
            long now = Talent(p.Ovr);
            long value = now;

            if (p.Age < PeakAge)
            {
                long future = Talent((p.Ovr + p.Potential) / 2);
                long youth = Math.Max(0, future - now) * (PeakAge - p.Age) / YouthYearsDivisor;
                if (outlook == TeamOutlook.Rebuilding) youth = youth * RebuildYouthBoostPct / 100;
                value += Math.Min(youth, future);
            }
            if (p.Age > DeclineAge)
            {
                int pct = Math.Max(MinAgedValuePct, 100 - (p.Age - DeclineAge) * DeclinePerYearPct);
                value = value * pct / 100;
            }
            if (outlook == TeamOutlook.Rebuilding && p.Age >= DeclineAge) value = value * RebuildVeteranPct / 100;

            return value + ContractSurplus(p, c, r) / 1_000_000 * SurplusPointsPerMillion;
        }

        // 남은 계약 기간 동안 (시장 가치 - 실제 연봉) 합계. 싸게 묶인 선수일수록 크다
        public static long ContractSurplus(Player p, Contract c, LeagueRules r)
        {
            long fair = SalaryScale.FairSalary(p, r);
            long surplus = 0;
            foreach (long salary in c.Salaries) surplus += fair - salary;
            return surplus;
        }

        // 로테이션 8명 평균 OVR이 리그 상위 절반이면 우승 경쟁, 아니면 리빌딩. 규칙 판 23부터는 리그에 저장된 팀 방향을 따른다
        public static TeamOutlook OutlookOf(League league, Team team)
        {
            TeamDirection? direction = league.DirectionOf(team.Id);
            if (direction.HasValue) return TeamDirections.OutlookFor(direction.Value);
            int Strength(Team t) => IntMath.Mean(t.Roster.OrderByDescending(x => x.Ovr).Take(RotationSize), x => x.Ovr);
            int mine = Strength(team);
            int better = league.Teams.Count(t => t.Id != team.Id && Strength(t) > mine);
            return better < league.Teams.Count / 2 ? TeamOutlook.Contending : TeamOutlook.Rebuilding;
        }
    }
}
