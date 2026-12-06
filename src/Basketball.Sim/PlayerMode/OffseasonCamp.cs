using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.PlayerMode
{
    // 오프시즌 유료 훈련 집중 영역 등급 (비쌀수록 많이 훈련한다). 이름으로 남을 수 있으니 바꾸지 않는다
    public enum CampTier
    {
        Basic,     // 일반
        Advanced,  // 고급
        Premium,   // 최고급
    }

    // 집중 영역 하나: 훈련 계통 + 등급
    public readonly struct CampFocus
    {
        public CampFocus(TrainingLine line, CampTier tier)
        {
            Line = line;
            Tier = tier;
        }

        public TrainingLine Line { get; }
        public CampTier Tier { get; }
    }

    // 고른 오프시즌 훈련: 기본 캠프(항상) + 집중 영역 0~3곳 (같은 계통은 한 번만)
    public sealed class OffseasonCampPlan
    {
        public OffseasonCampPlan(IEnumerable<CampFocus> focuses)
        {
            if (focuses == null) throw new ArgumentNullException(nameof(focuses));
            CampFocus[] list = focuses.ToArray();
            if (list.Length > OffseasonCamp.MaxFocus) throw new ArgumentException($"at most {OffseasonCamp.MaxFocus} focus areas", nameof(focuses));
            foreach (CampFocus f in list)
            {
                if (!Enum.IsDefined(typeof(TrainingLine), f.Line)) throw new ArgumentOutOfRangeException(nameof(focuses), f.Line, "unknown training line");
                if (!Enum.IsDefined(typeof(CampTier), f.Tier)) throw new ArgumentOutOfRangeException(nameof(focuses), f.Tier, "unknown camp tier");
            }
            if (list.Select(f => f.Line).Distinct().Count() != list.Length) throw new ArgumentException("the same training line was picked twice", nameof(focuses));
            Focuses = list;
        }

        public static OffseasonCampPlan BaseOnly { get; } = new OffseasonCampPlan(Array.Empty<CampFocus>());

        public IReadOnlyList<CampFocus> Focuses { get; }

        // 값은 내 선수 연봉에 비례한다 (salary = 방금 끝난 시즌 연봉)
        public long Price(long salary) => OffseasonCamp.BasePriceFor(salary) + Focuses.Sum(f => OffseasonCamp.Price(f.Tier, salary));

        public int Games => OffseasonCamp.BaseGames + Focuses.Sum(f => OffseasonCamp.Games(f.Tier));
    }

    // 오프시즌 유료 훈련 (시즌을 마무리할 때 오프시즌 전에 고른다, 건너뛸 수 있다).
    // 기본 캠프 = 지금 훈련 3칸의 10경기 분량. 집중 영역(계통 하나)마다 일반 10경기 · 고급 18경기 · 최고급 28경기 분량.
    // 값은 방금 끝난 시즌 내 연봉에 비례하고 바닥값이 있다 (연봉이 커져도 부담이 남도록):
    // 기본 캠프 max($0.5M, 연봉 1%) · 일반 max($0.5M, 2%) · 고급 max($1.5M, 5%) · 최고급 max($4M, 8%).
    // "N경기 분량" = 훈련 3칸 한 벌이 한 경기에 받는 경험치 × N (나이 보정·성장 배율·훈련 도구가 경기 때처럼 붙는다).
    // 집중 영역은 3칸을 모두 그 계통의 종합 훈련으로 채운 한 벌로 센다
    public static class OffseasonCamp
    {
        public const int MaxFocus = 3;
        public const long BaseFloor = 500_000;
        public const int BasePct = 1;
        public const int BaseGames = 10;

        public static IReadOnlyList<CampTier> TierList { get; } = new[] { CampTier.Basic, CampTier.Advanced, CampTier.Premium };

        // 기본 캠프 값 (salary = 방금 끝난 시즌 내 연봉)
        public static long BasePriceFor(long salary) => SalaryPrice.Of(salary, BasePct, BaseFloor);

        // 집중 영역 값 (salary = 방금 끝난 시즌 내 연봉)
        public static long Price(CampTier tier, long salary) => tier switch
        {
            CampTier.Basic => SalaryPrice.Of(salary, 2, 500_000),
            CampTier.Advanced => SalaryPrice.Of(salary, 5, 1_500_000),
            _ => SalaryPrice.Of(salary, 8, 4_000_000),
        };

        public static int Games(CampTier tier) => tier switch
        {
            CampTier.Basic => 10,
            CampTier.Advanced => 18,
            _ => 28,
        };

        public static string TierName(CampTier tier) => tier switch
        {
            CampTier.Basic => "일반",
            CampTier.Advanced => "고급",
            _ => "최고급",
        };

        // 계통의 종합 훈련 (능력치 3개를 고르게)
        public static TrainingDrill TotalDrill(TrainingLine line) => TrainingDrills.Of(line).First(d => d.Kind == DrillKind.Total).Id;

        // 집중 영역 한 벌 (3칸 모두 그 계통 종합 훈련)
        public static TrainingDrill[] FocusSet(TrainingLine line)
        {
            TrainingDrill d = TotalDrill(line);
            return new[] { d, d, d };
        }

        // 능력치마다 이 훈련으로 받는 경험치 (0.01 단위). drills = 지금 훈련 3칸
        public static int[] Exp(Player p, IReadOnlyList<TrainingDrill> drills, OffseasonCampPlan plan, int scalePct,
            ICollection<TrainingDrill>? gear = null, AgeCurve curve = AgeCurve.Standard)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            TrainingDrill[] slots = TrainingDrills.Validate(drills, nameof(drills));
            var exp = new int[RatingIds.Count];
            AddGames(exp, p, slots, BaseGames, scalePct, gear, curve);
            foreach (CampFocus f in plan.Focuses) AddGames(exp, p, FocusSet(f.Line), Games(f.Tier), scalePct, gear, curve);
            return exp;
        }

        private static void AddGames(int[] exp, Player p, IReadOnlyList<TrainingDrill> set, int games, int scalePct, ICollection<TrainingDrill>? gear, AgeCurve curve)
        {
            for (int i = 0; i < exp.Length; i++) exp[i] += GameGrowth.DrillExpPerGame(p, set, (RatingId)i, scalePct, gear, curve) * games;
        }

        // 경험치를 내 선수에게 쌓는다 (게이지가 차면 능력치 +1, 99에서 멈춘다). 남은 게이지(새 carry)를 돌려준다
        public static int[] Apply(League league, int playerId, IReadOnlyList<int> carry, int[] exp, out IReadOnlyList<RatingGain> gains)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (exp == null || exp.Length != RatingIds.Count) throw new ArgumentException($"need {RatingIds.Count} values", nameof(exp));
            Player me = league.FindPlayer(playerId) ?? throw new ArgumentException($"player {playerId} is not in the league", nameof(playerId));
            var tracker = new GameGrowthTracker(carry);
            gains = tracker.Add(league, me, exp);
            return tracker.Carry;
        }
    }
}
