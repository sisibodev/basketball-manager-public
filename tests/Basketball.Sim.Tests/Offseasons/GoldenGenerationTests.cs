using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Offseasons;

// 규칙 판 26: 환생 확률은 오프시즌마다 15% + 환생 없이 지난 해마다 3% (환생하면 15%부터 다시),
// 한 번에 2~5명 (2명 40%, 3명 30%, 4명 20%, 5명 10%. 후보·신인 명단이 모자라면 있는 만큼)
public sealed class GoldenGenerationTests
{
    private readonly ITestOutputHelper _output;

    public GoldenGenerationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Rules26_IsInNewPlayerModeSeasons()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.GoldenGenerations);
        Assert.True(SeasonRules.Latest >= SeasonRules.GoldenGenerations);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.GoldenGenerations).UsesGoldenGenerations);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.CoachChanges).UsesGoldenGenerations);
    }

    [Theory]
    [InlineData(1, 1500)]
    [InlineData(2, 1800)]
    [InlineData(10, 4200)]
    [InlineData(29, 9900)]
    [InlineData(30, 10000)]
    [InlineData(60, 10000)]
    public void Chance_Is15PercentPlus3PerYearWithout(int offseasons, int expectedBp)
    {
        Assert.Equal(expectedBp, HallOfFame.GoldenChanceBp(offseasons));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(39, 2)]
    [InlineData(40, 3)]
    [InlineData(69, 3)]
    [InlineData(70, 4)]
    [InlineData(89, 4)]
    [InlineData(90, 5)]
    [InlineData(99, 5)]
    public void Count_IsTwoToFive_40_30_20_10(int roll, int expected)
    {
        Assert.Equal(expected, HallOfFame.GoldenCount(roll));
    }

    private static League LeagueWithLegends(int legends)
    {
        League league = TestLeagues.Generate(77, teamCount: 2);
        int i = 0;
        foreach (Player p in league.Teams.SelectMany(t => t.Roster).ToList())
        {
            if (i >= legends) break;
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = 100000 + i, FirstName = "Legend" + i, LastName = p.LastName, Primary = p.Primary, Secondary = p.Secondary,
                HeightCm = p.HeightCm, PeakOvr = 95, Strengths = new[] { RatingId.Speed, RatingId.Jump, RatingId.Strength },
            });
            i++;
        }
        while (i < legends)
        {
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = 100000 + i, FirstName = "Legend" + i, LastName = "Old", Primary = Position.SF, HeightCm = 200, PeakOvr = 95,
                Strengths = new[] { RatingId.Speed, RatingId.Jump, RatingId.Strength },
            });
            i++;
        }
        return league;
    }

    private static List<Player> Prospects(League league, int n = 8) => league.Teams[1].Roster.Take(n).ToList();

    [Fact]
    public void AGoldenGeneration_BringsBackTwoToFiveLegendsAtOnce_AndResetsTheCounter()
    {
        League league = LeagueWithLegends(10);
        league.SeasonsSinceRebirth = 40;   // 다음 오프시즌은 100%
        List<Player> prospects = Prospects(league);

        List<Player> reborn = HallOfFame.TryGoldenGeneration(league, prospects, new Rng(3));

        Assert.InRange(reborn.Count, 2, 5);
        Assert.Equal(8, prospects.Count);                                  // 명단 수는 그대로 (끝의 신인이 빠진다)
        Assert.Equal(reborn.Select(p => p.Id).OrderBy(x => x), prospects.Take(reborn.Count).Select(p => p.Id).OrderBy(x => x));   // 명단 맨 앞
        Assert.Equal(reborn.Count, reborn.Select(p => p.Name).Distinct().Count());
        Assert.All(reborn, p => Assert.True(p.Reborn));
        Assert.Equal(reborn.Count, league.HallOfFame.Count(e => e.Reborn));
        Assert.Equal(0, league.SeasonsSinceRebirth);
    }

    [Fact]
    public void AGoldenGeneration_IsCappedByTheCandidates()
    {
        League league = LeagueWithLegends(1);
        league.SeasonsSinceRebirth = 40;
        List<Player> reborn = HallOfFame.TryGoldenGeneration(league, Prospects(league), new Rng(4));

        Assert.Single(reborn);
    }

    [Fact]
    public void NoRebirthYear_RaisesTheChanceForNextYear()
    {
        League league = LeagueWithLegends(10);
        int misses = 0;
        for (int i = 0; i < 200 && misses < 3; i++)
        {
            int before = league.SeasonsSinceRebirth;
            List<Player> reborn = HallOfFame.TryGoldenGeneration(league, Prospects(league), Rng.Derive(9, (ulong)i));
            if (reborn.Count == 0)
            {
                Assert.Equal(before + 1, league.SeasonsSinceRebirth);
                misses++;
            }
            else
            {
                Assert.Equal(0, league.SeasonsSinceRebirth);
            }
        }
        Assert.True(misses > 0);
    }

    // 20시즌 커리어 2000번: 평균 약 4.4번, 한 번 환생에 평균 3명
    [Fact]
    public void TwentySeasons_AverageAboutFourGoldenGenerations()
    {
        const int careers = 2000;
        int events = 0, players = 0, sixOrMore = 0, none = 0;
        for (int c = 0; c < careers; c++)
        {
            League league = LeagueWithLegends(120);
            int mine = 0;
            for (int season = 0; season < 20; season++)
            {
                List<Player> reborn = HallOfFame.TryGoldenGeneration(league, Prospects(league), Rng.Derive((ulong)c, (ulong)season));
                if (reborn.Count == 0) continue;
                mine++;
                players += reborn.Count;
            }
            events += mine;
            if (mine >= 6) sixOrMore++;
            if (mine == 0) none++;
        }
        double avg = (double)events / careers, perEvent = (double)players / events;
        _output.WriteLine($"golden generations per 20 seasons {avg:0.00} (6+: {100.0 * sixOrMore / careers:0.0}%, none: {100.0 * none / careers:0.0}%), players per generation {perEvent:0.00}");
        Assert.InRange(avg, 4.0, 4.8);
        Assert.InRange(perEvent, 2.8, 3.2);
        Assert.Equal(0, none);
    }

    [Fact]
    public void Rules26_Offseason_ReportsEveryRebornRookie()
    {
        League league = TestLeagues.GenerateWithContracts(71);
        for (int i = 0; i < 12; i++)
        {
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = 100000 + i, FirstName = "Legend" + i, LastName = "Old", Primary = (Position)(i % 5), HeightCm = 200, PeakOvr = 95,
                Strengths = new[] { RatingId.Three, RatingId.Pass, RatingId.Speed },
            });
        }
        league.SeasonsSinceRebirth = 40;
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.GoldenGenerations), 71);
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 71);
        off.RunToEnd();

        Assert.InRange(off.RebornRookies.Count, 2, 5);
        Assert.Equal(off.RebornRookies[0].Id, off.RebornRookie!.Id);
        Assert.All(off.RebornRookies, r => Assert.Contains(off.DraftResults, d => d.PlayerId == r.Id && d.Reborn));
        OffseasonHelpers.AssertLeagueIsValid(league);
    }
}
