using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Game;

// 규칙 판 9: 이번 경기 야투 실패 수가 성공 수보다 3개 이상 많으면 멘탈에 비례해 슛 성공률이 오른다
public sealed class SlumpReliefTests
{
    [Theory]
    [InlineData(3, 0, 99, 396)]
    [InlineData(5, 1, 70, 280)]
    [InlineData(7, 2, 50, 200)]
    [InlineData(9, 3, 30, 120)]
    public void Relief_ScalesWithMental_WhenMissesLeadMakesByThree(int fga, int fgm, int mental, int expectedBp)
    {
        Assert.Equal(expectedBp, ShotModel.SlumpReliefBp(fga, fgm, mental));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(4, 2)]
    [InlineData(5, 2)]
    [InlineData(5, 3)]
    public void Relief_IsOff_WhenTheGapIsUnderThree(int fga, int fgm)
    {
        Assert.Equal(0, ShotModel.SlumpReliefBp(fga, fgm, 99));
    }

    [Theory]
    [InlineData(SeasonRules.FoulManagement, false)]
    [InlineData(SeasonRules.SlumpRelief, true)]
    public void Rules_TurnItOn_OnlyFromVersionNine(int rules, bool expected)
    {
        Assert.Equal(expected, new SeasonOptions(rulesVersion: rules).UsesSlumpRelief);
    }

    private static GameResult Play(League league, ulong seed, bool? relief)
    {
        return relief.HasValue
            ? GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed, roleBasedPlay: true, slumpRelief: relief.Value))
            : GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed, roleBasedPlay: true));
    }

    [Fact]
    public void SameSeed_PlaysTheSameGame_WithTheFlagOff()
    {
        League league = TestLeagues.GenerateWithContracts(63);

        Assert.Equal(Play(league, 5, null).Hash, Play(league, 5, false).Hash);
    }

    [Fact]
    public void SameSeed_PlaysTheSameGame_WithTheFlagOn()
    {
        League league = TestLeagues.GenerateWithContracts(64);

        Assert.Equal(Play(league, 5, true).Hash, Play(league, 5, true).Hash);
    }

    [Fact]
    public void FlagOn_ChangesGames()
    {
        League league = TestLeagues.GenerateWithContracts(65);
        int changed = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            if (Play(league, seed, true).Hash != Play(league, seed, false).Hash) changed++;
        }

        Assert.True(changed > 0, "a slump in 20 games should change at least one result");
    }
}
