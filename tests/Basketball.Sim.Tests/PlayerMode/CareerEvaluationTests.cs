using Basketball.Sim.PlayerMode;
using Basketball.Sim.Records;

namespace Basketball.Sim.Tests.PlayerMode;

// 은퇴 커리어 평가 (공유 노트 retirement-evaluation-criteria.md): 레거시 점수 · 등급 · 수식어 · 유형 · 한 줄 평 · 숫자 칸 · 영구결번 · 명예의 전당
public sealed class CareerEvaluationTests
{
    // 원래 종합 값 → 화면 종합: 80 → 94 (올스타급, 헌액 조건), 74 → 85 (올스타급, 헌액 조건 아님), 73 → 84, 60 → 62
    private const int StarRaw = 80, AllStarRaw = 74, Raw84 = 73, PlainRaw = 60;

    private static CareerSeasonLine Line(int season, string team, int ovr = PlainRaw, int games = 70, int starts = 0, int pts = 0, int reb = 0, int ast = 0,
        int tpm = 0, int stl = 0, int blk = 0, int playoffs = 0, bool champ = false) => new CareerSeasonLine
    {
        SeasonNumber = season, Age = 18 + season, TeamAbbr = team, Ovr = ovr, Games = games, Starts = starts, Points = pts, Reb = reb, Ast = ast,
        Tpm = tpm, Stl = stl, Blk = blk, PlayoffGames = playoffs, Champion = champ,
    };

    private static List<CareerSeasonLine> Seasons(int count, Func<int, CareerSeasonLine> line) => Enumerable.Range(1, count).Select(line).ToList();

    // 시안 예시 강도윤: 19시즌 DET 4 → BOS 6 → MIA 9, MVP 1 · 파이널 MVP 1 · 우승 2 (시즌 7, 10) · 올스타급 12시즌 · 전 시즌 주전 · 36,975점
    private static List<CareerSeasonLine> Legend() => Seasons(19, s => Line(s, s <= 4 ? "DET" : s <= 10 ? "BOS" : "MIA", s >= 4 && s <= 15 ? StarRaw : PlainRaw,
        games: 76, starts: 76, pts: s == 1 ? 1947 : 1946, reb: 300, ast: 220, tpm: 150, playoffs: 10, champ: s == 7 || s == 10));

    private static readonly string[] LegendAwards = { "시즌 7 MVP", "시즌 10 플레이오프 MVP" };

    [Fact]
    public void SampleLegend_Scores176AndAHalf_WithTheMockupBreakdown()
    {
        CareerEvaluation e = CareerEvaluation.Evaluate(Legend(), LegendAwards, positionName: "슈팅 가드");

        Assert.Equal(36975, e.Points);
        Assert.Equal("176.5", e.ScoreText);
        Assert.Equal(CareerGrade.Legend, e.Grade);
        Assert.Equal("레전드", e.GradeName);
        Assert.Equal("리그 역사를 바꾼 선수", e.Tone);
        Assert.Equal(new[] { "정규 시즌 MVP", "파이널 MVP", "우승", "올스타급 시즌 (종합 85+)", "주전 시즌", "통산 3만 득점", "뛴 시즌" }, e.Items.Select(i => i.Name));
        Assert.Equal(new[] { "30", "20", "30", "48", "19", "20", "9.5" }, e.Items.Select(i => i.PointsText));
        Assert.Equal("12시즌", e.Items.Single(i => i.Name.StartsWith("올스타급")).Count);
        Assert.Null(e.Modifier);
        Assert.Equal("득점 기계", e.PlayerType);
        Assert.Equal("득점 기계 · MVP 1회 · 우승 2회 (파이널 MVP 1)", e.OneLine);
        Assert.Equal(new[] { ("DET", 4), ("BOS", 6), ("MIA", 9) }, e.Stints);
        Assert.Equal(3, e.TeamCount);
        Assert.Equal(new[] { 7 }, e.MvpSeasons);
        Assert.Equal(new[] { 10 }, e.FinalsMvpSeasons);
        Assert.Equal(new[] { 7, 10 }, e.TitleSeasons);
    }

    [Fact]
    public void SampleLegend_RetiresTheNumberAtMiami_AndShowsAllFiveScenes()
    {
        CareerEvaluation e = CareerEvaluation.Evaluate(Legend(), LegendAwards);

        Assert.NotNull(e.RetiredNumber);
        Assert.Equal("MIA", e.RetiredNumber!.TeamAbbr);
        Assert.Equal(9, e.RetiredNumber.Seasons);
        Assert.Equal(11, e.RetiredNumber.FirstSeason);
        Assert.Equal(19, e.RetiredNumber.LastSeason);
        Assert.True(e.HallInducted);
        Assert.Equal(new[] { CeremonyScene.Announce, CeremonyScene.Film, CeremonyScene.Numbers, CeremonyScene.Grade, CeremonyScene.RetiredNumber, CeremonyScene.HallOfFame }, e.Scenes);
        Assert.Equal("19시즌 · 36,975점 · MVP 1회 · 우승 2회 · 영구결번 마이애미 7", e.HallSummary("마이애미", 7));
    }

    [Theory]
    [InlineData(0, false, CareerGrade.Bench)]
    [InlineData(79, false, CareerGrade.Bench)]
    [InlineData(80, false, CareerGrade.RolePlayer)]
    [InlineData(199, false, CareerGrade.RolePlayer)]
    [InlineData(200, false, CareerGrade.Starter)]
    [InlineData(499, false, CareerGrade.Starter)]
    [InlineData(500, false, CareerGrade.AllStar)]
    [InlineData(899, false, CareerGrade.AllStar)]
    [InlineData(900, false, CareerGrade.HallOfFame)]
    [InlineData(1499, false, CareerGrade.HallOfFame)]
    [InlineData(1500, false, CareerGrade.Legend)]
    [InlineData(10, true, CareerGrade.HallOfFame)]
    [InlineData(1500, true, CareerGrade.Legend)]
    public void GradeOf_FollowsTheThresholds_AndTheHallCondition(int tenths, bool hall, CareerGrade expected)
    {
        Assert.Equal(expected, CareerEvaluation.GradeOf(tenths, hall));
    }

    [Fact]
    public void Ladder_ListsSixGradesFromBenchToLegend()
    {
        Assert.Equal(new[] { "8 미만", "8+", "20+", "50+", "90+", "150+" }, CareerEvaluation.Ladder.Select(l => l.rule));
        Assert.Equal(new[] { "벤치", "롤 플레이어", "주전", "올스타", "명예의 전당", "레전드" }, CareerEvaluation.Ladder.Select(l => CareerEvaluation.NameOf(l.grade)));
    }

    [Fact]
    public void ShortBenchCareer_IsBench_AndTheCeremonyEndsAtTheGrade()
    {
        CareerEvaluation e = CareerEvaluation.Evaluate(Seasons(3, s => Line(s, "AAA", pts: 300)), Array.Empty<string>(), positionName: "센터");

        Assert.Equal("1.5", e.ScoreText);
        Assert.Equal(CareerGrade.Bench, e.Grade);
        Assert.Equal("센터", e.PlayerType);
        Assert.Null(e.RetiredNumber);
        Assert.False(e.HallInducted);
        Assert.Equal(new[] { CeremonyScene.Announce, CeremonyScene.Film, CeremonyScene.Numbers, CeremonyScene.Grade }, e.Scenes);
    }

    [Fact]
    public void Starter_CountsStartingSeasons_AndOtherAwards()
    {
        // 주전 12시즌(12) + 신인상 · 식스맨상(16) + 12시즌(6) = 34 → 주전
        List<CareerSeasonLine> lines = Seasons(12, s => Line(s, s <= 6 ? "AAA" : "BBB", games: 60, starts: 30, pts: 600));
        CareerEvaluation e = CareerEvaluation.Evaluate(lines, new[] { "시즌 1 신인상", "시즌 2 식스맨상", "시즌 3 경기 MVP" });

        Assert.Equal(2, e.OtherAwards);
        Assert.Equal("34", e.ScoreText);
        Assert.Equal(CareerGrade.Starter, e.Grade);
        Assert.Equal(new[] { "그 밖의 상", "주전 시즌", "뛴 시즌" }, e.Items.Select(i => i.Name));
    }

    [Fact]
    public void MvpWinner_QualifiesForTheHall_EvenWithAFewPoints()
    {
        CareerEvaluation e = CareerEvaluation.Evaluate(Seasons(2, s => Line(s, "AAA")), new[] { "시즌 2 MVP" });

        Assert.Equal("31", e.ScoreText);
        Assert.True(e.HallQualified);
        Assert.Equal(CareerGrade.HallOfFame, e.Grade);
        Assert.Contains(CeremonyScene.HallOfFame, e.Scenes);
        Assert.DoesNotContain(CeremonyScene.RetiredNumber, e.Scenes);   // 한 팀 2시즌
    }

    [Fact]
    public void HighPeakOvr_QualifiesForTheHall_AndTrackedPeakCounts()
    {
        Assert.True(CareerEvaluation.Evaluate(Seasons(2, s => Line(s, "AAA", ovr: s == 2 ? StarRaw : PlainRaw)), Array.Empty<string>()).HallQualified);

        List<CareerSeasonLine> plain = Seasons(2, s => Line(s, "AAA", ovr: AllStarRaw));
        Assert.False(CareerEvaluation.Evaluate(plain, Array.Empty<string>()).HallQualified);
        Assert.True(CareerEvaluation.Evaluate(plain, Array.Empty<string>(), trackedRulesPeak: 95).HallQualified);
    }

    [Fact]
    public void Records_AndCareerPoints_AddToTheScore()
    {
        // 리그 기록 2개(20) + 통산 2만 득점(10) + 10시즌(5) = 35
        List<CareerSeasonLine> lines = Seasons(10, s => Line(s, s % 2 == 0 ? "AAA" : "BBB", pts: 2000));
        CareerEvaluation e = CareerEvaluation.Evaluate(lines, Array.Empty<string>(), new[] { "한 시즌 3점슛 성공 415개", "한 경기 득점 101점" });

        Assert.Equal("35", e.ScoreText);
        Assert.Equal("2개", e.Items.Single(i => i.Name == "리그 기록 보유").Count);
        Assert.Contains(e.Items, i => i.Name == "통산 2만 득점" && i.PointsText == "10");
    }

    [Fact]
    public void Modifier_OneClubMan_TenSeasonsAndRetiresThere_BeatsIronMan()
    {
        Assert.Equal("원클럽맨", CareerEvaluation.Evaluate(Seasons(14, s => Line(s, s <= 2 ? "BBB" : "AAA", games: 80)), Array.Empty<string>()).Modifier);
    }

    [Fact]
    public void Modifier_TenSeasonsSomewhereElse_IsNotOneClubMan()
    {
        Assert.Null(CareerEvaluation.Evaluate(Seasons(11, s => Line(s, s <= 10 ? "AAA" : "BBB")), Array.Empty<string>()).Modifier);
    }

    [Fact]
    public void Modifier_Journeyman_FiveTeams()
    {
        string[] teams = { "A1", "A2", "A3", "A4", "A5", "A5" };
        Assert.Equal("저니맨", CareerEvaluation.Evaluate(Seasons(6, s => Line(s, teams[s - 1])), Array.Empty<string>()).Modifier);
    }

    [Fact]
    public void Modifier_RingChaser_ThreeTitlesWithoutMvp()
    {
        List<CareerSeasonLine> lines = Seasons(6, s => Line(s, s <= 3 ? "AAA" : "BBB", champ: s % 2 == 0));
        Assert.Equal("우승 청부사", CareerEvaluation.Evaluate(lines, Array.Empty<string>()).Modifier);
        Assert.Null(CareerEvaluation.Evaluate(lines, new[] { "시즌 2 MVP" }).Modifier);
    }

    [Fact]
    public void Modifier_IronMan_TwelveSeasonsAveraging78Games()
    {
        Assert.Equal("철인", CareerEvaluation.Evaluate(Seasons(12, s => Line(s, s <= 6 ? "AAA" : "BBB", games: 78)), Array.Empty<string>()).Modifier);
        Assert.Null(CareerEvaluation.Evaluate(Seasons(12, s => Line(s, s <= 6 ? "AAA" : "BBB", games: 77)), Array.Empty<string>()).Modifier);
        Assert.Null(CareerEvaluation.Evaluate(Seasons(11, s => Line(s, s <= 6 ? "AAA" : "BBB", games: 82)), Array.Empty<string>()).Modifier);
    }

    [Theory]
    [InlineData(25, 0, 9, 0, 0, "득점 기계")]
    [InlineData(10, 2, 8, 9, 0, "야전 사령관")]
    [InlineData(10, 10, 0, 0, 0, "리바운드 왕")]
    [InlineData(10, 0, 0, 3, 0, "3점 저격수")]
    [InlineData(10, 0, 0, 0, 3, "수비 장인")]
    [InlineData(15, 5, 5, 0, 0, "올라운더")]
    [InlineData(14, 5, 5, 0, 0, "파워 포워드")]
    public void PlayerType_FirstMatchingPerGameRule(int ppg, int rpg, int apg, int tpg, int stocks, string expected)
    {
        const int g = 50;
        var lines = new List<CareerSeasonLine>
        {
            Line(1, "AAA", games: g, pts: ppg * g, reb: rpg * g, ast: apg * g, tpm: tpg * g, stl: stocks * g / 2, blk: stocks * g - stocks * g / 2),
        };
        Assert.Equal(expected, CareerEvaluation.Evaluate(lines, Array.Empty<string>(), positionName: "파워 포워드").PlayerType);
    }

    [Fact]
    public void OneLine_UsesModifierTypeAndFirstTwoAchievementsInOrder()
    {
        // 철인 · 유형 없음(포지션) · MVP · 우승 · 기록 · 득점 없음 → 최고 종합 · 시즌 수
        List<CareerSeasonLine> iron = Seasons(13, s => Line(s, s <= 6 ? "AAA" : "BBB", ovr: s == 5 ? Raw84 : PlainRaw, games: 80, pts: 400));
        Assert.Equal("철인 포인트 가드 · 최고 종합 84 · 13시즌", CareerEvaluation.Evaluate(iron, Array.Empty<string>(), positionName: "포인트 가드").OneLine);

        // 저니맨 3점 저격수 · 리그 기록이 통산 득점보다 앞
        string[] teams = { "A1", "A2", "A3", "A4", "A5" };
        List<CareerSeasonLine> shooter = Seasons(10, s => Line(s, teams[(s - 1) / 2], games: 82, pts: 2000, tpm: 300));
        CareerEvaluation e = CareerEvaluation.Evaluate(shooter, Array.Empty<string>(), new[] { "한 시즌 3점슛 성공 415개" });
        Assert.Equal("저니맨 3점 저격수 · 리그 기록 한 시즌 3점슛 성공 415개 · 통산 2만 득점", e.OneLine);

        // MVP가 우승보다 앞, 파이널 MVP가 없으면 괄호도 없다
        CareerEvaluation champ = CareerEvaluation.Evaluate(Seasons(3, s => Line(s, "AAA", champ: s == 3)), new[] { "시즌 1 MVP", "시즌 2 MVP" });
        Assert.Equal(new[] { "MVP 2회", "우승 1회" }, champ.Achievements.Take(2));
    }

    [Fact]
    public void Cells_KeepTitleAndMvp_WhenTheyAreNotZero()
    {
        CareerEvaluation e = CareerEvaluation.Evaluate(Legend(), LegendAwards);
        Assert.Equal(new[] { "뛴 시즌", "통산 득점", "통산 리바운드", "통산 어시스트", "우승", "정규 시즌 MVP" }, e.Cells.Select(c => c.Label));
        Assert.Equal(new[] { 19, 36975, 5700, 4180, 2, 1 }, e.Cells.Select(c => c.Value));
        Assert.Equal(new[] { false, false, false, false, true, true }, e.Cells.Select(c => c.Accent));
    }

    [Fact]
    public void Cells_ReplaceZeroTitleAndMvp_ThreesThenPeakThenPlayoffs()
    {
        List<CareerSeasonLine> shooter = Seasons(3, s => Line(s, "AAA", tpm: 100, playoffs: 4));
        Assert.Equal(new[] { "3점 성공", "최고 종합" }, CareerEvaluation.Evaluate(shooter, Array.Empty<string>()).Cells.Skip(4).Select(c => c.Label));

        // MVP만 0회: 우승 칸은 그대로, MVP 칸이 3점 성공
        List<CareerSeasonLine> champ = Seasons(3, s => Line(s, "AAA", tpm: 100, champ: s == 1));
        Assert.Equal(new[] { "우승", "3점 성공" }, CareerEvaluation.Evaluate(champ, Array.Empty<string>()).Cells.Skip(4).Select(c => c.Label));

        // 3점이 0개인 센터: 최고 종합 → 플레이오프 경기
        CareerEvaluation center = CareerEvaluation.Evaluate(Seasons(3, s => Line(s, "AAA", playoffs: 4)), Array.Empty<string>());
        Assert.Equal(new[] { "최고 종합", "플레이오프 경기" }, center.Cells.Skip(4).Select(x => x.Label));
        Assert.All(center.Cells.Skip(4), x => Assert.False(x.Accent));

        // 값이 0인 칸은 뒤로 (3점 0 · 플레이오프 0 → 최고 종합, 3점 성공)
        Assert.Equal(new[] { "최고 종합", "3점 성공" }, CareerEvaluation.Evaluate(Seasons(3, s => Line(s, "AAA")), Array.Empty<string>()).Cells.Skip(4).Select(x => x.Label));
    }

    [Fact]
    public void RetiredNumber_LongestTeamWithATitle_EvenWhenItIsNotTheLastTeam()
    {
        // 올스타 등급 (명예의 전당 아님): AAA 8시즌(우승) → BBB 3시즌. 결번은 AAA
        List<CareerSeasonLine> lines = Seasons(11, s => Line(s, s <= 8 ? "AAA" : "BBB", ovr: AllStarRaw, starts: 70, champ: s == 5));
        CareerEvaluation e = CareerEvaluation.Evaluate(lines, Array.Empty<string>());

        Assert.Equal(CareerGrade.AllStar, e.Grade);
        Assert.Equal("BBB", e.LastTeamAbbr);
        Assert.NotNull(e.RetiredNumber);
        Assert.Equal("AAA", e.RetiredNumber!.TeamAbbr);
        Assert.Equal((1, 8), (e.RetiredNumber.FirstSeason, e.RetiredNumber.LastSeason));
        Assert.Equal(new[] { CeremonyScene.Announce, CeremonyScene.Film, CeremonyScene.Numbers, CeremonyScene.Grade, CeremonyScene.RetiredNumber }, e.Scenes);
    }

    [Fact]
    public void RetiredNumber_NeedsSevenSeasons_AndHallGradeOrATitleThere()
    {
        // 7시즌이지만 우승은 다른 팀, 등급은 올스타 → 없음
        List<CareerSeasonLine> noTitle = Seasons(10, s => Line(s, s <= 7 ? "AAA" : "BBB", ovr: AllStarRaw, starts: 70, champ: s == 9));
        Assert.Null(CareerEvaluation.Evaluate(noTitle, Array.Empty<string>()).RetiredNumber);

        // 그 팀에서 우승했지만 6시즌 → 없음
        Assert.Null(CareerEvaluation.Evaluate(Seasons(9, s => Line(s, s <= 6 ? "AAA" : "BBB", champ: s == 2)), Array.Empty<string>()).RetiredNumber);

        // 우승이 없어도 명예의 전당 등급이면 → 결번
        CareerEvaluation e = CareerEvaluation.Evaluate(Seasons(9, s => Line(s, s <= 7 ? "AAA" : "BBB")), new[] { "시즌 3 MVP" });
        Assert.Equal(CareerGrade.HallOfFame, e.Grade);
        Assert.Equal("AAA", e.RetiredNumber?.TeamAbbr);
    }

    [Theory]
    [InlineData("시즌 3 MVP", 3, "MVP")]
    [InlineData("시즌 12 플레이오프 MVP", 12, "플레이오프 MVP")]
    [InlineData("시즌 1 신인상", 1, "신인상")]
    [InlineData("올스타", 0, "올스타")]
    [InlineData("시즌 x MVP", 0, "시즌 x MVP")]
    public void ParseAward_ReadsSeasonAndName(string label, int season, string name)
    {
        Assert.Equal((season, name), CareerEvaluation.ParseAward(label));
    }

    [Fact]
    public void HeldRecordLabels_OnlyInGameRecordsOfThatPlayer()
    {
        LeagueRecordBook book = LeagueRecordBook.Create();
        Assert.True(book.Offer(new LeagueRecord { Id = "season-3pm", Value = 415, Holder = "강도윤", PlayerId = 5, SeasonNumber = 3 }));
        Assert.True(book.Offer(new LeagueRecord { Id = "game-pts", Value = 120, Holder = "남", PlayerId = 6, SeasonNumber = 3 }));

        Assert.Equal(new[] { "한 시즌 3점슛 성공 415개" }, CareerEvaluation.HeldRecordLabels(book, 5));
        Assert.Empty(CareerEvaluation.HeldRecordLabels(null, 5));
        Assert.Empty(CareerEvaluation.HeldRecordLabels(book, -1));
    }

    [Fact]
    public void HallSummary_SkipsWhatTheCareerDoesNotHave()
    {
        CareerEvaluation e = CareerEvaluation.Evaluate(Seasons(2, s => Line(s, "AAA", pts: 500)), new[] { "시즌 2 MVP" });
        Assert.Equal("2시즌 · 1,000점 · MVP 1회", e.HallSummary("마이애미", 7));
    }

    [Fact]
    public void Evaluate_RejectsNullInputs()
    {
        Assert.Throws<ArgumentNullException>(() => CareerEvaluation.Evaluate(null!, Array.Empty<string>()));
        Assert.Throws<ArgumentNullException>(() => CareerEvaluation.Evaluate(new List<CareerSeasonLine>(), null!));
    }
}
