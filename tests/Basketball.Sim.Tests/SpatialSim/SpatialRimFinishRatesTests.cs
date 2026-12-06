using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 29: 골밑 마무리 성공률을 NBA 쪽으로 (레이업 +11%p, 골밑슛 +1.5%p, 풋백 +7%p),
// 림 가까이에서 패스를 받자마자 꽂은 덩크는 모두 앨리웁 덩크
public sealed class SpatialRimFinishRatesTests
{
    private static GameResult Game(ulong seed, bool rules29)
    {
        League league = TestLeagues.Generate(2929, teamCount: 4);
        var setup = new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: rules29);
        return SpatialSimulator.Run(setup, new SpatialOptions()).Result;
    }

    private static (int made, int taken) Rim(IEnumerable<GameResult> games)
    {
        int made = 0, taken = 0;
        foreach (GameResult r in games)
        {
            foreach (GameEvent e in r.Events)
            {
                if (e.Type != GameEventType.Shot || e.Shot != ShotKind.Rim) continue;
                taken++;
                if (e.Made) made++;
            }
        }
        return (made, taken);
    }

    [Fact]
    public void Rules29_RimShotsGoInMoreOften()
    {
        var seeds = Enumerable.Range(1, 16).Select(i => (ulong)i).ToList();
        (int made28, int taken28) = Rim(seeds.Select(s => Game(s, rules29: false)));
        (int made29, int taken29) = Rim(seeds.Select(s => Game(s, rules29: true)));
        Assert.True(made29 * taken28 > made28 * taken29, $"rules 28 {made28}/{taken28}, rules 29 {made29}/{taken29}");
    }

    // 앨리웁은 바로 앞 패스를 받은 선수의 성공한 덩크다 (판 28까지는 그중 일부만 확률로)
    [Fact]
    public void Rules29_CatchAtTheRimDunks_AreAlleyOops()
    {
        int alley28 = 0, alley29 = 0;
        for (ulong seed = 1; seed <= 16; seed++)
        {
            alley28 += Game(seed, rules29: false).Events.Count(e => e.Type == GameEventType.Shot && e.Style == PlayStyle.AlleyOop);
            GameResult r = Game(seed, rules29: true);
            for (int i = 0; i < r.Events.Count; i++)
            {
                GameEvent e = r.Events[i];
                if (e.Type != GameEventType.Shot || e.Style != PlayStyle.AlleyOop) continue;
                alley29++;
                Assert.True(e.Made && e.Dunk && e.Shot == ShotKind.Rim, $"seed {seed}: alley-oop must be a made dunk");
                GameEvent pass = r.Events.Take(i).Last(x => x.Type != GameEventType.Substitution && x.Type != GameEventType.Foul);
                Assert.True(pass.Type == GameEventType.Pass && pass.OtherId == e.PlayerId, $"seed {seed}: alley-oop after {pass.Type}");
            }
        }
        Assert.True(alley29 > alley28 * 3 && alley29 >= 10, $"alley-oops rules 28 {alley28}, rules 29 {alley29}");
    }

    [Fact]
    public void RimFinishRates_AreRules29PlayerMode()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.RimFinishRates);
        Assert.True(SeasonRules.Latest >= SeasonRules.RimFinishRates);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.RimFinishRates).UsesRimFinishRates);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.DriveFinish).UsesRimFinishRates);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesRimFinishRates);
    }
}
