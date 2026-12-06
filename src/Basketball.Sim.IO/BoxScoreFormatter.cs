using System.Globalization;
using System.Text;
using Basketball.Sim.Game;

namespace Basketball.Sim.IO;

// 텍스트 박스스코어 (CLI 출력용)
public static class BoxScoreFormatter
{
    private const string Header =
        "  {0,-24} {1,-5} {2,5} {3,4} {4,4} {5,4} {6,4} {7,4} {8,4} {9,7} {10,7} {11,7} {12,3} {13,4}";

    public static string Format(GameResult r)
    {
        var sb = new StringBuilder();
        AppendLineScore(sb, r);
        sb.AppendLine();
        AppendTeam(sb, r.Away);
        sb.AppendLine();
        AppendTeam(sb, r.Home);
        return sb.ToString();
    }

    private static void AppendLineScore(StringBuilder sb, GameResult r)
    {
        sb.Append(string.Format(CultureInfo.InvariantCulture, "{0,-28}", ""));
        for (int p = 1; p <= r.Periods; p++)
        {
            sb.Append(string.Format(CultureInfo.InvariantCulture, "{0,5}", p <= 4 ? "Q" + p : "OT" + (p - 4)));
        }
        sb.AppendLine("    T");

        AppendTeamLine(sb, r.Away, "(A)");
        AppendTeamLine(sb, r.Home, "(H)");
    }

    private static void AppendTeamLine(StringBuilder sb, TeamBox box, string tag)
    {
        sb.Append(string.Format(CultureInfo.InvariantCulture, "{0,-28}", box.Team.Identity.FullName + " " + tag));
        foreach (int pts in box.PeriodPoints)
        {
            sb.Append(string.Format(CultureInfo.InvariantCulture, "{0,5}", pts));
        }
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,5}", box.Points));
    }

    private static void AppendTeam(StringBuilder sb, TeamBox box)
    {
        sb.AppendLine($"{box.Team.Identity.FullName} ({box.Team.Identity.Abbr})  poss {box.Possessions}");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, Header,
            "PLAYER", "POS", "MIN", "PTS", "REB", "AST", "STL", "BLK", "TOV", "FG", "3P", "FT", "PF", "+/-"));

        foreach (PlayerLine l in box.Lines.OrderByDescending(l => l.Started).ThenByDescending(l => l.TimeDs))
        {
            string name = (l.Started ? "* " : "  ") + l.Player.Name + (l.Injured ? " (inj)" : "");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, Header,
                name, l.Player.PositionLabel, Minutes(l.TimeDs), l.Points, l.Reb, l.Ast, l.Stl, l.Blk, l.Tov,
                $"{l.Fgm}-{l.Fga}", $"{l.Tpm}-{l.Tpa}", $"{l.Ftm}-{l.Fta}", l.Pf, Signed(l.PlusMinus)));
        }

        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, Header,
            "TEAM", "", "", box.Points, box.Orb + box.Drb, box.Ast, box.Stl, box.Blk, box.Tov,
            $"{box.Fgm}-{box.Fga}", $"{box.Tpm}-{box.Tpa}", $"{box.Ftm}-{box.Fta}", box.Pf, ""));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  FG {0:F1}%  3P {1:F1}%  FT {2:F1}%",
            Pct(box.Fgm, box.Fga), Pct(box.Tpm, box.Tpa), Pct(box.Ftm, box.Fta)));
    }

    private static string Minutes(int ds)
    {
        int seconds = ds / 10;
        return string.Format(CultureInfo.InvariantCulture, "{0}:{1:D2}", seconds / 60, seconds % 60);
    }

    private static string Signed(int v) => v > 0 ? "+" + v : v.ToString(CultureInfo.InvariantCulture);

    private static double Pct(int made, int att) => att == 0 ? 0 : 100.0 * made / att;
}
