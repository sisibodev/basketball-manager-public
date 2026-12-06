using System;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // FA 계약 방식 (2023 CBA 단순화)
    public enum SigningMethod
    {
        BirdRights,     // 자기 팀 FA 재계약: 캡을 넘겨도 최대 연봉까지, 최장 5년, 연 8% 인상
        CapRoom,        // 캡 여유 안에서
        NonTaxpayerMle, // 계약 후 1차 에이프런 이하, 최대 4년
        TaxpayerMle,    // 계약 후 2차 에이프런 이하, 최대 2년
        RoomException,  // 캡 여유를 쓴 팀, 최대 2년
        Minimum,        // 최소 연봉, 최대 2년 (언제나 가능)
    }

    // 팀별 이번 오프시즌 예외 조항 사용 기록
    public sealed class TeamExceptionUse
    {
        public bool UsedMle { get; internal set; }
        public bool UsedRoomException { get; internal set; }
        public bool UsedCapRoom { get; internal set; }
    }

    public readonly struct SigningCheck
    {
        public SigningCheck(SigningMethod? method, string? error)
        {
            Method = method;
            Error = error;
        }

        public SigningMethod? Method { get; }
        public string? Error { get; }
        public bool Ok => Method.HasValue;
    }

    public static class SigningRules
    {
        public const int MinimumMaxYears = 2;
        public const int NonTaxpayerMleMaxYears = 4;
        public const int TaxpayerMleMaxYears = 2;
        public const int RoomExceptionMaxYears = 2;

        // 이 팀이 이 조건으로 계약할 수 있는 방식. 여러 방식이 되면 위에서부터(유리한 쪽) 고른다
        public static SigningCheck Check(League league, Team team, FreeAgentInfo agent, long firstYear, int years,
            TeamExceptionUse used, int rosterLimit)
        {
            LeagueRules r = league.Rules!;
            Player p = agent.Player;
            bool bird = agent.BirdTeamId == team.Id;
            int maxYears = bird ? r.MaxYearsBird : r.MaxYearsOther;
            long min = CapMath.MinSalary(r, p.YearsPro);
            long max = CapMath.MaxSalary(r, p.YearsPro);

            if (years < 1 || years > maxYears) return Fail($"contract length must be 1-{maxYears} years");
            if (firstYear < min) return Fail($"below the minimum salary ({Money(min)})");
            if (firstYear > max) return Fail($"above the maximum salary ({Money(max)})");
            if (team.Roster.Count >= rosterLimit) return Fail($"roster is full ({rosterLimit})");

            long payroll = CapMath.TeamSalary(league.Contracts, team);
            long after = payroll + firstYear;
            if (bird) return Ok(SigningMethod.BirdRights);
            if (after <= r.SalaryCap) return Ok(SigningMethod.CapRoom);
            if (firstYear == min && years <= MinimumMaxYears) return Ok(SigningMethod.Minimum);
            if (!used.UsedMle && firstYear <= r.NonTaxpayerMle && after <= r.FirstApron && years <= NonTaxpayerMleMaxYears)
            {
                return Ok(SigningMethod.NonTaxpayerMle);
            }
            if (!used.UsedMle && firstYear <= r.TaxpayerMle && after <= r.SecondApron && years <= TaxpayerMleMaxYears)
            {
                return Ok(SigningMethod.TaxpayerMle);
            }
            if (used.UsedCapRoom && !used.UsedRoomException && firstYear <= r.RoomException && years <= RoomExceptionMaxYears)
            {
                return Ok(SigningMethod.RoomException);
            }
            return Fail($"payroll {Money(payroll)}: no cap space or exception covers {Money(firstYear)} x {years}y. " + Options(r, payroll, used, min));
        }

        // 지금 이 팀이 쓸 수 있는 방법과 한도 (거절 사유 안내용)
        private static string Options(LeagueRules r, long payroll, TeamExceptionUse used, long min)
        {
            var parts = new System.Collections.Generic.List<string>();
            long space = CapMath.CapSpace(payroll, r);
            if (space > 0) parts.Add($"cap room up to {Money(space)}");
            if (!used.UsedMle)
            {
                long ntmle = Math.Min(r.NonTaxpayerMle, r.FirstApron - payroll);
                long tmle = Math.Min(r.TaxpayerMle, r.SecondApron - payroll);
                if (ntmle > 0) parts.Add($"non-taxpayer MLE up to {Money(ntmle)} x {NonTaxpayerMleMaxYears}y");
                else if (tmle > 0) parts.Add($"taxpayer MLE up to {Money(tmle)} x {TaxpayerMleMaxYears}y");
            }
            if (used.UsedCapRoom && !used.UsedRoomException) parts.Add($"room exception up to {Money(r.RoomException)} x {RoomExceptionMaxYears}y");
            parts.Add($"minimum {Money(min)} x 1-{MinimumMaxYears}y");
            return "Available: " + string.Join(", ", parts);
        }

        public static int RaiseBp(SigningMethod method, LeagueRules r) =>
            method == SigningMethod.BirdRights ? r.MaxRaiseBirdBp
            : method == SigningMethod.Minimum ? 0
            : r.MaxRaiseOtherBp;

        internal static void MarkUsed(TeamExceptionUse used, SigningMethod method)
        {
            switch (method)
            {
                case SigningMethod.CapRoom: used.UsedCapRoom = true; break;
                case SigningMethod.NonTaxpayerMle:
                case SigningMethod.TaxpayerMle: used.UsedMle = true; break;
                case SigningMethod.RoomException: used.UsedRoomException = true; break;
            }
        }

        private static SigningCheck Ok(SigningMethod m) => new SigningCheck(m, null);
        private static SigningCheck Fail(string error) => new SigningCheck(null, error);
        private static string Money(long d) => ContractRollover.Money(d);
    }
}
