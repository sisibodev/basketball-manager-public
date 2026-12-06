using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Trades
{
    // 한 팀 입장에서 본 트레이드 연봉 흐름
    public readonly struct TradeSalaryFlow
    {
        public TradeSalaryFlow(long before, long outgoing, long incoming, int outgoingCount, long largestOutgoing, long largestIncoming)
        {
            Before = before;
            Outgoing = outgoing;
            Incoming = incoming;
            OutgoingCount = outgoingCount;
            LargestOutgoing = largestOutgoing;
            LargestIncoming = largestIncoming;
        }

        public long Before { get; }
        public long Outgoing { get; }
        public long Incoming { get; }
        public int OutgoingCount { get; }
        public long LargestOutgoing { get; }
        public long LargestIncoming { get; }
        public long After => Before - Outgoing + Incoming;
    }

    // 트레이드 합법성 (2023 CBA 기준 단순화): 마감일, 소속, 로스터 인원, 샐러리 매칭, 에이프런 제한.
    // 최근 계약 선수 트레이드 금지, 드래프트 픽, 트레이드 예외(TPE)는 아직 다루지 않는다
    public static class TradeRules
    {
        public static IReadOnlyList<string> Violations(League league, TradeProposal p, bool pastDeadline)
        {
            var errors = new List<string>();
            LeagueRules? rules = league.Rules;
            if (rules == null)
            {
                errors.Add("league has no salary cap rules (generate it with LeagueOptions.Rules)");
                return errors;
            }
            if (pastDeadline) errors.Add("the trade deadline has passed");

            if (!IsTeamIndex(league, p.TeamA) || !IsTeamIndex(league, p.TeamB))
            {
                errors.Add("team id is not in this league");
                return errors;
            }

            Team a = league.Teams[p.TeamA];
            Team b = league.Teams[p.TeamB];
            CheckOwnership(league, a, p.ASends, errors);
            CheckOwnership(league, b, p.BSends, errors);
            if (errors.Count > 0) return errors;

            CheckRoster(a, p.ASends.Count, p.BSends.Count, rules, errors);
            CheckRoster(b, p.BSends.Count, p.ASends.Count, rules, errors);
            CheckSalary(a, Flow(league, a, p.ASends, p.BSends), rules, errors);
            CheckSalary(b, Flow(league, b, p.BSends, p.ASends), rules, errors);
            return errors;
        }

        public static TradeSalaryFlow Flow(League league, Team team, IReadOnlyList<int> sends, IReadOnlyList<int> receives)
        {
            long outgoing = 0, largestOut = 0, incoming = 0, largestIn = 0;
            foreach (int id in sends)
            {
                long s = SalaryOf(league, id);
                outgoing += s;
                if (s > largestOut) largestOut = s;
            }
            foreach (int id in receives)
            {
                long s = SalaryOf(league, id);
                incoming += s;
                if (s > largestIn) largestIn = s;
            }
            return new TradeSalaryFlow(CapMath.TeamSalary(league.Contracts, team), outgoing, incoming, sends.Count, largestOut, largestIn);
        }

        // 한 팀의 샐러리 매칭 위반 사유. 없으면 null
        public static string? SalaryViolation(TradeSalaryFlow f, LeagueRules r)
        {
            if (f.Incoming <= f.Outgoing)
            {
                // 합치기 = 여러 명의 연봉을 묶어야만 받는 선수 중 가장 큰 계약을 맞출 수 있는 경우
                bool aggregates = f.OutgoingCount > 1 && f.LargestIncoming > f.LargestOutgoing;
                return f.After > r.SecondApron && aggregates
                    ? "teams above the second apron cannot combine salaries to take back a bigger contract"
                    : null;
            }
            if (f.After <= r.SalaryCap) return null; // 캡 여유로 흡수

            if (f.After > r.SecondApron) return "teams above the second apron cannot take back more salary than they send";
            if (f.After > r.FirstApron)
            {
                long limit = Bp.Apply(f.Outgoing, r.FirstApronMatchBp);
                return f.Incoming > limit ? $"teams above the first apron can take back at most {Money(limit)}" : null;
            }
            long max = CapMath.MaxIncomingOverCap(f.Outgoing, r);
            return f.Incoming > max ? $"salary matching: can take back at most {Money(max)} for {Money(f.Outgoing)} sent" : null;
        }

        private static void CheckOwnership(League league, Team team, IReadOnlyList<int> sends, List<string> errors)
        {
            foreach (int id in sends)
            {
                if (!team.Has(id)) errors.Add($"player {id} is not on {team.Identity.Abbr}");
                else if (league.Contracts.Of(id) == null) errors.Add($"player {id} has no contract");
            }
        }

        private static void CheckRoster(Team team, int sends, int receives, LeagueRules r, List<string> errors)
        {
            int after = team.Roster.Count - sends + receives;
            if (after < r.MinRoster) errors.Add($"{team.Identity.Abbr} would have {after} players (minimum {r.MinRoster})");
            if (after > r.MaxRoster) errors.Add($"{team.Identity.Abbr} would have {after} players (maximum {r.MaxRoster})");
        }

        private static void CheckSalary(Team team, TradeSalaryFlow flow, LeagueRules r, List<string> errors)
        {
            string? v = SalaryViolation(flow, r);
            if (v != null) errors.Add($"{team.Identity.Abbr}: {v}");
        }

        // 팀 Id가 리그 목록의 인덱스와 같아야 한다 (LeagueGenerator가 그렇게 만든다)
        internal static bool IsTeamIndex(League league, int id) =>
            id >= 0 && id < league.Teams.Count && league.Teams[id].Id == id;

        private static long SalaryOf(League league, int playerId) => league.Contracts.Of(playerId)?.CurrentSalary ?? 0;

        internal static string Money(long dollars) =>
            string.Format(System.Globalization.CultureInfo.InvariantCulture, "${0:0.0}M", dollars / 1_000_000.0);
    }
}
