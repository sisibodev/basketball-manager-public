using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 31: 3점 능력치가 높을수록 성공률이 덜 오르고, 한 경기에 3점을 많이 던진 선수는 3점을 덜 고른다
public sealed class SpatialThreeBalanceTests
{
    private static GameResult Run(ulong seed, bool rules31)
    {
        League league = TestLeagues.Generate(3131, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: rules31);
        return SpatialSimulator.Run(setup, new SpatialOptions()).Result;
    }

    [Theory]
    [InlineData(40, 0)]
    [InlineData(55, 0)]
    [InlineData(70, 210)]
    [InlineData(80, 350)]
    [InlineData(90, 990)]
    [InlineData(95, 1310)]
    public void RatingDamp_GrowsFasterAboveEighty(int rating, int damp) =>
        Assert.Equal(damp, SpatialShotEval.ThreeRatingDamp(rating));

    // 같은 경기들에서 판 31은 3점 성공률이 낮고, 한 선수가 한 경기에 던지는 3점이 적다
    [Fact]
    public void Rules31_LowersThreeMakes_AndSpreadsAttempts()
    {
        int made30 = 0, tries30 = 0, made31 = 0, tries31 = 0, top30 = 0, top31 = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            foreach ((bool rules31, GameResult r) in new[] { (false, Run(seed, false)), (true, Run(seed, true)) })
            {
                foreach (PlayerLine l in r.Home.Lines.Concat(r.Away.Lines))
                {
                    if (rules31) { made31 += l.Tpm; tries31 += l.Tpa; top31 = Math.Max(top31, l.Tpa); }
                    else { made30 += l.Tpm; tries30 += l.Tpa; top30 = Math.Max(top30, l.Tpa); }
                }
            }
        }
        double pct30 = (double)made30 / tries30, pct31 = (double)made31 / tries31;
        Assert.True(pct31 < pct30 - 0.02, $"3P% {pct30:P1} → {pct31:P1}");
        Assert.True(top31 < top30, $"most threes by one player in a game {top30} → {top31}");
        Assert.True(tries31 > tries30 * 0.8, $"league attempts stay close: {tries30} → {tries31}");
    }

    [Fact]
    public void ThreeBalance_IsRules31PlayerMode()
    {
        Assert.Equal(31, SeasonRules.ThreeBalance);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.ThreeBalance);
        Assert.True(SeasonRules.Latest >= SeasonRules.ThreeBalance);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.ThreeBalance).UsesThreeBalance);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PaintZones).UsesThreeBalance);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesThreeBalance);
    }
}
