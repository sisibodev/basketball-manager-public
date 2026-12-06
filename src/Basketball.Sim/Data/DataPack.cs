using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Data
{
    // 이름·구단 데이터 팩. 코드에는 이름을 하드코딩하지 않고 팩 파일(JSON 등)에서 읽는다.
    // fictional = 배포용 가상 팩, parody = 개발·플레이용 패러디 팩. 로더는 Basketball.Sim.IO에 있다
    public sealed class DataPack
    {
        public const int MinFirstNames = 20;
        public const int MinLastNames = 20;

        public DataPack(
            string id,
            IReadOnlyList<string> firstNames,
            IReadOnlyList<string> lastNames,
            IReadOnlyList<TeamIdentity> teams,
            IReadOnlyList<FeaturedPlayer> featuredPlayers,
            IReadOnlyList<LegendSpec>? legends = null)
        {
            Id = id;
            FirstNames = firstNames;
            LastNames = lastNames;
            Teams = teams;
            FeaturedPlayers = featuredPlayers;
            Legends = legends ?? Array.Empty<LegendSpec>();
            Validate();
        }

        // 구단 전설 (실제 리그 팩만. 없으면 비어 있다) → HallOfFame.SeedLegends
        public IReadOnlyList<LegendSpec> Legends { get; }

        // 시작 연도 팩(실제 리그 1990~2025)만: 그 시즌이 시작하는 해. 지금 리그 팩은 null
        public int? StartYear { get; init; }

        public string Id { get; }
        public IReadOnlyList<string> FirstNames { get; }
        public IReadOnlyList<string> LastNames { get; }
        public IReadOnlyList<TeamIdentity> Teams { get; }
        public IReadOnlyList<FeaturedPlayer> FeaturedPlayers { get; }

        private void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new DataPackException("pack id is required");
            if (FirstNames == null || FirstNames.Count < MinFirstNames)
            {
                throw new DataPackException($"pack '{Id}': needs at least {MinFirstNames} first names");
            }
            if (LastNames == null || LastNames.Count < MinLastNames)
            {
                throw new DataPackException($"pack '{Id}': needs at least {MinLastNames} last names");
            }
            RequireNonBlank(FirstNames, "first name");
            RequireNonBlank(LastNames, "last name");
            if (Teams == null || Teams.Count < 2)
            {
                throw new DataPackException($"pack '{Id}': needs at least 2 teams");
            }
            if (FeaturedPlayers == null)
            {
                throw new DataPackException($"pack '{Id}': featured players list is required (may be empty)");
            }

            var abbrs = new HashSet<string>(StringComparer.Ordinal);
            foreach (TeamIdentity team in Teams)
            {
                if (!abbrs.Add(team.Abbr))
                {
                    throw new DataPackException($"pack '{Id}': duplicate team abbr '{team.Abbr}'");
                }
            }

            var perTeam = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (FeaturedPlayer p in FeaturedPlayers)
            {
                if (!abbrs.Contains(p.TeamAbbr))
                {
                    throw new DataPackException($"pack '{Id}': player '{p.Name}' references unknown team '{p.TeamAbbr}'");
                }
                perTeam.TryGetValue(p.TeamAbbr, out int n);
                perTeam[p.TeamAbbr] = n + 1;
                int rosterSize = Generation.LeagueGenerator.RosterSize;
                if (n + 1 > rosterSize)
                {
                    throw new DataPackException($"pack '{Id}': team '{p.TeamAbbr}' has more than {rosterSize} featured players");
                }
            }

            var legendNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (LegendSpec l in Legends)
            {
                if (!abbrs.Contains(l.TeamAbbr)) throw new DataPackException($"pack '{Id}': legend '{l.Name}' references unknown team '{l.TeamAbbr}'");
                if (!legendNames.Add(l.Name)) throw new DataPackException($"pack '{Id}': duplicate legend '{l.Name}'");
            }
        }

        private void RequireNonBlank(IReadOnlyList<string> names, string what)
        {
            for (int i = 0; i < names.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(names[i]))
                {
                    throw new DataPackException($"pack '{Id}': {what} #{i} is blank");
                }
            }
        }
    }

    public sealed class DataPackException : Exception
    {
        public DataPackException(string message)
            : base(message)
        {
        }
    }
}
