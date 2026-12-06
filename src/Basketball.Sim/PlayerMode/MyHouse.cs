using System.Collections.Generic;

namespace Basketball.Sim.PlayerMode
{
    // 내 집 한 등급: 이름, 놓을 수 있는 훈련 도구 수, 값
    public sealed class HouseTier
    {
        internal HouseTier(string name, int slots, long price)
        {
            Name = name;
            Slots = slots;
            Price = price;
        }

        public string Name { get; }
        public int Slots { get; }
        public long Price { get; }
    }

    // 내 집과 훈련 도구: 훈련마다 도구가 하나씩 있고, 집에 놓으면 그 훈련 경험치 +25%. 집이 넓을수록 많이 놓는다
    public static class MyHouse
    {
        public const int GearBonusPct = 25;
        public const long GearPrice = 1_000_000;
        public const long RookieSigningBonus = 1_500_000;   // 새 커리어 계약금: 원룸과 훈련 도구 하나를 살 만큼

        public static IReadOnlyList<HouseTier> Tiers { get; } = new[]
        {
            new HouseTier("원룸", 3, 500_000),
            new HouseTier("아파트", 6, 2_000_000),
            new HouseTier("단독 주택", 10, 5_000_000),
            new HouseTier("고급 주택", 16, 12_000_000),
            new HouseTier("대저택", 24, 25_000_000),
            new HouseTier("펜트하우스", 35, 50_000_000),
        };

        // level: 0 = 집 없음, 1 = 원룸 ...
        public static int SlotsAt(int level) => level <= 0 ? 0 : Tiers[level - 1].Slots;

        public static string GearName(TrainingDrill drill) => drill switch
        {
            TrainingDrill.InsideFinish => "미니 림 골대",
            TrainingDrill.MidRangeShot => "슈팅 라인 매트",
            TrainingDrill.PostUp => "포스트 더미",
            TrainingDrill.TwoPointTotal => "하프코트 타일",
            TrainingDrill.ThreeShot => "슈팅 머신",
            TrainingDrill.FreeThrowShot => "자유투 라인 세트",
            TrainingDrill.CatchAndShoot => "리바운드 네트",
            TrainingDrill.ShootingTotal => "슈팅 분석 카메라",
            TrainingDrill.DribbleDrill => "드리블 고글",
            TrainingDrill.PassDrill => "패스 리턴 보드",
            TrainingDrill.BallHandling => "무거운 농구공",
            TrainingDrill.PlaymakingTotal => "작전 보드",
            TrainingDrill.PerimeterDrill => "슬라이드 매트",
            TrainingDrill.StealDrill => "반응 라이트",
            TrainingDrill.OnBallDefense => "저항 밴드",
            TrainingDrill.DefensiveRotation => "로테이션 콘",
            TrainingDrill.InsideDefenseDrill => "버티기 패드",
            TrainingDrill.BlockDrill => "점프 터치 보드",
            TrainingDrill.RimProtection => "높은 림 타깃",
            TrainingDrill.InteriorDefenseTotal => "몸싸움 더미",
            TrainingDrill.OffRebDrill => "튕김 링",
            TrainingDrill.DefRebDrill => "볼 행거",
            TrainingDrill.BoxOut => "박스아웃 튜브",
            TrainingDrill.ReboundingTotal => "점프 타이머",
            TrainingDrill.SpeedDrill => "러닝 머신",
            TrainingDrill.JumpDrill => "플라이오 박스",
            TrainingDrill.StrengthDrill => "바벨 랙",
            TrainingDrill.StaminaDrill => "실내 자전거",
            TrainingDrill.Athleticism => "민첩 사다리",
            TrainingDrill.PhysicalTotal => "홈짐 머신",
            TrainingDrill.IQDrill => "경기 영상실",
            TrainingDrill.ClutchDrill => "소음 스피커",
            TrainingDrill.MentalDrill => "명상 의자",
            TrainingDrill.MentalToughness => "수면 캡슐",
            _ => "작전 테이블",
        };
    }
}
