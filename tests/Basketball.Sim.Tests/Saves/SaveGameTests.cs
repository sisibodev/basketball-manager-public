using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Tests.Saves;

public sealed class SaveGameTests
{
    private const int Human = 0;

    private static SaveGame Wrap(SeasonSave season) => new SaveGame { Version = SaveGame.CurrentVersion, Season = season };

    private static string LeagueJson(League league) =>
        SaveGameFile.ToJson(Wrap(new SeasonSave { StartLeague = LeagueSnapshot.Capture(league) }));

    private static string StandingsText(Season s) =>
        string.Join(";", s.League.Teams.Select(t => $"{t.Id}:{s.Standings.Of(t.Id).Wins}-{s.Standings.Of(t.Id).Losses}"));

    // 사람 팀과 1번 팀 사이에 규정상 가능한 1:1 트레이드를 찾는다
    private static TradeProposal LegalTrade(Season s)
    {
        foreach (var mine in s.League.Teams[Human].Roster.OrderBy(p => p.Id))
        {
            foreach (var theirs in s.League.Teams[1].Roster.OrderBy(p => p.Id))
            {
                var proposal = new TradeProposal(Human, new[] { mine.Id }, 1, new[] { theirs.Id });
                if (s.EvaluateTrade(proposal).IsLegal) return proposal;
            }
        }
        throw new InvalidOperationException("no legal trade found");
    }

    // 프리시즌 결정(작전·훈련·트레이드) 후 마감일까지 진행하고, 마감일에 작전 변경 + 트레이드
    private static Season SeasonWithDecisions(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 40, humanTeamId: Human), seed);
        s.HumanPlan = TacticPlan.ByHalf(new[] { TacticCardId.ThreePointFocus }, new[] { TacticCardId.ZoneDefense });
        s.SetTraining(Human, new TrainingPlan(TrainingFocus.Shooting, TrainingIntensity.Hard));
        s.ExecuteTrade(LegalTrade(s));
        s.Start();
        while (s.Day < s.TradeDeadlineDay) s.SimulateDay();
        s.HumanPlan = TacticPlan.WholeGame(TacticCardId.FullCourtPress);
        s.ExecuteTrade(LegalTrade(s));
        return s;
    }

    [Fact]
    public void LeagueSnapshot_RoundTrips()
    {
        League league = TestLeagues.GenerateWithContracts(901);
        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), league.Rules);

        Assert.Equal(LeagueJson(league), LeagueJson(restored));
    }

    [Fact]
    public void MidSeasonSave_ContinuesExactlyLikeTheOriginal()
    {
        Season original = SeasonWithDecisions(902);
        string json = SaveGameFile.ToJson(Wrap(original.CreateSave()));

        Season restored = Season.Restore(SaveGameFile.FromJson(json).Season, original.League.Rules);

        Assert.Equal(original.Day, restored.Day);
        Assert.Equal(original.Phase, restored.Phase);
        Assert.Equal(StandingsText(original), StandingsText(restored));
        Assert.Equal(original.RegularSeasonScores, restored.RegularSeasonScores);
        Assert.Equal(LeagueJson(original.League), LeagueJson(restored.League));
        Assert.Equal(original.HumanPlan.CardsFor(1), restored.HumanPlan.CardsFor(1));
        Assert.Equal(TrainingFocus.Shooting, restored.TrainingOf(Human).Focus);

        original.SimulateToEnd();
        restored.SimulateToEnd();
        Assert.Equal(original.ChampionId, restored.ChampionId);
        Assert.Equal(StandingsText(original), StandingsText(restored));
        Assert.Equal(original.Transactions, restored.Transactions);
        Assert.Equal(LeagueJson(original.League), LeagueJson(restored.League));
    }

    [Fact]
    public void SaveAfterAnOffseason_CarriesDraftFreeAgencyAndAging()
    {
        League league = TestLeagues.GenerateWithContracts(907);
        var first = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, humanTeamId: Human), 907);
        first.SimulateToEnd();
        var off = Basketball.Sim.Offseasons.Offseason.Begin(first, TestLeagues.Fictional, Human, 7);
        off.RunToEnd();
        Season second = off.StartNextSeason(first.Options);

        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(Wrap(second.CreateSave()))).Season, league.Rules);
        Assert.Equal(2, restored.League.SeasonNumber);
        Assert.Equal(LeagueJson(second.League), LeagueJson(restored.League));

        second.SimulateToEnd();
        restored.SimulateToEnd();
        Assert.Equal(LeagueJson(second.League), LeagueJson(restored.League));
        Assert.Throws<InvalidOperationException>(() => first.CreateSave()); // 오프시즌이 시작된 시즌은 저장 불가
    }

    [Fact]
    public void PreseasonSave_RestoresInPreseason()
    {
        League league = TestLeagues.GenerateWithContracts(903);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, humanTeamId: Human), 903);
        s.SetTraining(Human, new TrainingPlan(TrainingFocus.Defense, TrainingIntensity.Light));

        Season restored = Season.Restore(s.CreateSave(), league.Rules);

        Assert.Equal(SeasonPhase.Preseason, restored.Phase);
        Assert.Equal(0, restored.Day);
        Assert.Equal(TrainingFocus.Defense, restored.TrainingOf(Human).Focus);
    }

    [Fact]
    public void CompletedSeasonSave_RestoresTheChampion()
    {
        League league = TestLeagues.GenerateWithContracts(904);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, humanTeamId: Human), 904);
        s.SimulateToEnd();

        Season restored = Season.Restore(s.CreateSave(), league.Rules);

        Assert.Equal(SeasonPhase.Completed, restored.Phase);
        Assert.Equal(s.ChampionId, restored.ChampionId);
    }

    [Fact]
    public void Owner_RoundTrips()
    {
        var owner = new OwnerReview(3);
        League league = TestLeagues.GenerateWithContracts(905);
        owner.SetGoal(league);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10), 905);
        s.SimulateToEnd();
        owner.Evaluate(s);

        OwnerReview back = OwnerReview.FromSave(owner.ToSave());

        Assert.Equal(owner.Security, back.Security);
        Assert.Equal(owner.Goal, back.Goal);
        Assert.Equal(owner.History.Select(v => v.Summary), back.History.Select(v => v.Summary));
    }

    [Fact]
    public void WrongVersion_IsRejected()
    {
        string json = SaveGameFile.ToJson(new SaveGame { Version = 99 });
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson(json));
    }

    [Fact]
    public void MissingVersionOrNullArrays_AreRejected()
    {
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"season":{}}"""));
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"version":1,"season":{"actions":null}}"""));
        Assert.Throws<InvalidDataException>(() => SaveGameFile.FromJson("""{"version":1,"season":{"startLeague":{"teams":[{"roster":null}]}}}"""));
    }

    [Fact]
    public void RestoringAContractLeagueWithoutRules_IsRefused()
    {
        League league = TestLeagues.GenerateWithContracts(908);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10), 908);
        Assert.Throws<InvalidOperationException>(() => Season.Restore(s.CreateSave(), rules: null));
    }

    [Fact]
    public void FileWriteAndRead_RoundTrips()
    {
        League league = TestLeagues.GenerateWithContracts(906);
        var s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10), 906);
        SaveGame save = Wrap(s.CreateSave());
        save.PackId = "fictional";
        save.RulesId = "nba-2025-26";
        string path = Path.Combine(Path.GetTempPath(), $"bbm-save-{Guid.NewGuid():N}.json");
        try
        {
            SaveGameFile.Write(path, save);
            SaveGame back = SaveGameFile.Read(path);
            Assert.Equal(SaveGameFile.ToJson(save), SaveGameFile.ToJson(back));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
