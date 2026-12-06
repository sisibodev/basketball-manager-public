using Basketball.Sim.Core;
using Basketball.Sim.Development;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Development;

public sealed class ProgressionTests
{
    private static Player Make(int age, int rating, int potential, int mental = 50)
    {
        var values = Enumerable.Repeat(rating, RatingIds.Count).ToArray();
        values[(int)RatingId.Mental] = mental;
        return new Player(1, "Test", "Player", age, 200, 100, Position.SF, null, new Ratings(values), potential);
    }

    private static double AvgOvrChange(Player p, int trials = 400)
    {
        var rng = new Rng(7);
        return Enumerable.Range(0, trials).Average(_ => Progression.Develop(p, rng).Ovr - p.Ovr);
    }

    [Fact]
    public void Develop_AddsOneYear_AndKeepsIdentity()
    {
        Player p = Make(24, 60, 66);
        Player next = Progression.Develop(p, new Rng(1));

        Assert.Equal(25, next.Age);
        Assert.Equal(p.Id, next.Id);
        Assert.Equal(p.Name, next.Name);
        Assert.Equal(p.Primary, next.Primary);
    }

    [Fact]
    public void YoungPlayersGrow_VeteransHold_OldPlayersDecline()
    {
        double young = AvgOvrChange(Make(19, 50, 70));
        double prime = AvgOvrChange(Make(26, 65, 65));
        double old = AvgOvrChange(Make(34, 65, 65));

        Assert.True(young > 2.5, $"young {young:F2}");
        Assert.InRange(prime, -1.0, 1.0);
        Assert.True(old < -2.0, $"old {old:F2}");
    }

    [Fact]
    public void Growth_DependsOnPotentialAndMental()
    {
        Assert.True(AvgOvrChange(Make(20, 50, 75)) > AvgOvrChange(Make(20, 50, 52)) + 1);
        Assert.True(AvgOvrChange(Make(20, 50, 75, mental: 90)) > AvgOvrChange(Make(20, 50, 75, mental: 15)));
    }

    [Fact]
    public void Aging_HitsPhysicalRatingsHarderThanShooting()
    {
        var rng = new Rng(3);
        Player p = Make(33, 70, 70);
        double speedDrop = 0, threeDrop = 0;
        for (int i = 0; i < 400; i++)
        {
            Player n = Progression.Develop(p, rng);
            speedDrop += 70 - n.Ratings[RatingId.Speed];
            threeDrop += 70 - n.Ratings[RatingId.Three];
        }
        Assert.True(speedDrop > threeDrop * 2, $"speed {speedDrop / 400:F2} vs three {threeDrop / 400:F2}");
    }

    [Fact]
    public void Potential_BecomesCurrentOvrAfterTwentyFive()
    {
        Player next = Progression.Develop(Make(26, 60, 70), new Rng(1));
        Assert.Equal(next.Ovr, next.Potential);

        Player young = Progression.Develop(Make(19, 50, 72), new Rng(1));
        Assert.True(young.Potential >= young.Ovr);
    }

    [Fact]
    public void SameSeed_SameDevelopment()
    {
        Player p = Make(22, 55, 68);
        Assert.Equal(Progression.Develop(p, new Rng(9)).Ratings.ToArray(), Progression.Develop(p, new Rng(9)).Ratings.ToArray());
    }
}
