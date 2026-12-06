using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Finance
{
    // 리그 생성 시 선수마다 현실적인 계약을 붙인다.
    // 젊은 선수 일부 = 루키 스케일, 나머지 = 시장 가치(SalaryScale) ± 노이즈, 가치가 낮으면 최소 연봉 계약
    internal static class ContractGenerator
    {
        private const int RookieMaxAge = 22;
        private const int RookieChanceBp = 7000;
        private const int SalaryNoiseMinBp = 8000;
        private const int SalaryNoiseMaxBp = 12000;
        private const int MinimumContractThresholdBp = 13000; // 시장 가치가 최소 연봉의 1.3배 미만이면 최소 계약
        private const int PlayerOptionChanceBp = 3000;
        private const int PlayerOptionMinCapShareBp = 2500;  // 캡의 25% 이상 받는 선수만 플레이어 옵션
        private const int MaxSeasonsWithTeamAtStart = 6;

        public static ContractBook Generate(IReadOnlyList<Team> teams, LeagueRules rules, Rng rng)
        {
            var book = new ContractBook();
            foreach (Team team in teams)
            {
                foreach (Player p in team.Roster)
                {
                    bool rookie = IsRookieScale(p, rng);
                    Contract contract = rookie ? Rookie(p, rules) : Veteran(p, rules, rng);
                    int tenure = rng.NextInclusive(0, Math.Min(p.YearsPro, MaxSeasonsWithTeamAtStart));
                    // 루키 계약 선수는 지명한 팀에서 계약 기간만큼 뛰었다
                    book.Set(p.Id, contract, rookie ? RookieServed(p, rules) : tenure);
                }
                RaiseToMinimumTeamSalary(book, team, rules);
            }
            return book;
        }

        // 최소 팀 연봉에 못 미치면 (실제 NBA는 모자란 만큼을 선수들에게 나눠 준다) 일반 계약 선수들의 첫해 연봉을
        // 같은 비율로 올리고 인상률은 일반 한도로 다시 짠다. 최대 연봉에 막혀 조금 모자랄 수 있다 (그 차액은 무시)
        private static void RaiseToMinimumTeamSalary(ContractBook book, Team team, LeagueRules r)
        {
            long payroll = CapMath.TeamSalary(book, team);
            long shortfall = r.MinimumTeamSalary - payroll;
            if (shortfall <= 0) return;

            long standardTotal = 0;
            foreach (Player p in team.Roster)
            {
                Contract c = book.Of(p.Id)!;
                if (c.Kind == ContractKind.Standard) standardTotal += c.CurrentSalary;
            }
            if (standardTotal == 0) return;

            int raiseBp = (int)Math.Min(Bp.Scale, shortfall * Bp.Scale / standardTotal + 1);
            foreach (Player p in team.Roster)
            {
                Contract c = book.Of(p.Id)!;
                if (c.Kind != ContractKind.Standard) continue;

                long max = CapMath.MaxSalary(r, p.YearsPro);
                long first = Math.Min(max, Contract.RoundToThousand(c.CurrentSalary + Bp.Apply(c.CurrentSalary, raiseBp)));
                Contract raised = Contract.WithRaises(first, c.YearsRemaining, r.MaxRaiseOtherBp, c.Kind, c.FinalYearOption);
                book.Set(p.Id, raised, book.SeasonsWithTeam(p.Id));
            }
        }

        private static bool IsRookieScale(Player p, Rng rng) =>
            p.Age <= RookieMaxAge && rng.Chance(RookieChanceBp);

        // OVR이 높을수록 높은 순위로 뽑혔다고 보고 루키 스케일을 정한다 (76 이상 = 1순위, 47 이하 = 30순위)
        private static Contract Rookie(Player p, LeagueRules r)
        {
            int pick = Math.Min(r.RookieScale.Count, Math.Max(1, 77 - p.Ovr));
            int served = RookieServed(p, r);
            long firstYear = r.RookieScale[pick - 1];

            // 인상은 매년 첫해 연봉 기준 (복리 아님). 이미 지난 시즌 수만큼 앞부분을 잘라 낸다
            var salaries = new long[r.RookieYears - served];
            for (int i = 0; i < salaries.Length; i++)
            {
                salaries[i] = firstYear + Contract.RoundToThousand(Bp.Apply(firstYear, r.RookieRaiseBp * (served + i)));
            }
            return new Contract(salaries, ContractKind.Rookie, ContractOption.Team);
        }

        private static int RookieServed(Player p, LeagueRules r) => Math.Min(p.YearsPro, r.RookieYears - 1);

        private static Contract Veteran(Player p, LeagueRules r, Rng rng)
        {
            long min = CapMath.MinSalary(r, p.YearsPro);
            long fair = SalaryScale.FairSalary(p, r);
            if (fair < Bp.Apply(min, MinimumContractThresholdBp))
            {
                return Contract.WithRaises(min, rng.NextInclusive(1, 2), 0, ContractKind.Minimum);
            }

            long salary = Contract.RoundToThousand(Bp.Apply(fair, rng.NextInclusive(SalaryNoiseMinBp, SalaryNoiseMaxBp)));
            salary = Math.Min(CapMath.MaxSalary(r, p.YearsPro), Math.Max(min, salary));
            int years = Math.Min(r.MaxYearsBird, VeteranYears(p.Age, rng));
            bool option = salary >= Bp.Apply(r.SalaryCap, PlayerOptionMinCapShareBp) && years > 1 && rng.Chance(PlayerOptionChanceBp);
            return Contract.WithRaises(salary, years, r.MaxRaiseOtherBp, ContractKind.Standard,
                option ? ContractOption.Player : ContractOption.None);
        }

        private static int VeteranYears(int age, Rng rng)
        {
            if (age <= 27) return rng.NextInclusive(2, 5);
            if (age <= 31) return rng.NextInclusive(1, 4);
            return rng.NextInclusive(1, 2);
        }
    }
}
