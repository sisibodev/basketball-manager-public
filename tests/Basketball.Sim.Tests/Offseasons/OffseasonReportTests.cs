using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Offseasons;

// 오프시즌 결과 기록: 드래프트 지명과 은퇴 선수 (화면용, 시뮬레이션 결과는 바꾸지 않는다)
public sealed class OffseasonReportTests
{
    private static Season CompletedSeason(int rules, ulong seed, Action<League>? setup = null)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        setup?.Invoke(league);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 4, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateToEnd();
        return s;
    }

    private static Offseason Run(Season s, ulong seed)
    {
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
        off.RunToEnd();
        return off;
    }

    [Fact]
    public void DraftResults_FollowThePickOrder_AndShowTheRookiesAfterAging()
    {
        Offseason off = Run(CompletedSeason(SeasonRules.VeteranCare, 31), 7);
        League league = off.League;

        var made = off.Draft!.Picks.Where(p => p.PlayerId != null).ToList();
        Assert.Equal(made.Count, off.DraftResults.Count);
        for (int i = 0; i < made.Count; i++)
        {
            DraftResult r = off.DraftResults[i];
            Assert.Equal(made[i].Number, r.Pick);
            Assert.Equal(made[i].Round, r.Round);
            Assert.Equal(made[i].TeamId, r.TeamId);
            Assert.Equal(made[i].PlayerId, r.PlayerId);
            Assert.Equal(3, r.Strengths.Length);
            Assert.False(string.IsNullOrEmpty(r.Name));
            if (league.FindPlayer(r.PlayerId) is Player now)
            {
                Assert.Equal(now.DisplayOvr, r.Ovr);
                Assert.Equal(now.DisplayPotential, r.Potential);
                Assert.Equal(now.Age, r.Age);
                Assert.Equal(now.HeightCm, r.HeightCm);
            }
        }
        Assert.All(off.DraftResults, r => Assert.False(r.Reborn));
    }

    [Fact]
    public void Retirements_ListEveryRetiree_WithHallOfFameFlagAndShownPeak()
    {
        Season s = CompletedSeason(SeasonRules.VeteranCare, 32, league =>
        {
            // 계약이 남은 상위 선수 4명을 38세로: 오프시즌에 39세가 되어 반드시 은퇴한다
            foreach (Player p in league.Teams.SelectMany(t => t.Roster).Where(p => league.Contracts.Of(p.Id)!.YearsRemaining > 1)
                         .OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(4).ToList())
            {
                league.TeamOf(p.Id)!.Replace(p.Developed(38, p.Ratings, p.Potential));
            }
        });
        League league = s.League;
        var before = league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).ToDictionary(p => p.Id);
        var stars = before.Values.Where(p => p.Age == 38).Select(p => p.Id).ToList();

        Offseason off = Run(s, 9);

        Assert.NotEmpty(off.Retirements);
        Assert.Equal(off.Retirements.Count, off.Retirements.Select(r => r.PlayerId).Distinct().Count());
        Assert.All(stars, id => Assert.Contains(off.Retirements, r => r.PlayerId == id));
        foreach (RetiredPlayer r in off.Retirements)
        {
            Assert.Null(league.FindPlayer(r.PlayerId));
            Assert.Equal(before[r.PlayerId].Name, r.Name);
            Assert.Equal(league.HallOfFame.Any(e => e.PlayerId == r.PlayerId), r.HallOfFame);
            if (r.Mvps > 0) Assert.True(r.HallOfFame);
            Assert.True(r.PeakOvr >= before[r.PlayerId].DisplayOvr - 1, $"{r.Name}: peak {r.PeakOvr} vs ovr {before[r.PlayerId].DisplayOvr}");
            Assert.InRange(r.Seasons, 1, league.SeasonNumber);
        }
        Assert.All(off.Retirements.Where(r => stars.Contains(r.PlayerId)), r => Assert.Equal(39, r.Age));
    }

    [Fact]
    public void RebornLegend_IsMarkedInTheDraftResults()
    {
        Season s = CompletedSeason(SeasonRules.VeteranCare, 33, league =>
        {
            Player p = league.Teams[0].Roster[0];
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = 900_000, FirstName = "Legend", LastName = "Returns", Primary = p.Primary, HeightCm = p.HeightCm, PeakOvr = 95,
                Strengths = new[] { RatingId.Speed, RatingId.Jump, RatingId.Strength }, RetiredSeason = 1, Seasons = 12,
            });
            league.SeasonsSinceRebirth = 40;   // 다음 오프시즌은 100%
        });

        Offseason off = Run(s, 11);

        Assert.NotNull(off.RebornRookie);
        DraftResult reborn = Assert.Single(off.DraftResults, r => r.Reborn);
        Assert.Equal(off.RebornRookie!.Id, reborn.PlayerId);
        Assert.Equal(1, reborn.RebornRetiredSeason);
        Assert.All(off.DraftResults.Where(r => !r.Reborn), r => Assert.Equal(0, r.RebornRetiredSeason));
    }

    [Fact]
    public void Reports_AreDeterministic_ForTheSameSeed()
    {
        static string Dump(Offseason off) =>
            string.Join("|", off.DraftResults.Select(r => $"{r.Pick}:{r.TeamId}:{r.PlayerId}:{r.Ovr}/{r.Potential}:{string.Join(",", r.Strengths)}"))
            + "#" + string.Join("|", off.Retirements.Select(r => $"{r.PlayerId}:{r.PeakOvr}:{r.Seasons}:{r.Mvps}:{r.HallOfFame}:{r.LastTeam}"));

        string a = Dump(Run(CompletedSeason(SeasonRules.VeteranCare, 34), 5));
        string b = Dump(Run(CompletedSeason(SeasonRules.VeteranCare, 34), 5));
        Assert.Equal(a, b);
    }
}
