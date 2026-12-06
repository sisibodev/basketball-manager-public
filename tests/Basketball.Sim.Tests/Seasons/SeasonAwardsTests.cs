using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Tests.Offseasons;

namespace Basketball.Sim.Tests.Seasons;

// 시즌 시상: 정규 시즌 다섯 상(자격 조건·점수 순서)과 우승 팀에서 뽑는 플레이오프 MVP
public sealed class SeasonAwardsTests
{
    private static Season PlayedSeason(SeasonPhase until)
    {
        League league = TestLeagues.Generate(61, teamCount: 8);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 2), 61);
        s.SimulateUntil(until);
        return s;
    }

    [Fact]
    public void RegularSeason_HasFiveAwards_EachWithItsRules()
    {
        Season s = PlayedSeason(SeasonPhase.Playoffs);
        IReadOnlyList<SeasonAward> awards = SeasonAwards.Regular(s);

        Assert.Equal(SeasonAwards.RegularKinds, awards.Select(a => a.Kind));
        foreach (SeasonAward a in awards)
        {
            Assert.True(a.Top.Count <= SeasonAwards.Ballot);
            Assert.Equal(a.Top.OrderByDescending(v => v.Score).Select(v => v.Score), a.Top.Select(v => v.Score));
            Assert.Equal(a.Top.Count, a.Top.Select(v => v.Player.Id).Distinct().Count());
        }

        SeasonAward mvp = awards.Single(a => a.Kind == AwardKind.Mvp);
        Assert.NotNull(mvp.Winner);
        Assert.All(mvp.Top, v => Assert.True(v.Line.Games * 100 >= s.Standings.Of(v.Line.TeamId).Games * 65));

        Assert.All(awards.Single(a => a.Kind == AwardKind.SixthMan).Top, v => Assert.True(v.Line.Starts * 2 < v.Line.Games));
        Assert.Empty(awards.Single(a => a.Kind == AwardKind.MostImproved).Top);   // 첫 시즌은 비교할 지난 시즌이 없다
        Assert.All(awards.Single(a => a.Kind == AwardKind.Rookie).Top, v => Assert.True(v.Player.Age <= 19));   // 지난 기록이 없는 첫 시즌은 19세 이하
    }

    // 실제 NBA처럼 신인은 이 리그에서 처음 뛰는 시즌인 선수: 지난 시즌에 뛴 선수는 나이가 어려도 신인이 아니다
    [Fact]
    public void Rookies_AreFirstSeasonPlayers_OnceThereIsALastSeason()
    {
        Season first = OffseasonHelpers.CompletedSeason(101);
        var playedLastYear = first.RegularSeasonStats.All.Where(l => l.Games > 0).Select(l => l.Player.Id).ToHashSet();
        Offseason off = Offseason.Begin(first, TestLeagues.Fictional, humanTeamId: -1, seed: 5);
        off.RunToEnd();
        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20));
        next.SimulateUntil(SeasonPhase.Playoffs);

        Func<Basketball.Sim.Model.Player, bool> rookie = SeasonAwards.RookieTest(next);
        var lines = next.RegularSeasonStats.All.Where(l => l.Games > 0).ToList();
        Assert.All(lines.Where(l => playedLastYear.Contains(l.Player.Id)), l => Assert.False(rookie(l.Player), $"{l.Player.Name} played last season"));
        Assert.Contains(lines, l => !playedLastYear.Contains(l.Player.Id) && rookie(l.Player));

        SeasonAward award = SeasonAwards.Regular(next).Single(a => a.Kind == AwardKind.Rookie);
        Assert.NotEmpty(award.Top);
        Assert.All(award.Top, v => Assert.DoesNotContain(v.Player.Id, playedLastYear));
    }

    [Fact]
    public void MostImproved_ComparesTotalPerformanceWithLastSeason_AndSurvivesASave()
    {
        Season first = OffseasonHelpers.CompletedSeason(101);
        IReadOnlyDictionary<int, int> lastYear = SeasonAwards.QualifiedImpact(first);
        Offseason off = Offseason.Begin(first, TestLeagues.Fictional, humanTeamId: -1, seed: 5);
        off.RunToEnd();
        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20));
        next.SimulateUntil(SeasonPhase.Playoffs);

        SeasonAward award = SeasonAwards.Regular(next).Single(a => a.Kind == AwardKind.MostImproved);

        Assert.Equal(SeasonAwards.Ballot, award.Top.Count);
        foreach (AwardVote v in award.Top)
        {
            Assert.True(lastYear.ContainsKey(v.Player.Id), "must have played half of last season");
            Assert.Equal(SeasonAwards.Impact(v.Line) - lastYear[v.Player.Id], v.ImpactGain);
            Assert.True(v.ImpactGain > 0);
            Assert.Equal(v.ImpactGain, v.Score);
            Assert.True(v.Line.Games * 100 >= next.Standings.Of(v.Line.TeamId).Games * 50);
        }

        SeasonSave save = SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = next.CreateSave() })).Season;
        Season restored = Season.Restore(save, next.League.Rules);
        Assert.Equal(next.PriorImpact.OrderBy(kv => kv.Key), restored.PriorImpact.OrderBy(kv => kv.Key));
        Assert.Equal(award.Winner!.Player.Id, SeasonAwards.Regular(restored).Single(a => a.Kind == AwardKind.MostImproved).Winner!.Player.Id);
    }

    [Fact]
    public void Rookies_CanBeDecidedByTheCaller()
    {
        Season s = PlayedSeason(SeasonPhase.Playoffs);
        int mvpId = SeasonAwards.Regular(s).Single(a => a.Kind == AwardKind.Mvp).Winner!.Player.Id;
        SeasonAward rookie = SeasonAwards.Regular(s, p => p.Id == mvpId).Single(a => a.Kind == AwardKind.Rookie);
        Assert.Equal(mvpId, rookie.Winner!.Player.Id);
        Assert.Single(rookie.Top);
    }

    [Fact]
    public void PlayoffMvp_ComesFromTheChampion_OnceThereIsOne()
    {
        Assert.Null(SeasonAwards.PlayoffMvp(PlayedSeason(SeasonPhase.Playoffs)));
        Season done = PlayedSeason(SeasonPhase.Completed);
        SeasonAward? award = SeasonAwards.PlayoffMvp(done);
        Assert.NotNull(award);
        Assert.NotNull(award!.Winner);
        Assert.All(award.Top, v => Assert.Equal(done.ChampionId, v.Line.TeamId));
    }
}
