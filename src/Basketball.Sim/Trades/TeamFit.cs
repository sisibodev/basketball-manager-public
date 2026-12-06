using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Trades
{
    // 규칙 판 24: 팀에 맞는 선수 점수 (%). FA·드래프트·AI 트레이드가 선수 가치에 (100 + 적합도)%를 곱한다.
    // 포지션 필요 + 감독 기조 적합 + 프랜차이즈 스타(없으면 중심 선수) 보완, 합계 -10 ~ +40%
    public static class TeamFit
    {
        public const int TopRoster = 10;
        public const int MinPct = -10;
        public const int MaxPct = 40;
        private const int EmptyPositionPct = 25;    // 상위 10명 중 그 포지션이 0명
        private const int ThinPositionPct = 12;     // 1명
        private const int StyleMinPct = -10;
        private const int StyleMaxPct = 15;
        private const int ComplementMaxPct = 15;
        private const int HundredthsPerPct = 100;   // 능력치 1점 = 1%

        public static int PositionNeedPct(int playersAtPosition) =>
            playersAtPosition <= 0 ? EmptyPositionPct : playersAtPosition == 1 ? ThinPositionPct : 0;

        // diffHundredths: 감독 기조 능력치 2개 평균 - 리그 평균 (0.01점)
        public static int StyleFitPct(int diffHundredths) => Clamp(diffHundredths / HundredthsPerPct, StyleMinPct, StyleMaxPct);

        // diffHundredths: 스타 보완 능력치 평균 - 리그 평균 (0.01점). 보완이 안 된다고 깎지는 않는다
        public static int ComplementPct(int diffHundredths) => Clamp(diffHundredths / HundredthsPerPct, 0, ComplementMaxPct);

        // 리그 평균 능력치는 만들 때 한 번 구한다 (한 오프시즌 단계·트레이드 시도 동안 쓴다)
        public static TeamFitContext For(League league, int excludedPlayerId = -1) => new TeamFitContext(league, excludedPlayerId);

        internal static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        // 스타 유형: (알아보는 능력치, 보완하는 능력치). 스타의 알아보는 능력치 평균이 리그 평균보다 가장 높은 유형
        internal static readonly (RatingId[] marks, RatingId[] complement)[] Archetypes =
        {
            (new[] { RatingId.Three, RatingId.MidRange }, new[] { RatingId.InsideD, RatingId.DefReb, RatingId.Dribble }),        // 슈터
            (new[] { RatingId.Dribble, RatingId.Inside }, new[] { RatingId.Three, RatingId.MidRange }),                        // 돌파
            (new[] { RatingId.Inside, RatingId.Strength }, new[] { RatingId.Three, RatingId.Pass }),                           // 포스트
            (new[] { RatingId.Pass, RatingId.Dribble }, new[] { RatingId.Three, RatingId.Inside, RatingId.Jump }),             // 플레이메이커
            (new[] { RatingId.PerimeterD, RatingId.InsideD }, new[] { RatingId.Three, RatingId.MidRange, RatingId.Inside }),   // 수비형
        };
    }

    public sealed class TeamFitContext
    {
        private readonly League _league;
        private readonly int _excluded;
        private readonly int[] _leagueAvg = new int[RatingIds.Count];   // 0.01점
        private readonly Dictionary<int, RatingId[]?> _complement = new Dictionary<int, RatingId[]?>();

        internal TeamFitContext(League league, int excludedPlayerId)
        {
            _league = league ?? throw new ArgumentNullException(nameof(league));
            _excluded = excludedPlayerId;
            var players = league.Teams.SelectMany(t => t.Roster).ToList();
            for (int i = 0; i < RatingIds.Count; i++)
            {
                _leagueAvg[i] = players.Count == 0 ? 0 : (int)(players.Sum(p => (long)p.Ratings[(RatingId)i]) * 100 / players.Count);
            }
        }

        // 이 팀에 이 선수가 맞는 정도 (%). 선수가 이미 그 팀에 있어도 자기 자신은 포지션 수에 넣지 않는다
        public int Percent(Team team, Player p)
        {
            if (team == null) throw new ArgumentNullException(nameof(team));
            if (p == null) throw new ArgumentNullException(nameof(p));
            int atPosition = team.Roster.Where(x => x.Id != p.Id).OrderByDescending(x => x.Ovr).ThenBy(x => x.Id).Take(TeamFit.TopRoster)
                .Count(x => x.Primary == p.Primary);
            int pct = TeamFit.PositionNeedPct(atPosition);

            TacticCardId? style = _league.CoachOf(team.Id)?.Style;
            if (style.HasValue)
            {
                IReadOnlyList<RatingId> ids = TrainingPlan.StyleRatingsFor(style.Value, SeasonRules.TeamFit);
                if (ids.Count > 0) pct += TeamFit.StyleFitPct(Diff(p, ids));
            }

            RatingId[]? complement = ComplementOf(team);
            if (complement != null) pct += TeamFit.ComplementPct(Diff(p, complement));
            return TeamFit.Clamp(pct, TeamFit.MinPct, TeamFit.MaxPct);
        }

        // 가치에 적합도를 곱한다
        public long Apply(Team team, Player p, long value) => value * (100 + Percent(team, p)) / 100;

        // 선수의 능력치 평균 - 리그 평균 (0.01점)
        private int Diff(Player p, IReadOnlyList<RatingId> ids)
        {
            long mine = 0, avg = 0;
            foreach (RatingId id in ids)
            {
                mine += p.Ratings[id] * 100L;
                avg += _leagueAvg[(int)id];
            }
            return (int)((mine - avg) / ids.Count);
        }

        // 팀 스타(프랜차이즈 스타, 없으면 중심 선수) 유형의 보완 능력치. 팀마다 한 번 구해 둔다
        private RatingId[]? ComplementOf(Team team)
        {
            if (_complement.TryGetValue(team.Id, out RatingId[]? cached)) return cached;
            Player? star = TeamDirections.FranchiseStar(_league, team, _excluded) ?? TeamDirections.CorePlayer(_league, team, _excluded);
            RatingId[]? result = star == null ? null
                : TeamFit.Archetypes.OrderByDescending(a => Diff(star, a.marks)).First().complement;
            _complement[team.Id] = result;
            return result;
        }
    }
}
