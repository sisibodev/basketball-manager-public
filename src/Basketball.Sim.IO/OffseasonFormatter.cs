using System.Globalization;
using System.Text;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.IO;

// 오프시즌 텍스트 화면 (career CLI용): 우리 팀 재정, FA 목록, 드래프트 보드, 옵션
public static class OffseasonFormatter
{
    public static string TeamStatus(Offseason off)
    {
        League league = off.League;
        LeagueRules r = league.Rules!;
        Team team = league.Teams[off.HumanTeamId];
        long payroll = CapMath.TeamSalary(league.Contracts, team);
        var sb = new StringBuilder();
        sb.AppendLine($"{team.Identity.FullName} — phase {off.Phase}");
        sb.AppendLine($"  roster {team.Roster.Count} (season: {r.MinRoster}-{r.MaxRoster}, offseason max {r.OffseasonMaxRoster})");
        sb.AppendLine($"  payroll {M(payroll)} (dead money {M(league.Contracts.DeadMoney(team.Id))}) · {CapMath.StatusOf(payroll, r)}");
        sb.AppendLine($"  cap space {M(CapMath.CapSpace(payroll, r))} · to tax line {M(r.TaxLine - payroll)} · to 1st apron {M(r.FirstApron - payroll)} · to 2nd apron {M(r.SecondApron - payroll)}");
        sb.AppendLine($"  projected luxury tax {M(CapMath.LuxuryTax(payroll, r))}");

        if (off.Market != null)
        {
            TeamExceptionUse used = off.Market.ExceptionsOf(team.Id);
            sb.AppendLine($"  exceptions: MLE {(used.UsedMle ? "used" : $"available (non-taxpayer {M(r.NonTaxpayerMle)} if you stay under the 1st apron, taxpayer {M(r.TaxpayerMle)})")}" +
                          $" · room exception {(used.UsedCapRoom && !used.UsedRoomException ? $"available ({M(r.RoomException)})" : "n/a")}" +
                          $" · minimum contracts always");
            sb.AppendLine($"  free agency round {Math.Min(off.Market.Round + 1, off.Market.TotalRounds)}/{off.Market.TotalRounds}");
        }
        return sb.ToString();
    }

    public static string FreeAgents(Offseason off, string? position, int count)
    {
        FreeAgencyMarket market = off.Market ?? throw new InvalidOperationException("free agency has not started");
        var list = market.Agents
            .Where(a => position == null || a.Player.PositionLabel.Contains(position, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.Player.Ovr).ThenBy(a => a.Player.Id)
            .Take(count);

        var sb = new StringBuilder();
        sb.AppendLine("  NAME                       POS     AGE  OVR  POT   ASKS NOW  YRS  FROM  NOTE");
        foreach (FreeAgentInfo a in list)
        {
            Player p = a.Player;
            string from = a.PreviousTeamId >= 0 ? off.League.Teams[a.PreviousTeamId].Identity.Abbr : "-";
            string note = a.BirdTeamId == off.HumanTeamId ? "your Bird rights" : "";
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-26} {1,-6} {2,4} {3,4} {4,4}  {5,9}  {6,3}  {7,-4}  {8}",
                p.Name, p.PositionLabel, p.Age, p.DisplayOvr, p.DisplayPotential, M(market.Reservation(a)), a.AskingYears, from, note));
        }
        return sb.ToString();
    }

    // FA가 끝난 뒤 남은 선수 (최소 연봉으로만 영입 가능)
    public static string UnsignedPool(League league, string? position, int count)
    {
        var sb = new StringBuilder();
        sb.AppendLine("  NAME                       POS     AGE  OVR  POT   MINIMUM");
        foreach (Player p in league.FreeAgents
                     .Where(p => position == null || p.PositionLabel.Contains(position, StringComparison.OrdinalIgnoreCase))
                     .OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(count))
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-26} {1,-6} {2,4} {3,4} {4,4}  {5,8}",
                p.Name, p.PositionLabel, p.Age, p.DisplayOvr, p.DisplayPotential, M(CapMath.MinSalary(league.Rules!, p.YearsPro))));
        }
        return sb.ToString();
    }

    public static string MyOffers(Offseason off)
    {
        if (off.Market == null) return "  (free agency has not started)" + Environment.NewLine;
        var offers = off.Market.OffersBy(off.HumanTeamId);
        if (offers.Count == 0) return "  (no pending offers)" + Environment.NewLine;
        var sb = new StringBuilder();
        foreach (ContractOffer o in offers)
        {
            Player p = off.League.FindPlayer(o.PlayerId)!;
            sb.AppendLine($"  {p.Name}: {o.Years}y / {M(o.FirstYear)} first year");
        }
        return sb.ToString();
    }

    public static string DraftBoard(Offseason off, int count)
    {
        DraftBoard board = off.Draft ?? throw new InvalidOperationException("the draft has not started");
        var sb = new StringBuilder();
        if (board.Current != null)
        {
            sb.AppendLine($"  on the clock: #{board.Current.Number} {Abbr(off, board.Current.TeamId)}");
            var upcoming = board.Picks.Skip(board.CurrentIndex).Take(8).Select(p => $"#{p.Number} {Abbr(off, p.TeamId)}");
            sb.AppendLine("  next: " + string.Join(", ", upcoming));
            var mine = board.Picks.Skip(board.CurrentIndex).Where(p => p.TeamId == off.HumanTeamId).Select(p => "#" + p.Number);
            sb.AppendLine("  your picks: " + string.Join(", ", mine));
        }
        sb.AppendLine("  NAME                       POS     AGE  OVR  POT");
        foreach (Player p in board.Available.OrderByDescending(p => p.Ovr + 2 * p.Potential).ThenBy(p => p.Id).Take(count))
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-26} {1,-6} {2,4} {3,4} {4,4}",
                p.Name, p.PositionLabel, p.Age, p.DisplayOvr, p.DisplayPotential));
        }
        return sb.ToString();
    }

    public static string TeamOptions(Offseason off)
    {
        var options = off.HumanTeamOptions;
        if (options.Count == 0) return "  (no team options to decide)" + Environment.NewLine;
        var sb = new StringBuilder();
        foreach (OptionDecision d in options)
        {
            string state = d.Exercised == null ? "undecided" : d.Exercised.Value ? "exercise" : "decline";
            sb.AppendLine($"  {d.Player.Name} ({d.Player.PositionLabel}, {d.Player.Age}, OVR {d.Player.DisplayOvr}): option year {M(d.OptionSalary)} — {state}");
        }
        return sb.ToString();
    }

    private static string Abbr(Offseason off, int teamId) => off.League.Teams[teamId].Identity.Abbr;

    private static string M(long dollars) => string.Format(CultureInfo.InvariantCulture, "${0:0.0}M", dollars / 1_000_000.0);
}
