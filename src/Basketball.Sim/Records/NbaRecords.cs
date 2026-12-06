using System;
using System.Collections.Generic;
using System.Linq;

namespace Basketball.Sim.Records
{
    // 실제 NBA 정규 시즌 개인 기록 (2025-26 시즌 종료 기준). 새 커리어의 기록판은 이 값으로 시작한다.
    // 출처 (2026-11-12 확인): 위키백과 List of NBA regular season individual records ("accurate as of the end of 2025–26 NBA season"),
    // List of NBA career … leaders 각 목록. 어시스트 시즌 합계 1,164는 1990-91 (Guinness·NBA.com 선수 소개로 다시 확인)
    // 기준 기록 값(Baselines)은 NbaRecords.Real.cs에 있다. 공개판은 tools/export-public.ps1이 보유자 이름을 뺀 대체 파일을 쓴다
    public static partial class NbaRecords
    {
        public const string BaselineNote = "2025-26 시즌 종료 기준";

        public static readonly IReadOnlyList<RecordDef> Defs = new[]
        {
            new RecordDef("career-pts", RecordScope.Career, "득점", "점"),
            new RecordDef("career-reb", RecordScope.Career, "리바운드", "개"),
            new RecordDef("career-ast", RecordScope.Career, "어시스트", "개"),
            new RecordDef("career-stl", RecordScope.Career, "스틸", "개"),
            new RecordDef("career-blk", RecordScope.Career, "블록", "개"),
            new RecordDef("career-3pm", RecordScope.Career, "3점슛 성공", "개"),
            new RecordDef("career-ftm", RecordScope.Career, "자유투 성공", "개"),
            new RecordDef("career-gp", RecordScope.Career, "출전 경기", "경기"),

            new RecordDef("season-pts", RecordScope.Season, "득점", "점"),
            new RecordDef("season-ppg", RecordScope.Season, "평균 득점", "점", perGame: true),
            new RecordDef("season-reb", RecordScope.Season, "리바운드", "개"),
            new RecordDef("season-rpg", RecordScope.Season, "평균 리바운드", "개", perGame: true),
            new RecordDef("season-ast", RecordScope.Season, "어시스트", "개"),
            new RecordDef("season-apg", RecordScope.Season, "평균 어시스트", "개", perGame: true),
            new RecordDef("season-stl", RecordScope.Season, "스틸", "개"),
            new RecordDef("season-blk", RecordScope.Season, "블록", "개"),
            new RecordDef("season-3pm", RecordScope.Season, "3점슛 성공", "개"),

            new RecordDef("game-pts", RecordScope.Game, "득점", "점"),
            new RecordDef("game-reb", RecordScope.Game, "리바운드", "개"),
            new RecordDef("game-ast", RecordScope.Game, "어시스트", "개"),
            new RecordDef("game-stl", RecordScope.Game, "스틸", "개"),
            new RecordDef("game-blk", RecordScope.Game, "블록", "개"),
            new RecordDef("game-3pm", RecordScope.Game, "3점슛 성공", "개"),
            new RecordDef("game-ftm", RecordScope.Game, "자유투 성공", "개"),
        };

        public static RecordDef Def(string id) => Defs.FirstOrDefault(d => d.Id == id)
            ?? throw new ArgumentException($"unknown record {id}", nameof(id));

        public static IEnumerable<RecordDef> Of(RecordScope scope) => Defs.Where(d => d.Scope == scope);

        // 실제 NBA 기록 (새 사본)
        public static LeagueRecord Baseline(string id) => (Baselines.FirstOrDefault(r => r.Id == id)
            ?? throw new ArgumentException($"no NBA record for {id}", nameof(id))).Copy();

        // 게임 속 시즌 표기: 시즌 1 = 2026-27 (기준 기록 2025-26 다음 시즌). 시작 연도 실제 리그는 시즌 1 = 그 해 (startYear)
        public const int FirstSeasonStartYear = 2026;

        public static string SeasonLabel(int seasonNumber, int startYear = FirstSeasonStartYear)
        {
            int start = startYear + seasonNumber - 1;
            return $"{start}-{(start + 1) % 100:00}";
        }

        private static LeagueRecord R(string id, int value, string holder, string team, string when, string detail) =>
            new LeagueRecord { Id = id, Value = value, Holder = holder, Team = team, When = when, Detail = detail };
    }
}
