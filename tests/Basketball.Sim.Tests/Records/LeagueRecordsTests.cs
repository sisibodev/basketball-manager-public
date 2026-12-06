using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Records;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Records;

public sealed class LeagueRecordsTests
{
    // 실제 NBA 기록은 짧은 테스트 시즌에서 넘을 수 없으니 모든 값을 0으로 낮춘 기록판
    private static LeagueRecordBook LoweredBook()
    {
        LeagueRecordBook book = LeagueRecordBook.Create();
        foreach (LeagueRecord r in book.Records) r.Value = 0;
        return book;
    }

    private static LeagueRecord Cand(string id, int value, int playerId, int season) => new LeagueRecord
    {
        Id = id, Value = value, Holder = $"선수{playerId}", Team = "팀", When = NbaRecords.SeasonLabel(season), PlayerId = playerId, SeasonNumber = season,
    };

    private static (League league, Season season) NewSeason(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        return (league, Season.Create(league, new SeasonOptions(gamesPerTeam: 10), seed));
    }

    // 시즌을 끝까지 치르며 매일 기록판을 따진다 (육성 모드와 같은 순서)
    private static void PlayOut(LeagueRecordBook book, Season season)
    {
        while (season.Phase != SeasonPhase.Completed)
        {
            bool regular = RecordKeeper.IsRegularDay(season);
            IReadOnlyList<GameResult> results = season.SimulateDay();
            RecordKeeper.AfterDay(book, season, results, regular);
        }
    }

    [Fact]
    public void NewBook_StartsWithTheRealNbaRecords()
    {
        LeagueRecordBook book = LeagueRecordBook.Create();

        Assert.Equal(NbaRecords.Defs.Count, book.Records.Count);
        Assert.Equal(24, book.Records.Count);
        Assert.Empty(book.History);
        Assert.All(book.Records, r => Assert.False(r.InGame));
        Assert.Equal(100, book.Get("game-pts").Value);
        Assert.Equal(NbaRecords.Baseline("game-pts").Holder, book.Get("game-pts").Holder);
        Assert.Equal(43440, book.Get("career-pts").Value);
        Assert.Equal(4248, book.Get("career-3pm").Value);
        Assert.Equal(402, book.Get("season-3pm").Value);
        Assert.Equal("50.4점", NbaRecords.Def("season-ppg").Format(book.Get("season-ppg").Value));
        Assert.Equal("43,440점", NbaRecords.Def("career-pts").Format(43440));
    }

    [Fact]
    public void SeasonLabel_StartsTheGameAfterTheBaselineSeason()
    {
        Assert.Equal("2026-27", NbaRecords.SeasonLabel(1));
        Assert.Equal("2028-29", NbaRecords.SeasonLabel(3));
        Assert.Equal("2099-00", NbaRecords.SeasonLabel(74));
    }

    [Fact]
    public void Offer_ReplacesOnlyAHigherValue_AndKeepsWhoItBeat()
    {
        LeagueRecordBook book = LeagueRecordBook.Create();

        Assert.False(book.Offer(Cand("game-pts", 100, 7, 2)));   // 같으면 그대로
        Assert.True(book.Offer(Cand("game-pts", 101, 7, 2)));

        LeagueRecord now = book.Get("game-pts");
        Assert.Equal(101, now.Value);
        Assert.Equal("2027-28", now.When);
        Assert.True(now.InGame);
        RecordChange change = Assert.Single(book.History);
        Assert.Equal(NbaRecords.Baseline("game-pts").Holder, change.Previous.Holder);
        Assert.Equal(100, change.Previous.Value);
        Assert.Equal(2, change.SeasonNumber);
    }

    [Fact]
    public void Offer_SamePlayerExtendingASeasonOrCareerRecord_DoesNotAddHistory()
    {
        LeagueRecordBook book = LoweredBook();

        book.Offer(Cand("season-pts", 10, 3, 1));
        book.Offer(Cand("season-pts", 20, 3, 1));   // 같은 시즌 더 쌓임
        book.Offer(Cand("career-pts", 10, 3, 1));
        book.Offer(Cand("career-pts", 50, 3, 4));   // 같은 선수 통산 늘어남
        book.Offer(Cand("game-pts", 30, 3, 1));
        book.Offer(Cand("game-pts", 31, 3, 1));     // 한 경기 기록은 매번 새 줄

        Assert.Single(book.ChangesOf("season-pts"));
        Assert.Equal(20, book.ChangesOf("season-pts").Single().Current.Value);
        Assert.Single(book.ChangesOf("career-pts"));
        Assert.Equal(50, book.Get("career-pts").Value);
        Assert.Equal(2, book.ChangesOf("game-pts").Count());

        book.Offer(Cand("season-pts", 25, 3, 2));   // 다음 시즌에 자기 기록을 넘으면 새 줄
        Assert.Equal(2, book.ChangesOf("season-pts").Count());
    }

    [Fact]
    public void EnsureAll_FillsMissingRecordsFromAnOldSave()
    {
        var book = new LeagueRecordBook { Records = new List<LeagueRecord> { Cand("game-pts", 120, 5, 3) }, History = null! };

        book.EnsureAll();

        Assert.Equal(NbaRecords.Defs.Count, book.Records.Count);
        Assert.Equal(120, book.Get("game-pts").Value);
        Assert.Equal(55, book.Get("game-reb").Value);
        Assert.NotNull(book.History);
    }

    [Fact]
    public void AfterDay_RealRecordsStand_InAShortSeason()
    {
        var (_, season) = NewSeason(51);
        LeagueRecordBook book = LeagueRecordBook.Create();

        PlayOut(book, season);

        Assert.Empty(book.History);
        Assert.Equal(1, book.AveragesSeason);
    }

    [Fact]
    public void AfterDay_InGamePlayersTakeTheRecords_WithTheSeasonYear()
    {
        var (league, season) = NewSeason(52);
        LeagueRecordBook book = LoweredBook();

        PlayOut(book, season);

        Assert.All(book.Records, r => Assert.True(r.InGame, r.Id));
        Assert.All(book.Records, r => Assert.Equal("2026-27", r.When));
        LeagueRecord best = book.Get("season-pts");
        PlayerSeasonLine top = season.RegularSeasonStats.All.OrderByDescending(l => l.Points).First();
        Assert.Equal(top.Points, best.Value);
        Assert.Equal(league.FindPlayer(best.PlayerId)!.KoreanName, best.Holder);
        Assert.StartsWith("vs ", book.Get("game-pts").Detail);
        Assert.True(book.Get("career-gp").Value <= 10);   // 정규 시즌 경기만
        Assert.All(book.History, c => Assert.Equal(1, c.SeasonNumber));
    }

    [Fact]
    public void OpeningDay_CountsAsARegularSeasonDay()
    {
        var (_, season) = NewSeason(56);
        LeagueRecordBook book = LoweredBook();
        Assert.Equal(SeasonPhase.Preseason, season.Phase);

        bool regular = RecordKeeper.IsRegularDay(season);
        IReadOnlyList<GameResult> results = season.SimulateDay();
        RecordKeeper.AfterDay(book, season, results, regular);

        Assert.True(regular);
        Assert.NotEmpty(results);
        Assert.Equal(results.SelectMany(r => r.Home.Lines.Concat(r.Away.Lines)).Max(l => l.Points), book.Get("game-pts").Value);
    }

    [Fact]
    public void AfterDay_IgnoresPlayoffGames()
    {
        var (_, season) = NewSeason(53);
        LeagueRecordBook book = LoweredBook();
        while (season.Phase == SeasonPhase.RegularSeason) RecordKeeper.AfterDay(book, season, season.SimulateDay(), true);
        int gameHistory = book.ChangesOf("game-pts").Count();
        int seasonPts = book.Get("season-pts").Value;

        while (season.Phase != SeasonPhase.Completed) RecordKeeper.AfterDay(book, season, season.SimulateDay(), false);

        Assert.Equal(gameHistory, book.ChangesOf("game-pts").Count());
        Assert.Equal(seasonPts, book.Get("season-pts").Value);
    }

    [Fact]
    public void AfterDay_AveragesNeedSeventyPercentOfTheGames()
    {
        var (_, season) = NewSeason(54);
        LeagueRecordBook book = LoweredBook();

        PlayOut(book, season);

        LeagueRecord ppg = book.Get("season-ppg");
        PlayerSeasonLine line = season.RegularSeasonStats.Find(ppg.PlayerId)!;
        Assert.True(line.Games >= 7);
        Assert.Equal(line.Points * 100 / line.Games, ppg.Value);
    }

    [Fact]
    public void CareerTotals_AddFinishedSeasonsToThisSeason()
    {
        var (league, season) = NewSeason(55);
        LeagueRecordBook book = LoweredBook();
        PlayOut(book, season);
        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, 9);
        off.RunToEnd();
        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 10));
        PlayOut(book, next);

        Dictionary<int, int[]> past = RecordKeeper.PastCareerTotals(league);
        LeagueRecord career = book.Get("career-pts");
        int expected = (past.TryGetValue(career.PlayerId, out int[]? before) ? before[0] : 0)
            + (next.RegularSeasonStats.Find(career.PlayerId)?.Points ?? 0);

        Assert.Equal(2, league.SeasonNumber);
        Assert.Equal(expected, career.Value);
        Assert.True(career.Value > next.RegularSeasonStats.All.Max(l => l.Points));
        Assert.Equal(2, book.AveragesSeason);
    }
}
