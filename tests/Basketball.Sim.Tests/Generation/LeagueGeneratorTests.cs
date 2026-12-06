using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Generation;

public sealed class LeagueGeneratorTests
{
    [Fact]
    public void SameSeed_GeneratesIdenticalLeague()
    {
        League a = TestLeagues.Generate(77);
        League b = TestLeagues.Generate(77);

        Assert.Equal(Fingerprint(a), Fingerprint(b));
    }

    [Fact]
    public void DifferentSeeds_GenerateDifferentLeagues()
    {
        Assert.NotEqual(Fingerprint(TestLeagues.Generate(1)), Fingerprint(TestLeagues.Generate(2)));
    }

    [Fact]
    public void TeamCount_PicksEvenlyFromBothConferences()
    {
        League league = TestLeagues.Generate(5, teamCount: 8);

        Assert.Equal(8, league.Teams.Count);
        Assert.Equal(4, league.Teams.Count(t => t.Identity.Conference == Conference.East));
        Assert.Equal(TestLeagues.Fictional.Teams[0].Abbr, league.Teams[0].Identity.Abbr);
        Assert.Equal(Enumerable.Range(0, 8), league.Teams.Select(t => t.Id));
    }

    [Fact]
    public void TeamCount_RejectsMoreTeamsThanPack()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestLeagues.Generate(5, teamCount: 31));
    }

    [Fact]
    public void EveryTeam_HasFullRosterCoveringAllPositions()
    {
        League league = TestLeagues.Generate(9);

        foreach (Team team in league.Teams)
        {
            Assert.Equal(LeagueGenerator.RosterSize, team.Roster.Count);
            foreach (Position pos in Positions.All)
            {
                Assert.True(team.Roster.Count(p => p.Primary == pos) >= 2, $"{team.Identity.Abbr} lacks two {pos}s");
            }
        }
    }

    [Fact]
    public void PlayerIds_AreUniqueAcrossLeague()
    {
        League league = TestLeagues.Generate(9);
        var ids = league.Teams.SelectMany(t => t.Roster).Select(p => p.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Ratings_AreInRange_AndPositionsHaveDistinctProfiles()
    {
        League league = TestLeagues.Generate(13);
        var players = league.Teams.SelectMany(t => t.Roster).ToList();

        foreach (Player p in players)
        {
            foreach (RatingId id in Enum.GetValues<RatingId>())
            {
                Assert.InRange(p.Ratings[id], RatingIds.Min, RatingIds.Max);
            }
            Assert.InRange(p.Age, 19, 42);
            Assert.True(p.Potential >= p.Ovr);
        }

        double AvgOf(Position pos, RatingId id) =>
            players.Where(p => p.Primary == pos).Average(p => p.Ratings[id]);

        Assert.True(AvgOf(Position.C, RatingId.Block) > AvgOf(Position.PG, RatingId.Block) + 15);
        Assert.True(AvgOf(Position.PG, RatingId.Pass) > AvgOf(Position.C, RatingId.Pass) + 15);
        Assert.True(players.Where(p => p.Primary == Position.C).Average(p => p.HeightCm)
                    > players.Where(p => p.Primary == Position.PG).Average(p => p.HeightCm) + 15);
    }

    [Fact]
    public void Starters_AreStrongerThanDeepBench()
    {
        League league = TestLeagues.Generate(21);

        double topFive = league.Teams.Average(t => t.Roster.OrderByDescending(p => p.Ovr).Take(5).Average(p => p.Ovr));
        double lastFive = league.Teams.Average(t => t.Roster.OrderBy(p => p.Ovr).Take(5).Average(p => p.Ovr));

        Assert.True(topFive > lastFive + 8, $"top5 {topFive:F1} vs bottom5 {lastFive:F1}");
    }

    [Fact]
    public void FeaturedPlayers_AreOnTheirTeam_WithTierReflectedInOvr()
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), 3);

        foreach (FeaturedPlayer fp in TestLeagues.Parody.FeaturedPlayers)
        {
            Team team = league.Find(fp.TeamAbbr);
            Player p = Assert.Single(team.Roster, x => x.Name == fp.Name);
            Assert.Equal(fp.Primary, p.Primary);
            Assert.Equal(fp.Secondary, p.Secondary);
            if (fp.Age.HasValue) Assert.Equal(fp.Age.Value, p.Age);
        }

        var all = league.Teams.SelectMany(t => t.Roster).ToList();
        var superstars = TestLeagues.Parody.FeaturedPlayers.Where(f => f.Tier == PlayerTier.Superstar)
            .Select(f => all.Single(p => p.Name == f.Name).Ovr).ToList();
        Assert.NotEmpty(superstars);
        Assert.True(superstars.Average() > all.Average(p => p.Ovr) + 10);
    }

    [Fact]
    public void Strengths_RaiseTheirRating()
    {
        var withStrength = PlayerFactory.Create(new Rng(1), 1, "A", "B", Position.SG, null,
            PlayerTier.Role, null, null, new[] { RatingId.Three }, Array.Empty<RatingId>());
        var plain = PlayerFactory.Create(new Rng(1), 1, "A", "B", Position.SG, null,
            PlayerTier.Role, null, null, Array.Empty<RatingId>(), Array.Empty<RatingId>());

        Assert.True(withStrength.Ratings[RatingId.Three] > plain.Ratings[RatingId.Three]);
    }

    private static string Fingerprint(League league) =>
        string.Join("|", league.Teams.SelectMany(t => t.Roster)
            .Select(p => $"{p.Id}:{p.Name}:{p.Age}:{p.HeightCm}:{string.Join(",", p.Ratings.ToArray())}"));
}
