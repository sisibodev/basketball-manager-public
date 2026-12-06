using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 선수 선택·슛 선택·성공률·리바운드 확률 공식. 상태를 바꾸지 않는 순수 계산만 둔다
    internal static class ShotModel
    {
        // ── 선수 선택 가중치 ──

        // 공격 사용률. 득점 능력이 높을수록 공을 더 많이 쥔다 (제곱 비례 + 바닥값: 슈퍼스타 한 명이 슛을 독식하지 않게)
        public static long UsageWeight(PlayerState p)
        {
            int best = Effective(Max3(RimOffense(p), p[RatingId.MidRange], p[RatingId.Three]), SimTuning.EliteUsageSlopePct);
            int score = (best * 2 + p[RatingId.Dribble] + p[RatingId.IQ]) / 4;
            return (long)score * score + SimTuning.UsageFloor;
        }

        public static long PassWeight(PlayerState p) => Sq(p[RatingId.Pass]) * p.Style.PassPct / 100;

        public static long StealWeight(PlayerState p) => SkillEffects.Times(Sq(StealRating(p)), p, SkillId.StealMaster, 130) * p.Style.StealPct / 100;

        // 공을 뺏는 능력: 스틸에 대인 수비를 섞는다
        public static int StealRating(PlayerState p) => (p[RatingId.Steal] * 2 + p[RatingId.PerimeterD]) / 3;

        public static int Handling(PlayerState p) => (p[RatingId.Dribble] + p[RatingId.Pass] + p[RatingId.IQ]) / 3;

        // 턴오버하는 선수: 공을 많이 쥘수록, 핸들링이 낮을수록
        public static long TurnoverWeight(PlayerState p) =>
            ShortHandling(SkillEffects.Times(UsageWeight(p) * System.Math.Max(1, SimTuning.TurnoverProneCeiling - Handling(p)), p, SkillId.BallHandler, 75), p) * p.Style.TurnoverPct / 100;

        public static long BlockWeight(PlayerState p) => SkillEffects.Times(Sq(p[RatingId.Block]) * HeightFactor(p), p, SkillId.BlockGod, 130) * p.Style.BlockPct / 100;

        public static long ReboundWeight(PlayerState p, bool offensive)
        {
            // 능력치에 선형 비례 (제곱이면 리바운드 90짜리 빅맨이 경기당 17개 이상을 독식한다)
            int rating = offensive ? p[RatingId.OffReb] : p[RatingId.DefReb];
            long w = SkillEffects.Times((long)rating * HeightFactor(p), p, SkillId.ReboundMachine, 120);
            return offensive ? SkillEffects.Times(w, p, SkillId.OffensiveRebound, 130) : SkillEffects.Times(w, p, SkillId.BoxOut, 125) * p.Style.DefRebPct / 100;
        }

        // 키 150cm 초과분. 기준을 낮게 잡아 장신 한 명이 리바운드·블록을 독식하지 않게 한다 (최소 5)
        // 포지션 평균에서 벗어난 만큼은 절반만 친다: 포지션과 상관없이 고른 키는 조금의 이점만 준다
        private static long HeightFactor(PlayerState p)
        {
            int mean = Generation.Archetypes.HeightMean(p.Player.Primary);
            return System.Math.Max(5, mean - 150 + (p.Player.HeightCm - mean) / 2);
        }

        // 작은 선수는 공을 잘 다룬다: 190cm 아래로 1cm마다 턴오버 1% 감소
        private const int ShortHeightCm = 190;

        private static long ShortHandling(long weight, PlayerState p) =>
            weight * (100 - System.Math.Max(0, ShortHeightCm - p.Player.HeightCm)) / 100;

        // 일반 파울은 IQ가 낮을수록 잦다
        public static long FoulWeight(PlayerState p) => SkillEffects.Times(100L * (110 - p[RatingId.IQ]), p, SkillId.FoulDiscipline, 70) * p.Style.FoulPct / 100;

        // 규칙 판 8: 파울이 쌓인 선수는 조심한다. 파울을 덜 하는 배율(%)과 그만큼 약해지는 수비 능력
        public static int FoulCautionPct(int fouls) => fouls >= 5 ? 40 : fouls == 4 ? 65 : fouls == 3 ? 85 : 100;

        public static int FoulCautionDefense(int fouls) => fouls >= 5 ? 6 : fouls == 4 ? 4 : fouls == 3 ? 2 : 0;

        public static long CautiousFoulWeight(PlayerState p) => FoulWeight(p) * FoulCautionPct(p.Fouls) / 100;

        // ── 슛 선택 ──

        public static long KindWeight(PlayerState shooter, ShotKind kind, TacticModifiers mods, bool fastBreak, bool roleBased = false)
        {
            long w;
            switch (kind)
            {
                case ShotKind.Rim:
                    w = KindScaled(SimTuning.RimWeight, Effective(RimOffense(shooter), SimTuning.EliteUsageSlopePct), roleBased);
                    w = SkillEffects.Times(Bp.Apply(w, Bp.Scale + mods.RimRateBp), shooter, SkillId.FirstStep, 120);
                    return fastBreak ? w * SimTuning.FastBreakRimMultiplier : w;
                case ShotKind.Mid:
                    return KindScaled(SimTuning.MidWeight, Effective(shooter[RatingId.MidRange], SimTuning.EliteUsageSlopePct), roleBased);
                default:
                    w = KindScaled(SimTuning.ThreeWeight, Effective(shooter[RatingId.Three], SimTuning.EliteUsageSlopePct), roleBased);
                    return SkillEffects.Times(Bp.Apply(w, Bp.Scale + mods.ThreeRateBp), shooter, SkillId.DeepThree, 120);
            }
        }

        // ── 확률 ──

        public static int MakeChance(GameState g, TeamState off, PlayerState shooter, ShotKind kind, int defense, bool fastBreak, int skillBp = 0)
        {
            int baseBp = kind == ShotKind.Rim ? SimTuning.RimMakeBp
                : kind == ShotKind.Mid ? SimTuning.MidMakeBp
                : SimTuning.ThreeMakeBp;
            int offense = Effective(OffenseRating(shooter, kind));
            defense = Effective(defense);

            int bp = baseBp
                + (offense - SimTuning.RatingBaseline) * SimTuning.OffensePerPointBp
                - (defense - SimTuning.RatingBaseline) * SimTuning.DefensePerPointBp;
            bp -= (int)((long)(SimTuning.MaxEnergy - shooter.Energy) * SimTuning.FatigueMakePenaltyMaxBp / SimTuning.MaxEnergy);
            if (off.Side == GameResult.HomeSide) bp += SimTuning.HomeMakeBonusBp;
            if (fastBreak) bp += SimTuning.FastBreakMakeBonusBp;
            if (kind == ShotKind.Rim) bp += off.Mods.RimMakeBp;
            if (kind == ShotKind.Three) bp += off.Mods.ThreeMakeBp;
            if (IsClutch(g, off)) bp += (shooter[RatingId.Clutch] - SimTuning.RatingBaseline) * SimTuning.ClutchPerPointBp;

            return Bp.Clamp(bp + skillBp, SimTuning.MinMakeBp, SimTuning.MaxMakeBp);
        }

        // 규칙 판 9: 이번 경기 야투가 안 풀리면 멘탈에 비례해 성공률을 올린다
        public static int SlumpReliefBp(int fga, int fgm, int mental) =>
            fga - fgm - fgm >= SimTuning.SlumpReliefGap ? mental * SimTuning.SlumpReliefPerMentalBp : 0;

        public static int AssistedChance(ShotKind kind) =>
            kind == ShotKind.Rim ? SimTuning.RimAssistedBp
            : kind == ShotKind.Mid ? SimTuning.MidAssistedBp
            : SimTuning.ThreeAssistedBp;

        // 시즌 규칙 판 4: 수비를 잘하는 선수는 슈팅 파울을 덜 한다. 기준 수비에서 1점마다 1.5%, 위아래 30%까지
        public static int ShootingFoulVs(int foulBp, int defense, int baseline = SimTuning.FoulDefenseBaseline)
        {
            int pct = 100 + (baseline - defense) * SimTuning.FoulPerDefenseTenthPct / 10;
            pct = System.Math.Max(100 - SimTuning.FoulDefenseMaxPct, System.Math.Min(100 + SimTuning.FoulDefenseMaxPct, pct));
            return foulBp * pct / 100;
        }

        public static int ShootingFoulChance(ShotKind kind) =>
            kind == ShotKind.Rim ? SimTuning.RimFoulBp
            : kind == ShotKind.Mid ? SimTuning.MidFoulBp
            : SimTuning.ThreeFoulBp;

        public static int BlockChance(ShotKind kind, PlayerState bestBlocker, PlayerState shooter)
        {
            int baseBp = kind == ShotKind.Rim ? SimTuning.RimBlockBp
                : kind == ShotKind.Mid ? SimTuning.MidBlockBp
                : SimTuning.ThreeBlockBp;
            // 능력치에 선형 비례 (제곱이면 블록 90짜리 한 명이 경기당 5개 이상을 막는다)
            long bp = (long)baseBp * bestBlocker[RatingId.Block] / SimTuning.ReferenceRating;
            return (int)(bp * SkillEffects.BlockPct(kind, bestBlocker, shooter) / 100);
        }

        public static int FreeThrowChance(GameState g, TeamState off, PlayerState shooter)
        {
            int bp = FreeThrowBp(shooter[RatingId.FreeThrow], shooter.Has(SkillId.FreeThrowMaster), g.FreeThrowTouch);
            if (shooter.Has(SkillId.IceVeins) && IsClutch(g, off)) bp += SkillEffects.IceVeinsBp;
            return Bp.Clamp(bp, SimTuning.MinFreeThrowBp, g.FreeThrowTouch ? SimTuning.MaxFreeThrowTouchBp : SimTuning.MaxFreeThrowBp);
        }

        // 자유투 성공률 (클러치 스킬 전): 77.2% + (능력치 − 70) × 0.6%p, 최대 96%.
        // touch (규칙 판 41): 70 위쪽만 1점당 0.75%p, 최대 99% (99 → 99%)
        public static int FreeThrowBp(int rating, bool master, bool touch)
        {
            int diff = rating - SimTuning.FreeThrowReference;
            int perPoint = touch && diff > 0 ? SimTuning.FreeThrowTouchPerPointBp : SimTuning.FreeThrowPerPointBp;
            int bp = SimTuning.FreeThrowBaseBp + diff * perPoint;
            if (master) bp += SkillEffects.FreeThrowMasterBp;
            return Bp.Clamp(bp, SimTuning.MinFreeThrowBp, touch ? SimTuning.MaxFreeThrowTouchBp : SimTuning.MaxFreeThrowBp);
        }

        public static int TurnoverChance(TeamState off, TeamState def)
        {
            int handling = 0;
            foreach (PlayerState p in off.Court) handling += Handling(p);
            handling /= off.Court.Length;
            int steal = AverageSteal(def);

            int bp = SimTuning.TurnoverBaseBp
                - (handling - SimTuning.RatingBaseline) * SimTuning.TurnoverPerHandlingPointBp
                + (steal - SimTuning.RatingBaseline) * SimTuning.TurnoverPerStealPointBp;
            bp = (int)Bp.Apply(bp, Bp.Scale + off.Mods.TurnoverBp);
            return SkillEffects.Any(def, SkillId.PassingLane) ? bp + SkillEffects.PassingLaneBp : bp;
        }

        public static int StealShare(TeamState def) =>
            SimTuning.StealShareBaseBp + (AverageSteal(def) - SimTuning.RatingBaseline) * SimTuning.StealSharePerPointBp;

        private static int AverageSteal(TeamState def)
        {
            int sum = 0;
            foreach (PlayerState p in def.Court) sum += StealRating(p);
            return sum / def.Court.Length;
        }

        public static int OffRebChance(TeamState off, TeamState def, bool afterFreeThrow)
        {
            int baseBp = afterFreeThrow ? SimTuning.OffRebAfterFreeThrowBp : SimTuning.OffRebBaseBp;
            int diff = AverageOf(off, RatingId.OffReb) - AverageOf(def, RatingId.DefReb) + 8; // DefReb가 평균적으로 8 높다
            int bp = baseBp + diff * SimTuning.OffRebPerPointBp + off.Mods.OffRebBp;
            return Bp.Clamp(bp, SimTuning.MinOffRebBp, SimTuning.MaxOffRebBp);
        }

        // ── 수비 매치업 ──

        // 골밑 슛은 코트 위 최고의 림 프로텍터가 막는다
        public static PlayerState RimProtector(TeamState def)
        {
            PlayerState best = def.Court[0];
            int bestValue = int.MinValue;
            foreach (PlayerState p in def.Court)
            {
                int v = RimDefense(p);
                if (v > bestValue)
                {
                    best = p;
                    bestValue = v;
                }
            }
            return best;
        }

        public static int RimDefense(PlayerState p) => (p[RatingId.InsideD] * 2 + p[RatingId.Block]) / 3;

        public static int PerimeterDefense(PlayerState p) => (p[RatingId.PerimeterD] * 3 + p[RatingId.Speed]) / 4;

        public static PlayerState BestBlocker(TeamState def)
        {
            PlayerState best = def.Court[0];
            foreach (PlayerState p in def.Court)
            {
                if (p[RatingId.Block] > best[RatingId.Block]) best = p;
            }
            return best;
        }

        private static int OffenseRating(PlayerState p, ShotKind kind) =>
            kind == ShotKind.Rim ? RimOffense(p)
            : kind == ShotKind.Mid ? p[RatingId.MidRange]
            : p[RatingId.Three];

        private static int RimOffense(PlayerState p) =>
            (p[RatingId.Inside] * 2 + p[RatingId.Strength] + p[RatingId.Jump]) / 4;

        public static bool IsClutch(GameState g, TeamState off)
        {
            if (g.Period < SimTuning.RegulationPeriods || g.RemainingDs > SimTuning.ClutchWindowDs) return false;
            int margin = g.Margin(off);
            return margin <= SimTuning.ClutchMargin && margin >= -SimTuning.ClutchMargin;
        }

        private static int AverageOf(TeamState t, RatingId id)
        {
            int sum = 0;
            foreach (PlayerState p in t.Court) sum += p[id];
            return sum / t.Court.Length;
        }

        // 능력치 세제곱 비례: 잘하는 슛을 더 자주 고른다 (3점 80인 선수의 3점 비중이 50 미만보다 크게 높다)
        private static long Scaled(int weight, int rating) =>
            (long)weight * rating * rating * rating / ((long)SimTuning.ReferenceRating * SimTuning.ReferenceRating * SimTuning.ReferenceRating);

        // 슛 종류 가중치: 규칙 판 4는 네제곱이라 잘하는 슛과 못하는 슛의 차이가 더 크게 난다
        private static long KindScaled(int weight, int rating, bool roleBased)
        {
            if (!roleBased) return Scaled(weight, rating);
            long reference = SimTuning.ReferenceRating;
            return (long)weight * rating * rating * rating * rating / (reference * reference * reference * reference);
        }

        private static long Sq(int v) => (long)v * v;

        // 슛 성공률에 쓰는 능력치: 85를 넘는 부분은 70%만 반영한다 (97짜리 슈터도 현실적인 성공률에 머문다)
        // 공을 잡는 빈도·슛 종류 고르기는 50%만 (특기 하나로 슛을 독식하지 않게)
        public static int Effective(int rating, int slopePct = SimTuning.EliteSlopePct) =>
            rating <= SimTuning.EliteRating ? rating : SimTuning.EliteRating + (rating - SimTuning.EliteRating) * slopePct / 100;

        private static int Max3(int a, int b, int c)
        {
            int m = a > b ? a : b;
            return m > c ? m : c;
        }
    }
}
