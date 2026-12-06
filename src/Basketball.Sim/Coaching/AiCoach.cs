using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.Coaching
{
    // 팀 성향 요약 (로테이션 8명 기준)
    public readonly struct TeamProfile
    {
        public TeamProfile(int three, int speed, int aceGap, int rimOffense, int handling, int avgCondition)
        {
            Three = three;
            Speed = speed;
            AceGap = aceGap;
            RimOffense = rimOffense;
            Handling = handling;
            AvgCondition = avgCondition;
        }

        public int Three { get; }        // 3점 능력 평균
        public int Speed { get; }
        public int AceGap { get; }       // 1옵션 OVR - 2~5번째 평균
        public int RimOffense { get; }   // 골밑 공격력 평균
        public int Handling { get; }     // 볼 핸들러 3명의 (드리블+패스)/2 평균
        public int AvgCondition { get; } // 누적 컨디션 평균 (bp)
    }

    // AI 감독: 경기 전 카드(전·후반)와 경기 중 1회 카드를 정한다. 사람 작전 받아치기만 seed로 정하므로 seed가 같으면 같은 판단을 한다
    public static class AiCoach
    {
        private const int RotationSize = 8;
        private const int HandlerCount = 3;
        private const int LiveDeficit = 6;          // 3·4쿼터 시작 때 이만큼 지고 있으면 경기 중 카드를 쓴다
        private const int TiredConditionBp = 8800;  // 로테이션 평균 컨디션이 이보다 낮으면 후반에 로테이션 확대

        // isAvailable: 부상자를 빼고 실제로 뛸 선수만 본다 (null이면 전원)
        public static TeamProfile Profile(Team team, Func<int, int>? conditionOf = null, Func<int, bool>? isAvailable = null)
        {
            var healthy = team.Roster.Where(p => isAvailable == null || isAvailable(p.Id)).ToList();
            if (healthy.Count < Positions.Count) healthy = team.Roster.ToList(); // 다 빠진 비정상 상황은 전원 기준
            var rotation = healthy.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(RotationSize).ToList();
            var handlers = rotation
                .OrderByDescending(p => p.Ratings[RatingId.Dribble] + p.Ratings[RatingId.Pass]).ThenBy(p => p.Id)
                .Take(HandlerCount).ToList();
            int ace = rotation[0].Ovr;
            int nextFour = IntMath.Mean(rotation.Skip(1).Take(4), p => p.Ovr);

            return new TeamProfile(
                IntMath.Mean(rotation, p => p.Ratings[RatingId.Three]),
                IntMath.Mean(rotation, p => p.Ratings[RatingId.Speed]),
                ace - nextFour,
                IntMath.Mean(rotation, p => (p.Ratings[RatingId.Inside] * 2 + p.Ratings[RatingId.Strength] + p.Ratings[RatingId.Jump]) / 4),
                IntMath.Mean(handlers, p => (p.Ratings[RatingId.Dribble] + p.Ratings[RatingId.Pass]) / 2),
                conditionOf == null ? Condition.Full : IntMath.Mean(rotation, p => conditionOf(p.Id)));
        }

        // 카드별 점수: 우리 팀(m)과 상대(o) 성향에서 나온다. 양수일 때만 쓸 만하다
        private static (TacticCardId card, int score)[] Scores(TeamProfile m, TeamProfile o, bool twoMan)
        {
            (TacticCardId card, int score)[] scores = BaseScores(m, o);
            if (!twoMan) return scores;
            // 투맨 게임: 볼 핸들링이 좋고 에이스 혼자 튀지 않는 팀 (규칙 판 4부터)
            return scores.Append((TacticCardId.TwoManGame, (m.Handling - 62) * 15 + (6 - m.AceGap) * 10)).ToArray();
        }

        private static (TacticCardId card, int score)[] BaseScores(TeamProfile m, TeamProfile o) => new[]
        {
            (TacticCardId.ThreePointFocus, (m.Three - 56) * 20),
            (TacticCardId.RunAndGun, (m.Speed - 64) * 15),
            (TacticCardId.AceIsolation, (m.AceGap - 8) * 30),
            (TacticCardId.PostUpFocus, (m.RimOffense - 62) * 20 - (m.Three - 56) * 10),
            (TacticCardId.ReboundFocus, (m.RimOffense - o.RimOffense - 3) * 20),
            (TacticCardId.TempoDown, (o.Speed - m.Speed - 2) * 15),
            (TacticCardId.ZoneDefense, (o.RimOffense - 60) * 20 - (o.Three - 55) * 15),
            (TacticCardId.FullCourtPress, (60 - o.Handling) * 20 + (m.Speed - 61) * 5),
            (TacticCardId.BoxAndOne, (o.AceGap - 10) * 30),
            (TacticCardId.SwitchDefense, (o.Handling - 65) * 15),
        };

        // 팀 기조: 리그 평균 상대를 놓고 이 팀 성향에서 점수가 가장 높은 카드 (난수 없이 로스터만으로 정한다)
        public static TacticCardId StyleFor(Team team, IReadOnlyList<Team> league, bool twoMan = false)
        {
            return StyleScores(team, league, twoMan).OrderByDescending(s => s.score).ThenBy(s => s.card).First().card;
        }

        private static (TacticCardId card, int score)[] StyleScores(Team team, IReadOnlyList<Team> league, bool twoMan)
        {
            TeamProfile m = Profile(team);
            var all = league.Select(t => Profile(t)).ToList();
            var avg = new TeamProfile(
                IntMath.Mean(all, p => p.Three), IntMath.Mean(all, p => p.Speed), IntMath.Mean(all, p => p.AceGap),
                IntMath.Mean(all, p => p.RimOffense), IntMath.Mean(all, p => p.Handling), Condition.Full);
            return Scores(m, avg, twoMan);
        }

        public const int StyleKeepMargin = 60;   // 새 로스터의 1등 카드가 지금 기조보다 이만큼 넘게 높아야 기조를 바꾼다
        public const int SwitchMargin = 60;      // 쿼터 시작 때 지금 작전보다 이만큼 넘게 높아야 바꾼다 (능력치 3 차이 정도)
        public const int CounterBonus = 60;      // 상대 작전을 받아치는 카드에 얹는 점수
        public const int StyleCardBonus = 30;    // 규칙 판 22: 감독 기조 카드에 얹는 점수 (교체 기준의 절반만큼 기조를 더 오래 쓴다)

        // 시즌 시작: 로스터가 바뀌어 다른 카드가 확실히 나을 때만 기조를 바꾼다 (같은 로스터로 다시 불러도 같은 답)
        public static TacticCardId RefreshStyle(Team team, IReadOnlyList<Team> league, TacticCardId previous, bool twoMan = false)
        {
            var scores = StyleScores(team, league, twoMan).OrderByDescending(s => s.score).ThenBy(s => s.card).ToList();
            foreach (var s in scores)
            {
                if (s.card == previous && s.score + StyleKeepMargin >= scores[0].score) return previous;
            }
            return scores[0].card;
        }

        // 쿼터 시작 판단: 후반에 지쳤으면 로테이션 확대, 아니면 받아치기 점수까지 더해 지금 작전보다 확실히 나은 카드로 바꾼다.
        // 크게 지고 있으면(LiveDeficit) 조금이라도 나은 카드로 바꾼다. counter: 이번 쿼터에 상대 작전을 읽었는지.
        // style: 감독 기조 카드 (판 22, 없으면 null). 그 카드에 StyleCardBonus를 얹는다
        public static TacticCardId? QuarterCard(TeamProfile me, TeamProfile opponent, TacticCardId? current, IReadOnlyList<TacticCardId> theirs,
            int margin, bool counter, bool secondHalf, bool twoMan = false, TacticCardId? style = null)
        {
            if (secondHalf && me.AvgCondition < TiredConditionBp) return TacticCardId.RotationExpansion;

            TacticCardId? answer = null;
            if (counter)
            {
                foreach (var (threat, reply) in Counters)
                {
                    if (!theirs.Contains(threat)) continue;
                    answer = reply;
                    break;
                }
            }
            var scored = Scores(me, opponent, twoMan).Append((TacticCardId.RotationExpansion, 0))
                .Select(s => (card: s.Item1, score: s.Item2 + (s.Item1 == answer ? CounterBonus : 0) + (s.Item1 == style ? StyleCardBonus : 0)))
                .OrderByDescending(s => s.score).ThenBy(s => s.card).ToList();
            var best = scored[0];
            if (best.score <= 0) return current;
            if (!current.HasValue) return best.card;

            int now = scored.First(s => s.card == current.Value).score;
            int need = margin <= -LiveDeficit ? 0 : SwitchMargin;
            return best.card != current.Value && best.score > now + need ? best.card : current;
        }

        private const ulong VarietySalt = 0x5EED_CA2D;   // 경기 전 카드 고르기용 난수를 받아치기 난수와 떼어 놓는다

        public const int CounterChanceBp = 4000;   // 하프마다 사람 카드를 받아칠 확률 (2026-10-27 측정: 사람 평균 승률 -1.6%p)

        private static readonly HashSet<TacticCardId> DefenseCards = new HashSet<TacticCardId>
        {
            TacticCardId.ZoneDefense, TacticCardId.FullCourtPress, TacticCardId.BoxAndOne, TacticCardId.SwitchDefense,
        };

        // 상대 카드 → 받아치는 카드 (상성표 기준, LiveCounter와 같은 짝)
        private static readonly (TacticCardId threat, TacticCardId answer)[] Counters =
        {
            (TacticCardId.FullCourtPress, TacticCardId.RunAndGun),
            (TacticCardId.ZoneDefense, TacticCardId.ThreePointFocus),
            (TacticCardId.AceIsolation, TacticCardId.ZoneDefense),
            (TacticCardId.RunAndGun, TacticCardId.RotationExpansion),
            (TacticCardId.BoxAndOne, TacticCardId.ThreePointFocus),
            (TacticCardId.SwitchDefense, TacticCardId.PostUpFocus),
            (TacticCardId.PostUpFocus, TacticCardId.ZoneDefense),
        };

        // 전반 = 점수 1등 카드, 후반 = 반대 종류(공격 ↔ 수비)의 1등 카드 (양수가 없으면 전반과 같다).
        // opponentPlan(사람 팀 작전)이 있으면 하프마다 CounterChanceBp 확률로 그 하프 상대 카드를 받아친다 (seed로 정해져 미리 볼 수 있다).
        // 지쳐 있으면 후반은 로테이션 확대
        public static TacticPlan PlanFor(Team me, Team opponent, Func<int, int>? conditionOf = null, Func<int, bool>? isAvailable = null,
            TacticPlan? opponentPlan = null, ulong seed = 0, bool twoMan = false)
        {
            TeamProfile m = Profile(me, conditionOf, isAvailable);
            TeamProfile o = Profile(opponent, null, isAvailable);
            (TacticCardId card, int score)[] scores = Scores(m, o, twoMan);

            // 경기마다 조금씩 다르게: 점수가 양수인 상위 2장 중 점수에 비례해 고른다 (같은 날·팀 seed라 미리 같은 답이 나온다)
            var ranked = scores.OrderByDescending(s => s.score).ThenBy(s => s.card).ToList();
            var best = ranked[0];
            if (ranked[1].score > 0 && best.score > 0)
            {
                var pick = new Rng(seed ^ VarietySalt);
                if (pick.NextInt(best.score + ranked[1].score) >= best.score) best = ranked[1];
            }
            TacticCardId? first = best.score > 0 ? best.card : (TacticCardId?)null;
            bool firstIsDefense = first.HasValue && DefenseCards.Contains(first.Value);
            var other = scores.Where(s => DefenseCards.Contains(s.card) != firstIsDefense).OrderByDescending(s => s.score).ThenBy(s => s.card).First();
            TacticCardId? second = other.score > 0 ? other.card : first;

            if (opponentPlan != null)
            {
                var rng = new Rng(seed);
                first = CounterOrKeep(first, opponentPlan.CardsFor(1), rng);
                second = CounterOrKeep(second, opponentPlan.CardsFor(3), rng);
            }
            if (m.AvgCondition < TiredConditionBp) second = TacticCardId.RotationExpansion;
            return TacticPlan.ByHalf(One(first), One(second));
        }

        private static TacticCardId? CounterOrKeep(TacticCardId? mine, IReadOnlyList<TacticCardId> theirs, Rng rng)
        {
            bool counter = rng.NextInt(Bp.Scale) < CounterChanceBp;   // 받아칠 게 없어도 한 번 굴려 하프마다 난수 소비를 같게 한다
            if (!counter) return mine;
            foreach (var (threat, answer) in Counters)
            {
                if (theirs.Contains(threat)) return answer;
            }
            return mine;
        }

        private static TacticCardId[] One(TacticCardId? card) => card.HasValue ? new[] { card.Value } : Array.Empty<TacticCardId>();

        // 지고 있을 때 상대 카드를 받아치는 카드 (상성표 기준). 받아칠 게 없으면 null
        public static TacticCardId? LiveCounter(IReadOnlyList<TacticCardId> mine, IReadOnlyList<TacticCardId> theirs)
        {
            (TacticCardId threat, TacticCardId answer)[] counters =
            {
                (TacticCardId.FullCourtPress, TacticCardId.RunAndGun),
                (TacticCardId.ZoneDefense, TacticCardId.ThreePointFocus),
                (TacticCardId.AceIsolation, TacticCardId.ZoneDefense),
                (TacticCardId.RunAndGun, TacticCardId.RotationExpansion),
                (TacticCardId.BoxAndOne, TacticCardId.ThreePointFocus),
                (TacticCardId.SwitchDefense, TacticCardId.PostUpFocus),
                (TacticCardId.PostUpFocus, TacticCardId.ZoneDefense),
            };
            foreach (var (threat, answer) in counters)
            {
                if (theirs.Contains(threat) && !mine.Contains(answer)) return answer;
            }
            return null;
        }

        public static bool ShouldPlayLiveCard(int margin) => margin <= -LiveDeficit;

        // ── 경기 중 작전 타임 (AI 감독) ──

        public const int RunWindowDs = 1800;      // 같은 쿼터 최근 3분 동안
        public const int RunMargin = 8;           // 상대에게 이만큼 더 내주면 작전 타임
        public const int LateTimeoutDs = 1200;    // 4쿼터·연장 남은 2분 안에
        public const int LateDeficitMax = 6;      // 1~6점 지고 있으면 마지막 작전 타임 (쿼터마다 1번)
        public const int MaxTimeoutsPerGame = 5;

        public static int TimeoutsPerPeriod(int period) => period >= 4 ? 2 : 1;

        // 작전 타임에 고를 카드: 막판은 에이스 아이소, 아니면 상대 카드 받아치기, 없으면 성향 점수 1등 중 지금 안 쓰는 카드 (없으면 null = 팀 기조로)
        public static TacticCardId? TimeoutCard(TeamProfile me, TeamProfile opponent, IReadOnlyList<TacticCardId> mine, IReadOnlyList<TacticCardId> theirs, bool late, bool twoMan = false)
        {
            if (late) return TacticCardId.AceIsolation;
            TacticCardId? counter = LiveCounter(mine, theirs);
            if (counter.HasValue) return counter;
            var next = Scores(me, opponent, twoMan).Where(s => s.score > 0 && !mine.Contains(s.card)).OrderByDescending(s => s.score).ThenBy(s => s.card).ToList();
            return next.Count > 0 ? next[0].card : (TacticCardId?)null;
        }
    }
}
