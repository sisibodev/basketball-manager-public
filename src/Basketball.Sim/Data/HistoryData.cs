using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Records;

namespace Basketball.Sim.Data
{
    // 시작 연도 실제 리그(1990~2026)의 역대 자료 (2026-11-15). data/history/ (tools/history/build_history.py가 만든다)
    // - Drafts: 드래프트 연도 → 실제 신인 (실제 지명 순번 순). 그 해 오프시즌 드래프트에 생성 신인 대신 나온다
    // - Records: 시작 연도 → 기록판 기준값 (그 시즌 개막 전까지의 NBA 정규 시즌 개인 기록)
    // - SeasonPack: 시작 연도 → 그 해 개막 리그 팩 (오프시즌에 연고 이전·확장팀을 맞출 때 다음 해 팀 목록을 본다)
    public sealed class HistoryData
    {
        public const int FirstYear = 1990;
        public const int LastYear = NbaRecords.FirstSeasonStartYear;   // 2026 = 지금 리그 팩 (data/packs/real.json)

        public HistoryData(IReadOnlyDictionary<int, IReadOnlyList<HistoryRookie>> drafts,
            IReadOnlyDictionary<int, IReadOnlyList<LeagueRecord>> records, Func<int, DataPack?> seasonPack)
        {
            Drafts = drafts ?? throw new ArgumentNullException(nameof(drafts));
            Records = records ?? throw new ArgumentNullException(nameof(records));
            SeasonPack = seasonPack ?? throw new ArgumentNullException(nameof(seasonPack));
        }

        public IReadOnlyDictionary<int, IReadOnlyList<HistoryRookie>> Drafts { get; }
        public IReadOnlyDictionary<int, IReadOnlyList<LeagueRecord>> Records { get; }
        public Func<int, DataPack?> SeasonPack { get; }

        public static bool IsStartYear(int year) => year >= FirstYear && year <= LastYear;

        public IReadOnlyList<HistoryRookie> DraftOf(int year) =>
            Drafts.TryGetValue(year, out IReadOnlyList<HistoryRookie>? list) ? list : Array.Empty<HistoryRookie>();

        // 그 시작 연도의 기록판 기준값 (새 사본). 없으면 null → 지금 NBA 기록(NbaRecords)
        public IReadOnlyList<LeagueRecord>? RecordsOf(int startYear) =>
            Records.TryGetValue(startYear, out IReadOnlyList<LeagueRecord>? list) ? list.Select(r => r.Copy()).ToList() : null;

        // drafts.json: {"1996": [HistoryRookieDocument…]} · records.json: {"1990": [HistoryRecordDocument…]}
        public static HistoryData Map(Dictionary<string, List<HistoryRookieDocument>>? drafts,
            Dictionary<string, List<HistoryRecordDocument>>? records, Func<int, DataPack?> seasonPack)
        {
            var d = new Dictionary<int, IReadOnlyList<HistoryRookie>>();
            foreach (KeyValuePair<string, List<HistoryRookieDocument>> kv in drafts ?? new Dictionary<string, List<HistoryRookieDocument>>())
            {
                d[Year(kv.Key, "drafts")] = kv.Value.Select(r => r.Map()).ToList();
            }
            var r = new Dictionary<int, IReadOnlyList<LeagueRecord>>();
            foreach (KeyValuePair<string, List<HistoryRecordDocument>> kv in records ?? new Dictionary<string, List<HistoryRecordDocument>>())
            {
                r[Year(kv.Key, "records")] = kv.Value.Select(x => x.Map()).ToList();
            }
            return new HistoryData(d, r, seasonPack);
        }

        private static int Year(string key, string file) =>
            int.TryParse(key, out int y) && y >= 1946 && y <= 2100 ? y : throw new DataPackException($"history {file}: bad year '{key}'");
    }

    // 실제 신인 한 명. Tier = 첫 시즌 실력, PeakTier = 실제 커리어 최고 시즌 (잠재력)
    public sealed class HistoryRookie
    {
        public HistoryRookie(string name, int pick, Position primary, Position? secondary, int? age, int? heightCm,
            PlayerTier tier, PlayerTier peakTier, IReadOnlyList<RatingId> strengths, int? jersey)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new DataPackException("history rookie name is required");
            Name = name;
            Pick = pick;
            Primary = primary;
            Secondary = secondary;
            Age = age;
            HeightCm = heightCm;
            Tier = tier;
            PeakTier = peakTier;
            Strengths = strengths ?? Array.Empty<RatingId>();
            Jersey = jersey;
        }

        public string Name { get; }
        public int Pick { get; }
        public Position Primary { get; }
        public Position? Secondary { get; }
        public int? Age { get; }
        public int? HeightCm { get; }
        public PlayerTier Tier { get; }
        public PlayerTier PeakTier { get; }
        public IReadOnlyList<RatingId> Strengths { get; }
        public int? Jersey { get; }
    }

    public sealed class HistoryRookieDocument
    {
        public string? Name { get; set; }
        public int Pick { get; set; }
        public List<string>? Positions { get; set; }
        public int? Age { get; set; }
        public int? HeightCm { get; set; }
        public string? Tier { get; set; }
        public string? PeakTier { get; set; }
        public List<string>? Strengths { get; set; }
        public int? Jersey { get; set; }

        internal HistoryRookie Map()
        {
            string name = Name ?? string.Empty;
            List<string> positions = Positions ?? new List<string>();
            if (positions.Count < 1 || positions.Count > 2) throw new DataPackException($"history rookie '{name}': needs 1 or 2 positions");
            Position primary = PackPlayerDocument.ParsePosition(name, positions[0]);
            Position? secondary = positions.Count == 2 ? PackPlayerDocument.ParsePosition(name, positions[1]) : (Position?)null;
            if (secondary == primary) secondary = null;
            int? age = Age is int a ? Math.Max(FeaturedPlayer.MinAge, Math.Min(FeaturedPlayer.MaxAge, a)) : (int?)null;
            int? jersey = Jersey is >= 0 and <= PlayerHonors.MaxJersey ? Jersey : null;
            return new HistoryRookie(name, Pick, primary, secondary, age, HeightCm, ParseTier(name, Tier), ParseTier(name, PeakTier),
                PackPlayerDocument.ParseRatings(name, Strengths), jersey);
        }

        private static PlayerTier ParseTier(string name, string? text) =>
            Enum.TryParse(text, ignoreCase: true, out PlayerTier t) && Enum.IsDefined(typeof(PlayerTier), t)
                ? t : throw new DataPackException($"history rookie '{name}': unknown tier '{text}'");
    }

    // 기록판 기준값 한 줄. Holder는 영문 이름 (화면에는 KoreanNames로), Team은 한글 팀 이름
    public sealed class HistoryRecordDocument
    {
        public string? Id { get; set; }
        public int Value { get; set; }
        public string? Holder { get; set; }
        public string? Team { get; set; }
        public string? When { get; set; }
        public string? Detail { get; set; }

        internal LeagueRecord Map() => new LeagueRecord
        {
            Id = Id ?? throw new DataPackException("history record id is required"),
            Value = Value,
            Holder = string.IsNullOrEmpty(Holder) ? "여러 선수" : KoreanNames.Of(Holder!),
            Team = Team ?? string.Empty,
            When = When ?? string.Empty,
            Detail = Detail ?? string.Empty,
        };
    }
}
