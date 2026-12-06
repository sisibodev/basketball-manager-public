using System.Diagnostics;
using System.Globalization;
using Basketball.Cli;
using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

const string Usage = """
    usage: basketball <command> [options]

    commands
      teams    팩의 구단 목록
      roster   구단 로스터와 능력치          --team ABR
      game     한 경기 시뮬 + 박스스코어     --home ABR --away ABR --seed N
                                            --home-cards three          (전·후반 공통, 하프마다 1장)
                                            --home-first run --home-second three (전반·후반 따로)
                                            --home-live three@q3-5:00   (경기 중 1회, 3쿼터 5:00 남았을 때)
                                            (away도 같은 옵션) --injuries on|off
                                            --events out.json (이벤트 로그 저장)
      stats    N경기 리그 평균 vs 튜닝 목표  --games 1000 --seed N
      season   시즌 전체 (순위표·플레이오프·리더·부상자) --games 82 --seed N --injuries on|off
      cards    작전 카드 효과·상성 측정 (Markdown 표) --games 1000
      compare  기존 시뮬과 위치 기반 시험판 비교 (Markdown 표) --games 1000 --seed N --out report.md
               (--card-games 300 이면 작전 카드 효과도 잰다)
      career   한 팀을 맡아 시즌·오프시즌 진행 (대화형) --team ABR --seasons 3 --games 82 --auto on|off
               (정지점에서 save, 이어하기는 career --load career-save.json)
      payroll  팀별 페이롤·캡 상태·사치세 (--team ABR 이면 선수별 계약)
      trade    트레이드 평가                --team ABR --with ABR --give "이름,이름" --get "이름"
               (--rules nba-2025-26|<path.json> 로 규정 파일 지정)

    cards: three (3점 집중), run (런 앤 건), ace (에이스 아이솔), post (포스트업 집중), rebound (리바운드 집중),
           zone (지역 방어), press (풀코트 프레스), box (박스앤원), switch (스위치 디펜스),
           tempo (템포 다운), rotation (로테이션 확대)

    common options
      --pack fictional|parody|<path.json>   (기본 fictional)
      --league-seed N                       로스터 생성 시드 (기본 1)
      --teams N                             사용할 구단 수 (기본 팩 전체)
    """;

try
{
    var cli = CliArgs.Parse(args);
    switch (cli.Command)
    {
        case "teams": Teams(cli); break;
        case "roster": Roster(cli); break;
        case "game": Game(cli); break;
        case "stats": Stats(cli); break;
        case "season": RunSeason(cli); break;
        case "payroll": FinanceCommands.Payroll(cli, BuildLeagueWithContracts(cli)); break;
        case "trade": FinanceCommands.Trade(cli, BuildLeagueWithContracts(cli)); break;
        case "career":
            string? load = cli.GetOptional("load");
            if (load != null) CareerCommand.Resume(cli, load, LoadPackNamed, FinanceCommands.LoadRules);
            else CareerCommand.Run(cli, BuildLeagueWithContracts(cli), LoadPack(cli));
            break;
        case "cards": Console.WriteLine(TacticReport.Markdown(BuildLeague(cli), cli.GetInt("games", 1000), cli.GetULong("seed", 1))); break;
        case "compare": SpatialCompareCommand.Run(cli, BuildLeague(cli)); break;
        default:
            Console.WriteLine(Usage);
            return cli.Command is null or "help" ? 0 : 1;
    }
    return 0;
}
catch (Exception ex) when (ex is DataPackException or LeagueRulesException or ArgumentException or KeyNotFoundException
                               or IOException or InvalidDataException or UnauthorizedAccessException
                               or System.Text.Json.JsonException)
{
    Console.Error.WriteLine("error: " + ex.Message);
    return 1;
}

static DataPack LoadPack(CliArgs cli) => LoadPackNamed(cli.Get("pack", "fictional"));

static DataPack LoadPackNamed(string pack)
{
    string path = pack.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        ? pack
        : Path.Combine(AppContext.BaseDirectory, "packs", pack + ".json");
    return DataPackLoader.LoadFile(path);
}

static League BuildLeague(CliArgs cli) =>
    LeagueGenerator.Generate(LoadPack(cli), new LeagueOptions(cli.GetInt("teams", 0)), cli.GetULong("league-seed", 1));

static League BuildLeagueWithContracts(CliArgs cli) =>
    LeagueGenerator.Generate(LoadPack(cli), new LeagueOptions(cli.GetInt("teams", 0), FinanceCommands.LoadRules(cli)),
        cli.GetULong("league-seed", 1));

static void Teams(CliArgs cli)
{
    DataPack pack = LoadPack(cli);
    foreach (TeamIdentity t in pack.Teams)
    {
        Console.WriteLine($"{t.Abbr,-4} {t.FullName,-30} {t.Conference}");
    }
}

static void Roster(CliArgs cli)
{
    League league = BuildLeague(cli);
    Team team = league.Find(cli.Get("team", league.Teams[0].Identity.Abbr));
    Console.WriteLine($"{team.Identity.FullName} ({team.Identity.Abbr})");
    Console.WriteLine($"  {"NAME",-26} {"POS",-6} {"AGE",3} {"HT",4} {"OVR",4} {"POT",4}  3PT MID INS PAS DEF REB BLK");
    foreach (Player p in team.Roster)
    {
        Ratings r = p.Ratings;
        Console.WriteLine($"  {p.Name,-26} {p.PositionLabel,-6} {p.Age,3} {p.HeightCm,4} {p.DisplayOvr,4} {p.DisplayPotential,4}  " +
            $"{r[RatingId.Three],3} {r[RatingId.MidRange],3} {r[RatingId.Inside],3} {r[RatingId.Pass],3} " +
            $"{r[RatingId.PerimeterD],3} {r[RatingId.DefReb],3} {r[RatingId.Block],3}");
    }
}

static void Game(CliArgs cli)
{
    League league = BuildLeague(cli);
    Team home = league.Find(cli.Get("home", league.Teams[0].Identity.Abbr));
    Team away = league.Find(cli.Get("away", league.Teams[1].Identity.Abbr));
    var setup = new GameSetup(home, away, cli.GetULong("seed", 1),
        TacticArgs.PlanFor(cli, "home"), TacticArgs.PlanFor(cli, "away"),
        injuries: InjuriesOn(cli));

    var pending = new List<LiveCardSpec>();
    if (TacticArgs.LiveFor(cli, "home", GameResult.HomeSide) is { } homeLive) pending.Add(homeLive);
    if (TacticArgs.LiveFor(cli, "away", GameResult.AwaySide) is { } awayLive) pending.Add(awayLive);

    var session = new GameSession(setup);
    while (!session.IsFinished)
    {
        foreach (LiveCardSpec spec in pending.Where(s => ReachedMoment(session, s)).ToList())
        {
            LiveCardResult played = session.PlayLiveCard(spec.Side, spec.Card);
            Console.WriteLine($"[live card] {(spec.Side == 0 ? "home" : "away")} {spec.Card} at Q{session.Period} " +
                $"{session.RemainingDs / 600}:{session.RemainingDs / 10 % 60:D2} → {played} (score {session.AwayScore}-{session.HomeScore})");
            pending.Remove(spec);
        }
        session.Step();
    }
    foreach (LiveCardSpec spec in pending) Console.WriteLine($"[live card] {spec.Card} was never reached (game ended first)");

    GameResult result = session.Result;
    Console.WriteLine(BoxScoreFormatter.Format(result));
    foreach (InjuryReport injury in result.Injuries)
    {
        Player p = result.Box(injury.Side).Lines.Single(l => l.Player.Id == injury.PlayerId).Player;
        Console.WriteLine($"injury: {p.Name} out {injury.GamesOut} game(s)");
    }
    Console.WriteLine($"hash {result.Hash:X16}");

    string? eventsPath = cli.GetOptional("events");
    if (eventsPath != null)
    {
        EventLogWriter.WriteFile(result, eventsPath);
        Console.WriteLine($"events: {result.Events.Count} → {Path.GetFullPath(eventsPath)}");
    }
}

static void Stats(CliArgs cli)
{
    League league = BuildLeague(cli);
    int games = cli.GetInt("games", 1000);
    ulong seed = cli.GetULong("seed", 1);
    int n = league.Teams.Count;

    var summary = new StatsSummary();
    var watch = Stopwatch.StartNew();
    for (int i = 0; i < games; i++)
    {
        int home = i % n;
        int away = (home + 1 + (i / n) % (n - 1)) % n;
        summary.Add(GameSimulator.Simulate(new GameSetup(league.Teams[home], league.Teams[away], seed * 100_003 + (ulong)i)));
    }
    watch.Stop();

    Console.WriteLine($"{games} games, {n} teams, {watch.ElapsedMilliseconds} ms");
    Console.WriteLine("  stat          avg     target");
    Row("points", summary.Points, "110 전후");
    Row("possessions", summary.Possessions, "98~102");
    Row("FG%", summary.FgPct, "46~47");
    Row("3P%", summary.ThreePct, "35~37");
    Row("FT%", summary.FtPct, "77~79");
    Row("turnovers", summary.Turnovers, "13~15");
    Row("3PA share%", summary.ThreeRate, "35~40");
    Row("FGA", summary.Fga, "");
    Row("FTA", summary.Fta, "");
    Row("ORB", summary.OffRebounds, "");
    Row("DRB", summary.DefRebounds, "");
    Row("AST", summary.Assists, "");
    Row("STL", summary.Steals, "");
    Row("BLK", summary.Blocks, "");
    Row("PF", summary.Fouls, "");
    Row("home win%", summary.HomeWinPct, "");
    Console.WriteLine($"  overtime games {summary.OvertimeGames}");

    static void Row(string name, double value, string target) =>
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,-12} {1,6:F1}   {2}", name, value, target));
}

static void RunSeason(CliArgs cli)
{
    League league = BuildLeague(cli);
    var season = Season.Create(league, new SeasonOptions(cli.GetInt("games", 82), injuries: InjuriesOn(cli)), cli.GetULong("seed", 1));

    var watch = Stopwatch.StartNew();
    season.SimulateUntil(SeasonPhase.Playoffs);
    Console.WriteLine($"REGULAR SEASON ({season.RegularSeasonGamesPlayed} games, day {season.Day})");
    Console.WriteLine();
    Console.WriteLine(SeasonFormatter.StandingsTable(season));
    Console.WriteLine("LEADERS");
    Console.WriteLine(SeasonFormatter.Leaders(season));
    Console.WriteLine("INJURY REPORT (end of regular season)");
    Console.WriteLine(SeasonFormatter.InjuryReport(season));

    season.SimulateToEnd();
    watch.Stop();
    Console.WriteLine("PLAYOFFS");
    Console.WriteLine(SeasonFormatter.Playoffs(season));
    Console.WriteLine($"finished on day {season.Day}, {watch.ElapsedMilliseconds} ms");
}

// 지정한 쿼터에 들어와 남은 시간이 지정 시각 이하가 됐거나, 그 쿼터를 이미 지났으면 카드를 낸다
static bool ReachedMoment(GameSession s, LiveCardSpec spec) =>
    s.Period > spec.Period || (s.Period == spec.Period && s.RemainingDs <= spec.RemainingDs);

static bool InjuriesOn(CliArgs cli) => cli.Get("injuries", "on").ToLowerInvariant() switch
{
    "on" => true,
    "off" => false,
    var v => throw new ArgumentException($"--injuries must be on or off, got '{v}'"),
};
