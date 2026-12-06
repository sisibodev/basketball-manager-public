using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Data
{
    // 생성기가 능력치를 만들 때 기준이 되는 등급
    public enum PlayerTier
    {
        Superstar,
        Star,
        Starter,
        Role,
        Bench,
    }

    // 팩에 이름이 지정된 선수. 능력치는 저장하지 않고 등급·강점·약점으로 생성기가 만든다
    public sealed class FeaturedPlayer
    {
        public const int MinAge = 17;
        public const int MaxAge = 50;
        public const int MinHeightCm = 160;
        public const int MaxHeightCm = 240;

        public FeaturedPlayer(
            string name,
            string teamAbbr,
            Position primary,
            Position? secondary,
            PlayerTier tier,
            int? age,
            int? heightCm,
            IReadOnlyList<RatingId> strengths,
            IReadOnlyList<RatingId> weaknesses)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new DataPackException("featured player name is required");
            if (string.IsNullOrWhiteSpace(teamAbbr)) throw new DataPackException($"player '{name}': team is required");
            if (secondary == primary) throw new DataPackException($"player '{name}': secondary position must differ from primary");
            if (age is < MinAge or > MaxAge) throw new DataPackException($"player '{name}': age must be {MinAge}-{MaxAge}, got {age}");
            if (heightCm is < MinHeightCm or > MaxHeightCm)
            {
                throw new DataPackException($"player '{name}': heightCm must be {MinHeightCm}-{MaxHeightCm}, got {heightCm}");
            }

            Name = name;
            TeamAbbr = teamAbbr;
            Primary = primary;
            Secondary = secondary;
            Tier = tier;
            Age = age;
            HeightCm = heightCm;
            Strengths = strengths ?? Array.Empty<RatingId>();
            Weaknesses = weaknesses ?? Array.Empty<RatingId>();
        }

        public string Name { get; }
        public string TeamAbbr { get; }
        public Position Primary { get; }
        public Position? Secondary { get; }
        public PlayerTier Tier { get; }
        public int? Age { get; }
        public int? HeightCm { get; }
        public IReadOnlyList<RatingId> Strengths { get; }
        public IReadOnlyList<RatingId> Weaknesses { get; }

        // 실제 등번호·시작 업적 (없으면 null). 등번호 명성의 시작값
        public PlayerHonors? Honors { get; init; }
    }
}
