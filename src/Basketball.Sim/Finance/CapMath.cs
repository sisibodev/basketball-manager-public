using System;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Finance
{
    public enum CapStatus
    {
        UnderCap,
        OverCap,
        OverTax,
        OverFirstApron,
        OverSecondApron,
    }

    // 페이롤·캡 여유·사치세·최대/최소 연봉 계산 (정수 달러)
    public static class CapMath
    {
        // 로스터 선수 연봉 + 데드 머니
        public static long TeamSalary(ContractBook book, Team team)
        {
            long total = book.DeadMoney(team.Id);
            foreach (Player p in team.Roster)
            {
                Contract? c = book.Of(p.Id);
                if (c != null) total += c.CurrentSalary;
            }
            return total;
        }

        public static CapStatus StatusOf(long salary, LeagueRules r)
        {
            if (salary > r.SecondApron) return CapStatus.OverSecondApron;
            if (salary > r.FirstApron) return CapStatus.OverFirstApron;
            if (salary > r.TaxLine) return CapStatus.OverTax;
            if (salary > r.SalaryCap) return CapStatus.OverCap;
            return CapStatus.UnderCap;
        }

        public static long CapSpace(long salary, LeagueRules r) => Math.Max(0, r.SalaryCap - salary);

        // 세금 라인 초과분을 구간별 누진 세율로 계산. 표가 끝나면 마지막 세율 + incrementBp씩 올라간다
        public static long LuxuryTax(long salary, LeagueRules r, bool repeater = false)
        {
            long excess = salary - r.TaxLine;
            if (excess <= 0) return 0;

            var rates = repeater ? r.RepeaterTaxRatesBp : r.TaxRatesBp;
            long tax = 0;
            for (int bracket = 0; excess > 0; bracket++)
            {
                long portion = Math.Min(excess, r.TaxBracketSize);
                int rate = bracket < rates.Count
                    ? rates[bracket]
                    : rates[rates.Count - 1] + (bracket - rates.Count + 1) * r.TaxRateIncrementBp;
                tax += Bp.Apply(portion, rate);
                excess -= portion;
            }
            return tax;
        }

        public static long MaxSalary(LeagueRules r, int yearsPro)
        {
            int pct = r.MaxSalaryTiers[0].PercentBp;
            foreach (MaxSalaryTier tier in r.MaxSalaryTiers)
            {
                if (yearsPro >= tier.MinYears) pct = tier.PercentBp;
            }
            return Contract.RoundToThousand(Bp.Apply(r.SalaryCap, pct));
        }

        // designatedVeteran = 슈퍼맥스 대상: 연차 구간과 상관없이 DesignatedVeteranPctBp까지 (연차 구간이 더 높으면 그쪽)
        public static long MaxSalary(LeagueRules r, int yearsPro, bool designatedVeteran)
        {
            long tiered = MaxSalary(r, yearsPro);
            if (!designatedVeteran) return tiered;
            return Math.Max(tiered, Contract.RoundToThousand(Bp.Apply(r.SalaryCap, r.DesignatedVeteranPctBp)));
        }

        public static long MinSalary(LeagueRules r, int yearsPro)
        {
            int i = Math.Min(Math.Max(yearsPro, 0), r.MinimumSalaries.Count - 1);
            return r.MinimumSalaries[i];
        }

        // 캡을 넘는 팀이 보내는 연봉 outgoing에 대해 받을 수 있는 최대 연봉 (1차 에이프런 아래 기준)
        public static long MaxIncomingOverCap(long outgoing, LeagueRules r)
        {
            if (outgoing <= r.TradeSmallThreshold) return Bp.Apply(outgoing, r.TradeSmallMultiplierBp) + r.TradeBuffer;
            if (outgoing <= r.TradeLargeThreshold) return outgoing + r.TradeMidAddition;
            return Bp.Apply(outgoing, r.TradeLargeMultiplierBp) + r.TradeBuffer;
        }
    }
}
