using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 규칙 판 10: 육성 모드 시즌은 위치 기반 시뮬로 경기를 치르고, 내 선수 팀 경기만 좌표를 남긴다
public sealed class SpatialSeasonTests
{
    private const ulong Seed = 1010;

    private static (Season season, int myTeam) PlayerSeason(ulong seed = Seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Player me = league.Teams[0].Roster[0];
        var options = new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: me.Id, rulesVersion: SeasonRules.SpatialSim);
        Season s = Season.Create(league, options, seed);
        s.Start();
        return (s, 0);
    }

    private static bool Involves(GameResult r, int teamId) => r.Home.Team.Id == teamId || r.Away.Team.Id == teamId;

    [Fact]
    public void PlayerModeSeason_RecordsPositions_OnlyForMyTeamsGames()
    {
        var (s, myTeam) = PlayerSeason();
        var games = new List<GameResult>();
        for (int day = 0; day < 4; day++) games.AddRange(s.SimulateDay());

        Assert.Contains(games, r => Involves(r, myTeam));
        Assert.All(games, r => Assert.Equal(Involves(r, myTeam), r.Trace != null));
        Assert.All(games.Where(r => r.Trace != null), r => Assert.True(r.Trace!.FrameCount > 1000));
    }

    [Fact]
    public void SpatialSeason_Restored_ContinuesExactlyLikeTheOriginal()
    {
        var (original, _) = PlayerSeason();
        for (int day = 0; day < 3; day++) original.SimulateDay();
        SeasonSave save = SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = original.CreateSave() })).Season;

        Season restored = Season.Restore(save, original.League.Rules);

        Assert.Equal(SeasonRules.SpatialSim, restored.Options.RulesVersion);
        List<ulong> next = original.SimulateDay().Select(r => r.Hash).ToList();
        List<ulong> again = restored.SimulateDay().Select(r => r.Hash).ToList();
        Assert.NotEmpty(next);
        Assert.Equal(next, again);
    }

    [Fact]
    public void SameDayGames_PlayedTogether_MatchPlayingThemOneByOne()
    {
        var (together, _) = PlayerSeason();
        var (oneByOne, _) = PlayerSeason();
        oneByOne.SequentialDays = true;

        for (int day = 0; day < 3; day++)
        {
            Assert.Equal(oneByOne.SimulateDay().Select(r => r.Hash), together.SimulateDay().Select(r => r.Hash));
        }
    }

    [Fact]
    public void SpatialSeason_AiCoachesDecideAgainEachQuarter()
    {
        var (s, _) = PlayerSeason();
        List<GameResult> games = s.SimulateDay().ToList();

        // 규칙 판 6부터: 3쿼터는 바뀌지 않아도 기록하고, 2쿼터부터 쿼터 시작마다 판단한다 (GameSession과 같다)
        Assert.NotEmpty(games);
        Assert.All(games, r => Assert.Contains(r.Events, e => e.Type == GameEventType.TacticCard && e.Period == 3 && !e.IsLive));
    }

    [Fact]
    public void ManagerMode_StaysOnTheLegacySim()
    {
        Assert.Throws<ArgumentException>(() => new SeasonOptions(humanTeamId: 0, rulesVersion: SeasonRules.SpatialSim));
        Assert.Equal(SeasonRules.SlumpRelief, new SeasonOptions(humanTeamId: 0).RulesVersion);
    }

    [Fact]
    public void WithoutTrace_DropsOnlyThePositions()
    {
        var (s, myTeam) = PlayerSeason();
        GameResult mine = Enumerable.Range(0, 4).SelectMany(_ => s.SimulateDay()).First(r => Involves(r, myTeam));

        GameResult light = mine.WithoutTrace();

        Assert.Null(light.Trace);
        Assert.Equal(mine.Hash, light.Hash);
        Assert.Same(mine.Events, light.Events);
        Assert.Same(light, light.WithoutTrace());
    }
}
