using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Seasons;

// 30팀 82경기 시즌 전체는 몇 초 걸리므로 한 번만 돌려 여러 테스트가 공유한다
public sealed class FullSeasonFixture
{
    public FullSeasonFixture()
    {
        League = TestLeagues.Generate(2027);
        Season = Season.Create(League, new SeasonOptions(), 2027);
        Season.SimulateUntil(SeasonPhase.Playoffs);
        EndOfRegularSeasonCondition = League.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id, p => Season.ConditionOf(p.Id));
        Season.SimulateToEnd(r => PlayoffGames++);
    }

    public League League { get; }
    public Season Season { get; }
    public Dictionary<int, int> EndOfRegularSeasonCondition { get; }
    public int PlayoffGames { get; private set; }
}

public sealed class SeasonTests : IClassFixture<FullSeasonFixture>
{
    private readonly FullSeasonFixture _f;
    private readonly ITestOutputHelper _output;

    public SeasonTests(FullSeasonFixture fixture, ITestOutputHelper output)
    {
        _f = fixture;
        _output = output;
    }

    [Fact]
    public void FullSeason_KeepsEveryRegularSeasonScore_InScheduleOrder()
    {
        Season s = _f.Season;

        Assert.Equal(s.Schedule.Count, s.RegularSeasonScores.Count);
        foreach (Team team in _f.League.Teams)
        {
            int pointsFor = 0;
            for (int i = 0; i < s.Schedule.Count; i++)
            {
                ScheduledGame g = s.Schedule[i];
                if (g.HomeId == team.Id) pointsFor += s.RegularSeasonScores[i].Home;
                else if (g.AwayId == team.Id) pointsFor += s.RegularSeasonScores[i].Away;
            }
            Assert.Equal(s.Standings.Of(team.Id).PointsFor, pointsFor);
        }
        Assert.All(s.RegularSeasonScores, sc => Assert.NotEqual(sc.Home, sc.Away));
    }

    [Fact]
    public void FullSeason_EveryTeamPlays82_AndRecordsBalance()
    {
        var records = _f.Season.Standings.All;

        Assert.All(records, r => Assert.Equal(82, r.Games));
        Assert.Equal(30 * 82 / 2, records.Sum(r => r.Wins));
        Assert.Equal(records.Sum(r => r.Wins), records.Sum(r => r.Losses));
        Assert.Equal(records.Sum(r => r.PointsFor), records.Sum(r => r.PointsAgainst));
        Assert.Equal(1230, _f.Season.RegularSeasonGamesPlayed);
    }

    [Fact]
    public void FullSeason_WinDistributionLooksLikeARealLeague()
    {
        var wins = _f.Season.Standings.All.Select(r => r.Wins).ToList();
        double mean = wins.Average();
        double sd = Math.Sqrt(wins.Average(w => (w - mean) * (w - mean)));
        _output.WriteLine($"wins max {wins.Max()} min {wins.Min()} sd {sd:F1}");

        Assert.InRange(wins.Max(), 52, 72);
        Assert.InRange(wins.Min(), 10, 30);
        Assert.InRange(sd, 8, 17);
    }

    [Fact]
    public void FullSeason_CompletesWithPlayoffsAndChampion()
    {
        Season s = _f.Season;
        PlayoffBracket bracket = s.Playoffs!;

        Assert.Equal(SeasonPhase.Completed, s.Phase);
        Assert.Equal(new[] { 8, 4, 2, 1 }, bracket.Rounds.Select(r => r.Count));
        Assert.All(bracket.Rounds.SelectMany(r => r), series =>
        {
            Assert.True(series.IsOver);
            Assert.InRange(series.GamesPlayed, 4, 7);
        });
        Assert.Equal(bracket.Rounds.SelectMany(r => r).Sum(x => x.GamesPlayed) + s.PlayIn!.Games.Count, _f.PlayoffGames);

        PlayoffSeries finals = bracket.Rounds[3][0];
        Conference c1 = s.League.Teams[finals.HighId].Identity.Conference;
        Conference c2 = s.League.Teams[finals.LowId].Identity.Conference;
        Assert.NotEqual(c1, c2);
        Assert.Equal(finals.WinnerId, s.ChampionId);
    }

    [Fact]
    public void SeasonStats_MatchStandingsTotals()
    {
        int statPoints = _f.Season.RegularSeasonStats.All.Sum(l => l.Points);
        int standingsPoints = _f.Season.Standings.All.Sum(r => r.PointsFor);
        Assert.Equal(standingsPoints, statPoints);

        PlayerSeasonLine top = _f.Season.RegularSeasonStats.All.OrderByDescending(l => l.Points).First();
        double ppg = top.Points / (double)top.Games;
        _output.WriteLine($"scoring leader {top.Player.Name} {ppg:F1} ppg in {top.Games} games");
        Assert.InRange(ppg, 22, 40);
    }

    [Fact]
    public void Condition_WearsDownHeavyMinutePlayers_MoreThanBench()
    {
        var stats = _f.Season.RegularSeasonStats.All.Where(l => l.Games > 40).ToList();
        double heavy = stats.Where(l => l.TimeDs / l.Games >= 30 * 600).Average(l => _f.EndOfRegularSeasonCondition[l.Player.Id]);
        double light = stats.Where(l => l.TimeDs / l.Games < 15 * 600).Average(l => _f.EndOfRegularSeasonCondition[l.Player.Id]);
        _output.WriteLine($"end-of-season condition: 30+ mpg {heavy / 100:F1}% vs <15 mpg {light / 100:F1}%");

        Assert.True(heavy < light, $"heavy {heavy} vs light {light}");
        Assert.InRange(heavy, 7000, 9800);
        Assert.All(_f.EndOfRegularSeasonCondition.Values, c => Assert.InRange(c, Condition.Min, Condition.Full));
    }

    [Fact]
    public void FullSeason_InjuriesMakeKeyPlayersMissGames()
    {
        // 팀당 출전 시간 상위 5명. NBA 주전은 대부분 시즌 중 몇 경기씩 빠지고 평균 출전은 65~75경기 안팎이다
        var core = _f.League.Teams.SelectMany(t => t.Roster
            .Select(p => _f.Season.RegularSeasonStats.Find(p.Id)!)
            .OrderByDescending(l => l.TimeDs).Take(5)).ToList();
        int missed = core.Count(l => l.Games < 82);
        double avgGames = core.Average(l => l.Games);
        _output.WriteLine($"rotation players who missed games: {missed} of {core.Count}, avg GP {avgGames:F1}");

        Assert.InRange(missed, 20, core.Count);
        Assert.InRange(avgGames, 60, 80);
    }

    [Fact]
    public void SeasonLevelScoring_StaysNearTarget()
    {
        double ppg = _f.Season.Standings.All.Average(r => r.PointsFor / (double)r.Games);
        _output.WriteLine($"season ppg {ppg:F1}");
        Assert.InRange(ppg, 104, 114);
    }
}

public sealed class SeasonFlowTests
{
    private static Season Small(ulong seed) =>
        Season.Create(TestLeagues.Generate(77, teamCount: 8), new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4), seed);

    private static string Fingerprint(Season s) =>
        string.Join(",", s.Standings.Ranked().Select(r => $"{r.TeamId}:{r.Wins}:{r.PointDiff}"))
        + "|" + s.ChampionId
        + "|" + string.Join(",", s.League.Teams.SelectMany(t => t.Roster).Select(p => s.ConditionOf(p.Id)));

    [Fact]
    public void SameSeed_SameSeason()
    {
        Season a = Small(5);
        Season b = Small(5);
        a.SimulateToEnd();
        b.SimulateToEnd();

        Assert.Equal(Fingerprint(a), Fingerprint(b));
        Assert.NotEqual(Fingerprint(a), Fingerprint(Done(Small(6))));
    }

    [Fact]
    public void Phases_ProgressInOrder_AndTradeDeadlinePasses()
    {
        Season s = Small(1);
        Assert.Equal(SeasonPhase.Preseason, s.Phase);
        Assert.False(s.IsPastTradeDeadline);

        s.SimulateDay();
        Assert.Equal(SeasonPhase.RegularSeason, s.Phase);
        Assert.False(s.IsPastTradeDeadline);

        while (s.Day <= s.TradeDeadlineDay) s.SimulateDay();
        Assert.True(s.IsPastTradeDeadline);

        s.SimulateUntil(SeasonPhase.Playoffs);
        Assert.Equal(SeasonPhase.Playoffs, s.Phase);
        Assert.NotNull(s.Playoffs);
        Assert.Null(s.ChampionId);

        s.SimulateToEnd();
        Assert.Equal(SeasonPhase.Completed, s.Phase);
        Assert.NotNull(s.ChampionId);
        Assert.Throws<InvalidOperationException>(() => s.SimulateDay());
    }

    [Fact]
    public void SimulateUntilRegularSeason_StartsWithoutPlayingGames()
    {
        Season s = Small(2);

        s.SimulateUntil(SeasonPhase.RegularSeason);

        Assert.Equal(SeasonPhase.RegularSeason, s.Phase);
        Assert.Equal(0, s.RegularSeasonGamesPlayed);
        Assert.Equal(0, s.Day);
    }

    [Fact]
    public void Finals_HomeCourtGoesToBetterRecord_NotSeed()
    {
        League league = TestLeagues.Generate(8);
        var standings = new Standings(league);
        var east = league.Teams.Where(t => t.Identity.Conference == Conference.East).ToList();
        var west = league.Teams.Where(t => t.Identity.Conference == Conference.West).ToList();
        // 서부 1·2위가 동부 1위보다 승률이 높다
        standings.Record(west[0].Id, east[5].Id, 100, 90);
        standings.Record(west[0].Id, east[6].Id, 100, 90);
        standings.Record(west[1].Id, east[7].Id, 100, 90);
        standings.Record(west[1].Id, east[8].Id, 100, 90);
        standings.Record(east[0].Id, west[9].Id, 100, 90);
        standings.Record(west[10].Id, east[0].Id, 100, 90);

        PlayoffBracket bracket = PlayoffBracket.Create(standings, league, 8);
        while (!bracket.IsComplete)
        {
            foreach (PlayoffSeries series in bracket.CurrentRound)
            {
                // 서부 2시드(west[1])는 늘 이기고, 나머지 시리즈는 상위 시드가 이긴다
                bool west2Plays = series.HighId == west[1].Id || series.LowId == west[1].Id;
                int favored = west2Plays ? west[1].Id : series.HighId;
                while (!series.IsOver) series.RecordWin(favored);
            }
            bracket.AdvanceIfRoundComplete();
            if (!bracket.IsComplete && bracket.CurrentRound.Count == 1)
            {
                PlayoffSeries finals = bracket.CurrentRound[0];
                Assert.Equal(-1, finals.Pool);
                Assert.Equal(west[1].Id, finals.HighId); // 서부 2시드(2승 0패)가 동부 1시드(1승 1패)보다 위
            }
        }
    }

    [Fact]
    // 홀수 팀(1990년대 실제 리그 27·29팀)도 쉬는 라운드로 치른다 (2026-11-15). 홀수 팀 × 홀수 경기 수만 만들 수 없다
    public void Season_OddTeamCount_PlaysWithByes_ButOddGamesAreRejected()
    {
        League league = TestLeagues.Generate(1, teamCount: 7);
        Season season = Season.Create(league, new SeasonOptions(gamesPerTeam: 12), 1);
        Assert.All(league.Teams, t => Assert.Equal(12, season.Schedule.Count(g => g.HomeId == t.Id || g.AwayId == t.Id)));
        Assert.Throws<ArgumentException>(() => Season.Create(TestLeagues.Generate(1, teamCount: 7), new SeasonOptions(gamesPerTeam: 21), 1));
    }

    [Fact]
    public void InjuriesDisabled_NobodyIsEverOut()
    {
        Season s = Season.Create(TestLeagues.Generate(77, teamCount: 8),
            new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, injuries: false), 3);
        while (s.Phase != SeasonPhase.Completed)
        {
            s.SimulateDay();
            Assert.All(s.League.Teams, t => Assert.Empty(s.InjuredPlayers(t.Id)));
        }
    }

    [Fact]
    public void InjuredPlayer_SitsOutExactlyTheReportedGames()
    {
        Season s = Small(8);
        var log = new List<GameResult>();
        s.SimulateUntil(SeasonPhase.Playoffs, log.Add);

        var (game, injury) = log.SelectMany(r => r.Injuries.Select(i => (r, i))).First(x => x.i.GamesOut <= 5);
        int teamId = game.Box(injury.Side).Team.Id;
        var laterTeamGames = log.SkipWhile(r => r != game).Skip(1)
            .Where(r => r.Home.Team.Id == teamId || r.Away.Team.Id == teamId)
            .Take(injury.GamesOut + 1).ToList();
        if (laterTeamGames.Count <= injury.GamesOut) return; // 시즌 막판 부상이면 확인 불가

        PlayerLine LineOf(GameResult r) => r.Box(r.Home.Team.Id == teamId ? 0 : 1).Lines.Single(l => l.Player.Id == injury.PlayerId);
        Assert.All(laterTeamGames.Take(injury.GamesOut), r => Assert.Equal(0, LineOf(r).TimeDs));
    }

    [Fact]
    public void Trackers_AcceptPlayersWhoJoinedMidSeason()
    {
        Season s = Small(9); // 8팀 → 선수 Id 1~104
        int maxSeasonId = s.League.Teams.SelectMany(t => t.Roster).Max(p => p.Id);
        // 시즌 리그에 없는 선수들로 치른 경기 (트레이드·FA 영입 상황을 흉내 낸다). 30팀 리그 뒤쪽 팀은 Id가 104보다 크다
        League other = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), 1234);
        GameResult outside = GameSimulator.Simulate(new GameSetup(other.Teams[28], other.Teams[29], 1));
        PlayerLine newcomer = outside.Home.Lines.First(l => l.TimeDs > 0);
        Assert.True(newcomer.Player.Id > maxSeasonId);

        Assert.Null(s.RegularSeasonStats.Find(newcomer.Player.Id));
        s.RegularSeasonStats.Add(outside);
        PlayerSeasonLine? line = s.RegularSeasonStats.Find(newcomer.Player.Id);
        Assert.NotNull(line);
        Assert.Equal(1, line!.Games);
        Assert.Equal(newcomer.Points, line.Points);
    }

    [Fact]
    public void InjuryTracker_CountsDownAndRegistersNewInjuries()
    {
        var tracker = new InjuryTracker();
        League league = TestLeagues.Generate(3, teamCount: 4);
        GameResult r = Enumerable.Range(0, 300)
            .Select(i => GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], (ulong)i)))
            .First(x => x.Injuries.Count > 0);
        InjuryReport injury = r.Injuries[0];

        tracker.AfterGame(Array.Empty<int>(), r);
        Assert.Equal(injury.GamesOut, tracker.GamesOut(injury.PlayerId));

        for (int i = injury.GamesOut; i > 0; i--)
        {
            Assert.Equal(i, tracker.GamesOut(injury.PlayerId));
            tracker.AfterGame(new[] { injury.PlayerId }, GameSimulator.Simulate(
                new GameSetup(league.Teams[2], league.Teams[3], 1, injuries: false)));
        }
        Assert.Equal(0, tracker.GamesOut(injury.PlayerId));
    }

    [Fact]
    public void InjuryTracker_KeepsAtLeastEightHealthy_ReturningSoonestFirst()
    {
        var tracker = new InjuryTracker();
        League league = TestLeagues.Generate(4, teamCount: 4);
        Team team = league.Teams[0];
        // 건강한 선수가 6명만 남게 다치게 한다 → 결장이 가장 짧은 2명이 출전해야 한다
        int injuredCount = team.Roster.Count - 6;
        var injured = team.Roster.Take(injuredCount).Select((p, i) => (p.Id, games: 10 + i)).ToList();
        GameResult fake = FakeInjuries(league, injured);
        tracker.AfterGame(Array.Empty<int>(), fake);

        List<int> sitting = tracker.SittingOut(team);

        Assert.Equal(injuredCount - 2, sitting.Count);
        Assert.DoesNotContain(injured[0].Id, sitting);
        Assert.DoesNotContain(injured[1].Id, sitting);
        Assert.Equal(injuredCount, tracker.OutPlayers(team).Count); // 명단에서는 빠지지 않는다
    }

    // 지정한 선수들이 다친 경기 결과를 만든다 (부상 판정만 흉내 내기 위해 실제 시뮬 결과에 부상만 바꿔 끼운다)
    private static GameResult FakeInjuries(League league, List<(int id, int games)> injuries)
    {
        GameResult r = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], 1, injuries: false));
        var reports = injuries.Select(x => new InjuryReport(x.id, 0, x.games, 0)).ToList();
        return new GameResult(r.Seed, r.Home, r.Away, r.Events, r.Periods, reports);
    }

    [Fact]
    public void ConditionTracker_LossScalesWithMinutesAndStamina()
    {
        Assert.Equal(1620, ConditionTracker.Loss(36 * 600, 60));
        Assert.True(ConditionTracker.Loss(36 * 600, 90) < ConditionTracker.Loss(36 * 600, 40));
        Assert.Equal(0, ConditionTracker.Loss(0, 60));
    }

    private static Season Done(Season s)
    {
        s.SimulateToEnd();
        return s;
    }
}
