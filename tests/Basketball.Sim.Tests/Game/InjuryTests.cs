using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Game;

public sealed class InjuryTests
{
    private static readonly League League = TestLeagues.Generate(808, teamCount: 8);

    private static GameResult Play(ulong seed, IEnumerable<int>? unavailable = null, bool injuries = true) =>
        GameSimulator.Simulate(new GameSetup(League.Teams[0], League.Teams[1], seed, unavailable: unavailable, injuries: injuries));

    [Fact]
    public void InjuryRate_IsAboutAQuarterPerTeamGame()
    {
        var results = Enumerable.Range(0, 600).Select(i => Play((ulong)i)).ToList();
        double perTeamGame = results.Sum(r => r.Injuries.Count) / (results.Count * 2.0);

        Assert.InRange(perTeamGame, 0.12, 0.45);
    }

    // 규칙 판 16: 부상 기본 확률 250 → 120 (팀당 경기마다 약 0.12건)
    [Fact]
    public void LowerInjuries_AboutHalfAsOften_FromRules16()
    {
        int before = 0, after = 0;
        for (int i = 0; i < 600; i++)
        {
            before += Play((ulong)i).Injuries.Count;
            after += GameSimulator.Simulate(new GameSetup(League.Teams[0], League.Teams[1], (ulong)i, lowerInjuries: true)).Injuries.Count;
        }
        Assert.InRange(after / 1200.0, 0.06, 0.2);
        Assert.True(after * 100 < before * 65, $"injuries {before} -> {after}");
        Assert.True(new Basketball.Sim.Seasons.SeasonOptions(myPlayerId: 1, rulesVersion: Basketball.Sim.Seasons.SeasonRules.PassTravel).UsesLowerInjuries);
        Assert.False(new Basketball.Sim.Seasons.SeasonOptions(myPlayerId: 1, rulesVersion: Basketball.Sim.Seasons.SeasonRules.CatchFirst).UsesLowerInjuries);
    }

    [Fact]
    public void InjuredPlayer_LeavesTheGameForGood()
    {
        GameResult r = Enumerable.Range(0, 200).Select(i => Play((ulong)i)).First(x => x.Injuries.Count > 0);
        InjuryReport injury = r.Injuries[0];

        int injuryIndex = r.Events.ToList().FindIndex(e => e.Type == GameEventType.Injury && e.PlayerId == injury.PlayerId);
        Assert.True(injuryIndex >= 0);
        var after = r.Events.Skip(injuryIndex + 1).ToList();
        Assert.DoesNotContain(after, e => e.Type == GameEventType.Substitution && e.PlayerId == injury.PlayerId);
        Assert.DoesNotContain(after, e => e.Type == GameEventType.Shot && e.PlayerId == injury.PlayerId);

        PlayerLine line = r.Box(injury.Side).Lines.Single(l => l.Player.Id == injury.PlayerId);
        Assert.True(line.Injured);
        Assert.InRange(injury.GamesOut, 1, 82);
        Assert.Equal(5 * r.GameLengthDs, r.Box(injury.Side).Lines.Sum(l => l.TimeDs)); // 코트는 계속 5명
    }

    [Fact]
    public void DisabledInjuries_NeverHappen()
    {
        Assert.All(Enumerable.Range(0, 200), i => Assert.Empty(Play((ulong)i, injuries: false).Injuries));
    }

    [Fact]
    public void UnavailablePlayers_NeverPlay()
    {
        Team home = League.Teams[0];
        var out3 = home.Roster.Take(3).Select(p => p.Id).ToList(); // 상위 3명 결장

        for (int i = 0; i < 30; i++)
        {
            GameResult r = Play((ulong)i, unavailable: out3);
            foreach (PlayerLine l in r.Home.Lines.Where(l => out3.Contains(l.Player.Id)))
            {
                Assert.Equal(0, l.TimeDs);
                Assert.False(l.Started);
                Assert.True(l.OutInjured);
            }
            Assert.DoesNotContain(r.Home.Lines.Concat(r.Away.Lines), l => l.OutInjured && !out3.Contains(l.Player.Id));
            Assert.Equal(5 * r.GameLengthDs, r.Home.Lines.Sum(l => l.TimeDs));
        }
    }

    [Fact]
    public void LowCondition_RaisesInjuryRisk()
    {
        Player p = League.Teams[0].Roster[0];

        int fresh = Injuries.RiskPpm(new PlayerState(p, 0, Condition.Full));
        int tired = Injuries.RiskPpm(new PlayerState(p, 0, 7000));

        Assert.Equal(Injuries.PerPossessionPpm, fresh);
        Assert.True(tired > fresh * 3 / 2);
    }

    [Fact]
    public void GamesOut_AreMostlyShortWithARareLongTail()
    {
        var rng = new Rng(9);
        var draws = Enumerable.Range(0, 20_000).Select(_ => Injuries.DrawGamesOut(rng)).ToList();

        Assert.All(draws, d => Assert.InRange(d, 1, 82));
        Assert.InRange(draws.Count(d => d <= 3) / (double)draws.Count, 0.52, 0.58);
        Assert.InRange(draws.Average(), 5, 10);
        Assert.Contains(draws, d => d > 30);
    }
}
