using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 사람 팀 경기 관전: 미리 본 경기(HumanGameToday)와 경기 중 카드(SetHumanLiveCard)가 시즌 기록과 같아야 한다
public sealed class SeasonLiveCardTests
{
    private const int Human = 2;

    private static Season NewSeason()
    {
        League league = TestLeagues.Generate(601, teamCount: 8);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, playoffTeamsPerConference: 4, humanTeamId: Human), 7);
        s.Start();
        return s;
    }

    // 사람 팀 경기가 있는 날까지 진행하고 그 경기 설정을 돌려준다
    private static GameSetup AdvanceToHumanGame(Season s)
    {
        GameSetup? setup;
        while ((setup = s.HumanGameToday()) == null) s.SimulateDay();
        return setup;
    }

    private static GameResult HumanResult(IEnumerable<GameResult> day) =>
        day.Single(r => r.Home.Team.Id == Human || r.Away.Team.Id == Human);

    private static int Side(GameSetup setup) => setup.Home.Id == Human ? GameResult.HomeSide : GameResult.AwaySide;

    [Fact]
    public void HumanGameToday_IsTheGameTheSeasonPlays()
    {
        Season s = NewSeason();
        GameSetup setup = AdvanceToHumanGame(s);

        GameResult preview = GameSimulator.Simulate(setup);
        GameResult played = HumanResult(s.SimulateDay());

        Assert.Equal(preview.Hash, played.Hash);
    }

    [Fact]
    public void HumanGameToday_IsNullExactlyOnDaysWithoutAHumanGame()
    {
        Season s = NewSeason();
        for (int i = 0; i < 20 && s.Phase != SeasonPhase.Completed; i++)
        {
            bool expected = s.HumanGameToday() != null;
            bool played = s.SimulateDay().Any(r => r.Home.Team.Id == Human || r.Away.Team.Id == Human);
            Assert.Equal(expected, played);
        }
    }

    [Fact]
    public void LiveCard_SeasonGameEqualsTheWatchedGame()
    {
        Season s = NewSeason();
        GameSetup setup = AdvanceToHumanGame(s);
        GameResult watched = GameSimulator.SimulateWithLiveCard(setup, Side(setup), TacticCardId.RunAndGun, 3, 3000);

        s.SetHumanLiveCard(TacticCardId.RunAndGun, 3, 3000);
        GameResult played = HumanResult(s.SimulateDay());

        Assert.Equal(watched.Hash, played.Hash);
        GameEvent live = played.Events.Single(e => e.Type == GameEventType.TacticCard && e.IsLive && e.Team == Side(setup));
        Assert.Equal(TacticCardId.RunAndGun, live.Card);
        Assert.Equal(3, live.Period);
    }

    [Fact]
    public void LiveCard_ChangesNothingBeforeTheMoment()
    {
        Season s = NewSeason();
        GameSetup setup = AdvanceToHumanGame(s);
        GameResult plain = GameSimulator.Simulate(setup);
        GameResult watched = GameSimulator.SimulateWithLiveCard(setup, Side(setup), TacticCardId.ZoneDefense, 3, 3000);

        int cut = watched.Events.ToList().FindIndex(e => e.Type == GameEventType.TacticCard && e.IsLive && e.Team == Side(setup));
        Assert.True(cut > 0);
        for (int i = 0; i < cut; i++)
        {
            Assert.Equal(plain.Events[i].Type, watched.Events[i].Type);
            Assert.Equal(plain.Events[i].TimeDs, watched.Events[i].TimeDs);
            Assert.Equal(plain.Events[i].PlayerId, watched.Events[i].PlayerId);
        }
    }

    [Fact]
    public void LiveCard_OnADayWithoutAHumanGame_DoesNotCarryOver()
    {
        Season withCard = NewSeason();
        Season without = NewSeason();
        while (withCard.HumanGameToday() != null)
        {
            withCard.SimulateDay();
            without.SimulateDay();
        }
        withCard.SetHumanLiveCard(TacticCardId.FullCourtPress, 1, 6000); // 오늘은 사람 팀 경기가 없다
        withCard.SimulateDay();
        without.SimulateDay();

        AdvanceToHumanGame(withCard);
        AdvanceToHumanGame(without);
        Assert.Equal(HumanResult(without.SimulateDay()).Hash, HumanResult(withCard.SimulateDay()).Hash);
    }

    [Fact]
    public void LiveCard_IsSavedAndReplayed()
    {
        Season s = NewSeason();
        AdvanceToHumanGame(s);
        s.SetHumanLiveCard(TacticCardId.ThreePointFocus, 2, 4000);
        s.SimulateDay();
        s.SimulateDay();

        SeasonSave save = s.CreateSave();
        Assert.Contains(save.Actions, a => a.Kind == SeasonActionKind.LiveCard && a.Card == TacticCardId.ThreePointFocus && a.Period == 2 && a.RemainingDs == 4000);
        Season restored = Season.Restore(save, null);

        foreach (var team in s.League.Teams)
        {
            Assert.Equal(s.Standings.Of(team.Id).PointsFor, restored.Standings.Of(team.Id).PointsFor);
            Assert.Equal(s.Standings.Of(team.Id).Wins, restored.Standings.Of(team.Id).Wins);
        }
    }

    [Fact]
    public void SetHumanLiveCard_RejectsBadInput()
    {
        Season noHuman = Season.Create(TestLeagues.Generate(602, teamCount: 4), new SeasonOptions(gamesPerTeam: 4), 1);
        Assert.Throws<InvalidOperationException>(() => noHuman.SetHumanLiveCard(TacticCardId.RunAndGun, 1, 0));
        Season s = NewSeason();
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetHumanLiveCard(TacticCardId.RunAndGun, 0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetHumanLiveCard(TacticCardId.RunAndGun, 1, -1));
    }
}
