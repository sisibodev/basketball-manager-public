using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.Generation
{
    // 데이터 팩 + 시드 → 리그 (팀 + 14인 로스터 + 규정이 있으면 계약). 팩에 지정된 선수(FeaturedPlayer)를 먼저 배치하고 나머지를 생성한다
    public static class LeagueGenerator
    {
        // 14인 로스터 (NBA 최소 13명 + 1명 여유, 2대1 트레이드가 가능하도록). 앞 5개가 주전 슬롯이고 포지션마다 최소 2명이 된다
        private static readonly Position[] RosterPositions =
        {
            Position.PG, Position.SG, Position.SF, Position.PF, Position.C,
            Position.PG, Position.SG, Position.SF, Position.PF, Position.C,
            Position.PG, Position.SF, Position.C, Position.SG,
        };

        // RosterPositions와 짝을 이루는 등급 틀. 주전 5명 순서는 팀마다 섞는다
        private static readonly PlayerTier[] RosterTiers =
        {
            PlayerTier.Star, PlayerTier.Starter, PlayerTier.Starter, PlayerTier.Starter, PlayerTier.Starter,
            PlayerTier.Role, PlayerTier.Role, PlayerTier.Role, PlayerTier.Role,
            PlayerTier.Bench, PlayerTier.Bench, PlayerTier.Bench, PlayerTier.Bench, PlayerTier.Bench,
        };

        public static int RosterSize => RosterPositions.Length;

        private const ulong ContractSalt = 7;
        private const ulong FreeAgentSalt = 11;

        // 규정이 있는 리그는 시즌 중 영입할 수 있는 FA를 이만큼 두고 시작한다 (벤치급)
        public const int StartingFreeAgents = 20;

        private const int TeamStrengthSd = 3;
        private const int PlayerQualitySd = 2;
        private const int SecondaryPositionChanceBp = 4000;
        private const int MaxNameRetries = 20;

        public static League Generate(DataPack pack, LeagueOptions options, ulong seed)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            if (options == null) throw new ArgumentNullException(nameof(options));

            int teamCount = options.TeamCount == 0 ? pack.Teams.Count : options.TeamCount;
            if (teamCount < 2 || teamCount > pack.Teams.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(options), teamCount,
                    $"team count must be between 2 and {pack.Teams.Count} for pack '{pack.Id}'");
            }

            var rng = new Rng(seed);
            var usedNames = new HashSet<string>(pack.FeaturedPlayers.Select(p => p.Name), StringComparer.Ordinal);
            var ctx = new Context(pack, rng, usedNames);

            IReadOnlyList<TeamIdentity> identities = PickTeams(pack.Teams, teamCount);
            var teams = new List<Team>(teamCount);
            for (int i = 0; i < teamCount; i++)
            {
                teams.Add(new Team(i, identities[i], BuildRoster(ctx, identities[i])));
            }

            if (options.Rules == null) return WithHonors(new League(teams), ctx);
            // 계약은 별도 난수 스트림을 써서 규정 유무와 관계없이 로스터가 같게 나오도록 한다
            ContractBook contracts = ContractGenerator.Generate(teams, options.Rules, Rng.Derive(seed, ContractSalt));
            var league = new League(teams, options.Rules, contracts);
            // FA 풀도 별도 난수 스트림 (로스터·계약은 그대로)
            Rng faRng = Rng.Derive(seed, FreeAgentSalt);
            for (int i = 0; i < StartingFreeAgents; i++) league.AddFreeAgent(DraftClass.Filler(league, pack, faRng));
            return WithHonors(league, ctx);
        }

        // 팩 선수의 실제 등번호·시작 업적을 커리어 기록에 넣는다 (등번호 명성의 시작값). 업적이 없는 선수는 시즌이 끝날 때 기록이 생긴다
        private static League WithHonors(League league, Context ctx)
        {
            league.StartYear = ctx.Pack.StartYear ?? Records.NbaRecords.FirstSeasonStartYear;   // 시작 연도 실제 리그 (1990~2025 팩)
            foreach ((Player player, FeaturedPlayer fp) in ctx.Featured)
            {
                if (fp.Honors is not PlayerHonors h) continue;
                league.Careers[player.Id] = new CareerPeak
                {
                    PlayerId = player.Id, FirstSeason = league.SeasonNumber, PeakOvr = player.RulesOvr, BestSkills = player.Skills.ToArray(),
                    Jersey = h.Jersey, Mvps = h.Mvps, Titles = h.Titles, FinalsMvps = h.FinalsMvps, AllStars = h.AllStars,
                };
            }
            return league;
        }

        // 팩보다 적은 팀을 쓸 때 동·서부를 번갈아 골라 컨퍼런스 크기를 맞춘다 (각 컨퍼런스 안에서는 팩 순서)
        private static IReadOnlyList<TeamIdentity> PickTeams(IReadOnlyList<TeamIdentity> all, int count)
        {
            if (count == all.Count) return all;

            var east = all.Where(t => t.Conference == Conference.East).ToList();
            var west = all.Where(t => t.Conference == Conference.West).ToList();
            var picked = new List<TeamIdentity>(count);
            int e = 0, w = 0;
            while (picked.Count < count)
            {
                bool takeEast = (picked.Count % 2 == 0 && e < east.Count) || w >= west.Count;
                picked.Add(takeEast ? east[e++] : west[w++]);
            }
            return picked;
        }

        private static IReadOnlyList<Player> BuildRoster(Context ctx, TeamIdentity identity)
        {
            Rng rng = ctx.Rng;
            int teamStrength = rng.ApproxNormal(0, TeamStrengthSd);

            var positions = new List<Position>(RosterPositions);
            var tiers = new List<PlayerTier>(RosterTiers);
            Shuffle(rng, tiers, 0, Positions.Count);

            var roster = new List<Player>(RosterSize);
            foreach (FeaturedPlayer fp in ctx.Pack.FeaturedPlayers)
            {
                if (fp.TeamAbbr != identity.Abbr) continue;

                RemoveFirstOrLast(positions, fp.Primary);
                RemoveClosestTier(tiers, fp.Tier);
                SplitName(fp.Name, out string first, out string last);
                Player made = PlayerFactory.Create(rng, ctx.NextId++, first, last, fp.Primary, fp.Secondary,
                    fp.Tier, fp.Age, fp.HeightCm, fp.Strengths, fp.Weaknesses, specialty: true);
                roster.Add(made);
                ctx.Featured.Add((made, fp));
            }

            for (int i = 0; i < positions.Count; i++)
            {
                Position primary = positions[i];
                Position? secondary = rng.Chance(SecondaryPositionChanceBp) ? AdjacentPosition(rng, primary) : null;
                PickName(ctx, out string first, out string last);
                int quality = teamStrength + rng.ApproxNormal(0, PlayerQualitySd);
                roster.Add(PlayerFactory.Create(rng, ctx.NextId++, first, last, primary, secondary,
                    tiers[i], null, null, Array.Empty<RatingId>(), Array.Empty<RatingId>(), quality, specialty: true));
            }

            // OrderBy는 안정 정렬이라 같은 OVR이면 생성 순서(Id)가 유지된다
            return roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).ToList();
        }

        private static void PickName(Context ctx, out string first, out string last)
        {
            for (int attempt = 0; ; attempt++)
            {
                first = ctx.Pack.FirstNames[ctx.Rng.NextInt(ctx.Pack.FirstNames.Count)];
                last = ctx.Pack.LastNames[ctx.Rng.NextInt(ctx.Pack.LastNames.Count)];
                // 이름 조합이 모자라면 중복을 허용한다 (Id로 구분되므로 동작에는 문제없음)
                if (ctx.UsedNames.Add(first + " " + last) || attempt >= MaxNameRetries) return;
            }
        }

        private static void SplitName(string name, out string first, out string last)
        {
            int space = name.IndexOf(' ');
            if (space <= 0)
            {
                first = string.Empty;
                last = name;
                return;
            }
            first = name.Substring(0, space);
            last = name.Substring(space + 1);
        }

        private static Position AdjacentPosition(Rng rng, Position primary)
        {
            int p = (int)primary;
            if (p == 0) return Position.SG;
            if (p == Positions.Count - 1) return Position.PF;
            return (Position)(rng.Chance(Bp.Scale / 2) ? p - 1 : p + 1);
        }

        private static void RemoveFirstOrLast(List<Position> positions, Position pos)
        {
            int idx = positions.IndexOf(pos);
            positions.RemoveAt(idx >= 0 ? idx : positions.Count - 1);
        }

        private static void RemoveClosestTier(List<PlayerTier> tiers, PlayerTier tier)
        {
            int best = 0;
            int bestDist = int.MaxValue;
            for (int i = 0; i < tiers.Count; i++)
            {
                int dist = Math.Abs((int)tiers[i] - (int)tier);
                if (dist < bestDist)
                {
                    best = i;
                    bestDist = dist;
                }
            }
            tiers.RemoveAt(best);
        }

        private static void Shuffle<T>(Rng rng, List<T> list, int start, int count)
        {
            for (int i = count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                T tmp = list[start + i];
                list[start + i] = list[start + j];
                list[start + j] = tmp;
            }
        }

        private sealed class Context
        {
            public Context(DataPack pack, Rng rng, HashSet<string> usedNames)
            {
                Pack = pack;
                Rng = rng;
                UsedNames = usedNames;
            }

            public DataPack Pack { get; }
            public Rng Rng { get; }
            public HashSet<string> UsedNames { get; }
            public int NextId { get; set; } = 1;
            public List<(Player Player, FeaturedPlayer Spec)> Featured { get; } = new List<(Player, FeaturedPlayer)>();
        }
    }
}
