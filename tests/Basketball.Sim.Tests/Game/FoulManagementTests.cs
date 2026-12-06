using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Game;

// 규칙 판 8: 파울이 많은 선수는 조심하고(대신 수비가 약해진다), 감독은 4쿼터 남은 3분까지 파울 트러블을 관리한다
public sealed class FoulManagementTests
{
    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(2, 100, 0)]
    [InlineData(3, 85, 2)]
    [InlineData(4, 65, 4)]
    [InlineData(5, 40, 6)]
    public void Caution_GrowsWithFouls(int fouls, int foulPct, int defenseLoss)
    {
        Assert.Equal(foulPct, ShotModel.FoulCautionPct(fouls));
        Assert.Equal(defenseLoss, ShotModel.FoulCautionDefense(fouls));
    }

    [Theory]
    [InlineData(SeasonRules.GrowthBoost, false)]
    [InlineData(SeasonRules.FoulManagement, true)]
    public void Rules_TurnItOn_OnlyFromVersionEight(int rules, bool expected)
    {
        Assert.Equal(expected, new SeasonOptions(rulesVersion: rules).UsesFoulManagement);
    }

    private static int FoulOuts(bool managed)
    {
        League league = TestLeagues.GenerateWithContracts(61);
        int fouledOut = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            GameResult r = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed, roleBasedPlay: true, foulManagement: managed));
            fouledOut += r.Events.Where(e => e.Type == GameEventType.Foul).GroupBy(e => e.PlayerId).Count(p => p.Count() >= SimTuning.FoulOutLimit);
        }
        return fouledOut;
    }

    [Fact]
    public void FoulOuts_DropWithManagement()
    {
        int before = FoulOuts(false), after = FoulOuts(true);

        Assert.True(after < before, $"foul-outs {before} -> {after}");
    }

    [Fact]
    public void SameSeed_PlaysTheSameGame_WithTheFlagOff()
    {
        League league = TestLeagues.GenerateWithContracts(62);
        GameResult plain = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], 5, roleBasedPlay: true));
        GameResult off = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], 5, roleBasedPlay: true, foulManagement: false));

        Assert.Equal(plain.Hash, off.Hash);
    }
}
