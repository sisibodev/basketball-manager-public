using System;
using System.Collections.Generic;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Trades
{
    // 한 팀 입장의 트레이드 평가
    public sealed class TradeSide
    {
        internal TradeSide(Team team, TeamOutlook outlook, TradeSalaryFlow salary, long taxBefore, long taxAfter,
            long valueOut, long valueIn, long requiredGain)
        {
            Team = team;
            Outlook = outlook;
            Salary = salary;
            TaxBefore = taxBefore;
            TaxAfter = taxAfter;
            ValueOut = valueOut;
            ValueIn = valueIn;
            RequiredGain = requiredGain;
        }

        public Team Team { get; }
        public TeamOutlook Outlook { get; }
        public TradeSalaryFlow Salary { get; }
        public long TaxBefore { get; }
        public long TaxAfter { get; }
        public long ValueOut { get; }
        public long ValueIn { get; }
        public long RequiredGain { get; }

        // 받는 가치 - 주는 가치 - 늘어나는 사치세 부담
        public long Net => ValueIn - ValueOut - (TaxAfter - TaxBefore) / 1_000_000 * TradeEngine.TaxPointsPerMillion;
        public bool AiAccepts => Net >= RequiredGain;
    }

    public sealed class TradeEvaluation
    {
        internal TradeEvaluation(TradeProposal proposal, IReadOnlyList<string> violations, TradeSide? a, TradeSide? b)
        {
            Proposal = proposal;
            Violations = violations;
            SideA = a;
            SideB = b;
        }

        public TradeProposal Proposal { get; }
        public IReadOnlyList<string> Violations { get; }
        public bool IsLegal => Violations.Count == 0;

        // 소속·계약 문제로 평가 자체가 불가능하면 null
        public TradeSide? SideA { get; }
        public TradeSide? SideB { get; }

        public TradeSide? Side(int teamId) => SideA?.Team.Id == teamId ? SideA : SideB?.Team.Id == teamId ? SideB : null;

        // AI 팀이 이 제안을 받아들이는지 (사람이 맡은 팀은 스스로 정한다)
        public bool AiAccepts(int teamId) => IsLegal && (Side(teamId)?.AiAccepts ?? false);
    }

    public static class TradeEngine
    {
        public const int TaxPointsPerMillion = 12;
        private const int MinRequiredGain = 50;
        private const int RequiredGainPctOfOutgoing = 5;

        public static TradeEvaluation Evaluate(League league, TradeProposal proposal, bool pastDeadline = false)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (proposal == null) throw new ArgumentNullException(nameof(proposal));
            ValidateTeamIds(league, proposal);

            IReadOnlyList<string> violations = TradeRules.Violations(league, proposal, pastDeadline);
            if (league.Rules == null || !OwnershipOk(league, proposal))
            {
                return new TradeEvaluation(proposal, violations, null, null);
            }
            TradeSide a = SideOf(league, league.Teams[proposal.TeamA], proposal);
            TradeSide b = SideOf(league, league.Teams[proposal.TeamB], proposal);
            return new TradeEvaluation(proposal, violations, a, b);
        }

        // 합법적인 트레이드를 실행한다. 계약과 버드 권리는 선수를 따라간다.
        // 합법성 검사(소속·로스터 인원 포함)를 통과한 뒤에만 로스터를 바꾸므로 중간에 실패하지 않는다
        public static void Execute(League league, TradeProposal proposal, bool pastDeadline = false)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (proposal == null) throw new ArgumentNullException(nameof(proposal));
            IReadOnlyList<string> violations = TradeRules.Violations(league, proposal, pastDeadline);
            if (violations.Count > 0) throw new InvalidOperationException("illegal trade: " + string.Join("; ", violations));

            Team a = league.Teams[proposal.TeamA];
            Team b = league.Teams[proposal.TeamB];
            var toB = new List<Player>();
            var toA = new List<Player>();
            foreach (int id in proposal.ASends) toB.Add(a.Remove(id));
            foreach (int id in proposal.BSends) toA.Add(b.Remove(id));
            foreach (Player p in toB) b.Add(p);
            foreach (Player p in toA) a.Add(p);
        }

        private static TradeSide SideOf(League league, Team team, TradeProposal p)
        {
            LeagueRules r = league.Rules!;
            TeamOutlook outlook = TradeValue.OutlookOf(league, team);
            TradeSalaryFlow flow = TradeRules.Flow(league, team, p.Sends(team.Id), p.Receives(team.Id));
            long valueOut = ValueOf(league, p.Sends(team.Id), r, outlook);
            long valueIn = ValueOf(league, p.Receives(team.Id), r, outlook);
            long required = Math.Max(MinRequiredGain, valueOut * RequiredGainPctOfOutgoing / 100);
            return new TradeSide(team, outlook, flow, CapMath.LuxuryTax(flow.Before, r), CapMath.LuxuryTax(flow.After, r),
                valueOut, valueIn, required);
        }

        private static long ValueOf(League league, IReadOnlyList<int> ids, LeagueRules r, TeamOutlook outlook)
        {
            long total = 0;
            foreach (int id in ids)
            {
                Player p = FindPlayer(league, id);
                total += TradeValue.PlayerValue(p, league.Contracts.Of(id)!, r, outlook);
            }
            return total;
        }

        private static Player FindPlayer(League league, int id)
        {
            foreach (Team t in league.Teams)
            {
                foreach (Player p in t.Roster)
                {
                    if (p.Id == id) return p;
                }
            }
            throw new InvalidOperationException($"player {id} not found");
        }

        private static bool OwnershipOk(League league, TradeProposal p)
        {
            foreach (int id in p.ASends) if (!league.Teams[p.TeamA].Has(id) || league.Contracts.Of(id) == null) return false;
            foreach (int id in p.BSends) if (!league.Teams[p.TeamB].Has(id) || league.Contracts.Of(id) == null) return false;
            return true;
        }

        private static void ValidateTeamIds(League league, TradeProposal proposal)
        {
            if (!TradeRules.IsTeamIndex(league, proposal.TeamA) || !TradeRules.IsTeamIndex(league, proposal.TeamB))
            {
                throw new ArgumentOutOfRangeException(nameof(proposal), "team id is not in this league");
            }
        }
    }
}
