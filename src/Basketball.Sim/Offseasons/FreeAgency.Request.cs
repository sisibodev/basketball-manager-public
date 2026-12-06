using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;

namespace Basketball.Sim.Offseasons
{
    // 규칙 판 37: 육성 모드 내 선수의 FA 영입 요청 (감독 면담). 시장이 열릴 때 살필 선수 순서를 정해 두고,
    // 라운드마다 그 팀(내 팀)이 다른 제안보다 먼저 순서대로 한 명에게 제안한다 (요구 연봉의 110%까지, 예산 · 샐러리 캡 규정 안에서).
    // 보장은 아니다: 선수는 평소처럼 가장 좋은 제안을 고른다. 요청이 없으면 시장은 예전과 똑같다
    public sealed partial class FreeAgencyMarket
    {
        private RequestPlan? _request;

        // 요청 결과 (요청이 없으면 null). 시장이 끝난 뒤에 읽는다
        public FaRequestOutcome? RequestOutcome => _request?.Outcome();

        // allowExceptions (규칙 판 38): 감독 예산 한도를 넘어도 규정상 가능한 계약(캡 여유 · 예외 조항 · 최저 연봉)이면 낸다
        // ringChase (판 39): 우승 도전 할인 — 30세 이상 요청 선수는 우리 제안을 요구 연봉의 65%부터 받고 그만큼 더 쳐준다. cut: 이미 깎은 내 연봉 (결과에 남긴다)
        internal void SetRequest(int teamId, FaRequest request, bool allowExceptions = false, bool ringChase = false, long cut = 0)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (teamId < 0 || teamId >= _league.Teams.Count) throw new ArgumentOutOfRangeException(nameof(teamId), teamId, "unknown team");
            List<Player> pool = _agents.Select(a => a.Player).ToList();
            Team team = _league.Teams[teamId];
            long budget = allowExceptions ? FaRequests.OfferRoom(_league, team).amount : FaRequests.Budget(_league, team);
            var plan = new RequestPlan(teamId, request.Kind, budget) { AllowExceptions = allowExceptions, RingChase = ringChase, SalaryCut = cut };
            if (request.Kind == FaRequestKind.Player)
            {
                Player? target = pool.FirstOrDefault(p => p.Id == request.TargetId);
                plan.TargetId = request.TargetId;
                if (target != null) plan.Order.Add(target.Id);
                else
                {
                    // 시장이 열리기 전에 원소속 팀과 다시 계약했다 (또는 은퇴했다)
                    plan.RivalTeamId = _league.TeamOf(request.TargetId)?.Id ?? -1;
                    plan.RivalFirstYear = plan.RivalTeamId >= 0 ? _league.Contracts.Of(request.TargetId)?.CurrentSalary ?? 0 : 0;
                    target = _league.FindPlayer(request.TargetId);
                }
                if (target != null) plan.Order.AddRange(FaRequests.Similar(pool, target).Select(p => p.Id));
            }
            else
            {
                List<Player> matches = FaRequests.Matching(pool, request);
                plan.Order.AddRange(matches.Select(p => p.Id));
                plan.TargetId = matches.FirstOrDefault()?.Id ?? -1;
            }
            _request = plan;
        }

        // 판 39 우승 도전 할인: 요청한 팀의 제안을 이 선수가 얼마나 낮게까지 받아들이나 (%). 해당 없으면 100
        private int RingChasePctFor(FreeAgentInfo agent, int teamId)
        {
            RequestPlan? plan = _request;
            if (plan == null || !plan.RingChase || plan.TeamId != teamId || agent.Player.Age < FaRequests.RingChaseAge || !plan.Order.Contains(agent.Player.Id)) return 100;
            return FaRequests.RingChasePct;
        }

        // 요청한 팀에 대한 이번 라운드 최저 수용 연봉 (할인이 걸리면 65%, 최저 연봉 아래로는 안 내려간다)
        private long RequestReservation(FreeAgentInfo agent, int teamId)
        {
            long reservation = Reservation(agent);
            int pct = RingChasePctFor(agent, teamId);
            if (pct >= 100) return reservation;
            long min = CapMath.MinSalary(_r, agent.Player.YearsPro);
            return Math.Max(min, Contract.RoundToThousand(Bp.Apply(reservation, pct * 100)));
        }

        // 순서대로 아직 시장에 있는 선수에게 제안 (먼저 110%, 안 되면 이번 라운드 최저 수용 연봉). 냈으면 true
        private bool RequestOffer(Team team, ref long payroll, long limit)
        {
            RequestPlan plan = _request!;
            if (plan.SignedId >= 0) return false;
            foreach (int id in plan.Order)
            {
                FreeAgentInfo? agent = Find(id);
                if (agent == null) continue;
                long reservation = RequestReservation(agent, team.Id);
                long premium = Math.Max(reservation, Contract.RoundToThousand(Bp.Apply(agent.Asking, FaRequests.PremiumBp)));
                int askYears = Math.Min(agent.AskingYears, agent.BirdTeamId == team.Id ? _r.MaxYearsBird : _r.MaxYearsOther);
                var prices = new List<long> { premium };
                if (plan.AllowExceptions)
                {
                    // 예외 조항 한도에 맞춘 값: 110%가 MLE보다 크면 MLE 한도 그대로 (최저 수용 연봉 이상일 때)
                    long room = FaRequests.OfferRoom(_league, team).amount;
                    if (room > reservation && room < premium) prices.Add(room);
                }
                prices.Add(reservation);
                foreach (long price in prices.Distinct())
                {
                    // 예외 조항은 계약 기간이 짧다 (납세 MLE 2년): 요구 기간이 안 되면 2년으로 줄여 본다
                    int years = askYears;
                    SigningCheck check = SigningRules.Check(_league, team, agent, price, years, _used[team.Id], _r.MaxRoster);
                    if (!check.Ok && plan.AllowExceptions && askYears > 2)
                    {
                        years = 2;
                        check = SigningRules.Check(_league, team, agent, price, years, _used[team.Id], _r.MaxRoster);
                    }
                    if (!check.Ok) continue;
                    bool affordable = plan.AllowExceptions   // 판 38: 규정이 허락하면 예산 한도는 보지 않는다
                        || payroll + price <= limit
                        || check.Method == SigningMethod.Minimum
                        || (check.Method == SigningMethod.BirdRights && payroll + price <= _r.SecondApron);
                    if (!affordable) continue;
                    _offers.Add(new ContractOffer(team.Id, agent.Player.Id, price, years));
                    payroll += price;
                    return true;
                }
                if (id == plan.TargetId) plan.TargetShort = true;   // 요청한 선수에게는 예산 · 규정상 낼 수 없었다
            }
            return false;
        }

        private sealed class RequestPlan
        {
            public RequestPlan(int teamId, FaRequestKind kind, long budget)
            {
                TeamId = teamId;
                Kind = kind;
                Budget = budget;
            }

            public int TeamId { get; }
            public FaRequestKind Kind { get; }
            public long Budget { get; }
            public bool AllowExceptions { get; set; }
            public bool RingChase { get; set; }
            public long SalaryCut { get; set; }
            public List<int> Order { get; } = new List<int>();   // 살필 순서 (요청한 선수 → 비슷한 선수)
            public int TargetId { get; set; } = -1;
            public bool TargetShort { get; set; }
            public int SignedId { get; private set; } = -1;
            public long SignedFirstYear { get; private set; }
            public int SignedYears { get; private set; }
            public int RivalTeamId { get; set; } = -1;
            public long RivalFirstYear { get; set; }

            // 계약이 맺어질 때마다: 우리 팀이 순서 안의 선수를 데려왔는지, 요청한 선수가 어디로 갔는지
            public void Note(int playerId, ContractOffer offer)
            {
                if (offer.TeamId == TeamId && SignedId < 0 && Order.Contains(playerId))
                {
                    SignedId = playerId;
                    SignedFirstYear = offer.FirstYear;
                    SignedYears = offer.Years;
                }
                if (playerId == TargetId && offer.TeamId != TeamId)
                {
                    RivalTeamId = offer.TeamId;
                    RivalFirstYear = offer.FirstYear;
                }
            }

            public FaRequestOutcome Outcome()
            {
                FaRequestState state = SignedId >= 0
                    ? (SignedId == TargetId || Kind == FaRequestKind.Condition ? FaRequestState.Success : FaRequestState.Similar)
                    : TargetShort ? FaRequestState.Budget : FaRequestState.OtherTeam;
                return new FaRequestOutcome
                {
                    State = state, TargetId = TargetId, SignedId = SignedId, SignedFirstYear = SignedFirstYear, SignedYears = SignedYears,
                    RivalTeamId = RivalTeamId, RivalFirstYear = RivalFirstYear, Budget = Budget, SalaryCut = SalaryCut, RingChase = RingChase,
                };
            }
        }
    }
}
