using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Game;

// 경기 중 감독 지시(작전 타임·교체·자동 교체)와 선발 5명
public sealed class CoachCommandTests
{
    private const int Home = GameResult.HomeSide;

    private static GameSetup Setup(ulong seed = 11, TacticPlan? homePlan = null)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        return new GameSetup(league.Teams[0], league.Teams[1], seed, homePlan: homePlan);
    }

    private static IEnumerable<GameEvent> Of(GameResult r, GameEventType type, int side) => r.Events.Where(e => e.Type == type && e.Team == side);

    [Fact]
    public void NoCommands_IsTheSameGameAsSimulate()
    {
        GameSetup setup = Setup();

        Assert.Equal(GameSimulator.Simulate(setup).Hash, GameSimulator.SimulateWithCommands(setup, Home, Array.Empty<CoachCommand>()).Hash);
    }

    [Fact]
    public void Timeout_ChangesTheTacticForTheRestOfThatQuarterOnly()
    {
        GameSetup setup = Setup(homePlan: TacticPlan.WholeGame(TacticCardId.ThreePointFocus));
        var commands = new[] { CoachCommand.Timeout(2, 4800, TacticCardId.PostUpFocus) };

        GameSession during = GameSimulator.SessionAt(setup, Home, commands, 2, 3000);
        Assert.Equal(new[] { TacticCardId.PostUpFocus }, during.ActiveCards(Home));
        Assert.Equal(GameSession.TimeoutsPerGame - 1, during.TimeoutsLeft(Home));

        GameSession nextQuarter = GameSimulator.SessionAt(setup, Home, commands, 3, 7000);
        Assert.Equal(new[] { TacticCardId.ThreePointFocus }, nextQuarter.ActiveCards(Home));

        GameResult r = GameSimulator.SimulateWithCommands(setup, Home, commands);
        GameEvent timeout = Assert.Single(Of(r, GameEventType.Timeout, Home));
        Assert.Equal(2, timeout.Period);
        Assert.Equal(TacticCardId.PostUpFocus, timeout.Card);
    }

    [Fact]
    public void CommandsGivenOutOfOrder_AreAppliedInTimeOrder()
    {
        GameSetup setup = Setup();
        var late = CoachCommand.Timeout(3, 5000, TacticCardId.ZoneDefense);
        var early = CoachCommand.Timeout(1, 6000, TacticCardId.RunAndGun);

        Assert.Equal(GameSimulator.SimulateWithCommands(setup, Home, new[] { early, late }).Hash,
            GameSimulator.SimulateWithCommands(setup, Home, new[] { late, early }).Hash);
    }

    [Fact]
    public void TimeoutWithAnUnknownCard_IsRefused()
    {
        var session = new GameSession(Setup());
        session.Step();

        Assert.False(session.Apply(Home, CoachCommand.Timeout(1, 7200, (TacticCardId)999)));
        Assert.Equal(GameSession.TimeoutsPerGame, session.TimeoutsLeft(Home));
    }

    [Fact]
    public void ChosenStarters_AreDrawnInTheirChosenSlots()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        Team home = league.Teams[0];
        int[] lineup = StartingLineup.Pick(home.Roster, _ => true).Reverse().ToArray();

        GameResult r = GameSimulator.Simulate(new GameSetup(home, league.Teams[1], 5, homeStarters: lineup));

        Assert.Equal(lineup, Basketball.Sim.Replay.ReplayTimeline.Build(r).Frames[0].OnCourt(Home));
    }

    [Fact]
    public void TimeoutWithoutACard_GoesBackToTheTeamStyle()
    {
        GameSetup setup = Setup(homePlan: TacticPlan.WholeGame(TacticCardId.ThreePointFocus));
        var commands = new[] { CoachCommand.Timeout(1, 6000, TacticCardId.ZoneDefense), CoachCommand.Timeout(1, 3000, null) };

        GameSession s = GameSimulator.SessionAt(setup, Home, commands, 1, 2000);

        Assert.Equal(new[] { TacticCardId.ThreePointFocus }, s.ActiveCards(Home));
    }

    [Fact]
    public void Timeouts_RunOut()
    {
        var session = new GameSession(Setup());
        session.Step();
        for (int i = 0; i < GameSession.TimeoutsPerGame; i++) Assert.True(session.Apply(Home, CoachCommand.Timeout(1, 7200, null)));

        Assert.False(session.Apply(Home, CoachCommand.Timeout(1, 7200, null)));
        Assert.Equal(0, session.TimeoutsLeft(Home));
    }

    [Fact]
    public void ChosenStarters_StartTheGame()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        Team home = league.Teams[0];
        int[] auto = StartingLineup.Pick(home.Roster, _ => true);
        // 벤치에서 가장 OVR이 낮은 선수를 PG로 세운다
        Player benchGuy = home.Roster.Where(p => !auto.Contains(p.Id)).OrderBy(p => p.Ovr).First();
        int[] chosen = { benchGuy.Id, 0, 0, 0, 0 };

        GameResult r = GameSimulator.Simulate(new GameSetup(home, league.Teams[1], 5, homeStarters: chosen));

        var starters = r.Home.Lines.Where(l => l.Started).Select(l => l.Player.Id).OrderBy(x => x).ToList();
        Assert.Contains(benchGuy.Id, starters);
        Assert.Equal(StartingLineup.Pick(home.Roster, _ => true, chosen).OrderBy(x => x), starters);
    }

    [Fact]
    public void UnavailableChosenStarter_IsReplacedAutomatically()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        Team home = league.Teams[0];
        int[] chosen = StartingLineup.Pick(home.Roster, _ => true);
        int hurt = chosen[0];

        GameResult r = GameSimulator.Simulate(new GameSetup(home, league.Teams[1], 5, unavailable: new[] { hurt }, homeStarters: chosen));

        var starters = r.Home.Lines.Where(l => l.Started).Select(l => l.Player.Id).ToList();
        Assert.Equal(5, starters.Count);
        Assert.DoesNotContain(hurt, starters);
    }

    [Fact]
    public void ManualSubstitution_PutsTheBenchPlayerIn()
    {
        GameSetup setup = Setup();
        GameSession before = GameSimulator.SessionAt(setup, Home, Array.Empty<CoachCommand>(), 1, 5000);
        CourtPlayerStatus outgoing = before.Players(Home).First(p => p.OnCourt);
        CourtPlayerStatus incoming = before.Players(Home).First(p => !p.OnCourt && !p.IsOut);
        var commands = new[]
        {
            CoachCommand.AutoSubs(1, 5000, false),
            CoachCommand.Substitution(1, 5000, outgoing.PlayerId, incoming.PlayerId),
        };

        GameSession after = GameSimulator.SessionAt(setup, Home, commands, 1, 4000);

        Assert.True(after.Players(Home).Single(p => p.PlayerId == incoming.PlayerId).OnCourt);
        Assert.False(after.Players(Home).Single(p => p.PlayerId == outgoing.PlayerId).OnCourt);
        Assert.False(after.AutoSubs(Home));
    }

    [Fact]
    public void AutoSubsOff_OnlyFouledOutOrInjuredPlayersAreReplaced()
    {
        GameSetup setup = Setup();

        GameResult r = GameSimulator.SimulateWithCommands(setup, Home, new[] { CoachCommand.AutoSubs(1, 7200, false) });

        var lines = r.Home.Lines.ToDictionary(l => l.Player.Id);
        Assert.All(Of(r, GameEventType.Substitution, Home), e =>
            Assert.True(lines[e.OtherId].Pf >= SimTuning.FoulOutLimit || lines[e.OtherId].Injured, $"player {e.OtherId} was taken out"));
        Assert.True(Of(GameSimulator.Simulate(setup), GameEventType.Substitution, Home).Count() > Of(r, GameEventType.Substitution, Home).Count());
    }

    // 관전 화면은 세션 하나를 이어서 진행한다: 처음부터 다시 돌린 SessionAt과 모든 순간에 같아야 한다 (되감으면 처음부터)
    [Fact]
    public void SessionCursor_SteppingForward_MatchesSessionAtFromScratch()
    {
        GameSetup setup = Setup(seed: 23);
        var commands = new[]
        {
            CoachCommand.AutoSubs(1, 5000, false),
            CoachCommand.Timeout(2, 4800, TacticCardId.PostUpFocus),
            CoachCommand.Timeout(3, 6000, TacticCardId.ZoneDefense),
        };
        var cursor = new GameSimulator.SessionCursor(setup, Home, commands);
        (int period, int ds)[] moments =
        {
            (1, 7200), (1, 6000), (1, 5000), (1, 4999), (1, 100), (2, 7200), (2, 4800), (2, 4000), (3, 6000), (3, 10),
            (4, 7000), (4, 3000), (4, 0), (2, 2000), (3, 500), (5, 0),
        };
        foreach ((int period, int ds) in moments)
        {
            GameSession stepped = cursor.At(period, ds);
            GameSession scratch = GameSimulator.SessionAt(setup, Home, commands, period, ds);
            Assert.Equal(Snapshot(scratch), Snapshot(stepped));
        }
        Assert.Equal(2, cursor.Restarts);   // 처음 한 번 + (2쿼터로 되감기) 한 번
        Assert.Equal(GameSimulator.SimulateWithCommands(setup, Home, commands).Hash, cursor.At(int.MaxValue, 0).Result.Hash);
    }

    private static string Snapshot(GameSession s) =>
        $"{s.Period}|{s.RemainingDs}|{s.HomeScore}-{s.AwayScore}|{s.Events.Count}|{s.IsFinished}|{s.TimeoutsLeft(Home)}|{s.AutoSubs(Home)}|" +
        string.Join(",", s.ActiveCards(Home)) + "|" + string.Join(";", s.Players(Home).Select(p => $"{p.PlayerId}:{p.OnCourt}:{p.Slot}:{p.EnergyPct}:{p.Fouls}:{p.IsOut}:{p.Points}"));

    [Fact]
    public void Season_RecordsTheWatchedCommands_AndAStartingLineup_AndRestoresThem()
    {
        League league = TestLeagues.GenerateWithContracts(903);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, humanTeamId: 0), 903);
        s.Start();
        int[] lineup = StartingLineup.Pick(league.Teams[0].Roster, _ => true).Reverse().ToArray();
        s.SetHumanStarters(lineup);

        GameSetup? today;
        while ((today = s.HumanGameToday()) == null) s.SimulateDay();
        int side = today.Home.Id == 0 ? GameResult.HomeSide : GameResult.AwaySide;
        var commands = new[] { CoachCommand.Timeout(2, 3000, TacticCardId.RunAndGun) };
        GameResult watched = GameSimulator.SimulateWithCommands(today, side, commands);
        s.SetHumanCommands(commands);
        GameResult played = s.SimulateDay().Single(r => r.Home.Team.Id == 0 || r.Away.Team.Id == 0);
        Assert.Equal(watched.Hash, played.Hash);

        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() };
        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, league.Rules);
        Assert.Equal(lineup, restored.HumanStarters);
        Assert.Equal(s.RegularSeasonScores, restored.RegularSeasonScores);
    }
}
