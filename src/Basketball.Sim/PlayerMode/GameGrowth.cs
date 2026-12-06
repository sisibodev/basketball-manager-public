using System;
using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.PlayerMode
{
    // 한 경기로 쌓인 능력치 경험치 하나 (Exp = 경험치, Points = 게이지가 차서 오른 능력치)
    public readonly struct RatingGain
    {
        public RatingGain(RatingId id, int expUnits, int points)
        {
            Id = id;
            ExpUnits = expUnits;
            Points = points;
        }

        public RatingId Id { get; }
        public int ExpUnits { get; }                         // 0.01 경험치 단위
        public int Exp => ExpUnits / GameGrowth.ExpUnit;
        public int Points { get; }
    }

    // 내 선수 나이별 성장 배율 (시즌 규칙 판으로 정한다)
    public enum AgeCurve
    {
        Standard,
        FastYouth,
        Gentle,
    }

    // 육성 모드 경기당 성장 (경험치): 훈련 3칸(TrainingDrills) + 소속 팀 기조 능력치 2개.
    // 능력치마다 게이지가 차면 +1 (능력치가 높을수록 게이지가 길다). 다른 능력치는 내려가지 않는다. 노화(30대 하락)는 오프시즌 Progression이 맡는다
    public static class GameGrowth
    {
        public const int ExpUnit = 100;             // 0.01 경험치 단위로 쌓는다 (나이 보정 등 소수 손실을 막는다)
        public const int StyleExp = 6;              // 팀 기조 능력치 경기당 경험치 (규칙 판 6까지)
        public const int BoostedStyleExp = 12;      // 규칙 판 7부터

        public static int StyleExpFor(int rules) => rules >= SeasonRules.GrowthBoost ? BoostedStyleExp : StyleExp;
        public const int DidNotPlayPct = 33;        // 옛 규칙: 못 뛴 경기는 1/3
        public const int DailyDrillPct = 50;        // 새 규칙: 훈련은 하루마다 경기당 훈련의 절반 (82경기 = 164일이라 시즌 합계는 같다)
        public const int WinterCampPct = 800;       // 겨울 훈련 휴식기 하루 = 평소 하루의 8배

        // 능력치 +1에 드는 경험치: 59 이하 175, 60대 225, 70대 300, 80대 400, 90 이상 525 (99까지 가려면 한 능력치에 몰아야 한다)
        public static int ExpCost(int value) => value < 60 ? 175 : value < 70 ? 225 : value < 80 ? 300 : value < 90 ? 400 : 525;

        // 나이 보정. Standard: 19~20세 ×1.5, 21세 ×1.1, 22세 ×0.9, 23세 ×0.75, 24~27세 ×0.6, 28~30세 ×0.35, 31세 이상 ×0.2
        // FastYouth (규칙 판 5부터): 25세까지 ×1.5, 그 뒤는 Standard. Gentle (규칙 판 7부터): 25세까지 ×1.5, 26~27세 ×1.0, 28~30세 ×0.7, 31세 이상 ×0.4
        // legacy = 옛 규칙: 23세 이하 ×1.5, 24~27세 ×1.0, 28~30세 ×0.5, 31세 이상 ×0.25
        public static int AgePct(int age, bool legacy = false, AgeCurve curve = AgeCurve.Standard)
        {
            if (legacy) return age <= 23 ? 150 : age <= 27 ? 100 : age <= 30 ? 50 : 25;
            if (curve != AgeCurve.Standard && age <= FastYouthAge) return 150;
            if (curve == AgeCurve.Gentle) return age <= 27 ? 100 : age <= 30 ? 70 : 40;
            return age <= 20 ? 150 : age == 21 ? 110 : age == 22 ? 90 : age == 23 ? 75 : age <= 27 ? 60 : age <= 30 ? 35 : 20;
        }

        // 한 경기에 받는 경험치 (0.01 단위). baseExp = 보정 전 경험치, scalePct = 성장 배율 (100 = 기본)
        public const int FastYouthAge = 25;

        public static int PerGame(int baseExp, Player p, bool played, int scalePct, bool legacy = false, AgeCurve curve = AgeCurve.Standard)
        {
            long v = (long)baseExp * ExpUnit * AgePct(p.Age, legacy, curve) / 100;
            if (!played) v = v * DidNotPlayPct / 100;
            return (int)(v * scalePct / 100);
        }

        // 능력치마다 보정 전 경기당 경험치 (훈련 3칸 + 팀 기조)
        public static int[] BaseExp(IReadOnlyList<TrainingDrill> drills, TacticCardId style)
        {
            var exp = new int[RatingIds.Count];
            for (int i = 0; i < exp.Length; i++) exp[i] = TrainingDrills.BaseExp(drills, (RatingId)i);
            foreach (RatingId id in TrainingPlan.StyleRatingsFor(style, SeasonRules.Legacy)) exp[(int)id] += StyleExp;
            return exp;
        }

        // 옛 규칙: 능력치마다 한 경기에 쌓이는 경험치 (0.01 단위)
        public static int[] ExpPerGame(Player p, IReadOnlyList<TrainingDrill> drills, TacticCardId style, bool played, int scalePct, bool legacy = false)
        {
            int[] exp = BaseExp(drills, style);
            for (int i = 0; i < exp.Length; i++) exp[i] = exp[i] == 0 ? 0 : PerGame(exp[i], p, played, scalePct, legacy);
            return exp;
        }

        // 새 규칙: 능력치마다 하루 훈련 경험치 (0.01 단위, 경기가 없는 날도). campPct = 100 평소, WinterCampPct 겨울 훈련
        // gear = 집에 놓은 훈련 도구 (그 훈련 경험치 +25%)
        public static int[] DrillExpPerDay(Player p, IReadOnlyList<TrainingDrill> drills, int campPct, int scalePct, ICollection<TrainingDrill>? gear = null, AgeCurve curve = AgeCurve.Standard)
        {
            var exp = new int[RatingIds.Count];
            for (int i = 0; i < exp.Length; i++)
            {
                long perGame = DrillExpPerGame(p, drills, (RatingId)i, scalePct, gear, curve);
                exp[i] = (int)(perGame * DailyDrillPct / 100 * campPct / 100);
            }
            return exp;
        }

        // 훈련 3칸이 이 능력치에 주는 경기당 경험치 (0.01 단위, 나이 보정과 도구 보너스 포함)
        public static int DrillExpPerGame(Player p, IReadOnlyList<TrainingDrill> drills, RatingId rating, int scalePct, ICollection<TrainingDrill>? gear = null, AgeCurve curve = AgeCurve.Standard)
        {
            int baseExp = TrainingDrills.BaseExp(drills, rating);
            if (baseExp == 0) return 0;
            int perGame = PerGame(baseExp, p, true, scalePct, curve: curve);
            int geared = gear == null ? 0 : TrainingDrills.GearedExp(drills, rating, gear);
            return geared == 0 ? perGame : perGame + PerGame(geared, p, true, scalePct, curve: curve) * MyHouse.GearBonusPct / 100;
        }

        // 새 규칙: 경기에 뛰면 팀 기조 능력치 2개에 경험치 (못 뛰면 없다)
        public static int[] StyleExpPerGame(Player p, TacticCardId style, bool played, int scalePct, int rules = SeasonRules.Current)
        {
            var exp = new int[RatingIds.Count];
            if (!played) return exp;
            foreach (RatingId id in TrainingPlan.StyleRatingsFor(style, rules)) exp[(int)id] += PerGame(StyleExpFor(rules), p, true, scalePct, curve: SeasonRules.AgeCurveOf(rules));
            return exp;
        }

        // 지금 쌓인 경험치(carry, 0.01 단위)에서 games경기를 모두 뛰면 능력치마다 몇 점 오르나 (게이지는 오를 때마다 길어지고 99에서 멈춘다)
        public static int[] Project(Player p, IReadOnlyList<int> perGame, IReadOnlyList<int> carry, int games)
        {
            if (games < 0) throw new ArgumentOutOfRangeException(nameof(games), games, "must be >= 0");
            var gains = new int[RatingIds.Count];
            for (int i = 0; i < gains.Length; i++)
            {
                int value = p.Ratings[(RatingId)i];
                long acc = i < carry.Count ? carry[i] : 0;
                acc += (long)perGame[i] * games;
                while (value < RatingIds.Max && acc >= (long)ExpCost(value) * ExpUnit)
                {
                    acc -= (long)ExpCost(value) * ExpUnit;
                    value++;
                    gains[i]++;
                }
            }
            return gains;
        }

        // 옛 세이브의 성장 누적치 (1점 = 10000) → 지금 능력치 게이지의 같은 비율만큼의 경험치
        public static int[] FromLegacyCarry(IReadOnlyList<int> legacy, Player p)
        {
            var carry = new int[RatingIds.Count];
            for (int i = 0; i < carry.Length && i < legacy.Count; i++)
            {
                carry[i] = (int)((long)legacy[i] * ExpCost(p.Ratings[(RatingId)i]) * ExpUnit / LegacyUnitsPerPoint);
            }
            return carry;
        }

        private const int LegacyUnitsPerPoint = 10000;
    }

    // 경기마다 경험치를 쌓고 게이지가 차면 능력치에 반영한다. 남은 경험치는 다음 시즌으로 넘긴다 (Carry)
    internal sealed class GameGrowthTracker
    {
        private readonly int[] _acc = new int[RatingIds.Count];

        public GameGrowthTracker(IReadOnlyList<int>? carry)
        {
            if (carry == null) return;
            for (int i = 0; i < _acc.Length && i < carry.Count; i++) _acc[i] = carry[i];
        }

        public int[] Carry => (int[])_acc.Clone();

        // 옛 규칙: 경기마다 훈련 + 팀 기조 경험치
        public List<RatingGain> AfterGame(League league, Player p, TacticCardId style, IReadOnlyList<TrainingDrill> drills, bool played, int scalePct) =>
            Add(league, p, GameGrowth.ExpPerGame(p, drills, style, played, scalePct, legacy: true));

        // 경험치(0.01 단위)를 쌓고 게이지가 찬 능력치를 올린다
        public List<RatingGain> Add(League league, Player p, int[] gains)
        {
            var result = new List<RatingGain>();
            int[] values = p.Ratings.ToArray();
            bool changed = false;
            for (int i = 0; i < gains.Length; i++)
            {
                if (gains[i] == 0 || values[i] >= RatingIds.Max) continue;
                _acc[i] += gains[i];
                int points = 0;
                while (values[i] < RatingIds.Max && _acc[i] >= GameGrowth.ExpCost(values[i]) * GameGrowth.ExpUnit)
                {
                    _acc[i] -= GameGrowth.ExpCost(values[i]) * GameGrowth.ExpUnit;
                    values[i]++;
                    points++;
                }
                if (values[i] >= RatingIds.Max) _acc[i] = 0;
                result.Add(new RatingGain((RatingId)i, gains[i], points));
                changed |= points > 0;
            }
            if (changed)
            {
                var ratings = new Ratings(values);
                league.ReplacePlayer(p.Developed(p.Age, ratings, Math.Max(p.Potential, Ovr.At(ratings, p.Primary))));
            }
            return result;
        }
    }
}
