using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // 서버에 올라온 다른 사람의 은퇴 선수 (작업 69). 남의 리그 드래프트에 19세 신인으로 나온다 (환생과 같은 방법)
    public sealed class SharedRetiree
    {
        public const int MaxNicknameLength = 12;
        public const int MaxNamePartLength = 16;
        public const int MaxSkills = 8;
        public const int MinHeightCm = 150, MaxHeightCm = 240;

        public string Id { get; set; } = "";          // 올린 기기가 만든 Id (서버 목록의 키)
        public string Nickname { get; set; } = "";    // 올린 사람의 닉네임 ("파워차")
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public Position Primary { get; set; }
        public Position? Secondary { get; set; }
        public int HeightCm { get; set; }
        public RatingId[] Strengths { get; set; } = Array.Empty<RatingId>();   // 주특기 (높은 능력치 3개)
        public SkillId[] Skills { get; set; } = Array.Empty<SkillId>();        // 전성기 스킬
        public int PeakOvr { get; set; }              // 전성기 화면 종합
        public int Seasons { get; set; }
        public int Mvps { get; set; }
        public int Titles { get; set; }

        public string Name => FirstName.Length == 0 ? LastName : FirstName + " " + LastName;
        public string KoreanName => KoreanNames.Of(Name);

        // 은퇴한 내 선수로 올릴 내용을 만든다 (주특기는 지금 능력치의 높은 3개)
        public static SharedRetiree FromPlayer(Player me, string id, string nickname, IReadOnlyList<SkillId> skills, int peakOvr, int seasons, int mvps, int titles)
        {
            if (me == null) throw new ArgumentNullException(nameof(me));
            return new SharedRetiree
            {
                Id = id ?? "", Nickname = nickname ?? "", FirstName = me.FirstName, LastName = me.LastName,
                Primary = me.Primary, Secondary = me.Secondary, HeightCm = me.HeightCm,
                Strengths = OffseasonReport.Strengths(me), Skills = (skills ?? Array.Empty<SkillId>()).Distinct().Take(MaxSkills).ToArray(),
                PeakOvr = peakOvr, Seasons = seasons, Mvps = mvps, Titles = titles,
            };
        }

        // 드래프트에 넣을 수 있는 줄인가 (Id · 성 · 닉네임이 있고 키가 말이 되는가)
        public bool IsUsable => Id.Length > 0 && (LastName ?? "").Trim().Length > 0 && (Nickname ?? "").Length > 0
            && HeightCm >= MinHeightCm && HeightCm <= MaxHeightCm;
    }

    // 이번 오프시즌에 쓸 서버 선수 목록과 내가 올린 선수 Id (내가 올린 선수는 내 리그에 나오지 않는다)
    public sealed class SharedRetireePool
    {
        public static readonly SharedRetireePool Empty = new SharedRetireePool(Array.Empty<SharedRetiree>(), Array.Empty<string>());

        public SharedRetireePool(IReadOnlyList<SharedRetiree> entries, IEnumerable<string> ownIds)
        {
            Entries = entries ?? Array.Empty<SharedRetiree>();
            OwnIds = new HashSet<string>(ownIds ?? Array.Empty<string>(), StringComparer.Ordinal);
        }

        public IReadOnlyList<SharedRetiree> Entries { get; }
        public IReadOnlyCollection<string> OwnIds { get; }
    }

    // 리그에 들어온 서버 선수의 표시 (선수 Id별. 세이브에 남고, 같은 서버 선수는 한 리그에 한 번만)
    public sealed class SharedOrigin
    {
        public int PlayerId { get; set; }
        public string SharedId { get; set; } = "";
        public string Nickname { get; set; } = "";
        public int PeakOvr { get; set; }      // 올린 선수의 전성기 화면 종합
        public int SkillCount { get; set; }   // 물려받은 스킬 수

        public string Tag => $"{Nickname}의 선수";
    }

    // 드래프트 전: 서버 선수가 있으면 오프시즌마다 8% 확률로 한 명이 19세 신인으로 신인 명단 맨 앞에 든다 (명단 수는 그대로).
    // 따로 떼어 낸 난수를 쓰고, 후보가 없으면 난수를 굴리지 않는다: 목록이 비면 시즌 결과가 그대로다
    public static class SharedDraft
    {
        public const int ChanceBp = 800;

        // 후보: 쓸 수 있는 줄 중 내가 올리지 않았고 이 리그에 아직 안 나온 선수 (Id 순, 같은 Id는 하나만)
        public static List<SharedRetiree> Candidates(League league, SharedRetireePool pool)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (pool == null || pool.Entries.Count == 0) return new List<SharedRetiree>();
            var used = new HashSet<string>(league.SharedOrigins.Values.Select(o => o.SharedId), StringComparer.Ordinal);
            return pool.Entries.Where(r => r != null && r.IsUsable && !pool.OwnIds.Contains(r.Id) && !used.Contains(r.Id))
                .GroupBy(r => r.Id, StringComparer.Ordinal).Select(g => g.First())
                .OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
        }

        public static Player? TryDraft(League league, List<Player> prospects, SharedRetireePool pool, Rng rng)
        {
            if (prospects == null) throw new ArgumentNullException(nameof(prospects));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            List<SharedRetiree> candidates = Candidates(league, pool);
            if (candidates.Count == 0 || prospects.Count == 0 || !rng.Chance(ChanceBp)) return null;
            SharedRetiree pick = candidates[rng.NextInt(candidates.Count)];
            Player rookie = HallOfFame.Rookie(AsEntry(pick), rng, league.AllocatePlayerId());
            league.SharedOrigins[rookie.Id] = new SharedOrigin
            {
                PlayerId = rookie.Id, SharedId = pick.Id, Nickname = pick.Nickname, PeakOvr = pick.PeakOvr, SkillCount = pick.Skills.Length,
            };
            prospects.RemoveAt(prospects.Count - 1);
            prospects.Insert(0, rookie);
            return rookie;
        }

        // 리그에 들어온 서버 선수 표시 (아니면 null)
        public static SharedOrigin? OriginOf(League league, int playerId) =>
            league != null && league.SharedOrigins.TryGetValue(playerId, out SharedOrigin? o) ? o : null;

        private static HallEntry AsEntry(SharedRetiree r) => new HallEntry
        {
            PlayerId = -1, FirstName = r.FirstName ?? "", LastName = r.LastName.Trim(), Primary = r.Primary, Secondary = r.Secondary, HeightCm = r.HeightCm,
            Strengths = r.Strengths ?? Array.Empty<RatingId>(), Skills = r.Skills ?? Array.Empty<SkillId>(),
        };
    }
}
