using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Game;

// MVP 조건: 작전 카드 2종이 통계에 측정 가능한 차이를 낸다
public sealed class TacticTests
{
    private const int GameCount = 600;
    private readonly ITestOutputHelper _output;

    public TacticTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // 같은 시드·같은 대진에서 홈팀 카드만 바꿔 홈팀 기록을 비교한다
    private static (StatsSummary baseline, StatsSummary withCard) Compare(TacticPlan plan)
    {
        League league = TestLeagues.Generate(31);
        var baseline = new StatsSummary();
        var withCard = new StatsSummary();
        for (int i = 0; i < GameCount; i++)
        {
            GameSetup b = CalibrationTests.RandomMatchup(league, 31, i);
            baseline.Add(GameSimulator.Simulate(b));
            withCard.Add(GameSimulator.Simulate(new GameSetup(b.Home, b.Away, b.Seed, homePlan: plan)));
        }
        return (baseline, withCard);
    }

    [Fact]
    public void ThreePointFocus_RaisesThreeAttemptShare()
    {
        var (baseline, withCard) = Compare(TacticPlan.WholeGame(TacticCardId.ThreePointFocus));
        _output.WriteLine($"3PA rate {baseline.ThreeRate:F1}% -> {withCard.ThreeRate:F1}%, ORB {baseline.OffRebounds:F1} -> {withCard.OffRebounds:F1}");

        // 양 팀 합산 평균이라 홈팀 효과는 절반 정도로 희석된다
        Assert.True(withCard.ThreeRate > baseline.ThreeRate + 3, $"{baseline.ThreeRate:F1} -> {withCard.ThreeRate:F1}");
        Assert.True(withCard.OffRebounds < baseline.OffRebounds);
    }

    [Fact]
    public void RunAndGun_RaisesPaceAndTurnovers()
    {
        var (baseline, withCard) = Compare(TacticPlan.WholeGame(TacticCardId.RunAndGun));
        _output.WriteLine($"poss {baseline.Possessions:F1} -> {withCard.Possessions:F1}, TOV {baseline.Turnovers:F1} -> {withCard.Turnovers:F1}");

        Assert.True(withCard.Possessions > baseline.Possessions + 2.5, $"{baseline.Possessions:F1} -> {withCard.Possessions:F1}");
        Assert.True(withCard.Turnovers > baseline.Turnovers + 0.3, $"{baseline.Turnovers:F1} -> {withCard.Turnovers:F1}");
    }

    [Fact]
    public void ByHalfPlan_AppliesFirstHalfToQ1Q2_AndSecondHalfToQ3OnwardIncludingOvertime()
    {
        TacticPlan plan = TacticPlan.ByHalf(
            new[] { TacticCardId.RunAndGun },
            new[] { TacticCardId.ThreePointFocus });

        Assert.True(plan.ModifiersFor(1).PaceBp < 0);
        Assert.True(plan.ModifiersFor(2).PaceBp < 0);
        Assert.Equal(0, plan.ModifiersFor(1).ThreeRateBp);
        Assert.Equal(0, plan.ModifiersFor(3).PaceBp);
        Assert.True(plan.ModifiersFor(3).ThreeRateBp > 0);
        Assert.Equal(plan.ModifiersFor(4).ThreeRateBp, plan.ModifiersFor(5).ThreeRateBp); // 연장은 후반 카드
        Assert.True(plan.Contains(2, TacticCardId.RunAndGun));
        Assert.False(plan.Contains(3, TacticCardId.RunAndGun));
    }

    [Fact]
    public void SecondHalfCard_ChangesOnlySecondHalfEvents()
    {
        League league = TestLeagues.Generate(31, teamCount: 4);
        long firstHalfThrees = 0, secondHalfThrees = 0, baseFirst = 0, baseSecond = 0;
        TacticPlan plan = TacticPlan.ByHalf(Array.Empty<TacticCardId>(), new[] { TacticCardId.ThreePointFocus });

        for (int i = 0; i < 300; i++)
        {
            GameResult b = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], (ulong)i));
            GameResult c = GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], (ulong)i, homePlan: plan));
            baseFirst += HomeThrees(b, half: 0);
            baseSecond += HomeThrees(b, half: 1);
            firstHalfThrees += HomeThrees(c, half: 0);
            secondHalfThrees += HomeThrees(c, half: 1);
        }

        Assert.Equal(baseFirst, firstHalfThrees); // 전반은 RNG 흐름까지 똑같다
        Assert.True(secondHalfThrees > baseSecond * 11 / 10, $"2nd half 3PA {baseSecond} -> {secondHalfThrees}");
    }

    private static long HomeThrees(GameResult r, int half) =>
        r.Events.Count(e => e.Type == GameEventType.Shot && e.Team == 0 && e.Shot == ShotKind.Three
                            && TacticPlan.HalfOf(e.Period) == half);

    [Fact]
    public void Plan_RejectsDuplicateOrTooManyCards()
    {
        Assert.Throws<ArgumentException>(() => TacticPlan.WholeGame(TacticCardId.RunAndGun, TacticCardId.RunAndGun));
        Assert.Throws<ArgumentException>(() => TacticPlan.ByHalf(
            Array.Empty<TacticCardId>(), new[] { TacticCardId.ThreePointFocus, TacticCardId.ThreePointFocus }));
        Assert.Throws<ArgumentException>(() => TacticPlan.WholeGame(TacticCardId.RunAndGun, TacticCardId.ZoneDefense)); // 하프당 1장
    }

    [Fact]
    public void Plan_CopiesCallerArrays()
    {
        var cards = new[] { TacticCardId.RunAndGun };
        TacticPlan plan = TacticPlan.WholeGame(cards);
        cards[0] = TacticCardId.ThreePointFocus;

        Assert.Equal(TacticCardId.RunAndGun, plan.CardsFor(1)[0]);
    }

    // 각 카드가 의도한 통계를 움직이는지 (홈팀만 카드 사용, 같은 시드 비교)
    private static (Basketball.Sim.IO.TacticReport.SideStats baseline, Basketball.Sim.IO.TacticReport.SideStats card) Measure(
        TacticPlan home, TacticPlan away)
    {
        League league = TestLeagues.Generate(31);
        var b = Basketball.Sim.IO.TacticReport.Measure(league, 300, 3, TacticPlan.None, TacticPlan.None);
        var c = Basketball.Sim.IO.TacticReport.Measure(league, 300, 3, home, away);
        return (b, c);
    }

    [Fact]
    public void AceIsolation_RaisesTopPlayerShotShare()
    {
        var (b, c) = Measure(TacticPlan.WholeGame(TacticCardId.AceIsolation), TacticPlan.None);
        Assert.True(c.AceShare > b.AceShare + 3, $"{b.AceShare:F1} -> {c.AceShare:F1}");
    }

    [Fact]
    public void ZoneDefense_LowersOpponentRimPct_ButInvitesThrees()
    {
        var (b, c) = Measure(TacticPlan.WholeGame(TacticCardId.ZoneDefense), TacticPlan.None);
        Assert.True(c.OppRimPct < b.OppRimPct - 2, $"{b.OppRimPct:F1} -> {c.OppRimPct:F1}");
        Assert.True(c.OppThreeShare > b.OppThreeShare + 1);
    }

    [Fact]
    public void FullCourtPress_ForcesTurnovers_AtTheCostOfFouls()
    {
        var (b, c) = Measure(TacticPlan.WholeGame(TacticCardId.FullCourtPress), TacticPlan.None);
        Assert.True(c.OppTovPerGame > b.OppTovPerGame + 2, $"{b.OppTovPerGame:F1} -> {c.OppTovPerGame:F1}");
        Assert.True(c.FoulsPerGame > b.FoulsPerGame + 2);
    }

    [Fact]
    public void RotationExpansion_CutsStarterMinutes()
    {
        var (b, c) = Measure(TacticPlan.WholeGame(TacticCardId.RotationExpansion), TacticPlan.None);
        Assert.True(c.StarterMinutes < b.StarterMinutes - 0.5, $"{b.StarterMinutes:F1} -> {c.StarterMinutes:F1}");
    }

    [Fact]
    public void Matchup_RunAndGunBeatsThePress_TurnoversDrop()
    {
        var (_, alone) = Measure(TacticPlan.None, TacticPlan.WholeGame(TacticCardId.FullCourtPress));
        var (_, countered) = Measure(TacticPlan.WholeGame(TacticCardId.RunAndGun), TacticPlan.WholeGame(TacticCardId.FullCourtPress));
        // 홈팀(런 앤 건)의 턴오버: 프레스를 당해도 런 앤 건이면 덜 늘어난다
        Assert.True(countered.TovPerGame < alone.TovPerGame, $"vs press alone {alone.TovPerGame:F1}, with run&gun {countered.TovPerGame:F1}");
    }

    [Fact]
    public void Effective_CombinesSelfOpponentAndMatchup()
    {
        var mine = new[] { TacticCardId.ThreePointFocus };
        var theirs = new[] { TacticCardId.ZoneDefense };
        TacticModifiers m = TacticCatalog.Effective(mine, theirs);

        int expected = TacticCatalog.Get(TacticCardId.ThreePointFocus).Self.ThreeMakeBp
                       + TacticCatalog.Get(TacticCardId.ZoneDefense).Opponent.ThreeMakeBp
                       + TacticCatalog.Matchups.Single(x => x.Holder == TacticCardId.ThreePointFocus && x.Versus == TacticCardId.ZoneDefense).OnHolder.ThreeMakeBp;
        Assert.Equal(expected, m.ThreeMakeBp);
        Assert.Equal(0, TacticCatalog.Effective(theirs, mine).ThreeMakeBp); // 존을 쓴 쪽에는 공격 효과 없음
    }

    [Fact]
    public void Catalog_HasEntryForEveryCard()
    {
        foreach (TacticCardId id in Enum.GetValues<TacticCardId>())
        {
            TacticCard card = TacticCatalog.Get(id);
            Assert.False(string.IsNullOrWhiteSpace(card.Name));
        }
    }
}
