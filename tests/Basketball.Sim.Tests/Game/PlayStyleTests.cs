using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Game;

// 시즌 규칙 판 5: 내 선수 플레이 스타일, 블록된 공이 라인 밖으로 나가는 규칙
public sealed class PlayStyleTests
{
    private const int Games = 400;
    private const ulong Seed = 7;
    private readonly ITestOutputHelper _output;

    public PlayStyleTests(ITestOutputHelper output) => _output = output;

    private static readonly League Parody = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), Seed);
    private static readonly Player Star = Parody.Teams[0].Roster.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();

    private static GameSetup Setup(int i, OffenseStyle off, DefenseStyle def, bool blockOut = false)
    {
        int n = Parody.Teams.Count;
        int away = 1 + i % (n - 1);
        return new GameSetup(Parody.Teams[0], Parody.Teams[away], Seed * 100_003 + (ulong)i, roleBasedPlay: true, blockOutOfBounds: blockOut,
            styledPlayerId: Star.Id, styledOffense: off, styledDefense: def);
    }

    private sealed class Line
    {
        public double Fga, Rim, Mid, Three, Pts, Ast, Tov, Stl, Blk, Reb, Pf, Wins, Assisted;
    }

    private static Line Measure(OffenseStyle off, DefenseStyle def)
    {
        var t = new Line();
        for (int i = 0; i < Games; i++)
        {
            GameResult r = GameSimulator.Simulate(Setup(i, off, def));
            PlayerLine l = r.Home.Lines.First(x => x.Player.Id == Star.Id);
            t.Pts += l.Points; t.Ast += l.Ast; t.Tov += l.Tov; t.Stl += l.Stl; t.Blk += l.Blk; t.Reb += l.Drb; t.Pf += l.Pf;
            if (r.HomeWon) t.Wins++;
            GameEvent? lastPass = null;
            foreach (GameEvent e in r.Events)
            {
                if (e.Type == GameEventType.Pass) lastPass = e;
                if (e.Type != GameEventType.Shot || e.PlayerId != Star.Id) continue;
                t.Fga++;
                if (e.Shot == ShotKind.Rim) t.Rim++;
                else if (e.Shot == ShotKind.Mid) t.Mid++;
                else t.Three++;
                if (lastPass.HasValue && lastPass.Value.OtherId == Star.Id && lastPass.Value.TimeDs == e.TimeDs) t.Assisted++;
            }
        }
        return t;
    }

    private string Row(string name, Line l) =>
        $"{name}: FGA {l.Fga / Games:0.0} rim {100 * l.Rim / l.Fga:0} mid {100 * l.Mid / l.Fga:0} three {100 * l.Three / l.Fga:0} assisted {100 * l.Assisted / l.Fga:0} pts {l.Pts / Games:0.0} ast {l.Ast / Games:0.0} tov {l.Tov / Games:0.0} stl {l.Stl / Games:0.0} blk {l.Blk / Games:0.0} dreb {l.Reb / Games:0.0} pf {l.Pf / Games:0.0} win {100 * l.Wins / Games:0.0}";

    [Fact]
    public void Styles_ChangeHowMyPlayerPlays()
    {
        Line b = Measure(OffenseStyle.Balanced, DefenseStyle.Balanced);
        _output.WriteLine(Row("Balanced", b));
        foreach (OffenseStyle s in Enum.GetValues<OffenseStyle>().Skip(1)) _output.WriteLine(Row(s.ToString(), Measure(s, DefenseStyle.Balanced)));
        foreach (DefenseStyle s in Enum.GetValues<DefenseStyle>().Skip(1)) _output.WriteLine(Row("D " + s, Measure(OffenseStyle.Balanced, s)));

        Line driver = Measure(OffenseStyle.Driver, DefenseStyle.Balanced);
        Assert.True(driver.Rim / driver.Fga > b.Rim / b.Fga, "drivers go inside more");
        Line shooter = Measure(OffenseStyle.ThreeShooter, DefenseStyle.Balanced);
        Assert.True(shooter.Three / shooter.Fga > b.Three / b.Fga, "shooters take more threes");
        Line maker = Measure(OffenseStyle.Playmaker, DefenseStyle.Balanced);
        Assert.True(maker.Ast > b.Ast && maker.Fga < b.Fga, "playmakers pass more and shoot less");
        Line iso = Measure(OffenseStyle.Isolation, DefenseStyle.Balanced);
        Assert.True(iso.Fga > b.Fga, "isolation shoots more");
        Line hunter = Measure(OffenseStyle.Balanced, DefenseStyle.StealHunter);
        Assert.True(hunter.Stl > b.Stl, "steal hunters steal more");
        Line rim = Measure(OffenseStyle.Balanced, DefenseStyle.RimProtector);
        Assert.True(rim.Blk > b.Blk, "rim protectors block more");
        Line reb = Measure(OffenseStyle.Balanced, DefenseStyle.Rebounder);
        Assert.True(reb.Reb > b.Reb, "rebounders grab more");
    }

    [Fact]
    public void BalancedStyles_MatchHavingNoStyleAtAll()
    {
        var plain = new GameSetup(Parody.Teams[0], Parody.Teams[1], 99, roleBasedPlay: true);
        var styled = new GameSetup(Parody.Teams[0], Parody.Teams[1], 99, roleBasedPlay: true, styledPlayerId: Star.Id);
        Assert.Equal(GameSimulator.Simulate(plain).Hash, GameSimulator.Simulate(styled).Hash);
    }

    [Fact]
    public void BlockedShots_SometimesGoOut_AndTheOffenseKeepsTheBall()
    {
        int blocks = 0, outs = 0;
        double reb = 0, rebBefore = 0;
        for (int i = 0; i < Games; i++)
        {
            GameResult before = GameSimulator.Simulate(Setup(i, OffenseStyle.Balanced, DefenseStyle.Balanced));
            GameResult r = GameSimulator.Simulate(Setup(i, OffenseStyle.Balanced, DefenseStyle.Balanced, blockOut: true));
            rebBefore += before.Home.Lines.Concat(before.Away.Lines).Sum(l => l.Reb);
            reb += r.Home.Lines.Concat(r.Away.Lines).Sum(l => l.Reb);
            for (int k = 0; k < r.Events.Count; k++)
            {
                if (r.Events[k].Type == GameEventType.Block) blocks++;
                if (r.Events[k].Type != GameEventType.BlockedOut) continue;
                outs++;
                Assert.Equal(GameEventType.Block, r.Events[k - 1].Type);
                Assert.Equal(1 - r.Events[k - 1].Team, r.Events[k].Team);
            }
        }
        _output.WriteLine($"blocks {blocks}, out {outs}, rebounds per team game {rebBefore / Games / 2:0.0} -> {reb / Games / 2:0.0}");
        Assert.InRange(outs * 100 / blocks, 24, 36);
    }

    [Fact]
    public void Season_SavesAndRestoresTheStyle()
    {
        League league = TestLeagues.GenerateWithContracts(41);
        int me = league.Teams[0].Roster[0].Id;
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, myPlayerId: me), 41);
        for (int d = 0; d < 3; d++) s.SimulateDay();
        s.SetMyPlayStyle(OffenseStyle.Driver, DefenseStyle.StealHunter);
        for (int d = 0; d < 3; d++) s.SimulateDay();

        Season restored = Season.Restore(s.CreateSave(), league.Rules);

        Assert.Equal(OffenseStyle.Driver, restored.MyOffense);
        Assert.Equal(DefenseStyle.StealHunter, restored.MyDefense);
        Assert.Equal(s.RegularSeasonStats.Find(me)?.Points, restored.RegularSeasonStats.Find(me)?.Points);
    }
}
