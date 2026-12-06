using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Tests.Saves;

// 세이브는 저장 시점의 상태를 그대로 담는다 (2026-11-09): 불러올 때 지난 경기를 다시 돌리지 않고,
// 다시 진행해서 불러온 것(옛 방식)과 지금도 시즌 끝까지도 똑같이 이어 간다
public sealed class SeasonStateSaveTests
{
    private const int Human = 0;

    private static SaveGame Wrap(SeasonSave s) => new SaveGame { Version = SaveGame.CurrentVersion, Season = s };

    private static string Json(Season s) => SaveGameFile.ToJson(Wrap(s.CreateSave()));

    private static (Season byState, Season byReplay) RestoreBothWays(Season original)
    {
        string saved = Json(original);
        SeasonSave withState = SaveGameFile.FromJson(saved).Season;
        Assert.NotNull(withState.State);
        SeasonSave legacy = SaveGameFile.FromJson(saved).Season;
        legacy.State = null;

        Season byState = Season.Restore(withState, original.League.Rules);
        Season byReplay = Season.Restore(legacy, original.League.Rules);
        Assert.Equal(saved, Json(byReplay));   // 다시 진행한 결과 = 저장한 상태
        Assert.Equal(saved, Json(byState));    // 상태로 바로 불러온 결과 = 저장한 상태
        return (byState, byReplay);
    }

    // 셋 다 시즌 끝까지 치러도 같다
    private static void AssertSameToTheEnd(Season original)
    {
        var (byState, byReplay) = RestoreBothWays(original);
        original.SimulateToEnd();
        byState.SimulateToEnd();
        byReplay.SimulateToEnd();
        string end = Json(original);
        Assert.Equal(end, Json(byReplay));
        Assert.Equal(end, Json(byState));
        Assert.Equal(original.ChampionId, byState.ChampionId);
    }

    private static TradeProposal LegalTrade(Season s)
    {
        foreach (Player mine in s.League.Teams[Human].Roster.OrderBy(p => p.Id))
        {
            foreach (Player theirs in s.League.Teams[1].Roster.OrderBy(p => p.Id))
            {
                var proposal = new TradeProposal(Human, new[] { mine.Id }, 1, new[] { theirs.Id });
                if (s.EvaluateTrade(proposal).IsLegal) return proposal;
            }
        }
        throw new InvalidOperationException("no legal trade found");
    }

    private static Season ManagerSeason(ulong seed, int games = 20)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: games, humanTeamId: Human), seed);
        s.HumanPlan = TacticPlan.ByHalf(new[] { TacticCardId.ThreePointFocus }, new[] { TacticCardId.ZoneDefense });
        s.SetTraining(Human, new TrainingPlan(TrainingFocus.Shooting, TrainingIntensity.Hard));
        s.SetPlayerTraining(s.League.Teams[Human].Roster[2].Id, TrainingFocus.Defense);
        s.ExecuteTrade(LegalTrade(s));
        return s;
    }

    private static Season PlayerSeason(ulong seed, int rules, int games = 20)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Player me = league.Teams[0].Roster[0];
        var options = new SeasonOptions(gamesPerTeam: games, playoffTeamsPerConference: 4, myPlayerId: me.Id, rulesVersion: rules);
        Season s = Season.Create(league, options, seed);
        s.Start();
        return s;
    }

    [Fact]
    public void ManagerMidSeason_ContinuesLikeReplaying_ThroughTheSeasonAndTheOffseason()
    {
        Season original = ManagerSeason(1101);
        original.Start();
        while (original.Day < original.TradeDeadlineDay) original.SimulateDay();
        original.HumanPlan = TacticPlan.WholeGame(TacticCardId.FullCourtPress);
        original.SetHumanStarters(original.League.Teams[Human].Roster.Take(5).Select(p => p.Id).ToArray());
        original.ExecuteTrade(LegalTrade(original));

        // 고른 선발 중 한 명이 트레이드로 떠나도 다음 경기는 그 자리만 자동으로 채운다 (예전에는 시뮬이 멈췄다)
        var (byState, byReplay) = RestoreBothWays(original);
        original.SimulateToEnd();
        byState.SimulateToEnd();
        byReplay.SimulateToEnd();
        Assert.Equal(Json(original), Json(byState));

        // 오프시즌도 같다. 불러온 시즌끼리 비교한다: 불러오면 Options에 팀 기조가 들어 있어 처음부터 한 시즌과 다음 시즌 기조를 정하는 방식이 다르다 (예전부터)
        Offseason a = Offseason.Begin(byReplay, TestLeagues.Fictional, Human, 7);
        Offseason b = Offseason.Begin(byState, TestLeagues.Fictional, Human, 7);
        a.RunToEnd();
        b.RunToEnd();
        Assert.Equal(Json(a.StartNextSeason(byReplay.Options)), Json(b.StartNextSeason(byState.Options)));
    }

    [Fact]
    public void PreseasonAndCompletedSaves_RestoreTheSame()
    {
        Season preseason = ManagerSeason(1102);
        AssertSameToTheEnd(preseason);

        Season completed = ManagerSeason(1103);
        completed.SimulateToEnd();
        var (byState, _) = RestoreBothWays(completed);
        Assert.Equal(SeasonPhase.Completed, byState.Phase);
        Assert.Equal(completed.ChampionId, byState.ChampionId);
        Assert.Equal(completed.PlayoffGames.Count, byState.PlayoffGames.Count);
    }

    [Fact]
    public void PlayInAndPlayoffSaves_RebuildTheBracket()
    {
        Season playIn = ManagerSeason(1104);
        playIn.SimulateUntil(SeasonPhase.Playoffs);
        while (playIn.PlayoffGames.Count == 0) playIn.SimulateDay();
        Assert.Null(playIn.Playoffs);
        AssertSameToTheEnd(playIn);

        Season series = ManagerSeason(1105);
        series.SimulateUntil(SeasonPhase.Playoffs);
        while (series.Playoffs == null || series.PlayoffGames.Count(g => g.Round >= 1) < 10) series.SimulateDay();
        Assert.False(series.Playoffs.IsComplete);
        AssertSameToTheEnd(series);
    }

    [Fact]
    public void TodaysLiveCardAndCommands_SavedBeforeTheGame_StillApply()
    {
        Season card = ManagerSeason(1106);
        card.Start();
        for (int d = 0; d < 3; d++) card.SimulateDay();
        card.SetHumanLiveCard(TacticCardId.ZoneDefense, 3, 3000);
        AssertSameToTheEnd(card);

        Season commands = ManagerSeason(1107);
        commands.Start();
        for (int d = 0; d < 3; d++) commands.SimulateDay();
        commands.SetHumanCommands(new[] { CoachCommand.Timeout(2, 4800, TacticCardId.PostUpFocus) });
        AssertSameToTheEnd(commands);
    }

    [Fact]
    public void PlayerMode_DailyTrainingAndWinterBreak_ContinueLikeReplaying()
    {
        Season s = PlayerSeason(1108, SeasonRules.SlumpRelief);
        s.SetMyPlayStyle(OffenseStyle.CatchAndShoot, DefenseStyle.Lockdown);
        s.SetMyGear(new[] { TrainingDrill.MidRangeShot });
        while (!s.IsWinterBreak(s.Day)) s.SimulateDay();
        s.SimulateDay();
        AssertSameToTheEnd(s);
    }

    [Fact]
    public void SpatialPlayerMode_ContinuesLikeReplaying()
    {
        Season original = PlayerSeason(1109, SeasonRules.PlayerModeCurrent);
        for (int d = 0; d < 3; d++) original.SimulateDay();

        var (byState, byReplay) = RestoreBothWays(original);
        for (int d = 0; d < 2; d++)
        {
            List<ulong> next = original.SimulateDay().Select(r => r.Hash).ToList();
            Assert.Equal(next, byState.SimulateDay().Select(r => r.Hash));
            Assert.Equal(next, byReplay.SimulateDay().Select(r => r.Hash));
        }
        Assert.Equal(Json(original), Json(byState));
    }

    [Fact]
    public void StateWithNullArrays_IsRejected()
    {
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"version":1,"season":{"state":{"scores":null}}}"""));
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"version":1,"season":{"state":{"regularSeasonStats":[{"totals":null}]}}}"""));
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"version":1,"season":{"state":{"regularSeasonStats":[{"player":{"ratings":null}}]}}}"""));
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"version":1,"season":{"state":{"league":{"teams":[{"roster":null}]}}}}"""));
    }

    // 상태가 있으면 결정 기록을 다시 진행하지 않는다 (다시 진행하면 맞지 않는 기록이어도 불러온다)
    [Fact]
    public void WithState_TheJournalIsNotReplayed()
    {
        Season s = ManagerSeason(1110);
        s.Start();
        for (int d = 0; d < 5; d++) s.SimulateDay();
        SeasonSave save = SaveGameFile.FromJson(Json(s)).Season;
        save.Actions = save.Actions.Append(new SeasonActionSave { Day = save.Day + 50, Kind = SeasonActionKind.Plan }).ToArray();

        Season restored = Season.Restore(save, s.League.Rules);

        Assert.Equal(s.Day, restored.Day);
        Assert.Equal(s.RegularSeasonScores, restored.RegularSeasonScores);
        save.State = null;
        Assert.Throws<InvalidOperationException>(() => Season.Restore(save, s.League.Rules));
    }
}
