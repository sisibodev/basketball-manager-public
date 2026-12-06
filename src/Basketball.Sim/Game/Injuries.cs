using Basketball.Sim.Core;

namespace Basketball.Sim.Game
{
    // 경기 중 발생한 부상 1건. GamesOut = 이후 결장할 경기 수 (시즌이 관리한다)
    public readonly struct InjuryReport
    {
        public InjuryReport(int playerId, int side, int gamesOut, int timeDs)
        {
            PlayerId = playerId;
            Side = side;
            GamesOut = gamesOut;
            TimeDs = timeDs;
        }

        public int PlayerId { get; }
        public int Side { get; }
        public int GamesOut { get; }
        public int TimeDs { get; }
    }

    // 포제션마다 코트 위 선수 10명에게 부상 판정. 컨디션이 낮을수록 위험이 커진다.
    // 기준: 팀당 경기당 약 0.25건, 평균 결장 약 6경기 → 팀마다 늘 1~2명이 빠져 있는 수준
    internal static class Injuries
    {
        // 선수 1명·포제션 1회당 100만분율. 경기당 포제션 ~200회 × 코트 10명 = 2000회 판정 → 경기당 약 0.5건 (팀당 0.25)
        public const int PerPossessionPpm = 250;
        public const int LowerPerPossessionPpm = 120;     // 규칙 판 16: 팀당 경기마다 약 0.12건 (주전이 한 시즌에 약 1.4번 다친다)
        public const int ConditionRiskPerDeficit = 20000; // 컨디션 결손 1bp당 위험 +2bp (85%면 ×1.3)

        // 결장 경기 수 분포: 55% 1~3, 30% 4~10, 12% 11~30, 3% 31~82
        private static readonly int[] SeverityCumulativeBp = { 5500, 8500, 9700, Bp.Scale };
        private static readonly int[] SeverityMinGames = { 1, 4, 11, 31 };
        private static readonly int[] SeverityMaxGames = { 3, 10, 30, 82 };

        private const int IronBodyPct = 60;

        // 규칙 판 17: 체력(기본 능력치) 60 기준 1당 위험 1% 증감. 40 → 120%, 80 → 80%, 99 → 61%
        private const int StaminaRiskPivot = 60;
        private const int MinStaminaRiskPct = 60;
        private const int MaxStaminaRiskPct = 130;

        internal static int StaminaRiskPct(Model.Player p) =>
            Bp.Clamp(100 - (p.Ratings[Model.RatingId.Stamina] - StaminaRiskPivot), MinStaminaRiskPct, MaxStaminaRiskPct);

        public static void Roll(GameState g)
        {
            if (!g.InjuriesEnabled) return;
            foreach (TeamState t in g.Teams)
            {
                for (int slot = 0; slot < t.Court.Length; slot++)
                {
                    PlayerState p = t.Court[slot];
                    if (p.IsOut) continue;
                    int risk = RiskPpm(p, t.InjuryRiskBp, g.InjuryPpm);
                    if (g.StaminaInjuryCare) risk = risk * StaminaRiskPct(p.Player) / 100;
                    if (p.Has(Model.SkillId.IronBody)) risk = risk * IronBodyPct / 100;
                    if (g.Rng.NextInt(1_000_000) < risk) Injure(g, t, p);
                }
            }
        }

        // teamRiskBp: 팀 배율 (훈련 강도). 10000 = 기본
        internal static int RiskPpm(PlayerState p, int teamRiskBp = Bp.Scale, int basePpm = PerPossessionPpm)
        {
            int deficit = Condition.Full - p.ConditionBp;
            long risk = Bp.Apply(basePpm, Bp.Scale + (int)Bp.Apply(deficit, ConditionRiskPerDeficit));
            return (int)Bp.Apply(risk, teamRiskBp);
        }

        internal static int DrawGamesOut(Rng rng)
        {
            int roll = rng.NextInt(Bp.Scale);
            for (int i = 0; i < SeverityCumulativeBp.Length; i++)
            {
                if (roll < SeverityCumulativeBp[i]) return rng.NextInclusive(SeverityMinGames[i], SeverityMaxGames[i]);
            }
            return SeverityMaxGames[SeverityMaxGames.Length - 1];
        }

        private static void Injure(GameState g, TeamState t, PlayerState p)
        {
            p.Injured = true;
            p.Line.Injured = true;
            int gamesOut = DrawGamesOut(g.Rng);
            g.AddInjury(new InjuryReport(p.Player.Id, t.Side, gamesOut, g.NowDs));
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Injury, t.Side, p.Player.Id));
            Rotation.Check(g, t, forcedOnly: true); // 다친 선수만 즉시 교체
        }
    }
}
