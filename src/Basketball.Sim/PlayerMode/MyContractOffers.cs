using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.PlayerMode
{
    // 오퍼한 팀에서 내 선수가 맡을 역할 (그 팀 로스터에서 내 OVR 순위)
    public enum MyRole
    {
        Ace,       // 1위: 주전 · 1옵션
        Starter,   // 5위 안
        SixthMan,  // 7위 안
        Bench,
    }

    public sealed class MyContractOffer
    {
        public MyContractOffer(int teamId, bool own, long firstYear, int years, int raiseBp, MyRole role, bool contender, bool supermax = false)
        {
            Supermax = supermax;
            TeamId = teamId;
            Own = own;
            FirstYear = firstYear;
            Years = years;
            RaiseBp = raiseBp;
            Role = role;
            Contender = contender;
        }

        public int TeamId { get; }
        public bool Own { get; }          // 소속팀 재계약
        public long FirstYear { get; }
        public int Years { get; }
        public int RaiseBp { get; }        // 해마다 오르는 비율 (소속팀은 버드권 인상률)
        public MyRole Role { get; }
        public bool Contender { get; }     // 우승 도전 팀 (승률 .600 이상)
        public bool Supermax { get; }      // 슈퍼맥스 대상 소속팀 재계약 (상한이 캡의 35%)

        public Contract ToContract() => Contract.WithRaises(FirstYear, Years, RaiseBp, ContractKind.Standard);
        public long Total => ToContract().Salaries.Sum();
    }

    // 육성 모드 계약: 계약이 끝나는 시즌의 오프시즌에 소속팀 재계약 + 다른 팀 오퍼(최대 4개)를 만든다.
    // 금액 = OVR 시장 가치 × 성적·수상 보정 × 팀 형편 (소속팀은 +5%). 같은 시즌·seed면 늘 같은 오퍼다
    public static class MyContractOffers
    {
        public const int OtherTeams = 4;
        public const int OwnBonusPct = 5;
        public const int ContenderPermille = 600;   // 이 승률 이상이면 우승 도전 팀: 10% 덜 준다
        public const int RebuildPermille = 400;     // 이 승률 미만이면 리빌딩 팀: 10% 더 준다
        public const int ContenderPct = 90;
        public const int RebuildPct = 110;
        public const int MvpBonusPct = 15;
        public const int AwardBonusPct = 5;
        private const int NeedJitter = 5;           // 같은 필요도면 해마다 다른 팀이 오도록 섞는다

        // 활약 점수 리그 상위 %: 5% 안 +20%, 15% 안 +10%, 30% 안 +5%
        private static readonly (int topPct, int bonusPct)[] ImpactTiers = { (5, 20), (15, 10), (30, 5) };

        // 내 계약이 이번 시즌으로 끝나는가 (오프시즌에 FA가 된다)
        public static bool Expiring(Season season, int myId)
        {
            Contract? c = season.League.Contracts.Of(myId);
            return c != null && c.YearsRemaining <= 1 && season.League.TeamOf(myId) != null;
        }

        // supermax: 내 선수가 슈퍼맥스 대상 (Supermax.Eligible). 소속팀 재계약에만 높은 상한을 쓴다
        public static List<MyContractOffer> For(Season season, int myId, ulong seed, Func<Player, bool>? isRookie = null, bool supermax = false)
        {
            League league = season.League;
            if (league.Rules == null) throw new InvalidOperationException("contracts need league rules");
            Player me = league.FindPlayer(myId) ?? throw new ArgumentException($"player {myId} is not in the league", nameof(myId));
            Team? own = league.TeamOf(myId);
            long market = MarketValue(season, me, isRookie);

            var offers = new List<MyContractOffer>();
            if (own != null) offers.Add(Make(season, me, own, market, true, OwnYears(me.Age), supermax));
            var rng = new Rng(seed);
            var others = league.Teams.Where(t => t.Id != own?.Id)
                .Select(t => (team: t, need: Need(t, me) + rng.NextInt(NeedJitter)))
                .ToList()
                .OrderByDescending(x => x.need).ThenBy(x => x.team.Id)
                .Take(OtherTeams)
                .ToList();
            foreach ((Team team, int _) in others) offers.Add(Make(season, me, team, market, false, OtherYears(me.Age, rng)));
            return offers;
        }

        // OVR 시장 가치 × (성적 보정 + 수상 보정)
        public static long MarketValue(Season season, Player me, Func<Player, bool>? isRookie = null)
        {
            long fair = SalaryScale.FairSalary(me, season.League.Rules!);
            int pct = 100 + ImpactBonusPct(season, me.Id) + AwardBonusPctOf(season, me.Id, isRookie);
            return Bp.Apply(fair, pct * 100);
        }

        private static int ImpactBonusPct(Season season, int myId)
        {
            var eligible = season.RegularSeasonStats.All
                .Where(l => l.Games > 0 && l.Games * 2 >= Math.Max(1, season.Standings.Of(l.TeamId).Games))
                .OrderByDescending(SeasonAwards.Impact).ThenBy(l => l.Player.Id)
                .ToList();
            int index = eligible.FindIndex(l => l.Player.Id == myId);
            if (index < 0) return 0;
            int topPct = (index + 1) * 100 / eligible.Count;
            foreach ((int tier, int bonus) in ImpactTiers)
            {
                if (topPct <= tier) return bonus;
            }
            return 0;
        }

        private static int AwardBonusPctOf(Season season, int myId, Func<Player, bool>? isRookie)
        {
            if (season.Phase < SeasonPhase.Playoffs) return 0;
            var won = SeasonAwards.Regular(season, isRookie).Where(a => a.Winner?.Player.Id == myId).Select(a => a.Kind).ToList();
            return won.Contains(AwardKind.Mvp) ? MvpBonusPct : won.Count > 0 ? AwardBonusPct : 0;
        }

        private static MyContractOffer Make(Season season, Player me, Team team, long market, bool own, int years, bool supermax = false)
        {
            LeagueRules r = season.League.Rules!;
            bool designated = own && supermax;
            int permille = season.Standings.Of(team.Id).WinPctPermille;
            int pct = permille >= ContenderPermille ? ContenderPct : permille < RebuildPermille ? RebuildPct : 100;
            if (own) pct += OwnBonusPct;
            long salary = Bp.Apply(market, pct * 100);
            salary = Math.Min(CapMath.MaxSalary(r, me.YearsPro, designated), Math.Max(CapMath.MinSalary(r, me.YearsPro), salary));
            salary = (salary + 500) / 1000 * 1000;
            int raise = own ? r.MaxRaiseBirdBp : r.MaxRaiseOtherBp;
            // 슈퍼맥스 표시는 상한을 실제로 올릴 때만: 프로 10년 차 이상은 어느 팀이든 상한이 이미 캡의 35%라 다른 팀과 같다 (NBA 규칙)
            bool lifts = designated && CapMath.MaxSalary(r, me.YearsPro, true) > CapMath.MaxSalary(r, me.YearsPro);
            return new MyContractOffer(team.Id, own, salary, years, raise, RoleIn(team, me), permille >= ContenderPermille, lifts);
        }

        // 그 팀에서 내 순위: 나보다 OVR이 높은 선수 수
        public static MyRole RoleIn(Team team, Player me)
        {
            int better = team.Roster.Count(p => p.Id != me.Id && p.Ovr > me.Ovr);
            return better == 0 ? MyRole.Ace : better < 5 ? MyRole.Starter : better < 7 ? MyRole.SixthMan : MyRole.Bench;
        }

        // 내 포지션 주전보다 내가 얼마나 나은가 (클수록 나를 원한다)
        private static int Need(Team team, Player me)
        {
            int best = team.Roster.Where(p => p.Primary == me.Primary).Select(p => p.Ovr).DefaultIfEmpty(0).Max();
            return me.Ovr - best;
        }

        private static int OwnYears(int age) => age <= 26 ? 4 : age <= 29 ? 3 : 2;

        private static int OtherYears(int age, Rng rng) =>
            age <= 26 ? rng.NextInclusive(3, 4) : age <= 29 ? rng.NextInclusive(2, 3) : rng.NextInclusive(1, 2);

        // ── 수입: 시즌이 끝나면 그 시즌 연봉 + 보너스 (MVP $5M, 다른 상 $2M, 플레이오프 MVP $3M, 우승 $3M) ──

        public const long MvpBonus = 5_000_000;
        public const long AwardBonus = 2_000_000;
        public const long PlayoffMvpBonus = 3_000_000;
        public const long ChampionBonus = 3_000_000;

        public static (long salary, long bonus) SeasonIncome(Season season, int myId, Func<Player, bool>? isRookie = null)
        {
            long salary = season.League.Contracts.Of(myId)?.CurrentSalary ?? 0;
            long bonus = 0;
            if (season.Phase >= SeasonPhase.Playoffs)
            {
                foreach (SeasonAward a in SeasonAwards.Regular(season, isRookie).Where(a => a.Winner?.Player.Id == myId))
                {
                    bonus += a.Kind == AwardKind.Mvp ? MvpBonus : AwardBonus;
                }
            }
            if (SeasonAwards.PlayoffMvp(season)?.Winner?.Player.Id == myId) bonus += PlayoffMvpBonus;
            if (season.ChampionId is int champ && season.League.TeamOf(myId)?.Id == champ) bonus += ChampionBonus;
            return (salary, bonus);
        }
    }
}
