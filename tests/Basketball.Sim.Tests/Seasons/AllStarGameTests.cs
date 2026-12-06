using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// NBA 올스타전 (2026-11-16): 겨울 휴식기 가운데 날에 컨퍼런스마다 12명(선발 5 + 후보 7)을 뽑고 동부 vs 서부 한 경기.
// 경기는 순위 · 시즌 기록에 들어가지 않고, 시즌 진행(정규 시즌 결과)을 바꾸지 않는다
public sealed class AllStarGameTests
{
    private const int Seed = 905;
    private const int Games = 20;

    private static Season NewSeason(int rules = SeasonRules.Latest) =>
        Season.Create(TestLeagues.GenerateWithContracts(Seed), new SeasonOptions(gamesPerTeam: Games, rulesVersion: rules), Seed);

    private static Season PastAllStarDay(int rules = SeasonRules.Latest)
    {
        Season s = NewSeason(rules);
        int day = AllStarGame.Day(s);
        while (s.Day <= day) s.SimulateDay();
        return s;
    }

    private static string StandingsText(Season s) => string.Join(",", s.Standings.All.Select(r => $"{r.Wins}-{r.Losses}"));

    [Fact]
    public void Selection_IsMadeOnTheBreakMiddleDay_TwelveHealthyPlayersPerConference()
    {
        Season s = NewSeason();
        int day = AllStarGame.Day(s);
        Assert.True(s.IsWinterBreak(day));
        while (s.Day <= day)
        {
            Assert.Null(s.AllStars);
            s.SimulateDay();
        }
        AllStarSelection sel = Assert.IsType<AllStarSelection>(s.AllStars);
        foreach (AllStarTeam team in new[] { sel.East, sel.West })
        {
            Assert.Equal(AllStarGame.PerConference, team.Picks.Count);
            Assert.Equal(AllStarGame.Starters, team.Starters.Count());
            Assert.All(team.Picks, p => Assert.Equal(team.Conference, s.League.Teams[p.TeamId].Identity.Conference));
            Assert.All(team.Picks, p => Assert.Equal(0, s.InjuryGamesRemaining(p.Player.Id)));
        }
        Assert.Equal(sel.All.Count(), sel.All.Select(p => p.Player.Id).Distinct().Count());
    }

    [Fact]
    public void Starters_AreTheTopScores()
    {
        AllStarSelection sel = PastAllStarDay().AllStars!;
        foreach (AllStarTeam team in new[] { sel.East, sel.West })
        {
            int lowestStarter = team.Starters.Min(p => p.Score);
            Assert.All(team.Reserves, p => Assert.True(p.Score <= lowestStarter));
        }
    }

    // 선발은 포지션에 맞는 자리에 서서, 경기 시작 데드볼에 바로 교체되지 않는다 (2026-11-16 플레이 테스트)
    [Fact]
    public void Starters_StandInTheirPositions_AndPlayTheOpeningMinutes()
    {
        Season s = PastAllStarDay();
        foreach (AllStarTeam team in new[] { s.AllStars!.East, s.AllStars.West })
        {
            List<int> order = AllStarGame.SlotOrder(team.Starters);
            Assert.Equal(team.Starters.Select(p => p.Player.Id).OrderBy(id => id), order.OrderBy(id => id));
            int cost = order.Select((id, slot) => StartingLineup.Distance(team.Starters.Single(p => p.Player.Id == id).Player, slot)).Sum();
            int asRanked = team.Starters.Select((p, slot) => StartingLineup.Distance(p.Player, slot)).Sum();
            Assert.True(cost <= asRanked);
        }

        GameResult game = AllStarGame.Play(s, s.AllStars);
        const int OpeningDs = 2 * 60 * 10;   // 1쿼터 처음 2분
        Assert.DoesNotContain(game.Events, e => e.Type == GameEventType.Substitution && e.Period == 1 && e.TimeDs < OpeningDs);
    }

    [Fact]
    public void Game_LeavesStandingsAndStatsAlone_AndIsTheSameEachTime()
    {
        Season s = PastAllStarDay();
        string standings = StandingsText(s);
        string stats = string.Join(",", s.RegularSeasonStats.All.Select(l => $"{l.Games}:{l.Points}"));

        GameResult first = AllStarGame.Play(s, s.AllStars!);
        GameResult second = AllStarGame.Play(s, s.AllStars!);

        Assert.Equal(first.Hash, second.Hash);
        Assert.Equal(AllStarGame.EastTeamId, first.Home.Team.Id);
        Assert.Equal(AllStarGame.WestTeamId, first.Away.Team.Id);
        Assert.NotNull(first.Trace);   // 위치 기반 시뮬: 경기 화면으로 본다
        Assert.True(first.Home.Points + first.Away.Points > 0);
        Assert.Equal(standings, StandingsText(s));
        Assert.Equal(stats, string.Join(",", s.RegularSeasonStats.All.Select(l => $"{l.Games}:{l.Points}")));
    }

    [Fact]
    public void RegularSeason_IsTheSame_WithTheAllStarGamePlayedInBetween()
    {
        Season plain = NewSeason();
        Season withGame = NewSeason();
        int day = AllStarGame.Day(withGame);
        while (withGame.Day <= day) withGame.SimulateDay();
        AllStarGame.Play(withGame, withGame.AllStars!);
        plain.SimulateToEnd();
        withGame.SimulateToEnd();
        Assert.Equal(StandingsText(plain), StandingsText(withGame));
    }

    [Fact]
    public void Save_KeepsTheSelection_ByStateAndByReplay()
    {
        Season s = PastAllStarDay();
        string json = SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() });
        SeasonSave withState = SaveGameFile.FromJson(json).Season;
        SeasonSave legacy = SaveGameFile.FromJson(json).Season;
        legacy.State = null;
        foreach (Season restored in new[] { Season.Restore(withState, s.League.Rules), Season.Restore(legacy, s.League.Rules) })
        {
            Assert.Equal(s.AllStars!.East.Picks.Select(p => p.Player.Id), restored.AllStars!.East.Picks.Select(p => p.Player.Id));
            Assert.Equal(s.AllStars.West.Picks.Select(p => p.Player.Id), restored.AllStars.West.Picks.Select(p => p.Player.Id));
        }
    }

    [Fact]
    public void SeasonEnd_CountsOneAllStarSelection_ForEachPick()
    {
        Season s = PastAllStarDay();
        int[] ids = s.AllStars!.All.Select(p => p.Player.Id).ToArray();
        int Count(int id) => s.League.Careers.TryGetValue(id, out CareerPeak? c) ? c.AllStars : 0;
        int[] before = ids.Select(Count).ToArray();
        HallOfFame.RecordSeason(s.League, s);
        Assert.Equal(before.Select(b => b + 1), ids.Select(Count));
    }

    [Fact]
    public void Hosts_GoThroughEveryTeamOnce_InACareerSeedOrder()
    {
        League league = TestLeagues.GenerateWithContracts(Seed);
        int n = league.Teams.Count;
        int[] a = Enumerable.Range(1, n).Select(year => AllStarGame.HostTeamId(league, 111, year)).ToArray();
        int[] b = Enumerable.Range(1, n).Select(year => AllStarGame.HostTeamId(league, 222, year)).ToArray();

        Assert.Equal(league.Teams.Select(t => t.Id).OrderBy(id => id), a.OrderBy(id => id));   // 한 바퀴에 모든 팀이 한 번씩
        Assert.NotEqual(a, b);                                                                   // 커리어(시드)마다 순서가 다르다
        Assert.Equal(a[0], AllStarGame.HostTeamId(league, 111, n + 1));                          // 한 바퀴 뒤 같은 순서로
        Assert.Equal(a, Enumerable.Range(1, n).Select(year => AllStarGame.HostTeamId(league, 111, year)));   // 같은 시드는 늘 같다
    }

    [Fact]
    public void SeasonsWithoutAWinterBreak_HaveNoAllStarGame()
    {
        Season s = Season.Create(TestLeagues.GenerateWithContracts(Seed), new SeasonOptions(gamesPerTeam: Games, rulesVersion: 1), Seed);
        Assert.Equal(-1, AllStarGame.Day(s));
        s.SimulateToEnd();
        Assert.Null(s.AllStars);
    }
}
