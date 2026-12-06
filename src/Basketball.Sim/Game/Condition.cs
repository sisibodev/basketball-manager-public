using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 컨디션 화면 단계 (스타팅 소개·경기 세부 정보의 아이콘)
    public enum ConditionTier
    {
        Best,
        Good,
        Normal,
        Tired,
        Exhausted,
    }

    // 경기 간 누적 컨디션 (bp, 10000 = 100%). 시즌이 관리하고 경기 시작 시 GameSetup으로 넘어온다.
    // 컨디션이 낮으면 신체 능력치(스피드·점프 등)가 크게, 기술 능력치가 조금 떨어지고 경기 시작 체력도 낮아진다
    public static class Condition
    {
        public const int Full = Bp.Scale;
        public const int Min = 4000;

        // 컨디션 결손 1bp당 능력치 감소율 (bp). 결손 1500(=85%)이면 신체 -4.5%, 기술 -1.8%
        public const int PhysicalPenaltyPerDeficit = 3000;
        public const int SkillPenaltyPerDeficit = 1200;

        // 결손 1bp당 경기 시작 체력 감소 (GameState 체력 단위). 85%면 -6000/100000
        public const int StartEnergyPenaltyPerDeficit = 4;

        public static int Clamp(int conditionBp) => Bp.Clamp(conditionBp, Min, Full);

        // 화면에 보이는 % (내림)
        public static int Percent(int conditionBp) => conditionBp / 100;

        // 화면용 단계: 최상 96%+, 좋음 88~95, 보통 80~87, 지침 70~79, 탈진 70 미만
        public static ConditionTier TierOf(int conditionBp)
        {
            int pct = Percent(conditionBp);
            if (pct >= 96) return ConditionTier.Best;
            if (pct >= 88) return ConditionTier.Good;
            if (pct >= 80) return ConditionTier.Normal;
            if (pct >= 70) return ConditionTier.Tired;
            return ConditionTier.Exhausted;
        }

        // hurt: 판 35 통증 (모든 능력치 −5%를 컨디션 감소 위에 곱한다)
        internal static int[] EffectiveRatings(Ratings ratings, int conditionBp, bool hurt = false)
        {
            int deficit = Full - Clamp(conditionBp);
            int physicalBp = Bp.Scale - (int)Bp.Apply(deficit, PhysicalPenaltyPerDeficit);
            int skillBp = Bp.Scale - (int)Bp.Apply(deficit, SkillPenaltyPerDeficit);
            if (hurt)
            {
                physicalBp = (int)Bp.Apply(physicalBp, PlayingHurt.RatingBp);
                skillBp = (int)Bp.Apply(skillBp, PlayingHurt.RatingBp);
            }

            var values = new int[RatingIds.Count];
            for (int i = 0; i < values.Length; i++)
            {
                var id = (RatingId)i;
                int mul = RatingIds.IsPhysical(id) ? physicalBp : skillBp;
                values[i] = (int)Bp.Apply(ratings[id], mul);
            }
            return values;
        }

        internal static int StartEnergy(int conditionBp) =>
            SimTuning.MaxEnergy - (Full - Clamp(conditionBp)) * StartEnergyPenaltyPerDeficit;
    }
}
