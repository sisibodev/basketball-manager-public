using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 주간 팀 훈련 (브리프 6.1). Balanced = 변화 없음 (AI 기본값)
    public enum TrainingFocus
    {
        Balanced,
        Shooting,     // 포지션별: 가드 3점·미드레인지, SF 3점·미드레인지·골밑, 빅맨 골밑·미드레인지 (+ 모두 자유투)
        Defense,      // 외곽·골밑 수비, 스틸, 블록
        Conditioning, // 체력, 스피드, 힘 + 컨디션 회복
        Playmaking,   // 패스, 드리블, IQ
        Rebounding,   // 공격·수비 리바운드, 점프
    }

    public enum TrainingIntensity
    {
        Light,  // 성장 절반, 컨디션 +
        Normal,
        Hard,   // 성장 1.5배, 컨디션 -, 경기 중 부상 위험 ×1.25
    }

    public sealed class TrainingPlan
    {
        public TrainingPlan(TrainingFocus focus, TrainingIntensity intensity)
        {
            Focus = focus;
            Intensity = intensity;
        }

        public static TrainingPlan Default { get; } = new TrainingPlan(TrainingFocus.Balanced, TrainingIntensity.Normal);

        public TrainingFocus Focus { get; }
        public TrainingIntensity Intensity { get; }

        // 이 분야 훈련으로 오르는 능력치 (Balanced는 없음). 슈팅은 가드 기준 (포지션별은 아래)
        public static IReadOnlyList<RatingId> RatingsFor(TrainingFocus focus) => TrainingTracker.RatingsFor(focus);

        // 이 포지션 선수가 이 분야 훈련으로 올리는 능력치
        public static IReadOnlyList<RatingId> RatingsFor(TrainingFocus focus, Position position) => TrainingTracker.RatingsFor(focus, position);

        // 감독 팀 기조(작전 카드)로 매주 조금씩 오르는 능력치
        public static IReadOnlyList<RatingId> StyleRatingsFor(TacticCardId style, int rules = SeasonRules.Current) => TrainingTracker.StyleRatingsFor(style, rules);
    }

    // 주마다 집중 능력치를 조금 올리고 나머지를 아주 조금 내린다 (성장을 어디로 쏠리게 할지 고르는 것. 공짜 성장이 아니다).
    // 예외: 감독 팀은 팀 기조 능력치 2개가 주당 0.05점씩 더 오른다.
    // 규칙 판 21부터는 모든 팀이 기조 능력치를 나이별로 키우고 나머지 능력치를 그 1/8씩 내린다 (공짜 성장이 아니다).
    // 0.01점 단위로 쌓아 두었다가 1점이 되면 실제 능력치에 반영한다
    internal sealed class TrainingTracker
    {
        public const int DaysPerWeek = 7;
        private const int YoungAge = 23;
        private const int PrimeAge = 27;
        private const int YoungGain = 30; // 주당 0.30점
        private const int PrimeGain = 20;
        private const int VeteranGain = 10;
        private const int UnitsPerPoint = 100;
        private const int OtherRatingsShareDivisor = 4; // 나머지 능력치는 집중 능력치 이득의 1/4씩 내린다
        private const int StyleGain = 5;                // 팀 기조 능력치는 나이·강도와 무관하게 주당 0.05점 (판 20까지)
        private const int YoungStyleGain = 12;          // 판 21: 23세 이하 주당 0.12점
        private const int PrimeStyleGain = 8;           // 24~27세 0.08점
        private const int VeteranStyleGain = 4;         // 28세 이상 0.04점
        private const int StyleSpillDivisor = 8;        // 판 21: 나머지 능력치는 기조 성장의 1/8씩 내린다
        public const int HardConditionCostBp = 300;
        public const int LightConditionBonusBp = 300;
        public const int ConditioningRecoveryBp = 150;
        public const int HardInjuryRiskBp = 12500;           // Hard 훈련 팀은 경기 중 부상 위험 ×1.25 (브리프 6.1)

        public static int InjuryRiskBp(TrainingPlan plan) => plan.Intensity == TrainingIntensity.Hard ? HardInjuryRiskBp : Bp.Scale;

        private static readonly Dictionary<TrainingFocus, RatingId[]> FocusRatings = new Dictionary<TrainingFocus, RatingId[]>
        {
            [TrainingFocus.Shooting] = new[] { RatingId.Three, RatingId.MidRange, RatingId.FreeThrow },
            [TrainingFocus.Defense] = new[] { RatingId.PerimeterD, RatingId.InsideD, RatingId.Steal, RatingId.Block },
            [TrainingFocus.Conditioning] = new[] { RatingId.Stamina, RatingId.Speed, RatingId.Strength },
            [TrainingFocus.Playmaking] = new[] { RatingId.Pass, RatingId.Dribble, RatingId.IQ },
            [TrainingFocus.Rebounding] = new[] { RatingId.OffReb, RatingId.DefReb, RatingId.Jump },
        };

        // 훈련으로 올릴 수 없는 능력치는 다른 훈련 때문에 내려가지도 않는다
        private static readonly RatingId[] NeverDeclines = { RatingId.Clutch, RatingId.Mental };

        private static readonly Dictionary<TacticCardId, RatingId[]> StyleRatings = new Dictionary<TacticCardId, RatingId[]>
        {
            [TacticCardId.ThreePointFocus] = new[] { RatingId.Three, RatingId.MidRange },
            [TacticCardId.RunAndGun] = new[] { RatingId.Speed, RatingId.Stamina },
            [TacticCardId.AceIsolation] = new[] { RatingId.Dribble, RatingId.MidRange },
            [TacticCardId.ZoneDefense] = new[] { RatingId.InsideD, RatingId.Block },
            [TacticCardId.FullCourtPress] = new[] { RatingId.Steal, RatingId.Speed },
            [TacticCardId.RotationExpansion] = new[] { RatingId.Stamina, RatingId.IQ },
            [TacticCardId.BoxAndOne] = new[] { RatingId.PerimeterD, RatingId.Steal },
            [TacticCardId.PostUpFocus] = new[] { RatingId.Inside, RatingId.Strength },
            [TacticCardId.TempoDown] = new[] { RatingId.IQ, RatingId.Pass },
            [TacticCardId.ReboundFocus] = new[] { RatingId.OffReb, RatingId.DefReb },
            [TacticCardId.SwitchDefense] = new[] { RatingId.PerimeterD, RatingId.InsideD },
        };

        // 투맨 게임은 규칙 판 7부터 기조 능력치가 있다 (옛 세이브는 그대로)
        private static readonly RatingId[] TwoManRatings = { RatingId.Dribble, RatingId.Pass };

        // 이 나이 선수가 한 주에 기조 능력치를 키우는 양 (0.01점)
        internal static int StyleGainFor(int age, int rules)
        {
            if (rules < SeasonRules.StyleGrowth) return StyleGain;
            return age <= YoungAge ? YoungStyleGain : age <= PrimeAge ? PrimeStyleGain : VeteranStyleGain;
        }

        public static IReadOnlyList<RatingId> StyleRatingsFor(TacticCardId style, int rules = SeasonRules.Current)
        {
            if (style == TacticCardId.TwoManGame && rules >= SeasonRules.GrowthBoost) return TwoManRatings;
            return StyleRatings.TryGetValue(style, out RatingId[]? ids) ? ids : Array.Empty<RatingId>();
        }

        private readonly Dictionary<int, int[]> _tenths = new Dictionary<int, int[]>();

        // 세이브: 1점이 안 된 누적치 (선수 Id 순)
        public Saves.TrainingAccSave[] Capture()
        {
            var ids = new List<int>(_tenths.Keys);
            ids.Sort();
            return ids.ConvertAll(id => new Saves.TrainingAccSave { PlayerId = id, Values = (int[])_tenths[id].Clone() }).ToArray();
        }

        public void Load(IReadOnlyList<Saves.TrainingAccSave> saved)
        {
            _tenths.Clear();
            foreach (Saves.TrainingAccSave s in saved)
            {
                var acc = new int[RatingIds.Count];
                for (int i = 0; i < acc.Length && i < s.Values.Length; i++) acc[i] = s.Values[i];
                _tenths[s.PlayerId] = acc;
            }
        }

        // 슈팅 훈련은 포지션마다 오르는 슛이 다르다 (자유투는 공통)
        private static readonly RatingId[] WingShooting = { RatingId.Three, RatingId.MidRange, RatingId.Inside, RatingId.FreeThrow };
        private static readonly RatingId[] BigShooting = { RatingId.Inside, RatingId.MidRange, RatingId.FreeThrow };

        public static IReadOnlyList<RatingId> RatingsFor(TrainingFocus focus) =>
            FocusRatings.TryGetValue(focus, out RatingId[]? ids) ? ids : Array.Empty<RatingId>();

        public static IReadOnlyList<RatingId> RatingsFor(TrainingFocus focus, Position position)
        {
            if (focus != TrainingFocus.Shooting) return RatingsFor(focus);
            if (position == Position.SF) return WingShooting;
            if (position == Position.PF || position == Position.C) return BigShooting;
            return RatingsFor(focus);
        }

        // 한 주 훈련: 팀 로스터 순서로 처리해 결정론을 지킨다. 컨디션 변화량(bp)을 돌려준다.
        // playerFocus: 선수 개인 훈련 분야 (Balanced면 팀 훈련 분야를 따른다). style: 기조로 훈련할 팀의 기조 (없으면 null).
        // excludedPlayerId: 기조 훈련을 받지 않는 선수 (육성 모드 내 선수, -1 = 없음)
        public int Week(League league, Team team, TrainingPlan plan, Func<int, TrainingFocus>? playerFocus = null, TacticCardId? style = null,
            int rules = SeasonRules.Current, int excludedPlayerId = -1)
        {
            IReadOnlyList<RatingId> styleRatings = style.HasValue ? StyleRatingsFor(style.Value, rules) : Array.Empty<RatingId>();
            foreach (Player p in new List<Player>(team.Roster))
            {
                TrainingFocus own = playerFocus?.Invoke(p.Id) ?? TrainingFocus.Balanced;
                TrainingFocus focus = own != TrainingFocus.Balanced ? own : plan.Focus;
                IReadOnlyList<RatingId> mine = p.Id == excludedPlayerId ? Array.Empty<RatingId>() : styleRatings;
                if (focus == TrainingFocus.Balanced && mine.Count == 0) continue;
                Train(league, p, focus, plan.Intensity, mine, rules);
            }
            int condition = plan.Intensity == TrainingIntensity.Hard ? -HardConditionCostBp
                : plan.Intensity == TrainingIntensity.Light ? LightConditionBonusBp
                : 0;
            if (plan.Focus == TrainingFocus.Conditioning) condition += ConditioningRecoveryBp;
            return condition;
        }

        private void Train(League league, Player p, TrainingFocus focusId, TrainingIntensity intensity, IReadOnlyList<RatingId> styleRatings, int rules)
        {
            int gain = p.Age <= YoungAge ? YoungGain : p.Age <= PrimeAge ? PrimeGain : VeteranGain;
            gain = intensity == TrainingIntensity.Hard ? gain * 3 / 2
                : intensity == TrainingIntensity.Light ? gain / 2
                : gain;

            if (!_tenths.TryGetValue(p.Id, out int[]? acc))
            {
                acc = new int[RatingIds.Count];
                _tenths[p.Id] = acc;
            }
            if (focusId != TrainingFocus.Balanced)
            {
                var focus = RatingsFor(focusId, p.Primary);
                for (int i = 0; i < acc.Length; i++)
                {
                    var id = (RatingId)i;
                    if (Contains(focus, id)) acc[i] += gain * OtherRatingsShareDivisor;
                    else if (!Contains(NeverDeclines, id)) acc[i] -= gain;
                }
            }
            AddStyle(acc, StyleGainFor(p.Age, rules), styleRatings, spill: rules >= SeasonRules.StyleGrowth);
            Apply(league, p, acc);
        }

        // 기조 능력치를 키우고, spill이면 나머지 능력치(클러치·멘탈 제외)를 그 1/8씩 내린다
        private static void AddStyle(int[] acc, int gain, IReadOnlyList<RatingId> styleRatings, bool spill)
        {
            if (styleRatings.Count == 0) return;
            int units = gain * OtherRatingsShareDivisor;
            for (int i = 0; i < acc.Length; i++)
            {
                var id = (RatingId)i;
                if (Contains(styleRatings, id)) acc[i] += units;
                else if (spill && !Contains(NeverDeclines, id)) acc[i] -= units / StyleSpillDivisor;
            }
        }

        // 판 21: 정규 시즌이 끝날 때 1점이 안 된 누적치를 그 크기만큼의 확률로 1점 반영하고 비운다 (선수 Id 순, 능력치 순으로 난수를 쓴다)
        public void Settle(League league, Rng rng)
        {
            const int perPoint = UnitsPerPoint * OtherRatingsShareDivisor;
            var ids = new List<int>(_tenths.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                int[] acc = _tenths[id];
                Player? p = league.FindPlayer(id);
                int[]? values = p?.Ratings.ToArray();
                bool changed = false;
                for (int i = 0; i < acc.Length; i++)
                {
                    if (acc[i] == 0) continue;
                    bool hit = rng.NextInt(perPoint) < Math.Abs(acc[i]);
                    if (hit && values != null)
                    {
                        values[i] += Math.Sign(acc[i]);
                        changed = true;
                    }
                }
                if (changed) Replace(league, p!, new Ratings(values!));
            }
            _tenths.Clear();
        }

        private static bool Contains(IReadOnlyList<RatingId> ids, RatingId id)
        {
            foreach (RatingId x in ids)
            {
                if (x == id) return true;
            }
            return false;
        }

        // 쌓인 값이 ±1점(= 누적 ±400, 4배 스케일)을 넘으면 실제 능력치에 반영
        private static void Apply(League league, Player p, int[] acc)
        {
            const int perPoint = UnitsPerPoint * OtherRatingsShareDivisor;
            int[] values = p.Ratings.ToArray();
            bool changed = false;
            for (int i = 0; i < acc.Length; i++)
            {
                int points = acc[i] / perPoint;
                if (points == 0) continue;
                values[i] += points;
                acc[i] -= points * perPoint;
                changed = true;
            }
            if (!changed) return;
            Replace(league, p, new Ratings(values));
        }

        private static void Replace(League league, Player p, Ratings ratings) =>
            league.ReplacePlayer(p.Developed(p.Age, ratings, Math.Max(p.Potential, Ovr.At(ratings, p.Primary))));
    }
}
