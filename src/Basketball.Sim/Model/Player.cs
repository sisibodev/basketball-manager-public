using System;
using System.Collections.Generic;

namespace Basketball.Sim.Model
{
    // 불변 선수 엔티티. 1단계에서는 계약·부상·사기를 두지 않는다 (2~3단계에서 추가)
    public sealed class Player
    {
        public Player(
            int id,
            string firstName,
            string lastName,
            int age,
            int heightCm,
            int weightKg,
            Position primary,
            Position? secondary,
            Ratings ratings,
            int potential,
            IReadOnlyList<SkillId>? skills = null,
            bool reborn = false)
        {
            if (string.IsNullOrWhiteSpace(lastName)) throw new ArgumentException("last name is required", nameof(lastName));
            if (secondary == primary) throw new ArgumentException("secondary position must differ from primary", nameof(secondary));

            Id = id;
            FirstName = firstName ?? string.Empty;
            LastName = lastName;
            Age = age;
            HeightCm = heightCm;
            WeightKg = weightKg;
            Primary = primary;
            Secondary = secondary;
            Ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
            Potential = potential;
            Skills = skills ?? Array.Empty<SkillId>();
            Reborn = reborn;
        }

        public int Id { get; }
        public string FirstName { get; }
        public string LastName { get; }
        public string Name => FirstName.Length == 0 ? LastName : FirstName + " " + LastName;

        // 화면용 한글 이름 ("케이드 커닝엄")과 코트 위 짧은 이름 ("K.커닝엄")
        public string KoreanName => KoreanNames.Of(Name);
        public string ShortKoreanName => FirstName.Length == 0 ? KoreanNames.Of(LastName) : $"{FirstName[0]}.{KoreanNames.Of(LastName)}";
        public int Age { get; }
        public int HeightCm { get; }
        public int WeightKg { get; }
        public Position Primary { get; }
        public Position? Secondary { get; }
        public Ratings Ratings { get; }
        public int Potential { get; }
        public IReadOnlyList<SkillId> Skills { get; }
        public bool Reborn { get; }   // 명예의 전당에서 신인으로 돌아온 선수 (종합이 떨어져도 스킬을 잃지 않는다)

        public int Ovr => Model.Ovr.At(Ratings, Primary);

        // 화면용 종합·잠재력 (Ovr.Scale). 판단에는 Ovr·Potential을 쓴다
        public int DisplayOvr => Model.Ovr.Scale(Ovr);
        public int RulesOvr => Model.Ovr.RulesScale(Ovr);   // 스킬 수·명예의 전당 판단용 옛 척도
        public int DisplayPotential => Model.Ovr.Scale(Potential);

        // 리그 경력 연차 (최소·최대 연봉 기준). 20세 데뷔를 기준으로 나이에서 구한다
        public int YearsPro => Age > 20 ? Age - 20 : 0;

        public bool CanPlay(Position position) => Primary == position || Secondary == position;

        // 한 해가 지난 같은 선수 (성장·노화 결과). Id·이름·포지션·키는 그대로
        public Player Developed(int newAge, Ratings newRatings, int newPotential) =>
            new Player(Id, FirstName, LastName, newAge, HeightCm, WeightKg, Primary, Secondary, newRatings, newPotential, Skills, Reborn);

        public Player WithSkills(IReadOnlyList<SkillId> skills, bool? reborn = null) =>
            new Player(Id, FirstName, LastName, Age, HeightCm, WeightKg, Primary, Secondary, Ratings, Potential, skills, reborn ?? Reborn);

        public string PositionLabel => Secondary.HasValue ? $"{Primary}/{Secondary.Value}" : Primary.ToString();
    }
}
