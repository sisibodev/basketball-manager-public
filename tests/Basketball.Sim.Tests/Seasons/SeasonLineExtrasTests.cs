using Basketball.Sim.IO;
using Basketball.Sim.Generation;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 시상식 · 은퇴식 연출용 시즌 기록 (2026-11-16): 경기 MVP · 더블더블 · 트리플더블 횟수, 시즌 최고의 한 경기, 플레이오프 라운드별 기록
public sealed class SeasonLineExtrasTests
{
    private static Season Completed()
    {
        League league = TestLeagues.Generate(73, teamCount: 8);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 2), 73);
        s.SimulateUntil(SeasonPhase.Completed);
        return s;
    }

    [Fact]
    public void EveryRegularGame_HasOneGameMvp()
    {
        Season s = Completed();
        Assert.Equal(s.RegularSeasonScores.Count, s.RegularSeasonStats.All.Sum(l => l.GameMvps));
        Assert.True(s.PlayoffStats.All.Sum(l => l.GameMvps) > 0);
    }

    [Fact]
    public void BestGame_IsThePlayersHighestGameScore_AgainstAnotherTeam()
    {
        Season s = Completed();
        foreach (PlayerSeasonLine l in s.RegularSeasonStats.All.Where(l => l.Games > 0))
        {
            Assert.NotNull(l.Best);
            Assert.NotEqual(l.TeamId, l.Best!.OpponentId);
            Assert.True(l.Best.Points <= l.Points);
            Assert.InRange(l.Best.Day, 0, s.Day);
        }
        Assert.All(s.RegularSeasonStats.All.Where(l => l.Games == 0), l => Assert.Null(l.Best));
        Assert.Contains(s.RegularSeasonStats.All, l => l.DoubleDoubles > 0);
    }

    [Fact]
    public void PlayoffRounds_AddUpToThePlayoffTotals()
    {
        Season s = Completed();
        int rounds = s.Playoffs!.Rounds.Count;
        foreach (PlayerSeasonLine l in s.PlayoffStats.All.Where(l => l.Games > 0))
        {
            RoundTotals all = l.UpToRound(rounds);
            Assert.Equal(l.Games, all.Games);
            Assert.Equal(l.Points, all.Points);
            Assert.Equal(l.Reb, all.Reb);
            Assert.Equal(l.TimeDs, all.TimeDs);
            Assert.True(l.UpToRound(1).Games <= all.Games);
        }
        int champ = s.Playoffs.ChampionId!.Value;
        Assert.Contains(s.PlayoffStats.All, l => l.TeamId == champ && l.Rounds.Count == rounds);
    }

    [Fact]
    public void Extras_SurviveASaveRoundTrip()
    {
        Season s = Completed();
        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() };
        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, s.League.Rules);
        foreach ((PlayerSeasonLine a, PlayerSeasonLine b) in s.PlayoffStats.All.Zip(restored.PlayoffStats.All))
        {
            Assert.Equal(a.GameMvps, b.GameMvps);
            Assert.Equal(a.TripleDoubles, b.TripleDoubles);
            Assert.Equal(a.Best?.ScoreTenths, b.Best?.ScoreTenths);
            Assert.Equal(a.Best?.Day, b.Best?.Day);
            Assert.Equal(a.Rounds.Select(r => (r.Round, r.Games, r.Points, r.Stl)), b.Rounds.Select(r => (r.Round, r.Games, r.Points, r.Stl)));
        }
        foreach ((PlayerSeasonLine a, PlayerSeasonLine b) in s.RegularSeasonStats.All.Zip(restored.RegularSeasonStats.All))
        {
            Assert.Equal(a.DoubleDoubles, b.DoubleDoubles);
            Assert.Equal(a.Best?.OpponentId, b.Best?.OpponentId);
        }
    }
}
