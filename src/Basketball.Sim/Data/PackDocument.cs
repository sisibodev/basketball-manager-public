using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Data
{
    // data/packs/*.json의 모양 그대로인 문서. JSON 라이브러리는 쓰지 않는다:
    // .NET 쪽(System.Text.Json)과 Unity 쪽(Newtonsoft)이 각자 이 클래스로 읽고 Map으로 DataPack을 만든다
    public sealed class PackDocument
    {
        public string? Id { get; set; }
        public List<string>? FirstNames { get; set; }
        public List<string>? LastNames { get; set; }
        public List<PackTeamDocument?>? Teams { get; set; }
        public List<PackPlayerDocument?>? Players { get; set; }
        public List<PackLegendDocument?>? Legends { get; set; }   // 구단 전설 (선택. 실제 리그 팩만)
        public int? StartYear { get; set; }   // 시작 연도 팩 (data/history/season-YYYY.json)만: 그 시즌이 시작하는 해

        // 검증 실패는 DataPackException (파일 이름은 호출자가 붙인다)
        public DataPack Map()
        {
            var teams = new List<TeamIdentity>();
            var list = Teams ?? new List<PackTeamDocument?>();
            for (int i = 0; i < list.Count; i++) teams.Add(NotNull(list[i], "teams", i).Map());

            var players = new List<FeaturedPlayer>();
            var plist = Players ?? new List<PackPlayerDocument?>();
            for (int i = 0; i < plist.Count; i++) players.Add(NotNull(plist[i], "players", i).Map());

            var legends = new List<LegendSpec>();
            var llist = Legends ?? new List<PackLegendDocument?>();
            for (int i = 0; i < llist.Count; i++) legends.Add(NotNull(llist[i], "legends", i).Map());

            return new DataPack(Id ?? string.Empty, FirstNames ?? new List<string>(), LastNames ?? new List<string>(), teams, players, legends) { StartYear = StartYear };
        }

        private static T NotNull<T>(T? item, string list, int index) where T : class =>
            item ?? throw new DataPackException($"{list}[{index}] is null");
    }

    public sealed class PackTeamDocument
    {
        public string? Abbr { get; set; }
        public string? City { get; set; }
        public string? Nickname { get; set; }
        public string? CityKo { get; set; }
        public string? NicknameKo { get; set; }
        public string? Conference { get; set; }
        public string? Primary { get; set; }     // 팀 색 "#RRGGBB" (선택)
        public string? Secondary { get; set; }   // 보조색 "#RRGGBB" (선택, primary와 함께)
        public string? Franchise { get; set; }   // 지금 구단 약어 (연고 이전 전 이름만, 예: SEA → OKC). 없으면 abbr

        internal TeamIdentity Map()
        {
            if (string.IsNullOrWhiteSpace(Abbr) || string.IsNullOrWhiteSpace(Nickname))
            {
                throw new DataPackException("team requires abbr and nickname");
            }
            if (!Enum.TryParse(Conference, ignoreCase: true, out Conference conference) || !Enum.IsDefined(typeof(Conference), conference))
            {
                throw new DataPackException($"team '{Abbr}': conference must be East or West, got '{Conference}'");
            }
            bool anyColor = !string.IsNullOrEmpty(Primary) || !string.IsNullOrEmpty(Secondary);
            if (anyColor && (!TeamIdentity.IsHexColor(Primary) || !TeamIdentity.IsHexColor(Secondary)))
            {
                throw new DataPackException($"team '{Abbr}': primary and secondary must both be #RRGGBB, got '{Primary}', '{Secondary}'");
            }
            return new TeamIdentity(Abbr!, City ?? string.Empty, Nickname!, conference, CityKo, NicknameKo, Primary, Secondary)
            {
                Franchise = string.IsNullOrWhiteSpace(Franchise) ? Abbr! : Franchise!,
            };
        }
    }

    public sealed class PackPlayerDocument
    {
        public string? Name { get; set; }
        public string? Team { get; set; }
        public List<string>? Positions { get; set; }
        public string? Tier { get; set; }
        public int? Age { get; set; }
        public int? HeightCm { get; set; }
        public List<string>? Strengths { get; set; }
        public List<string>? Weaknesses { get; set; }
        public int? Jersey { get; set; }
        public int? Mvps { get; set; }
        public int? Titles { get; set; }
        public int? FinalsMvps { get; set; }
        public int? AllStars { get; set; }

        internal FeaturedPlayer Map()
        {
            string name = Name ?? string.Empty;
            List<string> positions = Positions ?? new List<string>();
            if (positions.Count < 1 || positions.Count > 2)
            {
                throw new DataPackException($"player '{name}': needs 1 or 2 positions");
            }

            Position primary = ParsePosition(name, positions[0]);
            Position? secondary = positions.Count == 2 ? ParsePosition(name, positions[1]) : (Position?)null;

            if (!Enum.TryParse(Tier, ignoreCase: true, out PlayerTier tier) || !Enum.IsDefined(typeof(PlayerTier), tier))
            {
                throw new DataPackException($"player '{name}': unknown tier '{Tier}' (superstar|star|starter|role|bench)");
            }

            var honors = new PlayerHonors(name, Jersey, Mvps ?? 0, Titles ?? 0, FinalsMvps ?? 0, AllStars ?? 0);
            return new FeaturedPlayer(name, Team ?? string.Empty, primary, secondary, tier, Age, HeightCm,
                ParseRatings(name, Strengths), ParseRatings(name, Weaknesses)) { Honors = honors.IsEmpty ? null : honors };
        }

        internal static Position ParsePosition(string player, string text)
        {
            if (!Model.Positions.TryParse(text, out Position pos))
            {
                throw new DataPackException($"player '{player}': unknown position '{text}'");
            }
            return pos;
        }

        internal static IReadOnlyList<RatingId> ParseRatings(string player, List<string>? keys)
        {
            if (keys == null) return Array.Empty<RatingId>();
            var result = new List<RatingId>(keys.Count);
            foreach (string key in keys)
            {
                if (!RatingIds.TryParse(key, out RatingId id))
                {
                    throw new DataPackException($"player '{player}': unknown rating key '{key}'");
                }
                result.Add(id);
            }
            return result;
        }
    }

    // 구단 전설: {"name", "ko", "team", "positions", "heightCm", "peak"(화면 종합), "mvps", "seasons", "strengths"(3개), "skills"(1~3개)}
    public sealed class PackLegendDocument
    {
        public const int MinPeak = 80;
        public const int MaxPeak = 99;
        public const int StrengthCount = 3;
        public const int MaxSkills = 3;

        public string? Name { get; set; }
        public string? Ko { get; set; }
        public string? Team { get; set; }
        public List<string>? Positions { get; set; }
        public int? HeightCm { get; set; }
        public int? Peak { get; set; }
        public int? Mvps { get; set; }
        public int? Seasons { get; set; }
        public List<string>? Strengths { get; set; }
        public List<string>? Skills { get; set; }

        internal LegendSpec Map()
        {
            string name = Name ?? string.Empty;
            int space = name.IndexOf(' ');
            if (space <= 0 || space == name.Length - 1) throw new DataPackException($"legend '{name}': name needs a first and last name");
            List<string> positions = Positions ?? new List<string>();
            if (positions.Count < 1 || positions.Count > 2) throw new DataPackException($"legend '{name}': needs 1 or 2 positions");
            Position primary = PackPlayerDocument.ParsePosition(name, positions[0]);
            Position? secondary = positions.Count == 2 ? PackPlayerDocument.ParsePosition(name, positions[1]) : (Position?)null;
            if (HeightCm == null || HeightCm < 150 || HeightCm > 240) throw new DataPackException($"legend '{name}': heightCm must be 150-240");
            if (Peak == null || Peak < MinPeak || Peak > MaxPeak) throw new DataPackException($"legend '{name}': peak must be {MinPeak}-{MaxPeak}");
            IReadOnlyList<RatingId> strengths = PackPlayerDocument.ParseRatings(name, Strengths);
            if (strengths.Count != StrengthCount) throw new DataPackException($"legend '{name}': needs exactly {StrengthCount} strengths");
            return new LegendSpec(name.Substring(0, space), name.Substring(space + 1), Ko ?? string.Empty, Team ?? string.Empty, primary, secondary,
                HeightCm.Value, Peak.Value, Math.Max(0, Mvps ?? 0), Math.Max(0, Seasons ?? 0), strengths, ParseSkills(name, Skills));
        }

        private static IReadOnlyList<SkillId> ParseSkills(string legend, List<string>? keys)
        {
            if (keys == null || keys.Count < 1 || keys.Count > MaxSkills) throw new DataPackException($"legend '{legend}': needs 1-{MaxSkills} skills");
            var result = new List<SkillId>(keys.Count);
            foreach (string key in keys)
            {
                if (!Enum.TryParse(key, ignoreCase: false, out SkillId id) || !Enum.IsDefined(typeof(SkillId), id))
                {
                    throw new DataPackException($"legend '{legend}': unknown skill '{key}'");
                }
                result.Add(id);
            }
            return result;
        }
    }
}
