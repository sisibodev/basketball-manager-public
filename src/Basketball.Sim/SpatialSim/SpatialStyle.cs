using Basketball.Sim.Coaching;

namespace Basketball.Sim.SpatialSim
{
    // 팀 성향: 같은 판단 점수 위에 얹는 가감. 로스터(AiCoach.TeamProfile)에서 자동으로 나오고, 나중에 감독이 고른 기조로 덮어쓸 수 있다.
    // 빠른 팀은 더 뛰고 더 트랩을 가고, 슈터가 많으면 3점을 좋아하고, 골밑이 센 팀은 포스트와 공격 리바운드를 노리고, 핸들러가 좋으면 픽앤롤을 자주 건다
    internal readonly struct SpatialStyle
    {
        public SpatialStyle(int pushBp, int trapPct, int threeTaste, int rimTaste, int screenBp, int crashRange, int aceUsageBp)
        {
            PushBp = pushBp;
            TrapPct = trapPct;
            ThreeTaste = threeTaste;
            RimTaste = rimTaste;
            ScreenBp = screenBp;
            CrashRange = crashRange;
            AceUsageBp = aceUsageBp;
        }

        public static SpatialStyle Default => new SpatialStyle(0, 100, 0, 0, 0, 0, 0);

        public int PushBp { get; }      // 속공 확률 가산
        public int TrapPct { get; }     // 트랩 확률 배율 (100 = 보통)
        public int ThreeTaste { get; }  // 3점 기대 득점 가산
        public int RimTaste { get; }    // 골밑 기대 득점 가산
        public int ScreenBp { get; }    // 픽앤롤 확률 가산
        public int CrashRange { get; }  // 공격 리바운드로 뛰어드는 거리 가산
        public int AceUsageBp { get; }  // 에이스 사용 가산

        public static SpatialStyle From(TeamProfile p) => new SpatialStyle(
            Clamp((p.Speed - SpatialTuning.StyleSpeedReference) * SpatialTuning.StylePushPerPoint, -SpatialTuning.StylePushMax, SpatialTuning.StylePushMax),
            Clamp(100 + (p.Speed - SpatialTuning.StyleSpeedReference) * SpatialTuning.StyleTrapPerPoint, SpatialTuning.StyleTrapMinPct, SpatialTuning.StyleTrapMaxPct),
            Clamp((p.Three - SpatialTuning.StyleThreeReference) * SpatialTuning.StyleTastePerPoint, -SpatialTuning.StyleTasteMax, SpatialTuning.StyleTasteMax),
            Clamp((p.RimOffense - SpatialTuning.StyleRimReference) * SpatialTuning.StyleTastePerPoint, -SpatialTuning.StyleTasteMax, SpatialTuning.StyleTasteMax),
            Clamp((p.Handling - SpatialTuning.StyleHandlingReference) * SpatialTuning.StyleScreenPerPoint, -SpatialTuning.StyleScreenMax, SpatialTuning.StyleScreenMax),
            Clamp((p.RimOffense - SpatialTuning.StyleRimReference) * SpatialTuning.StyleCrashPerPoint, -SpatialTuning.StyleCrashMax, SpatialTuning.StyleCrashMax),
            Clamp((p.AceGap - SpatialTuning.StyleAceGapReference) * SpatialTuning.StyleAcePerPoint, 0, SpatialTuning.StyleAceMax));

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
