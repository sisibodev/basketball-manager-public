using System.Globalization;
using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Cli;

// career: 한 팀을 맡아 시즌 → 오프시즌(옵션·드래프트·FA·로스터 정리)을 반복한다. 오프시즌 결정은 명령을 입력해 직접 한다
internal static class CareerCommand
{
    private const int DefaultSeasons = 3;

    private const string Help = """
        commands
          status                      우리 팀 페이롤·캡 여유·예외 조항
          roster                      우리 팀 선수 계약
          options                     결정할 팀 옵션        exercise "이름" / decline "이름"
          draft [n]                   드래프트 보드          pick "이름" (이름 없으면 보드 1순위)
          fa [POS] [n]                FA 목록 (지금 라운드 요구액)
          offer "이름" <백만달러> <년>  FA 제안 (예: offer "Alex Brooks" 12.5 3)
          offers                      내 제안 목록           withdraw "이름"
          waive "이름"                 방출 (남은 연봉은 데드 머니)
          sign "이름"                  로스터 정리 단계에서 남은 FA를 최소 연봉 1년으로 영입
          news [n]                    최근 소식
          next                        다음 단계 / FA 다음 라운드
          auto                        이번 오프시즌 남은 결정을 AI에 맡기기
          quit                        종료
        """;

    public static void Run(CliArgs cli, League league, DataPack pack)
    {
        Team mine = league.Find(cli.Get("team", league.Teams[0].Identity.Abbr));
        ulong seed = cli.GetULong("seed", 1);
        var state = new CareerState(cli.Get("pack", "fictional"), cli.Get("rules", "nba-2025-26"), pack, mine.Id, seed, new OwnerReview(mine.Id))
        {
            TotalSeasons = cli.GetInt("seasons", DefaultSeasons),
        };
        var options = new SeasonOptions(cli.GetInt("games", 82), humanTeamId: mine.Id);
        Loop(cli, state, Season.Create(league, options, seed), resumed: false);
    }

    // career --load 파일: 저장한 정지점(프리시즌·마감일)에서 이어 한다
    public static void Resume(CliArgs cli, string path, Func<string, DataPack> loadPack, Func<string, LeagueRules> loadRules)
    {
        SaveGame save = SaveGameFile.Read(path);
        CareerSave career = save.Career ?? throw new ArgumentException($"{path} is not a career save");
        Season season;
        try
        {
            season = Season.Restore(save.Season, loadRules(save.RulesId));
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidDataException($"{path} could not be restored: {ex.Message}", ex);
        }
        var state = new CareerState(save.PackId, save.RulesId, loadPack(save.PackId), career.HumanTeamId, career.Seed,
            OwnerReview.FromSave(career.Owner))
        {
            Year = career.Year,
            TotalSeasons = cli.GetOptional("seasons") != null || career.TotalSeasons < 1
                ? cli.GetInt("seasons", DefaultSeasons)
                : career.TotalSeasons,
            Plan = season.HumanPlan,
            Training = season.TrainingOf(career.HumanTeamId),
        };
        Console.WriteLine($"Loaded {path}: season {career.Year}, {season.Phase} day {season.Day}");
        Loop(cli, state, season, resumed: true);
    }

    private static void Loop(CliArgs cli, CareerState state, Season season, bool resumed)
    {
        bool auto = cli.Get("auto", "off") == "on";
        while (true)
        {
            if (!PlaySeason(season, state, auto, resumed)) return;
            resumed = false;
            if (state.Owner.Fired)
            {
                Console.WriteLine("You have been fired. Career over.");
                return;
            }
            if (state.Year >= state.TotalSeasons) return;

            var off = Offseason.Begin(season, state.Pack, state.HumanTeamId, state.Seed * 1000 + (ulong)state.Year);
            if (!RunOffseason(off, auto)) return;
            season = off.StartNextSeason(season.Options);
            state.Year++;
        }
    }

    // false = 사용자가 종료. resumed면 세이브에서 불러온 시즌이라 목표·계획을 다시 정하지 않는다
    private static bool PlaySeason(Season season, CareerState state, bool auto, bool resumed)
    {
        Team mine = season.League.Teams[state.HumanTeamId];
        OwnerReview owner = state.Owner;
        Console.WriteLine($"===== SEASON {state.Year} =====");
        if (!resumed)
        {
            season.HumanPlan = state.Plan;
            season.SetTraining(mine.Id, state.Training);
            owner.SetGoal(season.League);
        }
        Console.WriteLine($"Owner's goal: {owner.Goal} | job security {owner.Security}/100 (fired below {OwnerReview.FireBelow})");

        if (!auto)
        {
            if (season.Phase == SeasonPhase.Preseason)
            {
                if (!SeasonConsole.Stop(season, mine, "preseason", state)) return false;
                season.Start();
            }
            while (season.Phase == SeasonPhase.RegularSeason && season.Day < season.TradeDeadlineDay) season.SimulateDay();
            if (season.Phase == SeasonPhase.RegularSeason && season.Day == season.TradeDeadlineDay)
            {
                TeamRecord mid = season.Standings.Of(mine.Id);
                Console.WriteLine($"Trade deadline: {mine.Identity.Abbr} {mid.Wins}-{mid.Losses}");
                if (!SeasonConsole.Stop(season, mine, "deadline", state)) return false;
            }
        }
        season.SimulateToEnd();

        var conf = season.Standings.Ranked(mine.Identity.Conference);
        int rank = conf.ToList().FindIndex(r => r.TeamId == mine.Id) + 1;
        TeamRecord rec = season.Standings.Of(mine.Id);
        Console.WriteLine($"{mine.Identity.FullName}: {rec.Wins}-{rec.Losses}, #{rank} in the {mine.Identity.Conference}");
        Console.WriteLine($"Playoffs: {PlayoffResult(season, mine.Id)}");
        Console.WriteLine($"Champion: {season.League.Teams[season.ChampionId!.Value].Identity.FullName}");
        OwnerVerdict v = owner.Evaluate(season);
        Console.WriteLine($"Owner ({v.Goal}, {(v.Met ? "met" : "missed")}): {v.Summary} Job security {v.Change:+0;-0} → {v.Security}/100");
        Console.WriteLine();
        return true;
    }

    private static string PlayoffResult(Season season, int teamId)
    {
        var series = season.Playoffs!.Rounds.SelectMany(r => r).Where(s => s.HighId == teamId || s.LowId == teamId).ToList();
        if (series.Count == 0) return "missed the playoffs";
        PlayoffSeries last = series[^1];
        if (season.ChampionId == teamId) return "WON THE CHAMPIONSHIP";
        int opponent = last.HighId == teamId ? last.LowId : last.HighId;
        return $"lost in round {last.Round} to {season.League.Teams[opponent].Identity.Abbr} ({Math.Max(last.HighWins, last.LowWins)}-{Math.Min(last.HighWins, last.LowWins)})";
    }

    // false = 사용자가 종료
    private static bool RunOffseason(Offseason off, bool auto)
    {
        Console.WriteLine("===== OFFSEASON ===== (type 'help' for commands)");
        if (auto)
        {
            off.RunToEnd();
            PrintNews(off, 0, 15);
            return true;
        }

        int newsSeen = 0;
        Console.WriteLine(OffseasonFormatter.TeamStatus(off));
        while (off.Phase != OffseasonPhase.Complete)
        {
            Console.Write($"[{off.Phase}{(off.IsHumanOnTheClock ? " - you're on the clock" : "")}] > ");
            string? line = Console.ReadLine();
            if (line == null)
            {
                off.RunToEnd(); // 입력이 끝나면(파이프 등) 남은 결정은 AI가
                break;
            }
            try
            {
                List<string> args = Tokenize(line);
                if (args.Count == 0) continue;
                if (args[0] == "quit") return false;
                Execute(off, args);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FormatException or OverflowException)
            {
                Console.WriteLine("  error: " + ex.Message);
            }
            newsSeen = PrintNews(off, newsSeen, 40);
        }
        PrintNews(off, newsSeen, 40);
        Console.WriteLine($"Offseason complete. {off.League.Teams[off.HumanTeamId].Identity.Abbr} roster:");
        Console.WriteLine(FinanceFormatter.TeamContracts(off.League, off.League.Teams[off.HumanTeamId]));
        return true;
    }

    private static void Execute(Offseason off, List<string> a)
    {
        League league = off.League;
        Team mine = league.Teams[off.HumanTeamId];
        switch (a[0])
        {
            case "help": Console.WriteLine(Help); break;
            case "status": Console.WriteLine(OffseasonFormatter.TeamStatus(off)); break;
            case "roster": Console.WriteLine(FinanceFormatter.TeamContracts(league, mine)); break;
            case "options": Console.Write(OffseasonFormatter.TeamOptions(off)); break;
            case "exercise":
            case "decline":
                off.DecideTeamOption(FindOption(off, Arg(a, 1)), a[0] == "exercise");
                Console.WriteLine($"  {a[0]}d");
                break;
            case "draft": Console.Write(OffseasonFormatter.DraftBoard(off, IntArg(a, 1, 15))); break;
            case "pick":
                // 이름 없이 pick이면 보드 1순위 (현재 OVR + 잠재력 2배 기준)
                DraftBoard board = DraftOf(off);
                Player choice = a.Count > 1
                    ? FindByName(board.Available, a[1])
                    : board.Available.OrderByDescending(p => p.Ovr + 2 * p.Potential).ThenBy(p => p.Id).First();
                off.HumanPick(choice.Id);
                break;
            case "fa": Console.Write(FreeAgentsCommand(off, a)); break;
            case "offer": Offer(off, a); break;
            case "offers": Console.Write(OffseasonFormatter.MyOffers(off)); break;
            case "withdraw": MarketOf(off).Withdraw(mine.Id, FindByName(MarketOf(off).Agents.Select(x => x.Player), Arg(a, 1)).Id); break;
            case "sign": off.SignMinimum(FindByName(league.FreeAgents, Arg(a, 1)).Id); break;
            case "waive": off.Waive(FindByName(mine.Roster, Arg(a, 1)).Id); break;
            case "news": PrintNews(off, Math.Max(0, off.News.Count - IntArg(a, 1, 20)), int.MaxValue); break;
            case "next": Next(off, false); break;
            case "auto": off.RunToEnd(); break;
            default: Console.WriteLine("  unknown command (type 'help')"); break;
        }
    }

    private static string FreeAgentsCommand(Offseason off, List<string> a)
    {
        string? pos = a.Count > 1 && !int.TryParse(a[1], out _) ? a[1] : null;
        int n = IntArg(a, pos == null ? 1 : 2, 20);
        // FA가 끝난 뒤(로스터 정리)에는 남은 선수 풀을 보여 준다 (sign으로 최소 연봉 영입)
        return off.Phase == OffseasonPhase.RosterCuts
            ? OffseasonFormatter.UnsignedPool(off.League, pos, n)
            : OffseasonFormatter.FreeAgents(off, pos, n);
    }

    private static DraftBoard DraftOf(Offseason off) =>
        off.Draft ?? throw new InvalidOperationException("the draft has not started (type 'next')");

    private static FreeAgencyMarket MarketOf(Offseason off) =>
        off.Market ?? throw new InvalidOperationException("free agency has not started (type 'next')");

    private static void Offer(Offseason off, List<string> a)
    {
        Player p = FindByName(MarketOf(off).Agents.Select(x => x.Player), Arg(a, 1));
        decimal millions = decimal.Parse(Arg(a, 2), NumberStyles.Number, CultureInfo.InvariantCulture);
        int years = int.Parse(Arg(a, 3), CultureInfo.InvariantCulture);
        long dollars = (long)Math.Round(millions * 1000m) * 1000;
        var check = off.Offer(p.Id, dollars, years);
        Console.WriteLine(check.Ok
            ? $"  offer sent to {p.Name}: {years}y / ${millions}M ({check.Method}). He decides when you type 'next'."
            : $"  cannot offer: {check.Error}");
    }

    private static void Next(Offseason off, bool forHuman)
    {
        AdvanceResult r = off.Advance(forHuman);
        if (!r.Moved) Console.WriteLine($"  waiting for you: {r.WaitingFor}  (or type 'auto')");
        else if (off.Phase != OffseasonPhase.Complete) Console.WriteLine($"  → {off.Phase}");
    }

    private static int PrintNews(Offseason off, int from, int max)
    {
        int shown = 0;
        for (int i = from; i < off.News.Count; i++)
        {
            if (shown++ < max) Console.WriteLine("  · " + off.News[i]);
        }
        if (shown > max) Console.WriteLine($"  · ... and {shown - max} more (type 'news 100')");
        return off.News.Count;
    }

    private static int FindOption(Offseason off, string name) =>
        off.HumanTeamOptions.FirstOrDefault(o => o.Player.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Player.Id
        ?? throw new ArgumentException($"no pending team option for '{name}'");

    internal static Player FindByName(IEnumerable<Player> players, string name)
    {
        var matches = players.Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 1) return matches[0];
        throw new ArgumentException(matches.Count == 0 ? $"no player named '{name}' here" : $"more than one '{name}'");
    }

    private static string Arg(List<string> a, int i) =>
        i < a.Count ? a[i] : throw new ArgumentException("missing argument (type 'help')");

    private static int IntArg(List<string> a, int i, int fallback) =>
        i < a.Count && int.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : fallback;

    // 따옴표로 묶은 이름을 한 토큰으로
    internal static List<string> Tokenize(string line)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        bool quoted = false;
        foreach (char c in line.TrimStart('\uFEFF')) // 파이프 입력의 BOM 제거
        {
            if (c == '"') { quoted = !quoted; continue; }
            if (char.IsWhiteSpace(c) && !quoted)
            {
                if (current.Length > 0) { tokens.Add(current.ToString()); current.Clear(); }
                continue;
            }
            current.Append(c);
        }
        if (quoted) throw new ArgumentException("unbalanced quote");
        if (current.Length > 0) tokens.Add(current.ToString());
        return tokens;
    }
}
