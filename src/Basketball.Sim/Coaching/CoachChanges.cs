using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Coaching
{
    // 규칙 판 25: 시즌이 끝나면 감독을 평가한다 (오프시즌 시작, 팀 방향을 새로 정하기 전).
    // 경질 위기: ① 윈나우 팀 플레이오프 탈락 ② 승률 .350 미만 2시즌 연속 ③ 5시즌 이상 맡고 플레이오프 2번 연속 탈락 → 50% 경질.
    // 경질되면 새 감독이 그때 로스터에 가장 맞는 (이전과 다른) 기조로 부임한다.
    // 경질되지 않았는데 감독 기조 능력치가 리그 평균보다 3점 넘게 낮으면 감독이 로스터에 맞는 기조로 바꾼다
    public static class CoachChanges
    {
        public const int LowWinPctPermille = 350;
        public const int LowSeasonsToFire = 2;
        public const int LongTenure = 5;
        public const int MissedPlayoffsToFire = 2;
        public const int FireChanceBp = 5000;
        public const int MismatchHundredths = 300;   // 감독 기조 능력치가 리그 평균보다 3점 넘게 낮으면 기조를 바꾼다
        private const ulong FireSalt = 4UL << 32;     // + 팀 Id (오프시즌 다른 소금과 겹치지 않게)
        private const ulong HireSalt = 5UL << 32;

        public static bool OnHotSeat(TeamDirection direction, bool madePlayoffs, int lowSeasons, int tenure, int missedPlayoffs) =>
            FireReason(direction, madePlayoffs, lowSeasons, tenure, missedPlayoffs) != CoachFireReason.None;

        // 경질 위기 사유 (여럿이면 앞의 것, 위기가 아니면 None)
        public static CoachFireReason FireReason(TeamDirection direction, bool madePlayoffs, int lowSeasons, int tenure, int missedPlayoffs)
        {
            if (direction == TeamDirection.WinNow && !madePlayoffs) return CoachFireReason.WinNowMissedPlayoffs;
            if (lowSeasons >= LowSeasonsToFire) return CoachFireReason.LosingSeasons;
            if (tenure >= LongTenure && missedPlayoffs >= MissedPlayoffsToFire) return CoachFireReason.LongTenureMissedPlayoffs;
            return CoachFireReason.None;
        }

        // 감독 기조가 로스터와 크게 안 맞으면 로스터에 맞는 기조 (그대로 둘 거면 null). 감독은 바꾸지 않는다
        public static TacticCardId? AdaptedStyle(League league, int teamId)
        {
            Coach? coach = league.CoachOf(teamId);
            if (coach == null) return null;
            var fits = CoachAssignment.FitsFor(league);
            if (!fits[teamId].TryGetValue(coach.Style, out int now) || now >= -MismatchHundredths) return null;
            TacticCardId? best = CoachAssignment.BestStyle(league, fits, teamId, null);
            return best.HasValue && best.Value != coach.Style && fits[teamId][best.Value] > now ? best : null;
        }

        // 끝난 시즌으로 모든 AI 팀 감독을 평가한다 (팀 Id 순, 팀마다 따로 굴린다). news에 소식을 남기고,
        // 바뀐 팀마다 league.CoachChanges에 기록한다 (작업 84, 기록만 하고 난수는 더 쓰지 않는다)
        public static void Review(League league, Season completed, ulong seed, int humanTeamId, List<string> news)
        {
            int nextSeason = league.SeasonNumber + 1;
            if (league.Coaches.Count != league.Teams.Count) return;
            var playoffTeams = completed.Playoffs == null
                ? new HashSet<int>()
                : completed.Playoffs.Rounds[0].SelectMany(x => new[] { x.HighId, x.LowId }).ToHashSet();
            foreach (Team team in league.Teams)
            {
                if (team.Id == humanTeamId) continue;
                Coach coach = league.CoachOf(team.Id)!;
                bool made = playoffTeams.Contains(team.Id);
                int low = completed.Standings.Of(team.Id).WinPctPermille < LowWinPctPermille ? coach.LowSeasons + 1 : 0;
                int missed = made ? 0 : coach.MissedPlayoffs + 1;
                int tenure = coach.Tenure + 1;
                TeamDirection direction = league.DirectionOf(team.Id) ?? TeamDirection.Balanced;

                CoachFireReason reason = FireReason(direction, made, low, tenure, missed);
                bool fired = reason != CoachFireReason.None
                    && Rng.Derive(seed, FireSalt + (ulong)team.Id).NextInt(Bp.Scale) < FireChanceBp;
                if (fired)
                {
                    Coach hired = CoachAssignment.Hire(league, team.Id, coach.Style, Rng.Derive(seed, HireSalt + (ulong)team.Id));
                    Replace(league, hired);
                    news.Add($"{team.Identity.Abbr}: coach {coach.Name} fired, {hired.Name} hired ({hired.Style})");
                    league.CoachChanges.Add(Record(nextSeason, coach, tenure, CoachChangeKind.Fired, hired.Name, hired.Style, reason));
                    continue;
                }

                Replace(league, coach.WithRecord(tenure, low, missed));
                TacticCardId? adapted = AdaptedStyle(league, team.Id);
                if (!adapted.HasValue) continue;
                Replace(league, league.CoachOf(team.Id)!.WithStyle(adapted.Value));
                news.Add($"{team.Identity.Abbr}: coach {coach.Name} switches the team style {coach.Style} -> {adapted.Value} to fit the roster");
                league.CoachChanges.Add(Record(nextSeason, coach, tenure, CoachChangeKind.Adapted, coach.Name, adapted.Value, CoachFireReason.None));
            }
        }

        private static CoachChange Record(int season, Coach old, int tenure, CoachChangeKind kind, string newCoach, TacticCardId newStyle, CoachFireReason reason) =>
            new CoachChange
            {
                SeasonNumber = season, TeamId = old.TeamId, Kind = kind, OldCoach = old.Name, NewCoach = newCoach, OldTenure = tenure,
                OldStyle = old.Style, NewStyle = newStyle, Reason = reason,
            };

        private static void Replace(League league, Coach coach) =>
            league.SetCoaches(league.Coaches.Select(c => c.TeamId == coach.TeamId ? coach : c).ToList());
    }
}
