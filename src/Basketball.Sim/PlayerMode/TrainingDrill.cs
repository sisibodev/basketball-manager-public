using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.PlayerMode
{
    // 훈련 계통: 공격(2점·3점·플레이메이킹), 수비(외곽·골밑), 리바운드, 피지컬, 멘탈
    public enum TrainingLine
    {
        TwoPoint,
        ThreePoint,
        Playmaking,
        PerimeterDefense,
        InteriorDefense,
        Rebounding,
        Physical,
        Mental,
    }

    // 훈련 종류: 특훈(능력치 1개 집중), 복합(2개), 종합(3개 고르게)
    public enum DrillKind
    {
        Single,
        Combo,
        Total,
    }

    // 육성 모드 내 선수 훈련. 저장 파일에 이름으로 남으므로 이름을 바꾸지 않는다
    public enum TrainingDrill
    {
        // 2점 공격
        InsideFinish,
        MidRangeShot,
        PostUp,
        TwoPointTotal,

        // 3점 슛
        ThreeShot,
        FreeThrowShot,
        CatchAndShoot,
        ShootingTotal,

        // 플레이메이킹
        DribbleDrill,
        PassDrill,
        BallHandling,
        PlaymakingTotal,

        // 외곽 수비
        PerimeterDrill,
        StealDrill,
        OnBallDefense,
        DefensiveRotation,

        // 골밑 수비
        InsideDefenseDrill,
        BlockDrill,
        RimProtection,
        InteriorDefenseTotal,

        // 리바운드
        OffRebDrill,
        DefRebDrill,
        BoxOut,
        ReboundingTotal,

        // 피지컬
        SpeedDrill,
        JumpDrill,
        StrengthDrill,
        StaminaDrill,
        Athleticism,
        PhysicalTotal,

        // 멘탈
        IQDrill,
        ClutchDrill,
        MentalDrill,
        MentalToughness,
        GameManagement,
    }

    // 옛 세이브의 훈련 (훈련 1개를 고르던 때). 불러올 때 같은 성격의 새 훈련 3칸으로 바꾼다
    public enum LegacyDrill
    {
        Three, MidRange, Inside, FreeThrow, Dribble, Pass, OffReb, PerimeterD, InsideD, Block, Steal, DefReb,
        Speed, Jump, Strength, Stamina, IQ, Clutch, Mental,
        CatchAndShoot, PullUpJumper, RimAttack, BallHandling, OnBallDefense, RimProtection, BoxOut, Athleticism, MentalToughness,
        ShootingTotal, PlaymakingTotal, BigManOffense, ReboundingTotal, DefenseTotal, Physical,
    }

    // 훈련 하나: 이름, 계통, 종류, 오르는 능력치, 능력치마다 경기당 경험치 (나이 보정 전)
    public sealed class DrillInfo
    {
        internal DrillInfo(TrainingDrill id, string name, TrainingLine line, params RatingId[] ratings)
        {
            Id = id;
            Name = name;
            Line = line;
            Ratings = ratings;
            Kind = ratings.Length == 1 ? DrillKind.Single : ratings.Length == 2 ? DrillKind.Combo : DrillKind.Total;
        }

        public TrainingDrill Id { get; }
        public string Name { get; }
        public TrainingLine Line { get; }
        public DrillKind Kind { get; }
        public IReadOnlyList<RatingId> Ratings { get; }
        public int ExpPerGame => TrainingDrills.ExpPerGame(Kind);
    }

    // 훈련 목록과 3칸 규칙. 칸마다 훈련 하나를 넣고 (같은 훈련은 한 칸에만) 경험치가 쌓인다
    public static class TrainingDrills
    {
        public const int Slots = 3;
        public const int SingleExp = 12;   // 특훈: 능력치 1개에 12
        public const int ComboExp = 6;     // 복합: 2개에 각 6 (칸당 총량은 셋 다 12)
        public const int TotalExp = 4;     // 종합: 3개에 각 4

        private static readonly DrillInfo[] Catalog = BuildCatalog();

        public static IReadOnlyList<DrillInfo> All => Catalog;

        public static IReadOnlyList<TrainingLine> Lines { get; } = (TrainingLine[])Enum.GetValues(typeof(TrainingLine));

        public static DrillInfo Get(TrainingDrill drill)
        {
            if (!IsDefined(drill)) throw new ArgumentOutOfRangeException(nameof(drill), drill, "unknown drill");
            return Catalog[(int)drill];
        }

        public static bool IsDefined(TrainingDrill drill) => (int)drill >= 0 && (int)drill < Catalog.Length;

        public static IReadOnlyList<DrillInfo> Of(TrainingLine line) => Catalog.Where(d => d.Line == line).ToArray();

        public static int ExpPerGame(DrillKind kind) => kind == DrillKind.Single ? SingleExp : kind == DrillKind.Combo ? ComboExp : TotalExp;

        public static string KindName(DrillKind kind) => kind switch
        {
            DrillKind.Single => "특훈",
            DrillKind.Combo => "복합",
            _ => "종합",
        };

        public static string LineName(TrainingLine line) => line switch
        {
            TrainingLine.TwoPoint => "2점 공격",
            TrainingLine.ThreePoint => "3점 슛",
            TrainingLine.Playmaking => "플레이메이킹",
            TrainingLine.PerimeterDefense => "외곽 수비",
            TrainingLine.InteriorDefense => "골밑 수비",
            TrainingLine.Rebounding => "리바운드",
            TrainingLine.Physical => "피지컬",
            _ => "멘탈",
        };

        // 훈련 3칸이 맞는지 확인하고 복사한다
        public static TrainingDrill[] Validate(IReadOnlyList<TrainingDrill> drills, string paramName)
        {
            if (drills == null) throw new ArgumentNullException(paramName);
            if (drills.Count != Slots) throw new ArgumentException($"need exactly {Slots} drills", paramName);
            foreach (TrainingDrill d in drills)
            {
                if (!IsDefined(d)) throw new ArgumentOutOfRangeException(paramName, d, "unknown drill");
            }
            return drills.ToArray();
        }

        // 훈련 3칸이 이 능력치에 주는 경기당 경험치 (나이 보정 전, 팀 기조 빼고)
        public static int BaseExp(IReadOnlyList<TrainingDrill> drills, RatingId rating)
        {
            int sum = 0;
            foreach (TrainingDrill drill in drills)
            {
                DrillInfo d = Get(drill);
                if (d.Ratings.Contains(rating)) sum += d.ExpPerGame;
            }
            return sum;
        }

        // 이 능력치 경험치 중 도구를 놓은 훈련에서 오는 몫 (이 몫에 도구 보너스가 붙는다)
        public static int GearedExp(IReadOnlyList<TrainingDrill> drills, RatingId rating, ICollection<TrainingDrill> gear)
        {
            int sum = 0;
            foreach (TrainingDrill drill in drills)
            {
                DrillInfo d = Get(drill);
                if (gear.Contains(drill) && d.Ratings.Contains(rating)) sum += d.ExpPerGame;
            }
            return sum;
        }

        // 같은 훈련은 한 칸에만: 겹친 칸은 같은 계통의 안 쓴 훈련으로 바꾼다 (없으면 목록에서 안 쓴 첫 훈련). 옛 세이브와 기본 3칸도 여기서 정리된다
        public static TrainingDrill[] Dedupe(IReadOnlyList<TrainingDrill> drills)
        {
            var result = drills.ToArray();
            var used = new HashSet<TrainingDrill>();
            var repeats = new List<int>();
            for (int i = 0; i < result.Length; i++)
            {
                if (!used.Add(result[i])) repeats.Add(i);
            }
            foreach (int i in repeats)
            {
                TrainingLine line = Get(result[i]).Line;
                DrillInfo pick = Catalog.FirstOrDefault(d => d.Line == line && !used.Contains(d.Id)) ?? Catalog.First(d => !used.Contains(d.Id));
                result[i] = pick.Id;
                used.Add(pick.Id);
            }
            return result;
        }

        // 새 선수의 첫 훈련 3칸: 빌드 강점 계통 둘 + 포지션에 맞는 계통 하나
        public static TrainingDrill[] DefaultFor(PlayerBuild build, Position position) => build switch
        {
            PlayerBuild.Shooter => new[] { TrainingDrill.ShootingTotal, TrainingDrill.ShootingTotal, TrainingDrill.TwoPointTotal },
            PlayerBuild.Slasher => new[] { TrainingDrill.TwoPointTotal, TrainingDrill.Athleticism, TrainingDrill.PhysicalTotal },
            PlayerBuild.Playmaker => new[] { TrainingDrill.PlaymakingTotal, TrainingDrill.PlaymakingTotal, TrainingDrill.ShootingTotal },
            PlayerBuild.Lockdown => new[] { TrainingDrill.DefensiveRotation, TrainingDrill.InteriorDefenseTotal, TrainingDrill.OnBallDefense },
            PlayerBuild.Rebounder => new[] { TrainingDrill.ReboundingTotal, TrainingDrill.ReboundingTotal, TrainingDrill.InteriorDefenseTotal },
            _ => position == Position.PG ? new[] { TrainingDrill.PlaymakingTotal, TrainingDrill.ShootingTotal, TrainingDrill.PhysicalTotal }
                : position == Position.C || position == Position.PF ? new[] { TrainingDrill.TwoPointTotal, TrainingDrill.ReboundingTotal, TrainingDrill.InteriorDefenseTotal }
                : new[] { TrainingDrill.ShootingTotal, TrainingDrill.TwoPointTotal, TrainingDrill.DefensiveRotation },
        };

        // 옛 세이브의 훈련 1개 → 같은 성격의 새 훈련을 3칸 모두에
        public static TrainingDrill[] FromLegacy(LegacyDrill legacy)
        {
            TrainingDrill d = legacy switch
            {
                LegacyDrill.Three => TrainingDrill.ThreeShot,
                LegacyDrill.MidRange => TrainingDrill.MidRangeShot,
                LegacyDrill.Inside => TrainingDrill.InsideFinish,
                LegacyDrill.FreeThrow => TrainingDrill.FreeThrowShot,
                LegacyDrill.Dribble => TrainingDrill.DribbleDrill,
                LegacyDrill.Pass => TrainingDrill.PassDrill,
                LegacyDrill.OffReb => TrainingDrill.OffRebDrill,
                LegacyDrill.PerimeterD => TrainingDrill.PerimeterDrill,
                LegacyDrill.InsideD => TrainingDrill.InsideDefenseDrill,
                LegacyDrill.Block => TrainingDrill.BlockDrill,
                LegacyDrill.Steal => TrainingDrill.StealDrill,
                LegacyDrill.DefReb => TrainingDrill.DefRebDrill,
                LegacyDrill.Speed => TrainingDrill.SpeedDrill,
                LegacyDrill.Jump => TrainingDrill.JumpDrill,
                LegacyDrill.Strength => TrainingDrill.StrengthDrill,
                LegacyDrill.Stamina => TrainingDrill.StaminaDrill,
                LegacyDrill.IQ => TrainingDrill.IQDrill,
                LegacyDrill.Clutch => TrainingDrill.ClutchDrill,
                LegacyDrill.Mental => TrainingDrill.MentalDrill,
                LegacyDrill.CatchAndShoot => TrainingDrill.CatchAndShoot,
                LegacyDrill.PullUpJumper => TrainingDrill.TwoPointTotal,
                LegacyDrill.RimAttack => TrainingDrill.TwoPointTotal,
                LegacyDrill.BallHandling => TrainingDrill.BallHandling,
                LegacyDrill.OnBallDefense => TrainingDrill.OnBallDefense,
                LegacyDrill.RimProtection => TrainingDrill.RimProtection,
                LegacyDrill.BoxOut => TrainingDrill.BoxOut,
                LegacyDrill.Athleticism => TrainingDrill.Athleticism,
                LegacyDrill.MentalToughness => TrainingDrill.MentalToughness,
                LegacyDrill.ShootingTotal => TrainingDrill.ShootingTotal,
                LegacyDrill.PlaymakingTotal => TrainingDrill.PlaymakingTotal,
                LegacyDrill.BigManOffense => TrainingDrill.PostUp,
                LegacyDrill.ReboundingTotal => TrainingDrill.ReboundingTotal,
                LegacyDrill.DefenseTotal => TrainingDrill.DefensiveRotation,
                _ => TrainingDrill.PhysicalTotal,
            };
            return new[] { d, d, d };
        }

        // 옛 세이브의 훈련 분야 → 같은 성격의 종합 훈련 3칸 (균형 = 빌드 기본)
        public static TrainingDrill[] FromFocus(TrainingFocus focus, PlayerBuild build, Position position) => focus switch
        {
            TrainingFocus.Shooting => new[] { TrainingDrill.ShootingTotal, TrainingDrill.ShootingTotal, TrainingDrill.ShootingTotal },
            TrainingFocus.Defense => new[] { TrainingDrill.DefensiveRotation, TrainingDrill.InteriorDefenseTotal, TrainingDrill.DefensiveRotation },
            TrainingFocus.Conditioning => new[] { TrainingDrill.PhysicalTotal, TrainingDrill.PhysicalTotal, TrainingDrill.PhysicalTotal },
            TrainingFocus.Playmaking => new[] { TrainingDrill.PlaymakingTotal, TrainingDrill.PlaymakingTotal, TrainingDrill.PlaymakingTotal },
            TrainingFocus.Rebounding => new[] { TrainingDrill.ReboundingTotal, TrainingDrill.ReboundingTotal, TrainingDrill.ReboundingTotal },
            _ => DefaultFor(build, position),
        };

        private static DrillInfo[] BuildCatalog()
        {
            var list = new List<DrillInfo>
            {
                D(TrainingDrill.InsideFinish, "골밑 마무리 특훈", TrainingLine.TwoPoint, RatingId.Inside),
                D(TrainingDrill.MidRangeShot, "미드레인지 특훈", TrainingLine.TwoPoint, RatingId.MidRange),
                D(TrainingDrill.PostUp, "포스트업", TrainingLine.TwoPoint, RatingId.Inside, RatingId.Strength),
                D(TrainingDrill.TwoPointTotal, "2점 종합", TrainingLine.TwoPoint, RatingId.Inside, RatingId.MidRange, RatingId.FreeThrow),

                D(TrainingDrill.ThreeShot, "3점 특훈", TrainingLine.ThreePoint, RatingId.Three),
                D(TrainingDrill.FreeThrowShot, "자유투 특훈", TrainingLine.ThreePoint, RatingId.FreeThrow),
                D(TrainingDrill.CatchAndShoot, "캐치 앤 슛", TrainingLine.ThreePoint, RatingId.Three, RatingId.FreeThrow),
                D(TrainingDrill.ShootingTotal, "슈팅 종합", TrainingLine.ThreePoint, RatingId.Three, RatingId.MidRange, RatingId.FreeThrow),

                D(TrainingDrill.DribbleDrill, "드리블 특훈", TrainingLine.Playmaking, RatingId.Dribble),
                D(TrainingDrill.PassDrill, "패스 특훈", TrainingLine.Playmaking, RatingId.Pass),
                D(TrainingDrill.BallHandling, "볼 핸들링", TrainingLine.Playmaking, RatingId.Dribble, RatingId.Pass),
                D(TrainingDrill.PlaymakingTotal, "플레이메이킹 종합", TrainingLine.Playmaking, RatingId.Dribble, RatingId.Pass, RatingId.IQ),

                D(TrainingDrill.PerimeterDrill, "외곽 수비 특훈", TrainingLine.PerimeterDefense, RatingId.PerimeterD),
                D(TrainingDrill.StealDrill, "스틸 특훈", TrainingLine.PerimeterDefense, RatingId.Steal),
                D(TrainingDrill.OnBallDefense, "온볼 수비", TrainingLine.PerimeterDefense, RatingId.PerimeterD, RatingId.Steal),
                D(TrainingDrill.DefensiveRotation, "수비 로테이션", TrainingLine.PerimeterDefense, RatingId.PerimeterD, RatingId.Steal, RatingId.IQ),

                D(TrainingDrill.InsideDefenseDrill, "골밑 수비 특훈", TrainingLine.InteriorDefense, RatingId.InsideD),
                D(TrainingDrill.BlockDrill, "블록 특훈", TrainingLine.InteriorDefense, RatingId.Block),
                D(TrainingDrill.RimProtection, "림 보호", TrainingLine.InteriorDefense, RatingId.InsideD, RatingId.Block),
                D(TrainingDrill.InteriorDefenseTotal, "골밑 수비 종합", TrainingLine.InteriorDefense, RatingId.InsideD, RatingId.Block, RatingId.Strength),

                D(TrainingDrill.OffRebDrill, "공격 리바 특훈", TrainingLine.Rebounding, RatingId.OffReb),
                D(TrainingDrill.DefRebDrill, "수비 리바 특훈", TrainingLine.Rebounding, RatingId.DefReb),
                D(TrainingDrill.BoxOut, "박스아웃", TrainingLine.Rebounding, RatingId.OffReb, RatingId.DefReb),
                D(TrainingDrill.ReboundingTotal, "리바운드 종합", TrainingLine.Rebounding, RatingId.OffReb, RatingId.DefReb, RatingId.Jump),

                D(TrainingDrill.SpeedDrill, "스피드 특훈", TrainingLine.Physical, RatingId.Speed),
                D(TrainingDrill.JumpDrill, "점프 특훈", TrainingLine.Physical, RatingId.Jump),
                D(TrainingDrill.StrengthDrill, "힘 특훈", TrainingLine.Physical, RatingId.Strength),
                D(TrainingDrill.StaminaDrill, "체력 특훈", TrainingLine.Physical, RatingId.Stamina),
                D(TrainingDrill.Athleticism, "운동 능력", TrainingLine.Physical, RatingId.Speed, RatingId.Jump),
                D(TrainingDrill.PhysicalTotal, "피지컬 종합", TrainingLine.Physical, RatingId.Speed, RatingId.Strength, RatingId.Stamina),

                D(TrainingDrill.IQDrill, "IQ 특훈", TrainingLine.Mental, RatingId.IQ),
                D(TrainingDrill.ClutchDrill, "클러치 특훈", TrainingLine.Mental, RatingId.Clutch),
                D(TrainingDrill.MentalDrill, "멘탈 특훈", TrainingLine.Mental, RatingId.Mental),
                D(TrainingDrill.MentalToughness, "멘탈 강화", TrainingLine.Mental, RatingId.Clutch, RatingId.Mental),
                D(TrainingDrill.GameManagement, "경기 운영", TrainingLine.Mental, RatingId.IQ, RatingId.Clutch, RatingId.Mental),
            };
            for (int i = 0; i < list.Count; i++)
            {
                if ((int)list[i].Id != i) throw new InvalidOperationException($"drill catalog out of order at {list[i].Id}");
            }
            return list.ToArray();
        }

        private static DrillInfo D(TrainingDrill id, string name, TrainingLine line, params RatingId[] ratings) => new DrillInfo(id, name, line, ratings);
    }
}
