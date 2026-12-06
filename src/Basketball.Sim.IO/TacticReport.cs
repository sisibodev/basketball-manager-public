using System.Globalization;
using System.Text;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.IO;

// 작전 카드 효과 측정: 같은 대진·같은 시드로 카드 유무만 바꿔 홈팀 기록을 비교한다 (Docs/tactic-cards.md용)
public static class TacticReport
{
    public sealed class SideStats
    {
        public int Games, Wins;
        public long Fga, Fgm, Tpa, Tpm, RimA, RimM, Tov, Poss, Orb, AceFga, StarterTimeDs;
        public long OppFga, OppTpa, OppRimA, OppRimM, OppTov, OppPoss, Pf;

        public double WinPct => Pct(Wins, Games);
        public double ThreeShare => Pct(Tpa, Fga);
        public double ThreePct => Pct(Tpm, Tpa);
        public double RimPct => Pct(RimM, RimA);
        public double TovPerGame => (double)Tov / Games;
        public double PossPerGame => (double)Poss / Games;
        public double OrbPerGame => (double)Orb / Games;
        public double AceShare => Pct(AceFga, Fga);
        public double StarterMinutes => StarterTimeDs / 600.0 / (Games * 5);
        public double OppThreeShare => Pct(OppTpa, OppFga);
        public double OppRimPct => Pct(OppRimM, OppRimA);
        public double OppTovPerGame => (double)OppTov / Games;
        public double FoulsPerGame => (double)Pf / Games;

        private static double Pct(long a, long b) => b == 0 ? 0 : 100.0 * a / b;
    }

    public static SideStats Measure(League league, int games, ulong seed, TacticPlan home, TacticPlan away)
    {
        var s = new SideStats();
        int n = league.Teams.Count;
        for (int i = 0; i < games; i++)
        {
            Team h = league.Teams[i % n];
            Team a = league.Teams[(i % n + 1 + (i / n) % (n - 1)) % n];
            GameResult r = GameSimulator.Simulate(new GameSetup(h, a, seed * 1_000_003 + (ulong)i, home, away, injuries: false));
            Add(s, r);
        }
        return s;
    }

    private static void Add(SideStats s, GameResult r)
    {
        s.Games++;
        if (r.HomeWon) s.Wins++;
        TeamBox me = r.Home, opp = r.Away;
        s.Fga += me.Fga; s.Fgm += me.Fgm; s.Tpa += me.Tpa; s.Tpm += me.Tpm;
        s.Tov += me.Tov; s.Poss += me.Possessions; s.Orb += me.Orb; s.Pf += me.Pf;
        s.OppFga += opp.Fga; s.OppTpa += opp.Tpa; s.OppTov += opp.Tov; s.OppPoss += opp.Possessions;

        int aceId = me.Team.Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First().Id;
        s.AceFga += me.Lines.Where(l => l.Player.Id == aceId).Sum(l => l.Fga);
        s.StarterTimeDs += me.Lines.OrderByDescending(l => l.Player.Ovr).ThenBy(l => l.Player.Id).Take(5).Sum(l => l.TimeDs);

        foreach (GameEvent e in r.Events)
        {
            if (e.Type != GameEventType.Shot || e.Shot != ShotKind.Rim) continue;
            if (e.Team == 0) { s.RimA++; if (e.Made) s.RimM++; }
            else { s.OppRimA++; if (e.Made) s.OppRimM++; }
        }
    }

    // 카드별 단독 효과 + 상성 표 (Markdown)
    public static string Markdown(League league, int games, ulong seed)
    {
        SideStats baseline = Measure(league, games, seed, TacticPlan.None, TacticPlan.None);
        var sb = new StringBuilder();
        sb.AppendLine($"측정: 가상 팩 30팀 리그, 카드마다 {games}경기 (홈팀만 카드 사용, 상대는 카드 없음, 같은 시드·같은 대진 비교, 부상 끔)");
        sb.AppendLine();
        sb.AppendLine("| 카드 | 홈 승률 | 3점 시도 비율 | 3P% | 골밑 성공률 | 턴오버 | 포제션 | 공격 리바운드 | 에이스 슛 점유 | 주전 출전(분) | 상대 3점 비율 | 상대 골밑 성공률 | 상대 턴오버 | 파울 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        sb.AppendLine(Row("(카드 없음)", baseline, baseline));
        foreach (TacticCard card in TacticCatalog.All)
        {
            SideStats s = Measure(league, games, seed, TacticPlan.WholeGame(card.Id), TacticPlan.None);
            sb.AppendLine(Row(card.Name, s, baseline));
        }

        sb.AppendLine();
        sb.AppendLine("상성: 같은 카드를 상대가 쓰지 않을 때와 쓸 때의 홈 승률 비교");
        sb.AppendLine();
        sb.AppendLine("| 홈 카드 | 상대 카드 | 상대 카드 없을 때 승률 | 상대 카드 있을 때 승률 | 상성 없이 기대되는 승률 | 상성 효과 |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (TacticMatchup m in TacticCatalog.Matchups)
        {
            SideStats alone = Measure(league, games, seed, TacticPlan.WholeGame(m.Holder), TacticPlan.None);
            SideStats vs = Measure(league, games, seed, TacticPlan.WholeGame(m.Holder), TacticPlan.WholeGame(m.Versus));
            SideStats oppOnly = Measure(league, games, seed, TacticPlan.None, TacticPlan.WholeGame(m.Versus));
            // 상성이 없다면: 홈 카드 효과 + 상대 카드 효과가 그냥 더해진다고 본 기대치
            double expected = alone.WinPct + (oppOnly.WinPct - baseline.WinPct);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2:F1}% | {3:F1}% | {4:F1}% | {5:+0.0;-0.0}%p |",
                TacticCatalog.Get(m.Holder).Name, TacticCatalog.Get(m.Versus).Name,
                alone.WinPct, vs.WinPct, expected, vs.WinPct - expected));
        }
        return sb.ToString();
    }

    private static string Row(string name, SideStats s, SideStats b) => string.Format(CultureInfo.InvariantCulture,
        "| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} | {10} | {11} | {12} | {13} |",
        name,
        Cell(s.WinPct, b.WinPct, "%"), Cell(s.ThreeShare, b.ThreeShare, "%"), Cell(s.ThreePct, b.ThreePct, "%"),
        Cell(s.RimPct, b.RimPct, "%"), Cell(s.TovPerGame, b.TovPerGame, ""), Cell(s.PossPerGame, b.PossPerGame, ""),
        Cell(s.OrbPerGame, b.OrbPerGame, ""), Cell(s.AceShare, b.AceShare, "%"), Cell(s.StarterMinutes, b.StarterMinutes, ""),
        Cell(s.OppThreeShare, b.OppThreeShare, "%"), Cell(s.OppRimPct, b.OppRimPct, "%"), Cell(s.OppTovPerGame, b.OppTovPerGame, ""),
        Cell(s.FoulsPerGame, b.FoulsPerGame, ""));

    // 값 (기준 대비 변화)
    private static string Cell(double v, double baseline, string unit)
    {
        double d = v - baseline;
        string delta = Math.Abs(d) < 0.05 ? "" : string.Format(CultureInfo.InvariantCulture, " ({0:+0.0;-0.0})", d);
        return string.Format(CultureInfo.InvariantCulture, "{0:F1}{1}{2}", v, unit, delta);
    }
}
