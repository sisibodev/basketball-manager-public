using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Basketball.Sim.Records
{
    // 기록의 범위: 통산 · 단일 시즌 · 한 경기 (모두 정규 시즌)
    public enum RecordScope
    {
        Career,
        Season,
        Game,
    }

    // 기록 한 종류의 정의. PerGame이면 값은 0.01 단위 (5036 = 50.36)
    public sealed class RecordDef
    {
        public RecordDef(string id, RecordScope scope, string name, string unit, bool perGame = false)
        {
            Id = id;
            Scope = scope;
            Name = name;
            Unit = unit;
            PerGame = perGame;
        }

        public string Id { get; }
        public RecordScope Scope { get; }
        public string Name { get; }
        public string Unit { get; }
        public bool PerGame { get; }

        public string Format(int value) => PerGame
            ? (value / 100.0).ToString("0.0", CultureInfo.InvariantCulture) + Unit
            : value.ToString("N0", CultureInfo.InvariantCulture) + Unit;
    }

    // 지금 기록 보유자. SeasonNumber 0 = 실제 NBA 기록 (게임 시작 때 값), 1 이상 = 게임 속 그 시즌에 세운 기록
    public sealed class LeagueRecord
    {
        public string Id { get; set; } = "";
        public int Value { get; set; }
        public string Holder { get; set; } = "";
        public string Team { get; set; } = "";
        public string When { get; set; } = "";     // "1961-62", 통산은 활동 기간 "1984-2003"
        public string Detail { get; set; } = "";   // 한 경기 기록은 날짜·상대, 현역 통산은 "현역 · 2025-26 시즌 종료 기준"
        public int PlayerId { get; set; } = -1;
        public int SeasonNumber { get; set; }

        public bool InGame => SeasonNumber > 0;

        public LeagueRecord Copy() => (LeagueRecord)MemberwiseClone();
    }

    // 기록이 바뀐 한 번: 누가 언제 무엇을 넘었나 (Previous = 넘기 전 보유자)
    public sealed class RecordChange
    {
        public string Id { get; set; } = "";
        public int SeasonNumber { get; set; }
        public LeagueRecord Previous { get; set; } = new LeagueRecord();
        public LeagueRecord Current { get; set; } = new LeagueRecord();
    }

    // 리그 기록판: 실제 NBA 기록으로 시작해 게임 속 선수가 넘으면 바뀐다. 세이브에 그대로 들어간다
    public sealed class LeagueRecordBook
    {
        public List<LeagueRecord> Records { get; set; } = new List<LeagueRecord>();
        public List<RecordChange> History { get; set; } = new List<RecordChange>();   // 바뀐 순서 (오래된 것 먼저)
        public int AveragesSeason { get; set; }   // 평균 기록을 마지막으로 따진 시즌 (시즌마다 한 번)

        // 시즌 1이 시작하는 해 (시즌 표기용. 0 = 옛 세이브 → 2026). 시작 연도 실제 리그는 1990~2026
        public int StartYear { get; set; }

        // baseline: 시작 연도 실제 리그의 그 해 기준값 (HistoryData.RecordsOf). 없으면 지금 NBA 기록
        public static LeagueRecordBook Create(int startYear = NbaRecords.FirstSeasonStartYear, IReadOnlyList<LeagueRecord>? baseline = null)
        {
            var book = new LeagueRecordBook { StartYear = startYear };
            book.EnsureAll(baseline);
            return book;
        }

        // 빠진 기록 칸을 기준값(없으면 실제 NBA 값)으로 채운다 (기록 종류가 늘어난 뒤의 세이브). 정의 순서로 다시 놓는다
        public void EnsureAll(IReadOnlyList<LeagueRecord>? baseline = null)
        {
            Records ??= new List<LeagueRecord>();
            History ??= new List<RecordChange>();
            var byId = new Dictionary<string, LeagueRecord>();
            foreach (LeagueRecord r in Records)
            {
                if (r != null && !byId.ContainsKey(r.Id)) byId[r.Id] = r;
            }
            LeagueRecord Base(string id) => baseline?.FirstOrDefault(b => b.Id == id)?.Copy() ?? NbaRecords.Baseline(id);
            Records = NbaRecords.Defs.Select(d => byId.TryGetValue(d.Id, out LeagueRecord? r) ? r : Base(d.Id)).ToList();
        }

        public LeagueRecord Get(string id) => Records.FirstOrDefault(r => r.Id == id)
            ?? throw new ArgumentException($"unknown record {id}", nameof(id));

        public IEnumerable<RecordChange> ChangesOf(string id) => History.Where(c => c.Id == id);

        // 후보 기록을 내민다. 지금 기록보다 크면 바꾸고 true (같으면 그대로).
        // 같은 선수가 자기 기록을 늘리는 경우: 통산은 값만 늘리고, 단일 시즌은 같은 시즌이면 값만 (이력의 마지막 줄도) 늘린다.
        // 그 밖에는 이력에 한 줄 남긴다
        public bool Offer(LeagueRecord candidate)
        {
            if (candidate.When.Length == 0 && candidate.SeasonNumber > 0)
                candidate.When = NbaRecords.SeasonLabel(candidate.SeasonNumber, StartYear > 0 ? StartYear : NbaRecords.FirstSeasonStartYear);
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            RecordDef def = NbaRecords.Def(candidate.Id);
            int index = Records.FindIndex(r => r.Id == candidate.Id);
            if (index < 0) throw new ArgumentException($"unknown record {candidate.Id}", nameof(candidate));
            LeagueRecord now = Records[index];
            if (candidate.Value <= now.Value) return false;

            bool samePlayer = now.InGame && now.PlayerId >= 0 && now.PlayerId == candidate.PlayerId;
            bool extend = samePlayer && (def.Scope == RecordScope.Career || (def.Scope == RecordScope.Season && now.SeasonNumber == candidate.SeasonNumber));
            Records[index] = candidate.Copy();
            if (extend)
            {
                if (def.Scope == RecordScope.Season)
                {
                    RecordChange? last = History.LastOrDefault(c => c.Id == candidate.Id);
                    if (last != null) last.Current = candidate.Copy();
                }
                return true;
            }
            History.Add(new RecordChange { Id = candidate.Id, SeasonNumber = candidate.SeasonNumber, Previous = now.Copy(), Current = candidate.Copy() });
            return true;
        }
    }
}
