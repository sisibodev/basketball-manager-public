using Basketball.Sim.Core;

namespace Basketball.Sim.Game
{
    // 이벤트에 붙일 대략적 위치. 연출 전용 난수(GameState.Cosmetic)만 쓴다 (스틸 위치는 속공 여부도 정한다: FastBreakRules)
    internal static class Zones
    {
        private static readonly CourtZone[] ThreeZones =
        {
            CourtZone.TopOfKey, CourtZone.LeftWing, CourtZone.RightWing, CourtZone.LeftCorner, CourtZone.RightCorner,
        };

        private static readonly CourtZone[] MidZones =
        {
            CourtZone.LeftElbow, CourtZone.RightElbow, CourtZone.LeftBaseline, CourtZone.RightBaseline, CourtZone.Paint,
        };

        // 슬롯(PG~C)별 패스·스틸 위치
        private static readonly CourtZone[][] SlotZones =
        {
            new[] { CourtZone.TopOfKey },
            new[] { CourtZone.LeftWing, CourtZone.RightWing },
            new[] { CourtZone.LeftWing, CourtZone.RightWing, CourtZone.LeftCorner, CourtZone.RightCorner },
            new[] { CourtZone.LeftElbow, CourtZone.RightElbow, CourtZone.LeftBaseline, CourtZone.RightBaseline },
            new[] { CourtZone.Paint, CourtZone.LeftBaseline, CourtZone.RightBaseline },
        };

        public static CourtZone ForShot(Rng rng, ShotKind kind)
        {
            switch (kind)
            {
                case ShotKind.Rim:
                    return CourtZone.Rim;
                case ShotKind.Mid:
                    return MidZones[rng.NextInt(MidZones.Length)];
                default:
                    return ThreeZones[rng.NextInt(ThreeZones.Length)];
            }
        }

        public static CourtZone Perimeter(Rng rng, int slot)
        {
            if (slot < 0 || slot >= SlotZones.Length) return CourtZone.TopOfKey;
            CourtZone[] zones = SlotZones[slot];
            return zones[rng.NextInt(zones.Length)];
        }
    }
}
