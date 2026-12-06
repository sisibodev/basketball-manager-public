using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Offseasons;

// 규칙 판 17: 계약 중인 노장도 은퇴하고, 환생 확률은 지난 환생 뒤 오프시즌마다 3%씩 쌓인다
public sealed class VeteranCareTests
{
    private readonly ITestOutputHelper _output;

    public VeteranCareTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // ── 노장 은퇴 ──

    [Theory]
    [InlineData(34, 0)]
    [InlineData(35, 2500)]
    [InlineData(36, 4000)]
    [InlineData(37, 6000)]
    [InlineData(38, 8000)]
    [InlineData(39, 10000)]
    [InlineData(43, 10000)]
    public void VeteranRetireChance_ByAgeAfterAging(int age, int expectedBp)
    {
        Assert.Equal(expectedBp, Offseason.VeteranRetireChanceBp(age));
    }

    // 계약이 남은 상위 선수 8명을 38세로 만든 뒤 짧은 시즌을 치른다 (오프시즌에 39세 → 규칙 판 17이면 반드시 은퇴)
    private static (Season season, List<int> aged) SeasonWithOldStars(int rules, ulong seed = 4242)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var aged = league.Teams.SelectMany(t => t.Roster)
            .Where(p => league.Contracts.Of(p.Id)!.YearsRemaining > 1)
            .OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(8).Select(p => p.Id).ToList();
        foreach (int id in aged)
        {
            Player p = league.FindPlayer(id)!;
            league.TeamOf(id)!.Replace(p.Developed(38, p.Ratings, p.Potential));
        }
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateToEnd();
        return (s, aged);
    }

    [Fact]
    public void Rules17_ContractedVeteransRetire_AndRostersStayValid()
    {
        var (season, aged) = SeasonWithOldStars(SeasonRules.VeteranCare);
        League league = season.League;
        var names = aged.Select(id => league.FindPlayer(id)!.Name).ToList();

        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 9);
        off.RunToEnd();

        OffseasonHelpers.AssertLeagueIsValid(league);
        foreach (int id in aged)
        {
            Assert.Null(league.FindPlayer(id));        // 로스터에도 FA 풀에도 없다
            Assert.Null(league.Contracts.Of(id));
            Assert.False(league.Careers.ContainsKey(id));   // HallOfFame.Retire를 거쳤다
        }
        Assert.All(names, n => Assert.DoesNotContain(off.News, line => line.Contains("waived " + n)));
        Assert.Equal(aged.Count, off.News.Count(n => n.Contains("(age 39) retired")));
        _output.WriteLine($"hall of fame after one rules-17 offseason: {league.HallOfFame.Count} ({string.Join(", ", league.HallOfFame.Select(e => $"{e.LastName} peak {e.PeakOvr}"))})");
    }

    [Fact]
    public void Rules17_RetirementLeavesNoDeadMoney()
    {
        var (season, aged) = SeasonWithOldStars(SeasonRules.VeteranCare);
        League league = season.League;
        var before = league.Teams.ToDictionary(t => t.Id, t => league.Contracts.DeadMoneyOf(t.Id).Count);
        var left = aged.ToDictionary(id => id, id => league.Contracts.Of(id)!.TotalRemaining);

        Offseason off = Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 9);
        off.RunToEnd();

        // 은퇴한 계약(남은 총액이 같은 것)이 어느 팀 데드 머니에도 없다
        var deadTotals = league.Teams.SelectMany(t => league.Contracts.DeadMoneyOf(t.Id)).Select(c => c.TotalRemaining).ToList();
        int waives = off.News.Count(n => n.Contains(" waived "));
        _output.WriteLine($"dead money contracts before {before.Values.Sum()}, after {deadTotals.Count}, waives this offseason {waives}");
        Assert.True(deadTotals.Count <= before.Values.Sum() + waives);
    }

    [Fact]
    public void OldRules_ContractedVeteransKeepPlaying()
    {
        var (season, aged) = SeasonWithOldStars(SeasonRules.CatchFirst);
        League league = season.League;

        Offseason.Begin(season, TestLeagues.Fictional, humanTeamId: -1, seed: 9).RunToEnd();

        OffseasonHelpers.AssertLeagueIsValid(league);
        Assert.Contains(aged, id => league.TeamOf(id) != null && league.FindPlayer(id)!.Age == 39);
        Assert.Equal(0, league.SeasonsSinceRebirth);   // 옛 규칙은 환생 카운터를 쓰지 않는다
    }

    // ── 환생 확률 ──

    [Theory]
    [InlineData(1, 300)]
    [InlineData(2, 600)]
    [InlineData(5, 1500)]
    [InlineData(33, 9900)]
    [InlineData(34, 10000)]
    [InlineData(80, 10000)]
    public void PityChance_Is3PercentPerOffseason_CappedAt100(int offseasons, int expectedBp)
    {
        Assert.Equal(expectedBp, HallOfFame.PityChanceBp(offseasons));
    }

    private static League LeagueWithLegends(int legends)
    {
        League league = TestLeagues.Generate(77, teamCount: 2);
        foreach (Player p in league.Teams.SelectMany(t => t.Roster).Take(legends))
        {
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = p.Id, FirstName = p.FirstName, LastName = p.LastName, Primary = p.Primary, Secondary = p.Secondary,
                HeightCm = p.HeightCm, PeakOvr = 95, Strengths = new[] { RatingId.Speed, RatingId.Jump, RatingId.Strength },
            });
        }
        return league;
    }

    private static List<Player> Prospects(League league) => league.Teams[1].Roster.Take(3).ToList();

    [Fact]
    public void PityCounter_CountsEveryOffseason_EvenWithoutCandidates_AndResetsOnRebirth()
    {
        League empty = LeagueWithLegends(0);
        for (int i = 0; i < 5; i++) Assert.Null(HallOfFame.TryRebirth(empty, Prospects(empty), Rng.Derive(1, (ulong)i), pity: true));
        Assert.Equal(5, empty.SeasonsSinceRebirth);

        League league = LeagueWithLegends(3);
        league.SeasonsSinceRebirth = 40;   // 다음 오프시즌은 100%
        Assert.NotNull(HallOfFame.TryRebirth(league, Prospects(league), Rng.Derive(1, 99), pity: true));
        Assert.Equal(0, league.SeasonsSinceRebirth);
    }

    [Fact]
    public void OldRules_RebirthStays15Percent_AndIgnoresTheCounter()
    {
        int reborn = Enumerable.Range(0, 400).Count(i =>
        {
            League l = LeagueWithLegends(3);
            l.SeasonsSinceRebirth = 40;
            bool hit = HallOfFame.TryRebirth(l, Prospects(l), Rng.Derive(5, (ulong)i)) != null;
            Assert.Equal(40, l.SeasonsSinceRebirth);
            return hit;
        });
        Assert.InRange(reborn, 35, 90);   // 15% (400번 중 약 60번)
    }

    // 후보가 늘 있는 17번의 오프시즌: 평균 2~3번 환생한다
    [Fact]
    public void PityRebirths_AverageTwoToThreePer17Offseasons()
    {
        const int careers = 2000;
        const int offseasons = 17;
        var pity = new int[offseasons + 1];
        var flat = new int[offseasons + 1];
        for (int c = 0; c < careers; c++)
        {
            pity[Rebirths(c, offseasons, usePity: true)]++;
            flat[Rebirths(c, offseasons, usePity: false)]++;
        }
        double average = pity.Select((n, k) => (double)n * k).Sum() / careers;
        double flatAverage = flat.Select((n, k) => (double)n * k).Sum() / careers;
        _output.WriteLine($"rules 17 (3% x offseasons): average {average:0.00}; {Distribution(pity, careers)}");
        _output.WriteLine($"old rules (15% flat): average {flatAverage:0.00}; {Distribution(flat, careers)}");

        Assert.InRange(average, 2.0, 3.0);
    }

    private static string Distribution(int[] counts, int careers) =>
        string.Join(", ", counts.Select((n, k) => (n, k)).Where(x => x.n > 0).Select(x => $"{x.k}: {100.0 * x.n / careers:0.0}%"));

    private static int Rebirths(int career, int offseasons, bool usePity)
    {
        League league = LeagueWithLegends(20);
        List<Player> prospects = Prospects(league);
        int count = 0;
        for (int o = 0; o < offseasons; o++)
        {
            if (HallOfFame.TryRebirth(league, prospects, Rng.Derive((ulong)career, (ulong)o), usePity) != null) count++;
        }
        return count;
    }

    [Fact]
    public void Rules17_Offseason_AdvancesThePityCounter()
    {
        var options = new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.VeteranCare);
        Season s = Season.Create(TestLeagues.GenerateWithContracts(31), options, 31);
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 3);
        off.RunToEnd();

        Assert.Equal(off.RebornRookie == null ? 1 : 0, s.League.SeasonsSinceRebirth);
    }

    [Fact]
    public void PityCounter_SurvivesASave_AndOldSavesLoadAsZero()
    {
        League league = LeagueWithLegends(1);
        league.SeasonsSinceRebirth = 6;

        LeagueSave saved = LeagueSnapshot.Capture(league);
        Assert.Equal(6, LeagueSnapshot.Restore(saved, null).SeasonsSinceRebirth);
        Assert.Equal(0, new LeagueSave().SeasonsSinceRebirth);   // 필드가 없는 옛 파일 = 기본값 0
    }
}
