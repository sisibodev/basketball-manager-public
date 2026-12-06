using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;

namespace Basketball.Sim.Tests.PlayerMode;

// 선수 만들기 포지션별 추천 분배
public sealed class RecommendedBuildsTests
{
    private static readonly Position[] All = { Position.PG, Position.SG, Position.SF, Position.PF, Position.C };

    public static TheoryData<Position> Positions => new() { Position.PG, Position.SG, Position.SF, Position.PF, Position.C };

    [Theory]
    [MemberData(nameof(Positions))]
    public void For_UsesAllStartPoints_WithinPerRatingLimit_AndAllowedHeight(Position position)
    {
        RecommendedBuilds.Build build = RecommendedBuilds.For(position);

        Assert.Equal(position, build.Position);
        Assert.Equal(RatingIds.Count, build.Points.Count);
        Assert.Equal(PlayerCareer.StartPoints, build.Points.Sum());
        Assert.All(build.Points, p => Assert.InRange(p, 0, PlayerCareer.MaxPointsPerRating));
        Assert.InRange(build.HeightCm, PlayerCareer.MinHeightCm, PlayerCareer.MaxHeightCm);
    }

    [Theory]
    [MemberData(nameof(Positions))]
    public void For_MakesAPlayerWhoseOvrIsBestAtTheirOwnPosition(Position position)
    {
        RecommendedBuilds.Build build = RecommendedBuilds.For(position);
        Player p = PlayerCareer.Preview(new MyPlayerSpec("", "추천", position, build.Points.ToArray(), build.HeightCm), 7);

        int own = Ovr.At(p.Ratings, position);
        foreach (Position other in All)
        {
            if (other != position) Assert.True(own >= Ovr.At(p.Ratings, other), $"{position} {own} < {other} {Ovr.At(p.Ratings, other)}");
        }
    }
}
