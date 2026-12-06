using System.Globalization;
using System.Text;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;

namespace Basketball.Sim.IO;

// 페이롤·계약·트레이드 평가 텍스트 (CLI 출력용)
public static class FinanceFormatter
{
    public static string LeaguePayrolls(League league)
    {
        LeagueRules r = RulesOf(league);
        var sb = new StringBuilder();
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "cap {0}  tax {1}  1st apron {2}  2nd apron {3}  ({4})",
            M(r.SalaryCap), M(r.TaxLine), M(r.FirstApron), M(r.SecondApron), r.Season));
        sb.AppendLine("  TEAM  PAYROLL   CAP SPACE   STATUS            TAX BILL");
        foreach (Team t in league.Teams.OrderByDescending(t => CapMath.TeamSalary(league.Contracts, t)).ThenBy(t => t.Id))
        {
            long salary = CapMath.TeamSalary(league.Contracts, t);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-4}  {1,7}   {2,9}   {3,-16}  {4,8}",
                t.Identity.Abbr, M(salary), M(CapMath.CapSpace(salary, r)), CapMath.StatusOf(salary, r),
                M(CapMath.LuxuryTax(salary, r))));
        }
        return sb.ToString();
    }

    public static string TeamContracts(League league, Team team)
    {
        LeagueRules r = RulesOf(league);
        long salary = CapMath.TeamSalary(league.Contracts, team);
        var sb = new StringBuilder();
        sb.AppendLine($"{team.Identity.FullName} ({team.Identity.Abbr})  payroll {M(salary)}  {CapMath.StatusOf(salary, r)}  tax {M(CapMath.LuxuryTax(salary, r))}");
        sb.AppendLine("  NAME                       POS     AGE  OVR  YRS   THIS YEAR    TOTAL      KIND      OPTION  BIRD");
        foreach (Player p in team.Roster.OrderByDescending(p => league.Contracts.Of(p.Id)?.CurrentSalary ?? 0).ThenBy(p => p.Id))
        {
            Contract? c = league.Contracts.Of(p.Id);
            if (c == null) continue;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  {0,-26} {1,-6} {2,4} {3,4} {4,4}   {5,9}  {6,9}   {7,-8}  {8,-6}  {9}",
                p.Name, p.PositionLabel, p.Age, p.DisplayOvr, c.YearsRemaining, M(c.CurrentSalary), M(c.TotalRemaining),
                c.Kind, c.FinalYearOption == ContractOption.None ? "-" : c.FinalYearOption.ToString(),
                league.Contracts.HasBirdRights(p.Id, r) ? "yes" : "-"));
        }
        return sb.ToString();
    }

    public static string Trade(League league, TradeEvaluation e, int humanTeamId)
    {
        var sb = new StringBuilder();
        sb.AppendLine(e.IsLegal ? "LEGAL" : "ILLEGAL");
        foreach (string v in e.Violations) sb.AppendLine("  - " + v);

        foreach (TradeSide? side in new[] { e.SideA, e.SideB })
        {
            if (side == null) continue;
            TradeSalaryFlow f = side.Salary;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-4} {1,-10} out {2,7}  in {3,7}  payroll {4} -> {5}  tax {6} -> {7}  value out {8} in {9} net {10:+#;-#;0}",
                side.Team.Identity.Abbr, side.Outlook, M(f.Outgoing), M(f.Incoming), M(f.Before), M(f.After),
                M(side.TaxBefore), M(side.TaxAfter), side.ValueOut, side.ValueIn, side.Net));
        }

        TradeSide? ai = e.SideA?.Team.Id == humanTeamId ? e.SideB : e.SideA;
        if (ai != null)
        {
            string verdict = !e.IsLegal ? "cannot accept an illegal trade"
                : ai.AiAccepts ? "ACCEPTS"
                : $"declines (wants net value of at least {ai.RequiredGain}, gets {ai.Net})";
            sb.AppendLine($"{ai.Team.Identity.Abbr} {verdict}");
        }
        return sb.ToString();
    }

    private static LeagueRules RulesOf(League league) =>
        league.Rules ?? throw new InvalidOperationException("league was generated without salary cap rules");

    private static string M(long dollars) =>
        string.Format(CultureInfo.InvariantCulture, "${0:0.0}M", dollars / 1_000_000.0);
}
