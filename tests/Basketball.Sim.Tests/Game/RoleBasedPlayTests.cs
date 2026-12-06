using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Game;

// 시즌 규칙 판 4: 슛 선택에 주 능력치를 더 반영, 슈팅 파울에 수비 능력 반영, 투맨 게임
public sealed class RoleBasedPlayTests
{
    private const int Games = 400;
    private const ulong Seed = 7;
    private readonly ITestOutputHelper _output;

    public RoleBasedPlayTests(ITestOutputHelper output) => _output = output;

    private static readonly League Parody = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), Seed);

    private static GameSetup Setup(int i, bool role, TacticPlan? homePlan = null)
    {
        int n = Parody.Teams.Count;
        int home = i % n;
        int away = (home + 1 + (i / n) % (n - 1)) % n;
        return new GameSetup(Parody.Teams[home], Parody.Teams[away], Seed * 100_003 + (ulong)i, homePlan: homePlan, roleBasedPlay: role);
    }

    private static bool Outside(Player p)
    {
        int rim = (p.Ratings[RatingId.Inside] * 2 + p.Ratings[RatingId.Strength] + p.Ratings[RatingId.Jump]) / 4;
        return Math.Max(p.Ratings[RatingId.MidRange], p.Ratings[RatingId.Three]) - rim >= 15;
    }

    private static (double rimShare, StatsSummary league) Run(bool role)
    {
        var players = Parody.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id);
        long rim = 0, all = 0;
        var s = new StatsSummary();
        for (int i = 0; i < Games; i++)
        {
            GameResult r = GameSimulator.Simulate(Setup(i, role));
            s.Add(r);
            foreach (GameEvent e in r.Events)
            {
                if (e.Type != GameEventType.Shot || !players.TryGetValue(e.PlayerId, out Player? p) || !Outside(p)) continue;
                all++;
                if (e.Shot == ShotKind.Rim) rim++;
            }
        }
        return (100.0 * rim / all, s);
    }

    [Fact]
    public void OutsideShooters_TakeFewerRimShots_AndTheLeagueStaysInRange()
    {
        var before = Run(false);
        var after = Run(true);
        _output.WriteLine($"rim share {before.rimShare:0.0} -> {after.rimShare:0.0}; pts {before.league.Points:0.0} -> {after.league.Points:0.0}; fg {before.league.FgPct:0.0} -> {after.league.FgPct:0.0}; 3pa {before.league.ThreeRate:0.0} -> {after.league.ThreeRate:0.0}; fta {before.league.Fta:0.0} -> {after.league.Fta:0.0}");
        Assert.True(after.rimShare < before.rimShare - 2, $"{before.rimShare} -> {after.rimShare}");
        Assert.InRange(after.league.Points, 106, 114);
        Assert.InRange(after.league.FgPct, 46, 48);
        Assert.InRange(after.league.ThreeRate, 34, 40);
    }

    [Fact]
    public void ShootingFouls_DropForBetterDefenders()
    {
        Assert.Equal(1000, ShotModel.ShootingFoulVs(1000, 60));
        Assert.Equal(850, ShotModel.ShootingFoulVs(1000, 70));
        Assert.Equal(1150, ShotModel.ShootingFoulVs(1000, 50));
        Assert.Equal(700, ShotModel.ShootingFoulVs(1000, 99));
        Assert.Equal(1300, ShotModel.ShootingFoulVs(1000, 20));
    }

    [Fact]
    public void TwoManGame_GivesTheTopTwoMoreShots()
    {
        TacticPlan plan = TacticPlan.WholeGame(TacticCardId.TwoManGame);
        (double share, int wins, double margin) Measure(TacticPlan? homePlan)
        {
            long top = 0, all = 0;
            int wins = 0, margin = 0;
            for (int i = 0; i < Games; i++)
            {
                GameResult r = GameSimulator.Simulate(Setup(i, true, homePlan));
                if (r.HomeWon) wins++;
                margin += r.HomeScore - r.AwayScore;
                var two = r.Home.Lines.Select(l => l.Player).OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(2).Select(p => p.Id).ToHashSet();
                foreach (PlayerLine l in r.Home.Lines)
                {
                    all += l.Fga;
                    if (two.Contains(l.Player.Id)) top += l.Fga;
                }
            }
            return (100.0 * top / all, wins, (double)margin / Games);
        }
        var off = Measure(null);
        var on = Measure(plan);
        _output.WriteLine($"top two shot share {off.share:0.0} -> {on.share:0.0}; home wins {off.wins} -> {on.wins} of {Games}; margin {off.margin:0.0} -> {on.margin:0.0}");
        Assert.True(on.share > off.share + 2, $"{off.share} -> {on.share}");
    }

    [Fact]
    public void OldRules_NeverPickTheNewCard()
    {
        foreach (Team t in Parody.Teams)
        {
            Assert.NotEqual(TacticCardId.TwoManGame, Basketball.Sim.Coaching.AiCoach.StyleFor(t, Parody.Teams));
        }
    }
}
