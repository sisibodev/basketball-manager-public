using System;
using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;

namespace Basketball.Unity.PlayerMode
{
    // 규칙 판 37 FA 영입 요청 (감독 면담, 2026-11-17 사용자 설계 · 확정 시안 페이즈 57 A안).
    // 시즌이 끝나 오프시즌을 돌리기 전, 내 선수가 팀에 남고(계약 중이거나 소속팀 재계약을 골랐다) 그 팀의 중심 선수면
    // 감독 면담에서 선수 한 명 또는 조건을 요청한다. 오프시즌마다 한 번, 결과는 FA 시장 화면의 "우리 팀" 칸에 나온다
    public sealed partial class PlayerCareerSession
    {
        // 면담이 열리나 (choice: 계약이 끝나는 시즌이면 고른 오퍼. 다른 팀으로 가면 열리지 않는다)
        public bool FaMeetingOpen(MyContractOffer choice) =>
            CanFinishSeason && Season.Options.UsesFaRequest && Team != null
            && (!ContractEnding || choice?.Own == true)
            && FaRequests.IsCore(League, MyId);

        // 이번 시즌 면담을 마쳤나 (요청 안 함도 마친 것)
        public bool FaMeetingDone => Data.FaMeetingYear == Year;

        // 이번 시즌 면담에서 정한 요청 (요청 안 함 · 면담 전이면 null)
        public FaRequest ThisSeasonFaRequest => FaMeetingDone ? Data.FaRequest : null;

        // 면담을 마친다 (request = null이면 요청 없이)
        public void FinishFaMeeting(FaRequest request)
        {
            if (!CanFinishSeason) throw new InvalidOperationException("the season is not over or the player already retired");
            if (request != null && request.Kind == FaRequestKind.Player && League.FindPlayer(request.TargetId) == null)
            {
                throw new ArgumentException($"player {request.TargetId} is not in the league", nameof(request));
            }
            Data.FaRequest = request;
            Data.FaMeetingYear = Year;
        }

        // 팀 선수 중심 점수 순 (0.1점)
        public List<(Player player, int scoreTenths)> CoreRanking() =>
            Team == null ? new List<(Player, int)>() : FaRequests.CoreRanking(League, Team);

        // FA 예정 선수 (다른 팀 계약 만료 + 지금 FA, 종합 순)
        public List<Player> ExpectedFreeAgents() => FaRequests.ExpectedFreeAgents(League, TeamId, MyId);

        // 구단이 쓸 수 있는 돈 (지금 연봉 기준). 규칙 판 38: 요청 선수에게는 예외 조항까지 (규정상 낼 수 있는 가장 큰 첫해 연봉)
        public long FaBudget => Team == null ? 0 : Season.Options.UsesFaRequestExceptions ? FaRequests.OfferRoom(League, Team).amount : FaRequests.Budget(League, Team);

        // 그 돈의 방식 ("납세 MLE · 2년까지" 등, 판 38 전에는 "감독 FA 예산")
        public string FaBudgetHow => Team == null ? "" : Season.Options.UsesFaRequestExceptions ? FaRequests.OfferRoom(League, Team).how : "감독 FA 예산";

        public long ExpectedAsking(Player p) => FaRequests.ExpectedAsking(League, p);

        // ── 규칙 판 39: 내 연봉 양보 · 우승 도전 할인 (2026-11-19 사용자) ──

        public bool FaBoostOn => Season.Options.UsesFaBoost;

        // 우승 도전 할인이 걸리나 (윈나우 팀 + 내 선수 리그 종합 상위 10명): 30세 이상 요청 선수는 요구 연봉의 65%까지 받는다
        public bool RingChase => FaBoostOn && Team != null && FaRequests.RingChaseTeam(League, TeamId, MyId);

        // 다음 시즌 내 연봉 (계약이 남았으면 다음 해 값, 아니면 지금 값으로 어림)
        public long NextSalaryEstimate
        {
            get
            {
                Basketball.Sim.Finance.Contract c = League.Contracts.Of(MyId);
                if (c == null || c.YearsRemaining == 0) return 0;
                return c.YearsRemaining > 1 ? c.Salaries[1] : c.Salaries[0];
            }
        }

        // 양보하는 금액: $1,000 단위 반올림, 최저 연봉 아래로는 깎지 않는다 (시뮬 Offseason.CutMySalary와 같게)
        public long SalaryCutAmount(int pct)
        {
            if (pct <= 0 || Me == null || League.Rules == null) return 0;
            long next = NextSalaryEstimate;
            long cut = (next * pct / 100 + 500) / 1000 * 1000;
            long min = Basketball.Sim.Finance.CapMath.MinSalary(League.Rules, Me.YearsPro + 1);   // 다음 시즌 연차의 최저 연봉 (오프시즌과 같게)
            return Math.Max(0, Math.Min(cut, next - min));
        }

        // 연봉 양보를 반영한 구단이 쓸 수 있는 돈 (판 38 전에는 감독 예산 그대로)
        public long FaBudgetWith(int cutPct) =>
            Team == null ? 0 : Season.Options.UsesFaRequestExceptions ? FaRequests.OfferRoom(League, Team, SalaryCutAmount(cutPct)).amount : FaRequests.Budget(League, Team);

        public string FaBudgetHowWith(int cutPct) =>
            Team == null ? "" : Season.Options.UsesFaRequestExceptions ? FaRequests.OfferRoom(League, Team, SalaryCutAmount(cutPct)).how : "감독 FA 예산";

        // 이 선수에게 우승 도전 할인이 걸리면 낼 값 (아니면 요구 연봉 그대로)
        public long RequestPrice(Player p)
        {
            long asking = ExpectedAsking(p);
            return RingChase && p.Age >= FaRequests.RingChaseAge ? asking * FaRequests.RingChasePct / 100 : asking;
        }

        private void KeepFaRequestResult(FaRequest request, FaRequestOutcome outcome)
        {
            Data.LastFaRequest = outcome == null ? null : request;
            Data.LastFaOutcome = outcome;
            Data.FaRequest = null;
        }
    }
}
