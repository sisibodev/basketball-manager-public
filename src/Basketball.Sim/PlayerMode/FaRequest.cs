using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.PlayerMode
{
    public enum FaRequestKind
    {
        Player,      // 선수 지명: FA 예정 선수 한 명
        Condition,   // 조건 요청: 포지션(또는 상관없음) + 유형 또는 능력치
    }

    // 육성 모드 FA 영입 요청 (규칙 판 37, 2026-11-17 사용자 설계). 세이브에 남으므로 이름을 바꾸지 않는다
    public sealed class FaRequest
    {
        public FaRequestKind Kind { get; set; }
        public int TargetId { get; set; } = -1;          // 선수 지명: 그 선수
        public Position? Position { get; set; }          // 조건 요청: null = 상관없음
        public int Archetype { get; set; } = -1;         // 조건 요청 유형 (FaRequests.ArchetypeNames 순서), -1 = 능력치로
        public RatingId? Rating { get; set; }            // 조건 요청 능력치 (유형 대신)
        public int SalaryCutPct { get; set; }            // 규칙 판 39: 영입을 위해 다음 시즌 내 연봉을 깎는 비율 (0 · 10 · 20 · 30). 영입 실패면 돌려받는다

        public static FaRequest Pick(int playerId) => new FaRequest { Kind = FaRequestKind.Player, TargetId = playerId };

        public static FaRequest ByType(Position? position, int archetype)
        {
            if (archetype < 0 || archetype >= FaRequests.ArchetypeNames.Count) throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "unknown type");
            return new FaRequest { Kind = FaRequestKind.Condition, Position = position, Archetype = archetype };
        }

        public static FaRequest ByRating(Position? position, RatingId rating) =>
            new FaRequest { Kind = FaRequestKind.Condition, Position = position, Rating = rating };
    }

    public enum FaRequestState
    {
        Success,     // 요청한 선수(조건 요청은 맞는 선수)가 우리 팀에 왔다
        Similar,     // 놓쳤지만 같은 포지션 · 같은 유형의 비슷한 선수를 데려왔다
        Budget,      // 실패: 예산이 모자랐다
        OtherTeam,   // 실패: 선수가 다른 팀을 골랐다
    }

    // 요청 결과 (오프시즌이 끝날 때 정해진다)
    public sealed class FaRequestOutcome
    {
        public FaRequestState State { get; set; }
        public int TargetId { get; set; } = -1;          // 요청한 선수 (조건 요청은 시장이 열릴 때 가장 높은 종합의 맞는 선수)
        public int SignedId { get; set; } = -1;          // 우리 팀이 데려온 선수 (실패면 -1)
        public long SignedFirstYear { get; set; }
        public int SignedYears { get; set; }
        public int RivalTeamId { get; set; } = -1;       // 요청한 선수가 간 팀 (남았거나 우리 팀이면 -1)
        public long RivalFirstYear { get; set; }
        public long Budget { get; set; }                 // 시장이 열릴 때 구단이 쓸 수 있던 돈
        public long SalaryCut { get; set; }              // 판 39: 깎은 다음 시즌 내 연봉 (없으면 0)
        public bool CutReturned { get; set; }            // 판 39: 영입에 실패해 깎은 연봉을 돌려받았다
        public bool RingChase { get; set; }              // 판 39: 우승 도전 할인이 걸렸다 (윈나우 팀 + 내 선수 리그 상위권)
    }

    // 중심 선수 · FA 예정 선수 · 조건 맞추기
    public static class FaRequests
    {
        // 중심 점수 가산 (0.1점): 감독 방향마다 함께한 시즌당 · 상한
        public const int WinNowPerSeasonTenths = 15, WinNowCapTenths = 60;
        public const int BalancedPerSeasonTenths = 10, BalancedCapTenths = 40;
        public const int PremiumBp = 11_000;             // 요청 선수에게는 요구 연봉의 110%까지 먼저 낸다 (예산 안에서)
        public const int RatingCandidates = 5;           // 능력치 조건: 그 능력치 상위 5명까지만 맞는 선수로 본다
        public static IReadOnlyList<int> SalaryCuts { get; } = new[] { 0, 10, 20, 30 };   // 판 39: 내 연봉 양보 비율
        public const int RingChaseAge = 30;              // 판 39 우승 도전 할인: 이 나이 이상 요청 선수
        public const int RingChasePct = 65;              // 요구 연봉의 65%까지 받아들인다 (우리 제안은 그만큼 더 쳐준다)
        public const int RingChaseTopPlayers = 10;       // 내 선수가 리그 종합 상위 10명 안

        public static IReadOnlyList<string> ArchetypeNames { get; } = new[] { "슈터", "돌파", "포스트", "플레이메이커", "수비형" };
        public static IReadOnlyList<string> ArchetypeHints { get; } = new[] { "3점 · 중거리", "드리블 · 골밑 마무리", "포스트업 · 힘", "패스 · 시야", "외곽 · 골밑 수비" };

        // 조건 요청에 고를 수 있는 능력치
        public static IReadOnlyList<RatingId> RequestRatings { get; } =
            new[] { RatingId.Three, RatingId.Pass, RatingId.DefReb, RatingId.Inside, RatingId.PerimeterD, RatingId.InsideD };

        public static (int perSeason, int cap) TenureWeight(TeamDirection direction) => direction switch
        {
            TeamDirection.WinNow => (WinNowPerSeasonTenths, WinNowCapTenths),
            TeamDirection.Rebuild => (0, 0),
            _ => (BalancedPerSeasonTenths, BalancedCapTenths),
        };

        // 이 팀에서 뛴 시즌 (방금 끝난 시즌 포함)
        public static int SeasonsWith(League league, int playerId) => league.Contracts.SeasonsWithTeam(playerId) + 1;

        // 중심 점수 (0.1점) = 화면 종합 × 10 + 함께한 시즌 가산 (상한)
        public static int CoreScoreTenths(League league, int teamId, Player p)
        {
            (int per, int cap) = TenureWeight(league.DirectionOf(teamId) ?? TeamDirection.Balanced);
            return p.DisplayOvr * 10 + Math.Min(cap, per * SeasonsWith(league, p.Id));
        }

        public static int TenureBonusTenths(League league, int teamId, Player p) => CoreScoreTenths(league, teamId, p) - p.DisplayOvr * 10;

        // 팀 선수를 중심 점수 순으로 (같으면 종합, Id 순)
        public static List<(Player player, int scoreTenths)> CoreRanking(League league, Team team) =>
            team.Roster.Select(p => (p, CoreScoreTenths(league, team.Id, p)))
                .OrderByDescending(x => x.Item2).ThenByDescending(x => x.p.DisplayOvr).ThenBy(x => x.p.Id).ToList();

        // 내 선수가 그 팀의 중심 선수(중심 점수 1위)인가
        public static bool IsCore(League league, int myId)
        {
            Team? team = league.TeamOf(myId);
            if (team == null) return false;
            List<(Player player, int scoreTenths)> ranking = CoreRanking(league, team);
            return ranking.Count > 0 && ranking[0].player.Id == myId;
        }

        // 유형: 알아보는 능력치 평균이 가장 높은 유형 (같으면 앞 유형)
        public static int ArchetypeOf(Player p)
        {
            int best = 0, bestSum = int.MinValue;
            for (int i = 0; i < TeamFit.Archetypes.Length; i++)
            {
                RatingId[] marks = TeamFit.Archetypes[i].marks;
                int sum = marks.Sum(id => p.Ratings[id]) * 100 / marks.Length;
                if (sum > bestSum)
                {
                    best = i;
                    bestSum = sum;
                }
            }
            return best;
        }

        // FA 예정 선수: 이번 시즌으로 계약이 끝나는 다른 팀 선수 + 지금 FA (내 팀 · 내 선수 빼고). 종합 순
        public static List<Player> ExpectedFreeAgents(League league, int myTeamId, int myId)
        {
            var list = new List<Player>();
            foreach (Team t in league.Teams)
            {
                if (t.Id == myTeamId) continue;
                list.AddRange(t.Roster.Where(p => p.Id != myId && (league.Contracts.Of(p.Id)?.YearsRemaining ?? 0) <= 1));
            }
            list.AddRange(league.FreeAgents.Where(p => p.Id != myId));
            return list.OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
        }

        // 예상 몸값 (첫해): FA 요구 연봉
        public static long ExpectedAsking(League league, Player p) => FreeAgentPricing.Asking(p, league.Rules!);

        // 구단이 쓸 수 있는 돈: AI FA 예산(감독 방향별 한도) − 지금 연봉 총액
        public static long Budget(League league, Team team) =>
            Math.Max(0, FreeAgencyMarket.SpendLimit(league, team) - Finance.CapMath.TeamSalary(league.Contracts, team));

        // 규칙 판 38: 요청한 선수에게 낼 수 있는 가장 큰 첫해 연봉과 그 방식 (감독 예산 한도는 보지 않고 리그 규정만).
        // 캡 여유 · 비납세 MLE(1차 에이프런 아래) · 납세 MLE(2차 에이프런 아래) 중 큰 것, 모두 안 되면 최저 연봉만
        // payrollCut (판 39): 내 연봉 양보로 줄어들 팀 연봉 (미리 보기용)
        public static (long amount, string how) OfferRoom(League league, Team team, long payrollCut = 0)
        {
            Finance.LeagueRules r = league.Rules!;
            long payroll = Finance.CapMath.TeamSalary(league.Contracts, team) - Math.Max(0, payrollCut);
            long best = 0;
            string how = "최저 연봉만";
            void Try(long amount, string label)
            {
                if (amount > best)
                {
                    best = amount;
                    how = label;
                }
            }
            Try(r.SalaryCap - payroll, "캡 여유");
            if (payroll + r.NonTaxpayerMle <= r.FirstApron) Try(r.NonTaxpayerMle, "비납세 MLE · 4년까지");
            if (payroll + r.TaxpayerMle <= r.SecondApron) Try(r.TaxpayerMle, "납세 MLE · 2년까지");
            return (best, how);
        }

        // 판 39 우승 도전 할인: 윈나우 팀이고 내 선수가 리그 종합 상위 10명 안
        public static bool RingChaseTeam(League league, int teamId, int myId)
        {
            if (league.DirectionOf(teamId) != TeamDirection.WinNow) return false;
            Player? me = league.FindPlayer(myId);
            if (me == null) return false;
            int better = league.Teams.SelectMany(t => t.Roster).Count(p => p.Id != myId && p.DisplayOvr > me.DisplayOvr);
            return better < RingChaseTopPlayers;
        }

        // 조건에 맞는 선수 (유형은 종합 순, 능력치는 그 능력치 순 상위 몇 명)
        public static List<Player> Matching(IEnumerable<Player> pool, FaRequest request)
        {
            IEnumerable<Player> inPosition = pool.Where(p => !request.Position.HasValue || p.Primary == request.Position.Value);
            if (request.Rating is RatingId rating)
            {
                return inPosition.OrderByDescending(p => p.Ratings[rating]).ThenByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).Take(RatingCandidates).ToList();
            }
            return inPosition.Where(p => ArchetypeOf(p) == request.Archetype).OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
        }

        // 지명한 선수를 놓쳤을 때 넘어갈 비슷한 선수: 같은 포지션 · 같은 유형, 없으면 같은 포지션. 종합 순
        public static List<Player> Similar(IEnumerable<Player> pool, Player target)
        {
            List<Player> samePos = pool.Where(p => p.Id != target.Id && p.Primary == target.Primary).ToList();
            int type = ArchetypeOf(target);
            List<Player> sameType = samePos.Where(p => ArchetypeOf(p) == type).ToList();
            return (sameType.Count > 0 ? sameType : samePos).OrderByDescending(p => p.DisplayOvr).ThenBy(p => p.Id).ToList();
        }
    }
}
