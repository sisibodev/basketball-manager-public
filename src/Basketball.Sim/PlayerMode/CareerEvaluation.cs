using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.PlayerMode
{
    // 커리어 평가 등급 (낮은 것부터)
    public enum CareerGrade
    {
        Bench,
        RolePlayer,
        Starter,
        AllStar,
        HallOfFame,
        Legend,
    }

    // 은퇴식 장면 (순서대로. 영구결번 · 명예의 전당은 조건이 될 때만)
    public enum CeremonyScene
    {
        Announce,
        Numbers,
        Grade,
        RetiredNumber,
        HallOfFame,
        Film,   // 시즌 필름 (2026-11-16 확정 연출, 발표 다음). 번호는 뒤에 붙인다
    }

    // 레거시 점수 한 줄: 항목 이름 · 횟수 글 · 점수 (0.1점 단위)
    public sealed class LegacyItem
    {
        public LegacyItem(string name, string count, int pointsTenths)
        {
            Name = name;
            Count = count;
            PointsTenths = pointsTenths;
        }

        public string Name { get; }
        public string Count { get; }
        public int PointsTenths { get; }
        public string PointsText => CareerEvaluation.Tenths(PointsTenths);
    }

    // 커리어 숫자 장면의 칸 하나 (Accent = 보조 색 숫자: 진짜 우승 · MVP 칸만)
    public sealed class CeremonyCell
    {
        public CeremonyCell(string label, int value, string unit, bool accent = false)
        {
            Label = label;
            Value = value;
            Unit = unit;
            Accent = accent;
        }

        public string Label { get; }
        public int Value { get; }
        public string Unit { get; }
        public bool Accent { get; }
    }

    // 영구결번: 가장 오래 뛴 팀과 그 팀에서 뛴 시즌
    public sealed class RetiredNumber
    {
        public RetiredNumber(string teamAbbr, int seasons, int firstSeason, int lastSeason)
        {
            TeamAbbr = teamAbbr;
            Seasons = seasons;
            FirstSeason = firstSeason;
            LastSeason = lastSeason;
        }

        public string TeamAbbr { get; }
        public int Seasons { get; }
        public int FirstSeason { get; }
        public int LastSeason { get; }
    }

    // 은퇴한 내 선수의 커리어 평가 (공유 노트 retirement-evaluation-criteria.md · 은퇴식 시안 P52).
    // 화면과 상관없는 순수 계산: 시즌별 기록 · 받은 상 글("시즌 3 MVP") · 은퇴할 때 내 이름으로 남은 리그 기록 글만 받는다.
    // 문구(유형 · 한 줄 평 · 숫자 칸)는 CareerEvaluation.Text.cs
    public sealed partial class CareerEvaluation
    {
        // 점수 (0.1점 단위): 기준 문서 1장
        public const int MvpPoints = 300, FinalsMvpPoints = 200, TitlePoints = 150, OtherAwardPoints = 80;
        public const int AllStarSeasonPoints = 40, StarterSeasonPoints = 10, RecordPoints = 100, SeasonPoints = 5;
        public const int Points20kBonus = 100, Points30kBonus = 200;
        public const int AllStarOvr = 85;   // 올스타급 시즌: 시즌 말 화면 종합
        public const int Points20k = 20000, Points30k = 30000;

        // 등급 기준 (0.1점 단위, 기준 문서 2장)
        public const int LegendTenths = 1500, HallTenths = 900, AllStarTenths = 500, StarterTenths = 200, RoleTenths = 80;

        // 영구결번 · 수식어 (기준 문서 2장 · 5장)
        public const int RetiredNumberSeasons = 7, OneClubSeasons = 10, JourneymanTeams = 5, RingChaserTitles = 3;
        public const int IronManGames = 78, IronManSeasons = 12;

        private CareerEvaluation()
        {
        }

        public IReadOnlyList<CareerSeasonLine> Seasons { get; private set; } = Array.Empty<CareerSeasonLine>();
        public int SeasonCount => Seasons.Count;
        public int Games { get; private set; }
        public int Points { get; private set; }
        public int Rebounds { get; private set; }
        public int Assists { get; private set; }
        public int Steals { get; private set; }
        public int Blocks { get; private set; }
        public int Threes { get; private set; }
        public int PlayoffGames { get; private set; }
        public int PeakOvr { get; private set; }        // 최고 화면 종합
        public int Titles { get; private set; }
        public int Mvps { get; private set; }
        public int FinalsMvps { get; private set; }
        public int OtherAwards { get; private set; }
        public IReadOnlyList<int> TitleSeasons { get; private set; } = Array.Empty<int>();
        public IReadOnlyList<int> MvpSeasons { get; private set; } = Array.Empty<int>();
        public IReadOnlyList<int> FinalsMvpSeasons { get; private set; } = Array.Empty<int>();
        public IReadOnlyList<string> HeldRecords { get; private set; } = Array.Empty<string>();
        public string PositionName { get; private set; } = "";
        public string LastTeamAbbr { get; private set; } = "";
        public int LastSeasonNumber => Seasons.Count == 0 ? 0 : Seasons[Seasons.Count - 1].SeasonNumber;
        public int LastAge => Seasons.Count == 0 ? 0 : Seasons[Seasons.Count - 1].Age;

        // 거쳐 온 팀: 이어서 뛴 시즌을 한 덩어리로 (순서대로)
        public IReadOnlyList<(string abbr, int seasons)> Stints { get; private set; } = Array.Empty<(string, int)>();
        public int TeamCount { get; private set; }

        public IReadOnlyList<LegacyItem> Items { get; private set; } = Array.Empty<LegacyItem>();
        public int ScoreTenths { get; private set; }
        public string ScoreText => Tenths(ScoreTenths);
        public bool HallQualified { get; private set; }   // 명예의 전당 헌액 조건 (HallOfFame.Qualifies)
        public CareerGrade Grade { get; private set; }
        public string GradeName => NameOf(Grade);
        public string Tone => ToneOf(Grade);
        public string? Modifier { get; private set; }
        public string PlayerType { get; private set; } = "";
        public IReadOnlyList<string> Achievements { get; private set; } = Array.Empty<string>();
        public string OneLine { get; private set; } = "";
        public RetiredNumber? RetiredNumber { get; private set; }
        public bool HallInducted => Grade >= CareerGrade.HallOfFame;
        public IReadOnlyList<CeremonyCell> Cells { get; private set; } = Array.Empty<CeremonyCell>();

        // 은퇴식 장면: 발표 · (뛴 시즌이 있으면) 시즌 필름 · 숫자 · 평가는 항상, 영구결번 · 명예의 전당은 조건이 될 때만
        public IReadOnlyList<CeremonyScene> Scenes
        {
            get
            {
                var scenes = new List<CeremonyScene> { CeremonyScene.Announce };
                if (SeasonCount > 0) scenes.Add(CeremonyScene.Film);
                scenes.AddRange(new[] { CeremonyScene.Numbers, CeremonyScene.Grade });
                if (RetiredNumber != null) scenes.Add(CeremonyScene.RetiredNumber);
                if (HallInducted) scenes.Add(CeremonyScene.HallOfFame);
                return scenes;
            }
        }

        // seasons: 커리어 시즌별 기록 (시즌 순), awardLabels: 받은 상 ("시즌 3 MVP", Supermax.AwardLabel 모양),
        // heldRecords: 은퇴할 때 내 이름으로 남은 리그 기록 글 (HeldRecordLabels), positionName: 유형이 없을 때 쓸 포지션 이름,
        // trackedRulesPeak: 리그가 따로 기억한 최고 종합(옛 척도, League.Careers의 PeakOvr. 모르면 0)
        public static CareerEvaluation Evaluate(IReadOnlyList<CareerSeasonLine> seasons, IEnumerable<string> awardLabels,
            IReadOnlyList<string>? heldRecords = null, string positionName = "", int trackedRulesPeak = 0)
        {
            if (seasons == null) throw new ArgumentNullException(nameof(seasons));
            if (awardLabels == null) throw new ArgumentNullException(nameof(awardLabels));
            var e = new CareerEvaluation
            {
                Seasons = seasons.ToList(),
                HeldRecords = heldRecords?.Where(r => !string.IsNullOrEmpty(r)).ToList() ?? new List<string>(),
                PositionName = positionName ?? "",
            };
            e.Totals();
            e.CountAwards(awardLabels.ToList());
            e.Teams();
            e.Score();
            int rulesPeak = Math.Max(trackedRulesPeak, seasons.Count == 0 ? 0 : seasons.Max(l => Ovr.RulesScale(l.Ovr)));
            e.HallQualified = HallOfFame.Qualifies(rulesPeak, e.Mvps);
            e.Grade = GradeOf(e.ScoreTenths, e.HallQualified);
            e.Modifier = e.ModifierOf();
            e.PlayerType = e.TypeOf();
            e.Achievements = e.AchievementList();
            e.OneLine = e.LineOf();
            e.RetiredNumber = e.RetiredNumberOf();
            e.Cells = e.CellsOf();
            return e;
        }

        // 점수 → 등급. 명예의 전당 헌액 조건을 채우면 점수가 모자라도 명예의 전당
        public static CareerGrade GradeOf(int scoreTenths, bool hallQualified)
        {
            if (scoreTenths >= LegendTenths) return CareerGrade.Legend;
            if (scoreTenths >= HallTenths || hallQualified) return CareerGrade.HallOfFame;
            if (scoreTenths >= AllStarTenths) return CareerGrade.AllStar;
            if (scoreTenths >= StarterTenths) return CareerGrade.Starter;
            if (scoreTenths >= RoleTenths) return CareerGrade.RolePlayer;
            return CareerGrade.Bench;
        }

        private void Totals()
        {
            foreach (CareerSeasonLine l in Seasons)
            {
                Games += l.Games;
                Points += l.Points;
                Rebounds += l.Reb;
                Assists += l.Ast;
                Steals += l.Stl;
                Blocks += l.Blk;
                Threes += l.Tpm;
                PlayoffGames += l.PlayoffGames;
                PeakOvr = Math.Max(PeakOvr, Ovr.Scale(l.Ovr));
            }
            TitleSeasons = Seasons.Where(l => l.Champion).Select(l => l.SeasonNumber).ToList();
            Titles = TitleSeasons.Count;
        }

        // 받은 상 글 → 정규 시즌 MVP · 파이널(플레이오프) MVP · 그 밖의 상 (수비왕 · 신인왕 · 식스맨 · 기량발전)
        private void CountAwards(List<string> labels)
        {
            string mvp = SeasonAwards.Name(AwardKind.Mvp), finals = SeasonAwards.Name(AwardKind.PlayoffMvp);
            var others = new HashSet<string>(new[] { AwardKind.DefensivePlayer, AwardKind.Rookie, AwardKind.SixthMan, AwardKind.MostImproved }.Select(SeasonAwards.Name));
            var mvpSeasons = new List<int>();
            var finalsSeasons = new List<int>();
            foreach (string label in labels)
            {
                (int season, string name) = ParseAward(label);
                if (name == mvp) mvpSeasons.Add(season);
                else if (name == finals) finalsSeasons.Add(season);
                else if (others.Contains(name)) OtherAwards++;
            }
            MvpSeasons = mvpSeasons;
            FinalsMvpSeasons = finalsSeasons;
            Mvps = mvpSeasons.Count;
            FinalsMvps = finalsSeasons.Count;
        }

        // "시즌 3 MVP" → (3, "MVP"). 모양이 다르면 (0, 글 그대로)
        public static (int season, string name) ParseAward(string? label)
        {
            const string prefix = "시즌 ";
            if (label == null || label.Length == 0) return (0, "");
            if (!label.StartsWith(prefix, StringComparison.Ordinal)) return (0, label);
            string rest = label.Substring(prefix.Length);
            int space = rest.IndexOf(' ');
            if (space <= 0 || !int.TryParse(rest.Substring(0, space), out int season)) return (0, label);
            return (season, rest.Substring(space + 1));
        }

        private void Teams()
        {
            var stints = new List<(string abbr, int seasons)>();
            foreach (CareerSeasonLine l in Seasons)
            {
                if (l.TeamAbbr.Length == 0) continue;
                int last = stints.Count - 1;
                if (last >= 0 && stints[last].abbr == l.TeamAbbr) stints[last] = (l.TeamAbbr, stints[last].seasons + 1);
                else stints.Add((l.TeamAbbr, 1));
            }
            Stints = stints;
            TeamCount = stints.Select(s => s.abbr).Distinct().Count();
            LastTeamAbbr = stints.Count == 0 ? "" : stints[stints.Count - 1].abbr;
        }

        private int SeasonsWith(string abbr) => Seasons.Count(l => l.TeamAbbr == abbr);

        // 레거시 점수: 점수가 난 항목만 남긴다 (기준 문서 1장, 시안 P52Grade 순서)
        private void Score()
        {
            int allStar = Seasons.Count(l => Ovr.Scale(l.Ovr) >= AllStarOvr);
            int starter = Seasons.Count(l => l.Games > 0 && l.Starts * 2 >= l.Games);
            int bonus = Points >= Points30k ? Points30kBonus : Points >= Points20k ? Points20kBonus : 0;
            var items = new List<LegacyItem>
            {
                new LegacyItem("정규 시즌 MVP", $"{Mvps}회", Mvps * MvpPoints),
                new LegacyItem("파이널 MVP", $"{FinalsMvps}회", FinalsMvps * FinalsMvpPoints),
                new LegacyItem("우승", $"{Titles}회", Titles * TitlePoints),
                new LegacyItem("그 밖의 상", $"{OtherAwards}회", OtherAwards * OtherAwardPoints),
                new LegacyItem($"올스타급 시즌 (종합 {AllStarOvr}+)", $"{allStar}시즌", allStar * AllStarSeasonPoints),
                new LegacyItem("주전 시즌", $"{starter}시즌", starter * StarterSeasonPoints),
                new LegacyItem("리그 기록 보유", $"{HeldRecords.Count}개", HeldRecords.Count * RecordPoints),
                new LegacyItem(Points >= Points30k ? "통산 3만 득점" : "통산 2만 득점", "", bonus),
                new LegacyItem("뛴 시즌", $"{SeasonCount}시즌", SeasonCount * SeasonPoints),
            };
            Items = items.Where(i => i.PointsTenths > 0).ToList();
            ScoreTenths = Items.Sum(i => i.PointsTenths);
        }

        // 0.1 단위 정수 → "176.5", 소수점 아래가 0이면 "176"
        public static string Tenths(int tenths) => tenths % 10 == 0 ? (tenths / 10).ToString() : $"{tenths / 10}.{Math.Abs(tenths % 10)}";

        private RetiredNumber? RetiredNumberOf()
        {
            var teams = Seasons.Where(l => l.TeamAbbr.Length > 0).GroupBy(l => l.TeamAbbr)
                .Select(g => (abbr: g.Key, seasons: g.Count(), champion: g.Any(l => l.Champion), first: g.Min(l => l.SeasonNumber), last: g.Max(l => l.SeasonNumber)))
                .ToList();
            if (teams.Count == 0) return null;
            // 가장 오래 뛴 팀 (같으면 그 팀에서 우승한 팀, 그다음 더 늦게까지 뛴 팀). 마지막 소속 팀이 아니어도 그 팀이 건다
            var top = teams.OrderByDescending(t => t.seasons).ThenByDescending(t => t.champion).ThenByDescending(t => t.last).First();
            bool honored = Grade >= CareerGrade.HallOfFame || top.champion;
            return top.seasons >= RetiredNumberSeasons && honored ? new RetiredNumber(top.abbr, top.seasons, top.first, top.last) : null;
        }

        public static string NameOf(CareerGrade grade) => grade switch
        {
            CareerGrade.Legend => "레전드",
            CareerGrade.HallOfFame => "명예의 전당",
            CareerGrade.AllStar => "올스타",
            CareerGrade.Starter => "주전",
            CareerGrade.RolePlayer => "롤 플레이어",
            _ => "벤치",
        };

        public static string ToneOf(CareerGrade grade) => grade switch
        {
            CareerGrade.Legend => "리그 역사를 바꾼 선수",
            CareerGrade.HallOfFame => "명예의 전당 1순위",
            CareerGrade.AllStar => "한 시대를 대표한 올스타",
            CareerGrade.Starter => "믿고 맡기는 주전",
            CareerGrade.RolePlayer => "팀에 꼭 필요했던 롤 플레이어",
            _ => "코트를 끝까지 지킨 선수",
        };

        // 등급 사다리 (낮은 것부터): 등급 · 기준 글
        public static IReadOnlyList<(CareerGrade grade, string rule)> Ladder { get; } = new[]
        {
            (CareerGrade.Bench, $"{RoleTenths / 10} 미만"), (CareerGrade.RolePlayer, $"{RoleTenths / 10}+"), (CareerGrade.Starter, $"{StarterTenths / 10}+"),
            (CareerGrade.AllStar, $"{AllStarTenths / 10}+"), (CareerGrade.HallOfFame, $"{HallTenths / 10}+"), (CareerGrade.Legend, $"{LegendTenths / 10}+"),
        };
    }
}
