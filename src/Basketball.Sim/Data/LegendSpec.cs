using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Data
{
    // 팩의 구단 전설 한 명 (실제 리그 팩의 legends). 명예의 전당에 전설로 올려 환생 후보로 쓴다
    public sealed class LegendSpec
    {
        public LegendSpec(string firstName, string lastName, string ko, string teamAbbr, Position primary, Position? secondary,
            int heightCm, int shownPeak, int mvps, int seasons, IReadOnlyList<RatingId> strengths, IReadOnlyList<SkillId> skills)
        {
            FirstName = firstName ?? string.Empty;
            LastName = lastName ?? string.Empty;
            Ko = ko ?? string.Empty;
            TeamAbbr = teamAbbr ?? string.Empty;
            Primary = primary;
            Secondary = secondary;
            HeightCm = heightCm;
            ShownPeak = shownPeak;
            Mvps = mvps;
            Seasons = seasons;
            Strengths = strengths ?? Array.Empty<RatingId>();
            Skills = skills ?? Array.Empty<SkillId>();
        }

        public string FirstName { get; }
        public string LastName { get; }
        public string Name => FirstName.Length == 0 ? LastName : FirstName + " " + LastName;
        public string Ko { get; }            // 한글 이름 (KoreanNames.Of(Name)과 같아야 한다. 테스트가 확인한다)
        public string TeamAbbr { get; }
        public Position Primary { get; }
        public Position? Secondary { get; }
        public int HeightCm { get; }
        public int ShownPeak { get; }        // 화면 종합 전성기
        public int Mvps { get; }
        public int Seasons { get; }
        public IReadOnlyList<RatingId> Strengths { get; }   // 주특기 3개
        public IReadOnlyList<SkillId> Skills { get; }       // 물려줄 스킬 1~3개
    }
}
