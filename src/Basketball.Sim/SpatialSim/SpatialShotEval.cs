using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 어떤 자리에서 쏘면 얼마나 들어가나. 기존 ShotModel·SkillEffects 공식에 수비 거리 가감만 더한다.
    // 판단(기대 득점 추정)과 실제 슛이 같은 계산을 쓴다
    internal static class SpatialShotEval
    {
        public static int ContestBp(ShotKind kind, int dist)
        {
            switch (kind)
            {
                case ShotKind.Three:
                    return dist < 20 ? SpatialTuning.ThreeContestTight : dist < 40 ? SpatialTuning.ThreeContestNear
                        : dist < 80 ? SpatialTuning.ThreeContestOpen : SpatialTuning.ThreeContestWide;
                case ShotKind.Mid:
                    return dist < 20 ? SpatialTuning.MidContestTight : dist < 40 ? SpatialTuning.MidContestNear
                        : dist < 80 ? SpatialTuning.MidContestOpen : SpatialTuning.MidContestWide;
                default:
                    return dist < 20 ? SpatialTuning.RimContestTight : dist < 40 ? SpatialTuning.RimContestNear
                        : dist < 80 ? SpatialTuning.RimContestOpen : SpatialTuning.RimContestWide;
            }
        }

        private static int DistanceBp(PlayerState shooter, ShotKind kind, int rim)
        {
            if (kind != ShotKind.Three) return 0;
            int over = rim - Court.ThreeArc - 10;
            if (over <= 0) return 0;
            int penalty = over * SpatialTuning.ThreeDeepPenaltyPerUnit;
            return shooter.Has(SkillId.DeepThree) ? -penalty / 2 : -penalty;
        }

        // 속공 마무리: 달려온 공격이고 골대 앞에 수비가 하나 이하다
        public static bool IsBreak(SpatialWorld w, int x, int y) => IsBreak(w, x, y, Court.ToRim(x, y));

        private static bool IsBreak(SpatialWorld w, int x, int y, int rim) =>
            w.Push && w.AgeDs <= SpatialTuning.BreakWindowDs && rim <= SpatialTuning.BreakFinishDist && w.DefendersAhead(x, y) <= 1;

        // 한 자리·한 슈터의 슛 계산 중 수비 영향을 몇 %로 보느냐와 상관없는 부분 (한 번만 구해 두고 같이 쓴다)
        private struct ShotSetup
        {
            public ShotKind Kind;
            public CourtZone Zone;
            public int Contest;
            public PlayerState Defender;
            public bool FastBreak;
            public int Defense;
            public int Extra;   // 스킬 + 먼 3점 감점 (붙은 수비 가감은 빼고)
        }

        // needZone이 false면 구역은 코너 3점 스킬을 볼 때만 구한다 (구역을 돌려줄 필요가 없는 기대 득점 계산)
        private static ShotSetup Setup(SpatialWorld w, PlayerState shooter, int x, int y, PlayerState? passer, bool needZone)
        {
            var s = new ShotSetup();
            int rim = Court.ToRim(x, y);
            s.Kind = Court.KindAt(x, y, rim, w.RimRangeNow);
            s.Zone = s.Kind == ShotKind.Rim ? CourtZone.Rim
                : needZone || (s.Kind == ShotKind.Three && shooter.Has(SkillId.CornerSniper)) ? Court.ZoneAt(x, y, rim, w.RimRangeNow)
                : CourtZone.Rim;   // 코너 3점 스킬만 구역을 본다: 그 경우가 아니면 쓰지 않는 값
            int slot = w.Nearest(w.DefSide, x, y, out s.Contest);
            s.Defender = w.Def.Court[slot];
            s.FastBreak = IsBreak(w, x, y, rim);

            s.Defense = s.Contest >= SpatialTuning.OpenDefenseDist ? SimTuning.RatingBaseline
                : s.Kind == ShotKind.Rim ? ShotModel.RimDefense(s.Defender) : ShotModel.PerimeterDefense(s.Defender);
            if (s.Kind == ShotKind.Rim && shooter.Has(SkillId.PostMove)) s.Defense -= SkillEffects.PostMoveDefense;
            s.Extra = SkillEffects.MakeBp(w.G, w.Off, w.Def, shooter, passer, s.Defender, s.Kind, s.Zone) + DistanceBp(shooter, s.Kind, rim);
            if (s.Kind == ShotKind.Three && w.ThreeBalance) s.Extra -= ThreeRatingDamp(shooter[RatingId.Three]);
            if (s.Kind == ShotKind.Rim && w.Bal.SwitchCardRimMakePct != 100 && DefendsWithSwitchCard(w))
                s.Extra -= SwitchCardRimMakeBp * (100 - w.Bal.SwitchCardRimMakePct) / 100;   // 규칙 판 19: 미스매치 스위치가 없으니 그 대가도 뺀다
            return s;
        }

        private static readonly int SwitchCardRimMakeBp = TacticCatalog.Get(TacticCardId.SwitchDefense).Opponent.RimMakeBp;

        private static bool DefendsWithSwitchCard(SpatialWorld w)
        {
            foreach (TacticCardId c in w.Def.ActiveCards(w.G.Period))
            {
                if (c == TacticCardId.SwitchDefense) return true;
            }
            return false;
        }

        private static int Chance(SpatialWorld w, PlayerState shooter, in ShotSetup s, int contestSeenPct) =>
            ShotModel.MakeChance(w.G, w.Off, shooter, s.Kind, s.Defense, s.FastBreak, s.Extra + ContestBp(s.Kind, s.Contest) * contestSeenPct / 100);

        // (x, y)에서 shooter가 쏠 때 성공률 (bp)
        public static int MakeBp(SpatialWorld w, PlayerState shooter, int x, int y, PlayerState? passer,
            out ShotKind kind, out CourtZone zone, out int contest, out PlayerState defender, out bool fastBreak, int contestSeenPct = 100)
        {
            ShotSetup s = Setup(w, shooter, x, y, passer, needZone: true);
            kind = s.Kind;
            zone = s.Zone;
            contest = s.Contest;
            defender = s.Defender;
            fastBreak = s.FastBreak;
            return Chance(w, shooter, s, contestSeenPct);
        }

        // 규칙 판 16: 공 가진 선수가 느끼는 자기 슛의 기대 득점. 붙은 수비의 영향을 농구 IQ만큼만 보고 (IQ 60 이상은 다 본다), 판단마다 IQ가 낮을수록 흔들린다.
        // 느끼는 값과 실제 값은 붙은 수비 가감만 다르다: 자리·수비·스킬 계산은 한 번만 한다
        public static int SensedPoints(SpatialWorld w, PlayerState shooter, int x, int y, PlayerState? passer, out ShotKind kind, out int contest, out int rawPoints)
        {
            int iq = shooter[RatingId.IQ];
            int seen = System.Math.Min(100, 100 - (SpatialTuning.ShotSenseFullIq - iq) * SpatialTuning.ShotSenseContestPerIq);
            ShotSetup s = Setup(w, shooter, x, y, passer, needZone: false);
            kind = s.Kind;
            contest = s.Contest;
            int ev = PointsOf(w, kind, Chance(w, shooter, s, seen), out _);
            if (kind == ShotKind.Three) ev -= ThreeShareCost(w, shooter);
            PointsOf(w, kind, Chance(w, shooter, s, 100), out rawPoints);   // 진단의 "쏠 만한 슛"은 실제 성공률로 센다
            int spread = System.Math.Max(0, 100 - iq) * SpatialTuning.ShotSenseNoisePerIq;
            return spread == 0 ? ev : ev + w.G.Rng.NextInclusive(-spread, spread);
        }

        // 기대 득점 × 1000
        public static int ExpectedPoints(SpatialWorld w, PlayerState shooter, int x, int y, PlayerState? passer, out ShotKind kind, out int contest) =>
            ExpectedPoints(w, shooter, x, y, passer, out kind, out contest, out _);

        // rawPoints: 성향·카드를 빼고 실제 성공률로 계산한 기대 득점 × 1000
        public static int ExpectedPoints(SpatialWorld w, PlayerState shooter, int x, int y, PlayerState? passer, out ShotKind kind, out int contest, out int rawPoints, int contestSeenPct = 100)
        {
            ShotSetup s = Setup(w, shooter, x, y, passer, needZone: false);
            kind = s.Kind;
            contest = s.Contest;
            int ev = PointsOf(w, kind, Chance(w, shooter, s, contestSeenPct), out rawPoints);
            return kind == ShotKind.Three ? ev - ThreeShareCost(w, shooter) : ev;
        }

        // 규칙 판 31: 3점 능력치가 높을수록 성공률이 덜 오르게 (bp, 뺄 값). 능력치 90 → 990
        public static int ThreeRatingDamp(int rating) =>
            System.Math.Max(0, rating - SimTuning.RatingBaseline) * SpatialTuning.ThreeBalanceSlopeBp
            + System.Math.Max(0, rating - SpatialTuning.ThreeBalanceEliteRating) * SpatialTuning.ThreeBalanceEliteBp;

        // 규칙 판 31: 이번 경기 3점을 많이 던진 선수는 3점을 덜 고른다 (기대 득점 ×1000에서 뺄 값)
        public static int ThreeShareCost(SpatialWorld w, PlayerState shooter) =>
            w.ThreeBalance ? System.Math.Max(0, shooter.Line.Tpa - SpatialTuning.ThreeBalanceFreeAttempts) * SpatialTuning.ThreeBalanceExtraAttemptCost : 0;

        // 성공률 → 기대 득점 (성향·카드 선호를 더한다). rawPoints는 더하기 전
        private static int PointsOf(SpatialWorld w, ShotKind kind, int bp, out int rawPoints)
        {
            int points = kind == ShotKind.Three ? 3 : 2;
            int ev = bp * points / 10;
            rawPoints = ev;
            // 작전 카드의 슛 비중: 그 슛을 그만큼 더 좋게 본다
            // 작전 카드와 팀 성향이 슛 종류의 선호를 더한다
            if (kind == ShotKind.Three) ev += (w.ThreeBalance ? SpatialTuning.ThreeBalanceTaste : 0) + (OffenseAi.ClutchNeedThree(w) ? SpatialTuning.ClutchThreeTaste : 0) +CardThreeLean(w, ev) + w.Bal.ThreeTaste + (w.ReactiveDefense ? SpatialTuning.ThreeTasteV16Extra : 0) + w.OffStyle.ThreeTaste;
            else if (kind == ShotKind.Rim) ev += ev * w.Off.Mods.RimRateBp / w.Bal.CardShotRateDivisor + SpatialTuning.RimTaste + w.OffStyle.RimTaste;
            else ev += SpatialTuning.MidTaste;
            return ev;
        }

        private static readonly int ZoneCardThreeRateBp = TacticCatalog.Get(TacticCardId.ZoneDefense).Opponent.ThreeRateBp;

        // 카드의 3점 비중 → 3점 선호. 규칙 판 19부터 존 디펜스가 상대에게 주는 3점 비중만 따로 나눈다 (존은 판 18 세기 그대로)
        private static int CardThreeLean(SpatialWorld w, int ev)
        {
            int rate = w.Off.Mods.ThreeRateBp;
            if (!w.ZoneDefense || w.Bal.ZoneCardShotRateDivisor == w.Bal.CardShotRateDivisor) return ev * rate / w.Bal.CardShotRateDivisor;
            return ev * (rate - ZoneCardThreeRateBp) / w.Bal.CardShotRateDivisor + ev * ZoneCardThreeRateBp / w.Bal.ZoneCardShotRateDivisor;
        }
    }
}
