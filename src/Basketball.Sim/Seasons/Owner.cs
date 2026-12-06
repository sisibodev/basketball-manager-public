using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;

namespace Basketball.Sim.Seasons
{
    // 구단주 시즌 목표 (브리프 6.4). 시즌 시작 전 팀 전력 순위로 정한다
    public enum OwnerGoal
    {
        Contend,  // 플레이오프 시리즈 1번 이상 승리
        Playoffs, // 플레이오프 진출
        Rebuild,  // 승률 30% 이상 + 사치세 내지 않기
    }

    public sealed class OwnerVerdict
    {
        internal OwnerVerdict(OwnerGoal goal, bool met, int change, int security, bool fired, string summary)
        {
            Goal = goal;
            Met = met;
            Change = change;
            Security = security;
            Fired = fired;
            Summary = summary;
        }

        public OwnerGoal Goal { get; }
        public bool Met { get; }
        public int Change { get; }
        public int Security { get; }
        public bool Fired { get; }
        public string Summary { get; }
    }

    // 감독에 대한 구단주의 신뢰도 (0~100). 시즌마다 목표 달성 여부로 오르내리고 20 미만이면 경질
    public sealed class OwnerReview
    {
        public const int StartingSecurity = 60;
        public const int FireBelow = 20;
        private const int ContendTop = 6;
        private const int PlayoffTop = 16;
        private const int RotationSize = 8;
        internal const long TaxPenaltyThreshold = 30_000_000;
        private const int RebuildWinPctPermille = 300;

        private readonly List<OwnerVerdict> _history = new List<OwnerVerdict>();

        public OwnerReview(int teamId)
        {
            TeamId = teamId;
        }

        public int TeamId { get; }
        public int Security { get; private set; } = StartingSecurity;
        public OwnerGoal Goal { get; private set; } = OwnerGoal.Playoffs;
        public bool Fired { get; private set; }
        public IReadOnlyList<OwnerVerdict> History => _history.ToArray();

        public OwnerSave ToSave()
        {
            var history = new OwnerVerdictSave[_history.Count];
            for (int i = 0; i < history.Length; i++)
            {
                OwnerVerdict v = _history[i];
                history[i] = new OwnerVerdictSave { Goal = v.Goal, Met = v.Met, Change = v.Change, Security = v.Security, Fired = v.Fired, Summary = v.Summary };
            }
            return new OwnerSave { TeamId = TeamId, Security = Security, Goal = Goal, Fired = Fired, History = history };
        }

        public static OwnerReview FromSave(OwnerSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            if (save.Security < 0 || save.Security > 100) throw new ArgumentOutOfRangeException(nameof(save), save.Security, "security must be 0-100");
            var review = new OwnerReview(save.TeamId) { Security = save.Security, Goal = save.Goal, Fired = save.Fired };
            foreach (OwnerVerdictSave v in save.History)
            {
                review._history.Add(new OwnerVerdict(v.Goal, v.Met, v.Change, v.Security, v.Fired, v.Summary));
            }
            return review;
        }

        // 시즌 전: 로테이션 8명 평균 OVR 기준 리그 순위로 목표를 정한다
        public OwnerGoal SetGoal(League league)
        {
            int Strength(Team t) => IntMath.Mean(t.Roster.OrderByDescending(p => p.Ovr).Take(RotationSize), p => p.Ovr);
            int mine = Strength(league.Teams[TeamId]);
            int rank = league.Teams.Count(t => Strength(t) > mine) + 1;
            Goal = rank <= ContendTop ? OwnerGoal.Contend : rank <= PlayoffTop ? OwnerGoal.Playoffs : OwnerGoal.Rebuild;
            return Goal;
        }

        // 시즌 후 평가
        public OwnerVerdict Evaluate(Season season)
        {
            if (season.Phase != SeasonPhase.Completed) throw new InvalidOperationException("evaluate after the season is completed");
            if (Fired) throw new InvalidOperationException("the coach has already been fired");

            int seriesWon = SeriesWon(season);
            bool madePlayoffs = MadePlayoffs(season);
            bool champion = season.ChampionId == TeamId;
            TeamRecord rec = season.Standings.Of(TeamId);
            long tax = TaxBill(season.League);

            var (met, change, text) = Judge(Goal, seriesWon, madePlayoffs, champion, rec.WinPctPermille, tax);
            Security = Math.Max(0, Math.Min(100, Security + change));
            Fired = Security < FireBelow;
            var verdict = new OwnerVerdict(Goal, met, change, Security, Fired, text);
            _history.Add(verdict);
            return verdict;
        }

        // 우승이면 다른 조건과 상관없이 +35
        internal static (bool met, int change, string text) Judge(OwnerGoal goal, int seriesWon, bool playoffs, bool champion, int winPermille, long tax)
        {
            if (champion) return (true, 35, "Champions! The owner is thrilled.");
            int change;
            bool met;
            string text;
            switch (goal)
            {
                case OwnerGoal.Contend:
                    met = seriesWon >= 1;
                    change = met ? 15 + seriesWon * 5 : playoffs ? -12 : -30;
                    text = met ? $"Won {seriesWon} playoff series as expected." : playoffs ? "Out in the first round — not good enough." : "Missed the playoffs with a contender. Unacceptable.";
                    break;
                case OwnerGoal.Playoffs:
                    met = playoffs;
                    change = met ? 12 + seriesWon * 8 : -20;
                    text = met ? "Made the playoffs." : "Missed the playoffs.";
                    break;
                default:
                    met = winPermille >= RebuildWinPctPermille && tax == 0;
                    change = met ? 10 + (playoffs ? 10 : 0) : -12;
                    text = met ? "The rebuild is on track." : tax > 0 ? "Paying luxury tax during a rebuild." : "Too many losses, even for a rebuild.";
                    break;
            }
            if (goal != OwnerGoal.Contend && tax > TaxPenaltyThreshold)
            {
                change -= 10;
                text += $" Big tax bill ({tax / 1_000_000}M) without contending.";
            }
            return (met, change, text);
        }

        private int SeriesWon(Season s) =>
            s.Playoffs == null ? 0 : s.Playoffs.Rounds.SelectMany(r => r).Count(x => x.IsOver && x.WinnerId == TeamId);

        private bool MadePlayoffs(Season s) =>
            s.Playoffs != null && s.Playoffs.Rounds[0].Any(x => x.HighId == TeamId || x.LowId == TeamId);

        private long TaxBill(League league) =>
            league.Rules == null ? 0 : CapMath.LuxuryTax(CapMath.TeamSalary(league.Contracts, league.Teams[TeamId]), league.Rules);
    }
}
