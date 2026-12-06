using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Game;

public sealed class ConditionTests
{
    private static readonly League League = TestLeagues.Generate(404, teamCount: 8);

    private static Dictionary<int, int> TeamAt(Team team, int conditionBp) =>
        team.Roster.ToDictionary(p => p.Id, _ => conditionBp);

    [Fact]
    public void LowCondition_LowersPhysicalRatingsMoreThanSkill()
    {
        var ratings = new Ratings(Enumerable.Repeat(80, RatingIds.Count).ToArray());

        int[] tired = Condition.EffectiveRatings(ratings, 8500);

        Assert.True(tired[(int)RatingId.Speed] < tired[(int)RatingId.Three]);
        Assert.True(tired[(int)RatingId.Three] < 80);
        Assert.Equal(ratings.ToArray(), Condition.EffectiveRatings(ratings, Condition.Full));
    }

    [Fact]
    public void Condition_IsClampedToValidRange()
    {
        Assert.Equal(Condition.Min, Condition.Clamp(0));
        Assert.Equal(Condition.Full, Condition.Clamp(20_000));
    }

    [Fact]
    public void FullConditionDictionary_MatchesNoDictionary()
    {
        Team home = League.Teams[0];
        Team away = League.Teams[1];
        var all = TeamAt(home, Condition.Full).Concat(TeamAt(away, Condition.Full)).ToDictionary(kv => kv.Key, kv => kv.Value);

        GameResult plain = GameSimulator.Simulate(new GameSetup(home, away, 12));
        GameResult explicitFull = GameSimulator.Simulate(new GameSetup(home, away, 12, conditions: all));

        Assert.Equal(plain.Hash, explicitFull.Hash);
    }

    [Fact]
    public void TiredTeam_ShootsWorseAndWinsLess()
    {
        Team home = League.Teams[2];
        Team away = League.Teams[3];
        var tired = TeamAt(home, 6500);
        int freshWins = 0, wornWins = 0;
        long freshFgm = 0, freshFga = 0, wornFgm = 0, wornFga = 0;

        for (int i = 0; i < 400; i++)
        {
            GameResult f = GameSimulator.Simulate(new GameSetup(home, away, (ulong)i));
            GameResult w = GameSimulator.Simulate(new GameSetup(home, away, (ulong)i, conditions: tired));
            if (f.HomeWon) freshWins++;
            if (w.HomeWon) wornWins++;
            freshFgm += f.Home.Fgm;
            freshFga += f.Home.Fga;
            wornFgm += w.Home.Fgm;
            wornFga += w.Home.Fga;
        }

        // 지친 팀 자신의 야투율만 본다 (상대 야투율은 지친 수비 때문에 오히려 오른다)
        double freshPct = 100.0 * freshFgm / freshFga;
        double wornPct = 100.0 * wornFgm / wornFga;
        Assert.True(wornWins < freshWins - 40, $"home wins fresh {freshWins} vs tired {wornWins}");
        Assert.True(wornPct < freshPct - 0.5, $"home FG% fresh {freshPct:F1} vs tired {wornPct:F1}");
    }
}
