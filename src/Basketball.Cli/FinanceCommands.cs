using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Cli;

// payroll·trade 명령. 리그는 규정 파일(--rules, 기본 nba-2025-26)과 함께 생성한다
internal static class FinanceCommands
{
    public static LeagueRules LoadRules(CliArgs cli) => LoadRules(cli.Get("rules", "nba-2025-26"));

    // 이름(rules 폴더의 파일) 또는 .json 경로
    public static LeagueRules LoadRules(string rules)
    {
        string path = rules.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? rules
            : Path.Combine(AppContext.BaseDirectory, "rules", rules + ".json");
        return LeagueRulesLoader.LoadFile(path);
    }

    public static void Payroll(CliArgs cli, League league)
    {
        string? abbr = cli.GetOptional("team");
        Console.WriteLine(abbr == null
            ? FinanceFormatter.LeaguePayrolls(league)
            : FinanceFormatter.TeamContracts(league, league.Find(abbr)));
    }

    // trade --team LAL --with BOS --give "Name A,Name B" --get "Name C"
    public static void Trade(CliArgs cli, League league)
    {
        Team mine = league.Find(Required(cli, "team"));
        Team theirs = league.Find(Required(cli, "with"));
        var proposal = new TradeProposal(
            mine.Id, PlayerIds(mine, cli.Get("give", "")),
            theirs.Id, PlayerIds(theirs, cli.Get("get", "")));

        Console.WriteLine(FinanceFormatter.Trade(league, TradeEngine.Evaluate(league, proposal), mine.Id));
    }

    private static int[] PlayerIds(Team team, string names) =>
        names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => FindByName(team, name).Id)
            .ToArray();

    private static Player FindByName(Team team, string name)
    {
        var matches = team.Roster.Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 1) return matches[0];
        if (matches.Count == 0) throw new ArgumentException($"no player named '{name}' on {team.Identity.Abbr}");
        throw new ArgumentException($"more than one player named '{name}' on {team.Identity.Abbr}");
    }

    private static string Required(CliArgs cli, string key) =>
        cli.GetOptional(key) ?? throw new ArgumentException($"--{key} is required");
}
