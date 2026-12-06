using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;

namespace Basketball.Sim.Tests.PlayerMode;

// 오프시즌 유료 훈련: 기본 캠프 = 지금 3칸 10경기, 집중 영역 일반 10 · 고급 18 · 최고급 28경기 (경험치 = 경기당 훈련 경험치 × 경기 수).
// 값은 방금 끝난 시즌 연봉 비례 + 바닥값: 기본 max($0.5M, 1%) · 일반 max($0.5M, 2%) · 고급 max($1.5M, 5%) · 최고급 max($4M, 8%)
public sealed class OffseasonCampTests
{
    private static readonly TrainingDrill[] Drills = { TrainingDrill.ThreeShot, TrainingDrill.PassDrill, TrainingDrill.PhysicalTotal };

    private static Player Make(int age, int rating = 60)
    {
        var values = Enumerable.Repeat(rating, RatingIds.Count).ToArray();
        return new Player(1, "Test", "Player", age, 200, 100, Position.SG, null, new Ratings(values), 80);
    }

    [Fact]
    public void BaseCamp_IsTenGamesOfTheCurrentDrills()
    {
        Player p = Make(22);
        int[] exp = OffseasonCamp.Exp(p, Drills, OffseasonCampPlan.BaseOnly, 100);

        for (int i = 0; i < RatingIds.Count; i++)
        {
            int perGame = GameGrowth.DrillExpPerGame(p, Drills, (RatingId)i, 100);
            Assert.Equal(perGame * OffseasonCamp.BaseGames, exp[i]);
        }
        Assert.True(exp[(int)RatingId.Three] > 0);
        Assert.Equal(0, exp[(int)RatingId.Block]);
    }

    [Theory]
    [InlineData(CampTier.Basic, 10)]
    [InlineData(CampTier.Advanced, 18)]
    [InlineData(CampTier.Premium, 28)]
    public void FocusArea_AddsGamesOfThatLinesTotalDrillInAllThreeSlots(CampTier tier, int games)
    {
        Player p = Make(22);
        var plan = new OffseasonCampPlan(new[] { new CampFocus(TrainingLine.InteriorDefense, tier) });
        int[] withFocus = OffseasonCamp.Exp(p, Drills, plan, 100);
        int[] baseOnly = OffseasonCamp.Exp(p, Drills, OffseasonCampPlan.BaseOnly, 100);
        TrainingDrill[] set = { TrainingDrill.InteriorDefenseTotal, TrainingDrill.InteriorDefenseTotal, TrainingDrill.InteriorDefenseTotal };

        Assert.Equal(games, OffseasonCamp.Games(tier));
        foreach (RatingId id in new[] { RatingId.InsideD, RatingId.Block, RatingId.Strength })
        {
            int perGame = GameGrowth.DrillExpPerGame(p, set, id, 100);
            Assert.Equal(baseOnly[(int)id] + perGame * games, withFocus[(int)id]);
        }
        // 3칸 × 종합 4 = 능력치마다 경기당 12 (나이 22세 ×0.9)
        Assert.Equal(12 * GameGrowth.ExpUnit * 90 / 100 * games, withFocus[(int)RatingId.Block]);
    }

    [Fact]
    public void Exp_FollowsAgeMultiplierAndGrowthScale()
    {
        var plan = new OffseasonCampPlan(new[] { new CampFocus(TrainingLine.ThreePoint, CampTier.Premium) });
        int young = OffseasonCamp.Exp(Make(20), Drills, plan, 100)[(int)RatingId.Three];
        int old = OffseasonCamp.Exp(Make(31), Drills, plan, 100)[(int)RatingId.Three];
        int doubled = OffseasonCamp.Exp(Make(20), Drills, plan, 200)[(int)RatingId.Three];

        Assert.Equal(young * GameGrowth.AgePct(31) / GameGrowth.AgePct(20), old);
        Assert.Equal(young * 2, doubled);
    }

    [Fact]
    public void Prices_AndGames_AddUp()
    {
        var plan = new OffseasonCampPlan(new[]
        {
            new CampFocus(TrainingLine.ThreePoint, CampTier.Basic),
            new CampFocus(TrainingLine.Physical, CampTier.Advanced),
            new CampFocus(TrainingLine.Mental, CampTier.Premium),
        });
        // 신인 연봉($5M): 모두 바닥값
        Assert.Equal(500_000 + 500_000 + 1_500_000 + 4_000_000, plan.Price(5_000_000));
        Assert.Equal(10 + 10 + 18 + 28, plan.Games);
        Assert.Equal(500_000, OffseasonCampPlan.BaseOnly.Price(5_000_000));
        Assert.Equal(10, OffseasonCampPlan.BaseOnly.Games);
        // 연봉 $50M: 1% + 2% + 5% + 8%
        Assert.Equal(500_000 + 1_000_000 + 2_500_000 + 4_000_000, plan.Price(50_000_000));
    }

    [Theory]
    [InlineData(0L, 500_000L, 500_000L, 1_500_000L, 4_000_000L)]             // 연봉 없음: 바닥값
    [InlineData(20_000_000L, 500_000L, 500_000L, 1_500_000L, 4_000_000L)]    // 1% $0.2M · 2% $0.4M · 5% $1M · 8% $1.6M < 바닥값
    [InlineData(40_000_000L, 500_000L, 800_000L, 2_000_000L, 4_000_000L)]    // 2%·5%가 바닥값을 넘는다, 8% = $3.2M은 아직 바닥값
    [InlineData(60_000_000L, 600_000L, 1_200_000L, 3_000_000L, 4_800_000L)]  // 모두 연봉 비례
    public void Prices_ScaleWithSalary_AndRespectTheFloors(long salary, long basePrice, long basic, long advanced, long premium)
    {
        Assert.Equal(basePrice, OffseasonCamp.BasePriceFor(salary));
        Assert.Equal(basic, OffseasonCamp.Price(CampTier.Basic, salary));
        Assert.Equal(advanced, OffseasonCamp.Price(CampTier.Advanced, salary));
        Assert.Equal(premium, OffseasonCamp.Price(CampTier.Premium, salary));
    }

    [Fact]
    public void SalaryPrice_RoundsToTenThousand_AndRejectsNegativePct()
    {
        Assert.Equal(120_000, SalaryPrice.Of(12_345_678, 1, 0));   // 123,456 → $0.12M
        Assert.Equal(130_000, SalaryPrice.Of(12_500_000, 1, 0));   // 125,000 → $0.13M (반올림)
        Assert.Equal(500_000, SalaryPrice.Of(-1, 8, 500_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => SalaryPrice.Of(1_000_000, -1, 0));
    }

    [Fact]
    public void Plan_RejectsTheSameLineTwice_AndMoreThanThreeAreas()
    {
        Assert.Throws<ArgumentException>(() => new OffseasonCampPlan(new[]
        {
            new CampFocus(TrainingLine.ThreePoint, CampTier.Basic), new CampFocus(TrainingLine.ThreePoint, CampTier.Premium),
        }));
        Assert.Throws<ArgumentException>(() => new OffseasonCampPlan(new[]
        {
            new CampFocus(TrainingLine.ThreePoint, CampTier.Basic), new CampFocus(TrainingLine.Physical, CampTier.Basic),
            new CampFocus(TrainingLine.Mental, CampTier.Basic), new CampFocus(TrainingLine.Rebounding, CampTier.Basic),
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OffseasonCampPlan(new[] { new CampFocus((TrainingLine)99, CampTier.Basic) }));
    }

    [Fact]
    public void EveryLine_HasATotalDrill()
    {
        foreach (TrainingLine line in TrainingDrills.Lines)
        {
            DrillInfo d = TrainingDrills.Get(OffseasonCamp.TotalDrill(line));
            Assert.Equal(line, d.Line);
            Assert.Equal(DrillKind.Total, d.Kind);
        }
    }

    [Fact]
    public void Apply_RaisesRatingsAndKeepsTheRestOfTheGauge()
    {
        League league = TestLeagues.Generate(5);
        Player me = league.Teams[0].Roster.First(p => p.Ratings[RatingId.Three] < 90);
        int three = me.Ratings[RatingId.Three];
        var exp = new int[RatingIds.Count];
        exp[(int)RatingId.Three] = GameGrowth.ExpCost(three) * GameGrowth.ExpUnit + 50;

        int[] carry = OffseasonCamp.Apply(league, me.Id, new int[RatingIds.Count], exp, out IReadOnlyList<RatingGain> gains);

        Assert.Equal(three + 1, league.FindPlayer(me.Id)!.Ratings[RatingId.Three]);
        Assert.Equal(50, carry[(int)RatingId.Three]);
        Assert.Contains(gains, g => g.Id == RatingId.Three && g.Points == 1);
    }
}
