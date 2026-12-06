using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Basketball.Sim.Records;

namespace Basketball.Sim.PlayerMode
{
    // 커리어 평가의 문구: 수식어 · 선수 유형 · 가장 큰 업적 · 한 줄 평 · 커리어 숫자 칸 (기준 문서 2~4장, 인계 문서 7장)
    public sealed partial class CareerEvaluation
    {
        // 유형 기준 (통산 경기당)
        public const int ScorerPpg = 25, PlaymakerApg = 8, ReboundRpg = 10, ShooterTpg = 3, DefenderStocks = 3;
        public const int AllRoundPpg = 15, AllRoundRpg = 5, AllRoundApg = 5;
        private const int LineAchievements = 2;   // 한 줄 평에 붙이는 업적 수

        // 수식어 하나 (앞에서부터 처음 맞는 것): 원클럽맨 → 저니맨 → 우승 청부사 → 철인
        private string? ModifierOf()
        {
            if (LastTeamAbbr.Length > 0 && SeasonsWith(LastTeamAbbr) >= OneClubSeasons) return "원클럽맨";
            if (TeamCount >= JourneymanTeams) return "저니맨";
            if (Titles >= RingChaserTitles && Mvps == 0) return "우승 청부사";
            if (SeasonCount >= IronManSeasons && Games >= IronManGames * SeasonCount) return "철인";
            return null;
        }

        // 선수 유형 (통산 경기당 기록, 처음 맞는 것). 경기가 없거나 맞는 것이 없으면 포지션 이름
        private string TypeOf()
        {
            int g = Games;
            if (g <= 0) return PositionName;
            if (Points >= ScorerPpg * g) return "득점 기계";
            if (Assists >= PlaymakerApg * g) return "야전 사령관";
            if (Rebounds >= ReboundRpg * g) return "리바운드 왕";
            if (Threes >= ShooterTpg * g) return "3점 저격수";
            if (Steals + Blocks >= DefenderStocks * g) return "수비 장인";
            if (Points >= AllRoundPpg * g && Rebounds >= AllRoundRpg * g && Assists >= AllRoundApg * g) return "올라운더";
            return PositionName;
        }

        // 업적 (이 순서로): MVP → 우승(파이널 MVP) → 리그 기록 → 통산 3만/2만 득점 → 최고 종합 → 시즌 수
        private List<string> AchievementList()
        {
            var list = new List<string>();
            if (Mvps > 0) list.Add($"MVP {Mvps}회");
            if (Titles > 0) list.Add(FinalsMvps > 0 ? $"우승 {Titles}회 (파이널 MVP {FinalsMvps})" : $"우승 {Titles}회");
            if (HeldRecords.Count > 0) list.Add($"리그 기록 {HeldRecords[0]}");
            if (Points >= Points30k) list.Add("통산 3만 득점");
            else if (Points >= Points20k) list.Add("통산 2만 득점");
            if (PeakOvr > 0) list.Add($"최고 종합 {PeakOvr}");
            list.Add($"{SeasonCount}시즌");
            return list;
        }

        // "{수식어} {유형} · {업적 1} · {업적 2}"
        private string LineOf()
        {
            string who = string.Join(" ", new[] { Modifier, PlayerType }.Where(s => !string.IsNullOrEmpty(s)));
            IEnumerable<string> parts = new[] { who }.Where(s => s.Length > 0).Concat(Achievements.Take(LineAchievements));
            return string.Join(" · ", parts);
        }

        // 커리어 숫자 여섯 칸: 뛴 시즌 · 통산 득점 · 리바운드 / 어시스트 · 우승 · 정규 시즌 MVP.
        // 우승 · MVP가 0회면 그 칸을 3점 성공 → 최고 종합 → 플레이오프 경기 순서로 바꾼다 (값이 0인 것은 뒤로 미룬다)
        private List<CeremonyCell> CellsOf()
        {
            var cells = new List<CeremonyCell>
            {
                new CeremonyCell("뛴 시즌", SeasonCount, "시즌"),
                new CeremonyCell("통산 득점", Points, "점"),
                new CeremonyCell("통산 리바운드", Rebounds, "개"),
                new CeremonyCell("통산 어시스트", Assists, "개"),
            };
            var spares = new List<CeremonyCell>
            {
                new CeremonyCell("3점 성공", Threes, "개"),
                new CeremonyCell("최고 종합", PeakOvr, ""),
                new CeremonyCell("플레이오프 경기", PlayoffGames, "경기"),
            };
            var fill = new Queue<CeremonyCell>(spares.Where(c => c.Value > 0).Concat(spares.Where(c => c.Value <= 0)));
            cells.Add(Titles > 0 ? new CeremonyCell("우승", Titles, "회", true) : fill.Dequeue());
            cells.Add(Mvps > 0 ? new CeremonyCell("정규 시즌 MVP", Mvps, "회", true) : fill.Dequeue());
            return cells;
        }

        // 명예의 전당 장면의 요약 한 줄: 시즌 수 · 통산 득점 뒤에 있는 것만 (MVP · 우승 · 영구결번)
        public string HallSummary(string? retiredTeamName, int jersey)
        {
            var parts = new List<string> { $"{SeasonCount}시즌", $"{Points.ToString("N0", CultureInfo.InvariantCulture)}점" };
            if (Mvps > 0) parts.Add($"MVP {Mvps}회");
            if (Titles > 0) parts.Add($"우승 {Titles}회");
            if (RetiredNumber != null && !string.IsNullOrEmpty(retiredTeamName)) parts.Add($"영구결번 {retiredTeamName} {jersey}");
            return string.Join(" · ", parts);
        }

        // 은퇴할 때 그 선수 이름으로 남은 리그 기록 글 ("한 시즌 3점슛 성공 415개"). 기록판이 없으면 빈 목록
        public static IReadOnlyList<string> HeldRecordLabels(LeagueRecordBook? book, int playerId)
        {
            var labels = new List<string>();
            if (book?.Records == null || playerId < 0) return labels;
            foreach (LeagueRecord r in book.Records)
            {
                if (r == null || !r.InGame || r.PlayerId != playerId) continue;
                RecordDef? def = NbaRecords.Defs.FirstOrDefault(d => d.Id == r.Id);
                if (def != null) labels.Add($"{ScopeName(def.Scope)} {def.Name} {def.Format(r.Value)}");
            }
            return labels;
        }

        private static string ScopeName(RecordScope scope) => scope switch
        {
            RecordScope.Career => "통산",
            RecordScope.Season => "한 시즌",
            _ => "한 경기",
        };
    }
}
