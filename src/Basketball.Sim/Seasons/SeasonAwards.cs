using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    public enum AwardKind
    {
        Mvp,
        DefensivePlayer,
        Rookie,
        SixthMan,
        MostImproved,
        PlayoffMvp,
        AllRookie,   // 올루키 팀 (시상식에만 낀다: Top = 자격을 채운 신인 전원 순위, 앞 5명 1군 · 다음 5명 2군)
    }

    // 투표 한 줄: 선수, 그 시즌 기록, 점수 (높을수록 위)
    public sealed class AwardVote
    {
        public AwardVote(Player player, PlayerSeasonLine line, int score, int impactGain)
        {
            Player = player;
            Line = line;
            Score = score;
            ImpactGain = impactGain;
        }

        public Player Player { get; }
        public PlayerSeasonLine Line { get; }
        public int Score { get; }
        public int ImpactGain { get; }   // 기량발전상: 지난 시즌 대비 활약 점수 상승 (×10)
    }

    public sealed class SeasonAward
    {
        public SeasonAward(AwardKind kind, IReadOnlyList<AwardVote> top)
        {
            Kind = kind;
            Top = top;
        }

        public AwardKind Kind { get; }
        public IReadOnlyList<AwardVote> Top { get; }   // 상위 Ballot명 (비었으면 수상자 없음)
        public AwardVote? Winner => Top.Count > 0 ? Top[0] : null;
    }

    // 시즌 시상 (정규 시즌이 끝나면 MVP·올해의 수비수·신인상·식스맨상·기량발전상, 우승이 정해지면 플레이오프 MVP).
    // 기록과 능력치만으로 정해 같은 시즌이면 늘 같은 결과다
    public static class SeasonAwards
    {
        public const int Ballot = 5;
        private const int MvpGamesPct = 65;     // MVP는 팀 경기의 65% 이상 뛰어야 한다
        private const int OtherGamesPct = 50;
        private const int RookieGamesPct = 40;
        public const int AllRookieTeamSize = 5;           // 올루키 1군 · 2군 각 5명 (포지션은 따지지 않는다)
        public const int FirstSeasonRookieMaxAge = 19;   // 지난 시즌 기록이 없는 리그 첫 시즌: 19세 이하를 신인으로 본다

        public static IReadOnlyList<AwardKind> RegularKinds { get; } = new[]
        {
            // 실제 NBA처럼 작은 상부터 발표하고 MVP는 마지막
            AwardKind.SixthMan, AwardKind.MostImproved, AwardKind.DefensivePlayer, AwardKind.Rookie, AwardKind.Mvp,
        };

        // 시상식 순서: 정규 시즌 다섯 상 + 신인상 바로 뒤 올루키 팀 (MVP는 마지막)
        public static IReadOnlyList<AwardKind> CeremonyKinds { get; } = new[]
        {
            AwardKind.SixthMan, AwardKind.MostImproved, AwardKind.DefensivePlayer, AwardKind.Rookie, AwardKind.AllRookie, AwardKind.Mvp,
        };

        public static string Name(AwardKind kind) => kind switch
        {
            AwardKind.AllRookie => "올루키 팀",
            AwardKind.Mvp => "MVP",
            AwardKind.DefensivePlayer => "올해의 수비수",
            AwardKind.Rookie => "신인상",
            AwardKind.SixthMan => "식스맨상",
            AwardKind.MostImproved => "기량발전상",
            _ => "플레이오프 MVP",
        };

        // 경기당 활약 점수 ×10: 득점 + 리바 1.2 + 어시 1.5 + 스틸·블록 2 − 턴오버
        public static int Impact(PlayerSeasonLine l) =>
            l.Games == 0 ? 0 : (l.Points * 10 + l.Reb * 12 + l.Ast * 15 + l.Stl * 20 + l.Blk * 20 - l.Tov * 10) / l.Games;

        // 정규 시즌 상 다섯 개. isRookie가 없으면 RookieTest(이 리그에서 처음 뛰는 시즌)로 신인을 가린다
        public static IReadOnlyList<SeasonAward> Regular(Season season, Func<Player, bool>? isRookie = null)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            Func<Player, bool> rookie = isRookie ?? RookieTest(season);
            return RegularKinds.Select(k => new SeasonAward(k, Vote(season, k, rookie, Ballot))).ToList();
        }

        // 시상식에 보여 줄 상: 정규 시즌 다섯 상 + 올루키 팀 (CeremonyKinds 순서). 계약 · 슈퍼맥스 · 명예의 전당은 Regular만 읽는다
        public static IReadOnlyList<SeasonAward> Ceremony(Season season, Func<Player, bool>? isRookie = null)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            Func<Player, bool> rookie = isRookie ?? RookieTest(season);
            var regular = Regular(season, rookie).ToDictionary(a => a.Kind);
            return CeremonyKinds.Select(k => k == AwardKind.AllRookie ? AllRookie(season, rookie) : regular[k]).ToList();
        }

        // 올루키 팀: 신인상과 같은 신인(isRookie · 팀 경기의 40% 이상) · 같은 점수(활약 점수) 순위 전원. 앞 5명이 1군, 다음 5명이 2군.
        // 기록에서 뽑기만 해 경기 결과에는 아무 영향이 없다
        public static SeasonAward AllRookie(Season season, Func<Player, bool>? isRookie = null)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            return new SeasonAward(AwardKind.AllRookie, Vote(season, AwardKind.Rookie, isRookie ?? RookieTest(season), int.MaxValue));
        }

        // 올루키 1군(team 1) · 2군(team 2) 다섯 명 (모자라면 있는 만큼)
        public static IReadOnlyList<AwardVote> AllRookieTeam(SeasonAward allRookie, int team)
        {
            if (allRookie == null) throw new ArgumentNullException(nameof(allRookie));
            if (team != 1 && team != 2) throw new ArgumentOutOfRangeException(nameof(team));
            return allRookie.Top.Skip((team - 1) * AllRookieTeamSize).Take(AllRookieTeamSize).ToList();
        }

        // 그 선수가 뽑힌 군 (1 · 2, 못 들었으면 0)
        public static int AllRookieTeamOf(SeasonAward allRookie, int playerId)
        {
            if (allRookie == null) throw new ArgumentNullException(nameof(allRookie));
            int rank = allRookie.Top.TakeWhile(v => v.Player.Id != playerId).Count();
            return rank >= allRookie.Top.Count || rank >= AllRookieTeamSize * 2 ? 0 : rank / AllRookieTeamSize + 1;
        }

        public static string AllRookieLabel(int team) => team == 1 ? "올루키 1군" : "올루키 2군";

        // 신인 = 실제 NBA처럼 이 리그에서 처음 뛰는 시즌인 선수: 지난 시즌 기록(SeasonHistory)에 한 경기라도 뛴 줄이 없다.
        // 나이·드래프트 연도와 상관없다 (지명되고 한 해 쉬었다 처음 뛰어도 신인). 지난 시즌 기록이 없는 리그 첫 시즌은
        // 판 40부터 실제 리그면 그해 드래프트 명단(이름)으로, 명단이 없으면(가상 리그 · 1990) 19세 이하로 어림한다
        public static Func<Player, bool> RookieTest(Season season)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            var league = season.League;
            var past = league.SeasonHistory.Where(s => s.Year < league.SeasonNumber && s.Players.Length > 0).ToList();
            if (past.Count == 0) return FirstSeasonRookieTest(season);
            var veterans = new HashSet<int>(past.SelectMany(s => s.Players).Where(l => l.Games > 0).Select(l => l.Id));
            return p => !veterans.Contains(p.Id);
        }

        private static Func<Player, bool> FirstSeasonRookieTest(Season season)
        {
            var draft = season.Options.UsesDraftRookies ? season.League.History?.DraftOf(season.League.StartYear) : null;
            if (draft == null || draft.Count == 0) return p => p.Age <= FirstSeasonRookieMaxAge;
            var names = new HashSet<string>(draft.Select(r => r.Name));
            return p => names.Contains(p.Name);
        }

        // 우승 팀 선수의 플레이오프 활약으로 뽑는다 (우승 팀이 아직 없으면 null)
        public static SeasonAward? PlayoffMvp(Season season)
        {
            if (season?.ChampionId is not int champion) return null;
            var top = season.PlayoffStats.All
                .Where(l => l.TeamId == champion && l.Games > 0)
                .Select(l => new AwardVote(Current(season, l), l, Impact(l) + l.Games * 10, 0))
                .OrderByDescending(v => v.Score).ThenBy(v => v.Player.Id)
                .Take(Ballot).ToList();
            return new SeasonAward(AwardKind.PlayoffMvp, top);
        }

        private static List<AwardVote> Vote(Season season, AwardKind kind, Func<Player, bool> isRookie, int take)
        {
            var votes = new List<AwardVote>();
            foreach (PlayerSeasonLine l in season.RegularSeasonStats.All)
            {
                if (l.Games == 0) continue;
                Player p = Current(season, l);
                int pct = GamesPct(season, l);
                int impact = Impact(l);
                int gain = season.PriorImpact.TryGetValue(p.Id, out int prior) ? impact - prior : 0;
                int? score = kind switch
                {
                    AwardKind.Mvp when pct >= MvpGamesPct => impact + (season.Standings.Of(l.TeamId).WinPctPermille - 500) / 6,
                    AwardKind.DefensivePlayer when pct >= OtherGamesPct =>
                        (l.Stl * 30 + l.Blk * 30 + l.Drb * 6) / l.Games + p.Ratings[RatingId.PerimeterD] + p.Ratings[RatingId.InsideD],
                    AwardKind.Rookie when pct >= RookieGamesPct && isRookie(p) => impact,
                    AwardKind.SixthMan when pct >= OtherGamesPct && l.Starts * 2 < l.Games => impact,
                    AwardKind.MostImproved when pct >= OtherGamesPct && gain > 0 => gain,
                    _ => null,
                };
                if (score.HasValue) votes.Add(new AwardVote(p, l, score.Value, gain));
            }
            return votes.OrderByDescending(v => v.Score).ThenBy(v => v.Player.Id).Take(take).ToList();
        }

        // 다음 시즌 기량발전상의 비교 기준: 이번 정규 시즌에 팀 경기의 절반 이상 뛴 선수의 활약 점수
        public static Dictionary<int, int> QualifiedImpact(Season season)
        {
            if (season == null) throw new ArgumentNullException(nameof(season));
            var impact = new Dictionary<int, int>();
            foreach (PlayerSeasonLine l in season.RegularSeasonStats.All)
            {
                if (l.Games > 0 && GamesPct(season, l) >= OtherGamesPct) impact[l.Player.Id] = Impact(l);
            }
            return impact;
        }

        private static int GamesPct(Season season, PlayerSeasonLine l) => l.Games * 100 / Math.Max(1, season.Standings.Of(l.TeamId).Games);

        // 기록의 선수 객체는 시즌 시작 때 것일 수 있어, 리그에 있으면 지금 선수(능력치)를 쓴다
        private static Player Current(Season season, PlayerSeasonLine l) => season.League.FindPlayer(l.Player.Id) ?? l.Player;
    }
}
