using System.Globalization;
using System.Text;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.IO;

// 시즌 텍스트 리포트 (CLI 출력용): 순위표, 플레이오프, 리그 리더
public static class SeasonFormatter
{
    private const int LeaderCount = 5;
    private const int RotationSize = 8;

    public static string StandingsTable(Season season)
    {
        var sb = new StringBuilder();
        foreach (Conference conf in new[] { Conference.East, Conference.West })
        {
            IReadOnlyList<TeamRecord> ranked = season.Standings.Ranked(conf);
            if (ranked.Count == 0) continue;

            sb.AppendLine($"{conf}");
            sb.AppendLine("   #  TEAM                            W   L   PCT    GB   HOME   AWAY   CONF   DIFF  STRK  COND  OUT");
            TeamRecord leader = ranked[0];
            for (int i = 0; i < ranked.Count; i++)
            {
                TeamRecord r = ranked[i];
                int halfGb = Standings.HalfGamesBehind(leader, r);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,2}  {1,-30} {2,2} {3,3}  {4}  {5,5}  {6,5}  {7,5}  {8,5}  {9,5}  {10,4}  {11,3}%  {12,3}",
                    i + 1, r.Team.Identity.FullName, r.Wins, r.Losses, Pct(r.WinPctPermille),
                    halfGb == 0 ? "-" : (halfGb / 2.0).ToString("0.0", CultureInfo.InvariantCulture),
                    $"{r.HomeWins}-{r.HomeLosses}", $"{r.AwayWins}-{r.AwayLosses}", $"{r.ConfWins}-{r.ConfLosses}",
                    Signed(r.PointDiff), Streak(r.Streak), TeamCondition(season, r.Team) / 100,
                    season.InjuredPlayers(r.TeamId).Count));
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    public static string Playoffs(Season season)
    {
        if (season.Playoffs == null) return "playoffs not started" + Environment.NewLine;

        var sb = new StringBuilder();
        IReadOnlyList<IReadOnlyList<PlayoffSeries>> rounds = season.Playoffs.Rounds;
        for (int i = 0; i < rounds.Count; i++)
        {
            sb.AppendLine(RoundName(rounds[i], i));
            foreach (PlayoffSeries s in rounds[i])
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  ({0}) {1,-4} {2}-{3} {4,-4} ({5})",
                    s.HighSeed, Abbr(season, s.HighId), s.HighWins, s.LowWins, Abbr(season, s.LowId), s.LowSeed));
            }
        }
        if (season.ChampionId is int champ)
        {
            sb.AppendLine();
            sb.AppendLine($"CHAMPION: {season.League.Teams[champ].Identity.FullName}");
        }
        return sb.ToString();
    }

    public static string Leaders(Season season)
    {
        int minGames = season.Options.GamesPerTeam / 2;
        var eligible = season.RegularSeasonStats.All.Where(l => l.Games >= minGames).ToList();
        var sb = new StringBuilder();
        AppendLeaders(sb, season, eligible, "PPG", l => l.Points);
        AppendLeaders(sb, season, eligible, "RPG", l => l.Reb);
        AppendLeaders(sb, season, eligible, "APG", l => l.Ast);
        AppendLeaders(sb, season, eligible, "SPG", l => l.Stl);
        AppendLeaders(sb, season, eligible, "BPG", l => l.Blk);
        return sb.ToString();
    }

    // 현재 부상자 명단 (남은 결장 경기 수 순)
    public static string InjuryReport(Season season)
    {
        var rows = new List<(string team, Player player, int games)>();
        foreach (Team team in season.League.Teams)
        {
            foreach (int id in season.InjuredPlayers(team.Id))
            {
                Player p = team.Roster.First(x => x.Id == id);
                rows.Add((team.Identity.Abbr, p, season.InjuryGamesRemaining(id)));
            }
        }
        if (rows.Count == 0) return "  (none)" + Environment.NewLine;

        var sb = new StringBuilder();
        foreach (var row in rows.OrderByDescending(r => r.games).ThenBy(r => r.player.Id))
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-4} {1,-26} {2,-6} out {3} more game(s)",
                row.team, row.player.Name, row.player.PositionLabel, row.games));
        }
        return sb.ToString();
    }

    private static void AppendLeaders(StringBuilder sb, Season season, List<PlayerSeasonLine> lines,
        string label, Func<PlayerSeasonLine, int> stat)
    {
        sb.AppendLine(label);
        // 동률은 선수 Id 순으로 고정해 출력도 결정론적으로 둔다
        foreach (PlayerSeasonLine l in lines.OrderByDescending(l => stat(l) / (double)l.Games).ThenBy(l => l.Player.Id).Take(LeaderCount))
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-26} {1,-4} {2,5:F1}  ({3} G, {4:F1} MPG)",
                l.Player.Name, Abbr(season, l.TeamId), stat(l) / (double)l.Games, l.Games, l.TimeDs / 600.0 / l.Games));
        }
    }

    // 정규 시즌 출전 시간 상위 8명의 평균 컨디션 (bp)
    private static int TeamCondition(Season season, Team team)
    {
        var rotation = team.Roster
            .OrderByDescending(p => season.RegularSeasonStats.Find(p.Id)?.TimeDs ?? 0)
            .ThenBy(p => p.Id)
            .Take(RotationSize)
            .ToList();
        return (int)rotation.Average(p => season.ConditionOf(p.Id));
    }

    private static string RoundName(IReadOnlyList<PlayoffSeries> round, int index) =>
        round.Count == 1 ? "FINALS" : round.Count == 2 && round[0].Pool != round[1].Pool ? "CONFERENCE FINALS" : $"ROUND {index + 1}";

    private static string Abbr(Season season, int teamId) => season.League.Teams[teamId].Identity.Abbr;

    private static string Pct(int permille) => permille == 1000 ? "1.000" : "." + permille.ToString("000", CultureInfo.InvariantCulture);

    private static string Signed(int v) => v > 0 ? "+" + v : v.ToString(CultureInfo.InvariantCulture);

    private static string Streak(int s) => s == 0 ? "-" : (s > 0 ? "W" + s : "L" + (-s));
}
