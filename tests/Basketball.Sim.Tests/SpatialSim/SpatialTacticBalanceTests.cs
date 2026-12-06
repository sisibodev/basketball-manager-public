using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 19: 위치 기반 시뮬 작전 카드 밸런스 (슛 비중 나눗수·공격 리바운드 기준·스위치 디펜스 체격·프레스 턴오버).
// 카드를 안 쓰는 경기는 판 18과 한 점도 다르지 않고, 카드를 쓰면 달라진다
public sealed class SpatialTacticBalanceTests
{
    private static GameSetup Setup(Team home, Team away, ulong seed, TacticPlan? homePlan, bool rules19) =>
        new GameSetup(home, away, seed, homePlan,
            roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: rules19);

    private static ulong Hash(TacticPlan? plan, bool rules19, int i = 0)
    {
        League league = TestLeagues.Generate(1919, teamCount: 4);
        return SpatialSimulator.Simulate(Setup(league.Teams[i % 4], league.Teams[(i + 1) % 4], (ulong)(1900 + i), plan, rules19)).Hash;
    }

    [Fact]
    public void Rules19_IsTheNewestPlayerModeRules_AndManagerModeStays()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.TacticBalance);
        Assert.True(SeasonRules.Latest >= SeasonRules.TacticBalance);
        Assert.Equal(SeasonRules.SlumpRelief, SeasonRules.Current);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.TacticBalance).UsesTacticBalance);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.QuickWhileHurt).UsesTacticBalance);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesTacticBalance);   // 감독 모드는 기존 시뮬
    }

    [Fact]
    public void V19_WeakensTheFourCards_AndKeepsTheRestOfV12()
    {
        SpatialBalance v12 = SpatialBalance.V12, v19 = SpatialBalance.V19;
        Assert.Equal(60000, v12.CardShotRateDivisor);
        Assert.Equal(110000, v19.CardShotRateDivisor);
        Assert.Equal(2150, v12.OffRebScaleBase);
        Assert.Equal(4500, v19.OffRebScaleBase);
        Assert.Equal(100, v12.PressCardTurnoverPct);
        Assert.Equal(45, v19.PressCardTurnoverPct);
        Assert.Equal(int.MaxValue, v12.SwitchCardPositionGap);
        Assert.Equal(SpatialTuning.SwitchPositionGap, v19.SwitchCardPositionGap);
        Assert.Equal(v12.CardShotRateDivisor, v12.ZoneCardShotRateDivisor);
        Assert.Equal(60000, v19.ZoneCardShotRateDivisor);
        Assert.Equal(100, v12.SwitchCardRimMakePct);
        Assert.Equal(0, v19.SwitchCardRimMakePct);
        Assert.Equal(v12.PatienceDs, v19.PatienceDs);
        Assert.Equal(v12.ThreeTaste, v19.ThreeTaste);
        Assert.Equal(v12.UsageDivisor, v19.UsageDivisor);
        Assert.Equal(v12.ShotShareAllowance, v19.ShotShareAllowance);
        Assert.Equal(v12.ShotSharePenalty, v19.ShotSharePenalty);
        Assert.Equal(v12.AceCardDivisor, v19.AceCardDivisor);
        Assert.Equal(v12.ZoneExtraGap, v19.ZoneExtraGap);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NoCards_SameGameAsRules18(int i)
    {
        Assert.Equal(Hash(null, rules19: false, i), Hash(null, rules19: true, i));
    }

    [Theory]
    [InlineData(TacticCardId.ThreePointFocus)]
    [InlineData(TacticCardId.ReboundFocus)]
    [InlineData(TacticCardId.SwitchDefense)]
    [InlineData(TacticCardId.FullCourtPress)]
    [InlineData(TacticCardId.ZoneDefense)]
    public void ChangedCards_PlayDifferentlyUnderRules19(TacticCardId card)
    {
        TacticPlan plan = TacticPlan.WholeGame(card);
        Assert.NotEqual(Hash(plan, rules19: false), Hash(plan, rules19: true));
    }
}
