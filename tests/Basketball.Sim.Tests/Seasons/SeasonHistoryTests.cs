using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Replay;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

public sealed class SeasonHistoryTests
{
    private static (League league, Season season) FinishedSeason()
    {
        League league = TestLeagues.GenerateWithContracts(41);
        Season season = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, humanTeamId: 3), 41);
        season.SimulateToEnd();
        return (league, season);
    }

    [Fact]
    public void Offseason_RecordsTheFinishedSeason_OnceWithChampionAndLeaders()
    {
        var (league, season) = FinishedSeason();
        Offseason.Begin(season, TestLeagues.Fictional, -1, 5);
        SeasonHistoryBook.Record(league, season);   // 다시 불러도 늘지 않는다

        SeasonSummary s = Assert.Single(league.SeasonHistory);
        Assert.Equal(league.SeasonNumber, s.Year);
        Assert.Equal(season.Playoffs!.ChampionId, s.ChampionId);
        Assert.Equal("우승", s.Team(s.ChampionId)!.Finish);
        Assert.Equal("파이널 준우승", s.Team(s.FinalsLoserId)!.Finish);
        Assert.StartsWith("4-", s.FinalsScore);
        Assert.Equal(league.Teams.Count, s.Teams.Length);
        Assert.Equal(3, s.MyTeamId);
        Assert.Contains(s.Leaders, l => l.Title == "득점왕" && l.Name.Length > 0);
        Assert.Contains(s.Leaders, l => l.Title == "3점슛왕" && l.Value.EndsWith("개"));
    }

    [Fact]
    public void History_SurvivesASaveRoundTrip()
    {
        var (league, season) = FinishedSeason();
        Offseason.Begin(season, TestLeagues.Fictional, -1, 5);

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), league.Rules);

        Assert.Equal(league.SeasonHistory[0].ChampionId, Assert.Single(restored.SeasonHistory).ChampionId);
    }

    [Fact]
    public void OldSaves_WithoutHistory_RestoreToAnEmptyList()
    {
        League league = TestLeagues.GenerateWithContracts(41);
        LeagueSave save = LeagueSnapshot.Capture(league);
        save.SeasonHistory = null!;

        Assert.Empty(LeagueSnapshot.Restore(save, league.Rules).SeasonHistory);
    }

    [Fact]
    public void OffBallFouls_AreOnlyHoldingOrPushing_AndTheTextSaysSo()
    {
        League league = TestLeagues.GenerateWithContracts(41);
        int offBall = 0, common = 0;
        for (int i = 0; i < 20; i++)
        {
            GameResult r = GameSimulator.Simulate(new GameSetup(league.Teams[i % 10], league.Teams[10 + i % 10], 9UL + (ulong)i));
            foreach (GameEvent e in r.Events.Where(e => e.Type == GameEventType.Foul && !e.Offensive && e.Style == PlayStyle.None))
            {
                common++;
                string name = ReplayTimeline.FoulName(e);
                if (!ReplayTimeline.IsOffBallFoul(e))
                {
                    Assert.StartsWith("수비 파울", name);
                    continue;
                }
                offBall++;
                Assert.True(name == "공 없는 곳 파울 · 홀딩" || name == "공 없는 곳 파울 · 푸싱", name);
            }
        }
        Assert.InRange(offBall * 100 / common, 10, 40);
    }
}
