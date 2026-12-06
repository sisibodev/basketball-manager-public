using System.Collections.Generic;

namespace Basketball.Sim.Game
{
    // 내 선수의 공격 스타일 (세이브가 번호로 저장하므로 끝에만 더한다)
    public enum OffenseStyle
    {
        Balanced,
        CatchAndShoot,
        Driver,
        PullUp,
        ThreeShooter,
        PostUp,
        Playmaker,
        Isolation,
        OffBallCut,
    }

    // 내 선수의 수비 스타일 (세이브가 번호로 저장하므로 끝에만 더한다)
    public enum DefenseStyle
    {
        Balanced,
        Lockdown,
        RimProtector,
        StealHunter,
        HelpDefense,
        Rebounder,
    }

    // 스타일이 경기에 주는 효과. Pct는 100 = 그대로, 나머지는 더하는 값. 기본값이면 계산 결과가 스타일이 없을 때와 같다
    public sealed class PlayStyleEffect
    {
        public static readonly PlayStyleEffect None = new PlayStyleEffect();

        public int RimPct { get; set; } = 100;        // 골밑 시도
        public int MidPct { get; set; } = 100;        // 미드레인지 시도
        public int ThreePct { get; set; } = 100;      // 3점 시도
        public int AssistedBp { get; set; }           // 패스 받아 쏘는 비율 가산
        public int UsagePct { get; set; } = 100;      // 내 슛 기회
        public int PassPct { get; set; } = 100;       // 어시스트 기회
        public int TurnoverPct { get; set; } = 100;   // 내가 턴오버할 비중
        public int DrawFoulPct { get; set; } = 100;   // 슈팅 파울 유도
        public int DrainPct { get; set; } = 100;      // 체력 소모

        public int MatchupDefense { get; set; }       // 맡은 상대의 미드·3점을 막는 능력 가산
        public int RimDefense { get; set; }           // 골밑을 막는 능력 가산
        public int BlockPct { get; set; } = 100;      // 블록 기회
        public int StealPct { get; set; } = 100;      // 스틸 기회
        public int FoulPct { get; set; } = 100;       // 일반 파울 비중
        public int ShootingFoulPct { get; set; } = 100; // 내가 막을 때 슈팅 파울
        public int HelpRimMakeBp { get; set; }        // 내가 코트에 있으면 상대 골밑 성공률 가산 (음수 = 낮아짐)
        public int MatchupThreeMakeBp { get; set; }   // 맡은 상대의 3점 성공률 가산
        public int DefRebPct { get; set; } = 100;     // 수비 리바운드 기회

        internal PlayStyleEffect With(PlayStyleEffect o) => new PlayStyleEffect
        {
            RimPct = RimPct * o.RimPct / 100, MidPct = MidPct * o.MidPct / 100, ThreePct = ThreePct * o.ThreePct / 100,
            AssistedBp = AssistedBp + o.AssistedBp, UsagePct = UsagePct * o.UsagePct / 100, PassPct = PassPct * o.PassPct / 100,
            TurnoverPct = TurnoverPct * o.TurnoverPct / 100, DrawFoulPct = DrawFoulPct * o.DrawFoulPct / 100, DrainPct = DrainPct * o.DrainPct / 100,
            MatchupDefense = MatchupDefense + o.MatchupDefense, RimDefense = RimDefense + o.RimDefense, BlockPct = BlockPct * o.BlockPct / 100,
            StealPct = StealPct * o.StealPct / 100, FoulPct = FoulPct * o.FoulPct / 100, ShootingFoulPct = ShootingFoulPct * o.ShootingFoulPct / 100,
            HelpRimMakeBp = HelpRimMakeBp + o.HelpRimMakeBp, MatchupThreeMakeBp = MatchupThreeMakeBp + o.MatchupThreeMakeBp, DefRebPct = DefRebPct * o.DefRebPct / 100,
        };
    }

    // 스타일 수치표 (승인값, 화면 문구는 PlayStylePage). 수치를 바꾸면 같이 고친다
    public static class PlayStyleCatalog
    {
        private static readonly Dictionary<OffenseStyle, PlayStyleEffect> Offense = new Dictionary<OffenseStyle, PlayStyleEffect>
        {
            [OffenseStyle.Balanced] = PlayStyleEffect.None,
            [OffenseStyle.CatchAndShoot] = new PlayStyleEffect { AssistedBp = 2000, ThreePct = 125, RimPct = 75, UsagePct = 95 },
            [OffenseStyle.Driver] = new PlayStyleEffect { RimPct = 135, DrawFoulPct = 110, ThreePct = 75, TurnoverPct = 105 },
            [OffenseStyle.PullUp] = new PlayStyleEffect { MidPct = 140, RimPct = 85, AssistedBp = -1000 },
            [OffenseStyle.ThreeShooter] = new PlayStyleEffect { ThreePct = 135, RimPct = 80, AssistedBp = -1000 },
            [OffenseStyle.PostUp] = new PlayStyleEffect { RimPct = 125, ThreePct = 65 },
            [OffenseStyle.Playmaker] = new PlayStyleEffect { PassPct = 130, UsagePct = 85, TurnoverPct = 105 },
            [OffenseStyle.Isolation] = new PlayStyleEffect { UsagePct = 120, AssistedBp = -2000, TurnoverPct = 108 },
            [OffenseStyle.OffBallCut] = new PlayStyleEffect { RimPct = 120, AssistedBp = 2000, UsagePct = 95, DrainPct = 105 },
        };

        private static readonly Dictionary<DefenseStyle, PlayStyleEffect> Defense = new Dictionary<DefenseStyle, PlayStyleEffect>
        {
            [DefenseStyle.Balanced] = PlayStyleEffect.None,
            [DefenseStyle.Lockdown] = new PlayStyleEffect { MatchupDefense = 3, DrainPct = 105, UsagePct = 95 },
            [DefenseStyle.RimProtector] = new PlayStyleEffect { BlockPct = 130, RimDefense = 2, ShootingFoulPct = 115, MatchupDefense = -2 },
            [DefenseStyle.StealHunter] = new PlayStyleEffect { StealPct = 130, FoulPct = 115, MatchupDefense = -2 },
            [DefenseStyle.HelpDefense] = new PlayStyleEffect { HelpRimMakeBp = -100, MatchupThreeMakeBp = 50 },
            [DefenseStyle.Rebounder] = new PlayStyleEffect { DefRebPct = 125, DrainPct = 105, UsagePct = 95 },
        };

        public static PlayStyleEffect EffectOf(OffenseStyle offense, DefenseStyle defense) => Offense[offense].With(Defense[defense]);
    }
}
