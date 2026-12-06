using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Offseasons
{
    public sealed class ContractOffer
    {
        internal ContractOffer(int teamId, int playerId, long firstYear, int years)
        {
            TeamId = teamId;
            PlayerId = playerId;
            FirstYear = firstYear;
            Years = years;
        }

        public int TeamId { get; }
        public int PlayerId { get; }
        public long FirstYear { get; }
        public int Years { get; }
    }

    // FA 시장. 라운드마다 팀들이 제안하고, 각 선수는 받아들일 만한 제안 중 가장 좋은 것을 고른다.
    // 선수의 최저 수용 연봉은 라운드마다 내려가고 마지막 라운드에는 최소 연봉 이상이면 받아들인다
    public sealed partial class FreeAgencyMarket
    {
        private const int AiMaxOffersPerRound = 2;
        private const long ContenderTaxBuffer = 5_000_000;
        private const int BenchmarkRank = 10;          // AI는 로스터 10번째 선수보다 나은 선수만 노린다 (인원이 모자라면 예외)
        private const int VeteranSecurityAge = 29;
        private const int YearsBonusBp = 300;           // 29세 이상은 계약 1년 늘 때마다 3% 더 쳐준다
        private const int ContenderBonusBp = 500;

        private readonly League _league;
        private readonly LeagueRules _r;
        private readonly int _humanTeamId;
        private readonly List<FreeAgentInfo> _agents;
        private readonly Dictionary<int, TeamExceptionUse> _used = new Dictionary<int, TeamExceptionUse>();
        private readonly List<ContractOffer> _offers = new List<ContractOffer>();

        private readonly List<Seasons.LeagueNewsItem> _moves;   // 계약 소식 (Day = 계약한 라운드)

        private readonly bool _teamFit;      // 판 24: 선수 가치에 팀 적합도를 곱한다
        private readonly int _myPlayerId;    // 팀 스타로 보지 않을 육성 모드 내 선수
        private TeamFitContext? _fit;        // 이번 라운드의 적합도 (리그 평균은 라운드마다 다시 구한다)

        internal FreeAgencyMarket(League league, IEnumerable<FreeAgentInfo> agents, int humanTeamId, List<Seasons.LeagueNewsItem>? moves = null,
            bool teamFit = false, int myPlayerId = -1)
        {
            _teamFit = teamFit;
            _myPlayerId = myPlayerId;
            _moves = moves ?? new List<Seasons.LeagueNewsItem>();
            _league = league;
            _r = league.Rules!;
            _humanTeamId = humanTeamId;
            _agents = agents.OrderByDescending(a => a.Asking).ThenBy(a => a.Player.Id).ToList();
            foreach (Team t in league.Teams) _used[t.Id] = new TeamExceptionUse();
        }

        // 남은 FA (스냅샷: 순회 중에 웨이브·계약이 일어나도 안전)
        public IReadOnlyList<FreeAgentInfo> Agents => _agents.ToArray();
        public int Round { get; private set; }
        public int TotalRounds => _r.FreeAgencyRounds;
        public bool IsOver => Round >= TotalRounds || _agents.Count == 0;
        public bool IsFinalRound => Round == TotalRounds - 1;

        public TeamExceptionUse ExceptionsOf(int teamId) => _used[teamId];

        public FreeAgentInfo? Find(int playerId) => _agents.Find(a => a.Player.Id == playerId);

        public IReadOnlyList<ContractOffer> OffersBy(int teamId) => _offers.Where(o => o.TeamId == teamId).ToList();

        // 이번 라운드에 선수가 받아들이는 최저 첫해 연봉
        public long Reservation(FreeAgentInfo a)
        {
            long min = CapMath.MinSalary(_r, a.Player.YearsPro);
            if (IsFinalRound) return min;
            int pct = Math.Max(_r.MinAskingBp, Bp.Scale - _r.AskingDecayBp * Round);
            return Math.Max(min, Contract.RoundToThousand(Bp.Apply(a.Asking, pct)));
        }

        // 제안 (같은 선수에게 다시 내면 덮어쓴다). 규정 위반이면 이유와 함께 거절
        public SigningCheck Offer(int teamId, int playerId, long firstYear, int years)
        {
            if (IsOver) return new SigningCheck(null, "free agency is over");
            FreeAgentInfo? agent = Find(playerId);
            if (agent == null) return new SigningCheck(null, $"player {playerId} is not a free agent");

            Team team = _league.Teams[teamId];
            int pending = _offers.Count(o => o.TeamId == teamId && o.PlayerId != playerId);
            SigningCheck check = SigningRules.Check(_league, team, agent, firstYear, years, _used[teamId], _r.OffseasonMaxRoster - pending);
            if (!check.Ok) return check;

            _offers.RemoveAll(o => o.TeamId == teamId && o.PlayerId == playerId);
            _offers.Add(new ContractOffer(teamId, playerId, firstYear, years));
            return check;
        }

        public void Withdraw(int teamId, int playerId) => _offers.RemoveAll(o => o.TeamId == teamId && o.PlayerId == playerId);

        internal void AddAgent(FreeAgentInfo agent) => _agents.Add(agent);

        // AI 팀들의 이번 라운드 제안
        internal void MakeAiOffers(Rng rng)
        {
            var order = _league.Teams.Where(t => t.Id != _humanTeamId).Select(t => t.Id).ToList();
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            _fit = _teamFit ? TeamFit.For(_league, _myPlayerId) : null;
            foreach (int teamId in order) AiOffersFor(_league.Teams[teamId]);
        }

        private void AiOffersFor(Team team)
        {
            int slots = _r.MaxRoster - team.Roster.Count;
            if (slots <= 0) return;

            TeamOutlook outlook = TradeValue.OutlookOf(_league, team);
            long payroll = CapMath.TeamSalary(_league.Contracts, team);
            long limit = SpendLimit(_league, team);
            long benchmark = Benchmark(team, outlook);
            bool needBodies = team.Roster.Count < _r.MinRoster;

            int made = 0;
            if (_request != null && _request.TeamId == team.Id && RequestOffer(team, ref payroll, limit)) made++;   // 판 37: 내 선수의 영입 요청 먼저
            foreach (var (agent, value, price, years) in Candidates(team, outlook))
            {
                if (made >= Math.Min(AiMaxOffersPerRound, slots)) break;
                if (!needBodies && value <= benchmark) continue;

                SigningCheck check = SigningRules.Check(_league, team, agent, price, years, _used[team.Id], _r.MaxRoster - made);
                if (!check.Ok) continue;
                bool affordable = payroll + price <= limit
                    || check.Method == SigningMethod.Minimum
                    || (check.Method == SigningMethod.BirdRights && payroll + price <= _r.SecondApron);
                if (!affordable) continue;

                _offers.Add(new ContractOffer(team.Id, agent.Player.Id, price, years));
                payroll += price; // 같은 라운드의 두 제안이 모두 받아들여져도 예산을 넘지 않게
                made++;
            }
        }

        // AI 팀의 FA 예산 한도 (연봉 총액이 이만큼까지): 균형 팀(판 23)은 캡과 사치세선 가운데, 우승 경쟁은 사치세선 + 여유, 그 밖에는 캡
        internal static long SpendLimit(League league, Team team)
        {
            LeagueRules r = league.Rules!;
            long payroll = CapMath.TeamSalary(league.Contracts, team);
            if (league.DirectionOf(team.Id) == TeamDirection.Balanced) return Math.Max(payroll, (r.SalaryCap + r.TaxLine) / 2);
            return TradeValue.OutlookOf(league, team) == TeamOutlook.Contending ? r.TaxLine + ContenderTaxBuffer : Math.Max(payroll, r.SalaryCap);
        }

        private IEnumerable<(FreeAgentInfo agent, long value, long price, int years)> Candidates(Team team, TeamOutlook outlook)
        {
            var list = new List<(FreeAgentInfo, long, long, int)>();
            foreach (FreeAgentInfo a in _agents)
            {
                if (_offers.Exists(o => o.TeamId == team.Id && o.PlayerId == a.Player.Id)) continue;
                long price = Reservation(a);
                int maxYears = a.BirdTeamId == team.Id ? _r.MaxYearsBird : _r.MaxYearsOther;
                int years = Math.Min(a.AskingYears, maxYears);
                var hypothetical = Contract.WithRaises(price, years, _r.MaxRaiseOtherBp, ContractKind.Standard);
                long value = TradeValue.PlayerValue(a.Player, hypothetical, _r, outlook);
                list.Add((a, Fit(team, a.Player, value), price, years));
            }
            return list.OrderByDescending(x => x.Item2).ThenBy(x => x.Item1.Player.Id);
        }

        private long Fit(Team team, Player p, long value) => _fit?.Apply(team, p, value) ?? value;

        private long Benchmark(Team team, TeamOutlook outlook)
        {
            var values = team.Roster
                .Select(p => Fit(team, p, TradeValue.PlayerValue(p, _league.Contracts.Of(p.Id)!, _r, outlook)))
                .OrderByDescending(v => v)
                .ToList();
            return values.Count >= BenchmarkRank ? values[BenchmarkRank - 1] : 0;
        }

        // 선수들이 결정하고 계약을 맺는다. 결과 소식을 news에 남긴다
        internal void ResolveRound(List<string> news)
        {
            var contending = _league.Teams.ToDictionary(t => t.Id, t => TradeValue.OutlookOf(_league, t) == TeamOutlook.Contending);
            foreach (FreeAgentInfo agent in _agents.ToList())
            {
                var offers = _offers.Where(o => o.PlayerId == agent.Player.Id).ToList();
                if (offers.Count == 0) continue;

                long reservation = Reservation(agent);
                ContractOffer? best = null;
                SigningMethod bestMethod = default;
                long bestScore = long.MinValue;
                foreach (ContractOffer o in offers.OrderBy(o => o.TeamId))
                {
                    int ring = RingChasePctFor(agent, o.TeamId);   // 판 39 우승 도전 할인 (요청한 팀의 제안만, 아니면 100)
                    if (o.FirstYear < (ring < 100 ? RequestReservation(agent, o.TeamId) : reservation)) continue;
                    SigningCheck check = SigningRules.Check(_league, _league.Teams[o.TeamId], agent, o.FirstYear, o.Years,
                        _used[o.TeamId], _r.OffseasonMaxRoster);
                    if (!check.Ok) continue;
                    long score = Score(agent, o, contending[o.TeamId]);
                    if (ring < 100) score = score * 100 / ring;   // 우승을 노려 그만큼 더 쳐준다
                    if (score > bestScore)
                    {
                        best = o;
                        bestMethod = check.Method!.Value;
                        bestScore = score;
                    }
                }

                if (best != null) Sign(agent, best, bestMethod, news);
                else ReportRejections(agent, offers, reservation, news);
            }
            _offers.Clear();
            Round++;
        }

        // 선수가 제안을 얼마나 쳐주는지 (연봉에 기간·우승 경쟁·원소속 팀 가산)
        internal static long Score(FreeAgentInfo a, ContractOffer o, bool contending)
        {
            int yearsBonus = a.Player.Age >= VeteranSecurityAge ? YearsBonusBp * (o.Years - 1) : 0;
            // 원소속 팀: 사기가 보통(50)이면 +5%, 높을수록 더, 25 미만이면 오히려 감점
            int teamBonus = (contending ? ContenderBonusBp : 0) + (o.TeamId == a.PreviousTeamId ? Seasons.Morale.LoyaltyBonusBp(a.Morale) : 0);
            long score = Bp.Apply(o.FirstYear, Bp.Scale + yearsBonus);
            return Bp.Apply(score, Bp.Scale + teamBonus);
        }

        private void Sign(FreeAgentInfo agent, ContractOffer offer, SigningMethod method, List<string> news)
        {
            Team team = _league.Teams[offer.TeamId];
            Contract contract = Contract.WithRaises(offer.FirstYear, offer.Years, SigningRules.RaiseBp(method, _r), ContractKind.Standard);
            int tenure = method == SigningMethod.BirdRights ? agent.PreviousTenure : 0;

            _league.RemoveFreeAgent(agent.Player.Id);
            team.Add(agent.Player);
            _league.Contracts.Set(agent.Player.Id, contract, tenure);
            SigningRules.MarkUsed(_used[team.Id], method);
            _agents.Remove(agent);
            _moves.Add(Seasons.LeagueNews.Signing(team, agent.Player, agent.PreviousTeamId, offer.Years, offer.FirstYear, Round));
            _request?.Note(agent.Player.Id, offer);   // 판 37: 영입 요청 결과

            string verb = offer.TeamId == agent.PreviousTeamId ? "re-signed" : "signed";
            news.Add($"FA: {team.Identity.Abbr} {verb} {agent.Player.Name} ({agent.Player.PositionLabel}, OVR {agent.Player.DisplayOvr}) " +
                     $"{offer.Years}y / {ContractRollover.Money(offer.FirstYear)} first year [{method}]");
        }

        private void ReportRejections(FreeAgentInfo agent, List<ContractOffer> offers, long reservation, List<string> news)
        {
            foreach (ContractOffer o in offers.Where(o => o.TeamId == _humanTeamId))
            {
                string why = o.FirstYear < reservation
                    ? $"wants at least {ContractRollover.Money(reservation)} this round"
                    : "the offer no longer fits your cap or roster";
                news.Add($"FA: {agent.Player.Name} declined your offer of {ContractRollover.Money(o.FirstYear)} ({why})");
            }
        }
    }
}
