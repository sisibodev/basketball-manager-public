using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.Game;

// 규칙 판 17: 체력(기본 능력치)이 경기 중 부상 위험을 바꾼다. 60 = 그대로, 1당 1%, 60%~130%
public sealed class StaminaInjuryTests
{
    private static Player WithStamina(Player p, int stamina) => p.Developed(p.Age, p.Ratings.With(RatingId.Stamina, stamina), p.Potential);

    private static League LeagueWithStamina(int stamina)
    {
        League league = TestLeagues.Generate(808, teamCount: 4);
        foreach (Team t in league.Teams)
        {
            foreach (Player p in t.Roster.ToList()) t.Replace(WithStamina(p, stamina));
        }
        return league;
    }

    [Theory]
    [InlineData(40, 120)]
    [InlineData(60, 100)]
    [InlineData(80, 80)]
    [InlineData(99, 61)]
    [InlineData(1, 130)]   // 위쪽 한계
    public void StaminaRiskPct_FollowsTheApprovedCurve(int stamina, int expectedPct)
    {
        Player p = WithStamina(TestLeagues.Generate(808, teamCount: 2).Teams[0].Roster[0], stamina);

        Assert.Equal(expectedPct, Injuries.StaminaRiskPct(p));
    }

    [Fact]
    public void OnlyRules17_UseStaminaInjuryCare()
    {
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.CatchFirst).UsesStaminaInjuryCare);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.VeteranCare).UsesStaminaInjuryCare);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PlayerModeCurrent).UsesStaminaInjuryCare);
    }

    // 체력 60이면 배율 100%라 켜도 경기가 한 판도 달라지지 않는다 (옛 규칙과 같은 결과)
    [Fact]
    public void Stamina60_PlaysExactlyTheSameGame()
    {
        League league = LeagueWithStamina(60);
        for (ulong seed = 0; seed < 40; seed++)
        {
            GameResult off = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed));
            GameResult on = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed, staminaInjuryCare: true));
            Assert.Equal(off.Events.Count, on.Events.Count);
            Assert.Equal(off.Injuries.Count, on.Injuries.Count);
            Assert.Equal(off.Home.Points, on.Home.Points);
        }
    }

    private static int CountInjuries(League league, bool care, bool spatial, int games)
    {
        int total = 0;
        for (int i = 0; i < games; i++)
        {
            var setup = new GameSetup(league.Teams[i % 4], league.Teams[(i + 1) % 4], (ulong)(3000 + i), staminaInjuryCare: care);
            total += (spatial ? SpatialSimulator.Simulate(setup) : GameSimulator.Simulate(setup)).Injuries.Count;
        }
        return total;
    }

    [Fact]
    public void HighStamina_CutsInjuries_OnlyWhenTheRuleIsOn()
    {
        League tough = LeagueWithStamina(99);   // ×0.61
        int off = CountInjuries(tough, care: false, spatial: false, games: 600);
        int on = CountInjuries(tough, care: true, spatial: false, games: 600);

        Assert.InRange(on, off * 40 / 100, off * 80 / 100);
    }

    [Fact]
    public void LowStamina_RaisesInjuries_InTheSpatialSimToo()
    {
        League fragile = LeagueWithStamina(30);   // ×1.3
        int off = CountInjuries(fragile, care: false, spatial: true, games: 200);
        int on = CountInjuries(fragile, care: true, spatial: true, games: 200);

        Assert.True(on > off, $"stamina 30: {on} injuries with the rule vs {off} without");
    }
}
