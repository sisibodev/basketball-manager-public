using Basketball.Sim.Coaching;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.PlayerMode;

// 육성 모드: 내 선수 만들기, 경기당 성장, 저장, 오프시즌, 은퇴
public sealed class PlayerModeTests
{
    private static readonly MyPlayerSpec Shooter = new("민준", "김", Position.SG, PlayerBuild.Shooter);

    private static (League league, PlayerEntry entry) NewCareer(ulong seed = 903)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        return (league, PlayerCareer.Enter(league, Shooter, seed));
    }

    private static Season NewSeason(League league, int myId, ulong seed = 903, int games = 20) =>
        Season.Create(league, new SeasonOptions(gamesPerTeam: games, myPlayerId: myId, myBuild: Shooter.Build), seed);

    [Fact]
    public void Enter_DraftsMyPlayerAtARandomSlot_WithTheDealForThatSlot()
    {
        var (league, entry) = NewCareer();
        Player me = entry.Player;

        Assert.Equal(PlayerCareer.StartAge, me.Age);
        Assert.Equal(Position.SG, me.Primary);
        Assert.Equal(Math.Min(99, me.Ovr + PlayerCareer.PotentialHeadroom), me.Potential);
        Assert.Equal(entry.TeamId, league.TeamOf(me.Id)!.Id);
        int teams = league.Teams.Count;
        Assert.InRange(entry.PickNumber, 1, league.Rules!.DraftRounds * teams);
        Assert.Equal(1 + (entry.PickNumber - 1) / teams, entry.Round);
        Assert.Equal(entry.Round == 1 ? ContractKind.Rookie : ContractKind.Minimum, league.Contracts.Of(me.Id)!.Kind);
        Assert.InRange(league.Teams[entry.TeamId].Roster.Count, 13, league.Rules!.MaxRoster);
        Assert.Equal(PlayerCareer.Preview(Shooter, 903).Ratings.ToArray(), me.Ratings.ToArray());
        Assert.True(me.Ratings[RatingId.Three] > me.Ratings[RatingId.InsideD], "a shooter build shoots better than he defends inside");
    }

    [Fact]
    public void DraftSlotAndTeam_VaryWithTheSeed()
    {
        var entries = Enumerable.Range(0, 12).Select(i => NewCareer(1000 + (ulong)i).entry).ToList();

        Assert.True(entries.Select(e => e.TeamId).Distinct().Count() > 4, "teams are random");
        Assert.True(entries.Select(e => e.PickNumber).Distinct().Count() > 6, "pick numbers are random");
        Assert.Contains(entries, e => e.Round == 2);
    }

    [Fact]
    public void EveryGame_RaisesOnlyTheStyleAndDrillRatings_WithNoBuildGrowth()
    {
        var (league, entry) = NewCareer();
        Season s = NewSeason(league, entry.Player.Id, games: 82);
        s.SetMyDrills(new[] { TrainingDrill.BlockDrill, TrainingDrill.InsideDefenseDrill, TrainingDrill.RimProtection });
        TacticCardId style = s.TeamStyle(entry.TeamId);

        s.SimulateUntil(SeasonPhase.Playoffs);

        Player after = league.FindPlayer(entry.Player.Id)!;
        var grown = TrainingPlan.StyleRatingsFor(style).Append(RatingId.Block).Append(RatingId.InsideD).ToHashSet();
        foreach (RatingId id in Enum.GetValues<RatingId>())
        {
            int before = entry.Player.Ratings[id], now = after.Ratings[id];
            if (id == RatingId.Block) Assert.True(now > before, $"{id} should grow every day from the drills ({before} -> {now})");
            else if (grown.Contains(id)) Assert.True(now >= before, $"{id} grows only in games I play ({before} -> {now})");
            else Assert.Equal(before, now); // 빌드 강점(3점·미드레인지·자유투)도 훈련하지 않으면 오르지 않는다
        }
        Assert.NotEmpty(s.LastGameGrowth);
        Assert.All(s.LastGameGrowth, g => Assert.Contains(g.Id, grown));
    }

    [Fact]
    public void ThreeSlots_AddUpTheirExp_AndTheGaugeGrowsWithTheRating()
    {
        var drills = new[] { TrainingDrill.ThreeShot, TrainingDrill.CatchAndShoot, TrainingDrill.ShootingTotal };
        Assert.Equal(TrainingDrills.SingleExp + TrainingDrills.ComboExp + TrainingDrills.TotalExp, TrainingDrills.BaseExp(drills, RatingId.Three));
        Assert.Equal(TrainingDrills.ComboExp + TrainingDrills.TotalExp, TrainingDrills.BaseExp(drills, RatingId.FreeThrow));
        Assert.Equal(TrainingDrills.TotalExp, TrainingDrills.BaseExp(drills, RatingId.MidRange));
        Assert.Equal(0, TrainingDrills.BaseExp(drills, RatingId.Block));

        Assert.Equal(175, GameGrowth.ExpCost(59));
        Assert.Equal(225, GameGrowth.ExpCost(60));
        Assert.Equal(300, GameGrowth.ExpCost(75));
        Assert.Equal(400, GameGrowth.ExpCost(80));
        Assert.Equal(525, GameGrowth.ExpCost(95));

        // 19세(×1.5): 3점 특훈 3칸 = 경기당 54 경험치
        Player young = PlayerCareer.Preview(Shooter, 1);
        var allThree = new[] { TrainingDrill.ThreeShot, TrainingDrill.ThreeShot, TrainingDrill.ThreeShot };
        int[] perGame = GameGrowth.ExpPerGame(young, allThree, TacticCardId.SwitchDefense, played: true, 100);
        Assert.Equal(3 * TrainingDrills.SingleExp * 150, perGame[(int)RatingId.Three]);

        // 지금 값부터 게이지 길이대로 한 칸씩 채운 결과와 같다
        int value = young.Ratings[RatingId.Three], exp = perGame[(int)RatingId.Three] * 10, expected = 0;
        while (exp >= GameGrowth.ExpCost(value) * GameGrowth.ExpUnit) { exp -= GameGrowth.ExpCost(value) * GameGrowth.ExpUnit; value++; expected++; }
        int[] projected = GameGrowth.Project(young, perGame, Array.Empty<int>(), 10);
        Assert.Equal(expected, projected[(int)RatingId.Three]);
        Assert.Equal(0, projected[(int)RatingId.Block]);
    }

    [Fact]
    public void DrillCatalog_HasEightLines_EachWithSingleComboAndTotalDrills()
    {
        Assert.Equal(8, TrainingDrills.Lines.Count);
        foreach (TrainingLine line in TrainingDrills.Lines)
        {
            IReadOnlyList<DrillInfo> drills = TrainingDrills.Of(line);
            Assert.Contains(drills, d => d.Kind == DrillKind.Single);
            Assert.Contains(drills, d => d.Kind == DrillKind.Combo);
            Assert.Contains(drills, d => d.Kind == DrillKind.Total);
        }
        var singles = TrainingDrills.All.Where(d => d.Kind == DrillKind.Single).Select(d => Assert.Single(d.Ratings)).ToList();
        Assert.Equal(Enum.GetValues<RatingId>().ToHashSet(), singles.ToHashSet());
        Assert.Equal(singles.Count, singles.Distinct().Count());
        Assert.All(TrainingDrills.All.Where(d => d.Kind == DrillKind.Total), d => Assert.Equal(3, d.Ratings.Count));
        Assert.Equal(Enum.GetValues<TrainingDrill>().Length, TrainingDrills.All.Count);
        Assert.All(TrainingDrills.All, d => Assert.False(string.IsNullOrWhiteSpace(d.Name)));
        Assert.All(Enum.GetValues<LegacyDrill>(), l => Assert.Equal(TrainingDrills.Slots, TrainingDrills.FromLegacy(l).Length));
    }

    [Fact]
    public void Drills_NeedExactlyThreeSlots()
    {
        var (league, entry) = NewCareer();
        Season s = NewSeason(league, entry.Player.Id);
        Assert.Throws<ArgumentException>(() => s.SetMyDrills(new[] { TrainingDrill.ThreeShot }));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetMyDrills(new[] { TrainingDrill.ThreeShot, TrainingDrill.ThreeShot, (TrainingDrill)999 }));
    }

    [Fact]
    public void OldSave_WithOneDrillAndPointCarry_LoadsAsThreeSlotsAndExp()
    {
        var (league, entry) = NewCareer();
        var carry = new int[RatingIds.Count];
        carry[(int)RatingId.Three] = 5000; // 옛 단위: 0.5점
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 40, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id), 11);
        SeasonSave save = s.CreateSave();
        save.State = null;   // 옛 세이브에는 저장 시점 상태가 없다 (다시 진행해서 불러온다)
        save.MyDrills = Array.Empty<TrainingDrill>();
        save.MyDrill = LegacyDrill.BoxOut;
        save.MyExpCarry = Array.Empty<int>();
        save.MyGrowthCarry = carry;

        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = save })).Season,
            league.Rules);

        Assert.Equal(new[] { TrainingDrill.BoxOut, TrainingDrill.OffRebDrill, TrainingDrill.DefRebDrill }, restored.MyDrills);
        int three = entry.Player.Ratings[RatingId.Three];
        Assert.Equal(GameGrowth.ExpCost(three) * GameGrowth.ExpUnit / 2, restored.MyGrowthCarry[(int)RatingId.Three]);
    }

    [Fact]
    public void ChangingDrillMidSeason_AppliesFromTheNextGame_AndSurvivesASave()
    {
        var (league, entry) = NewCareer();
        Season s = NewSeason(league, entry.Player.Id, games: 40);
        Assert.Equal(TrainingDrills.Dedupe(TrainingDrills.DefaultFor(PlayerBuild.Shooter, entry.Player.Primary)), s.MyDrills); // 슈터는 슈팅 종합 2칸으로 시작한다
        PlayUntilMyGame(s, entry.Player.Id);
        Assert.Contains(s.LastGameGrowth, g => g.Id == RatingId.Three);

        s.SetMyDrills(new[] { TrainingDrill.OnBallDefense, TrainingDrill.PerimeterDrill, TrainingDrill.StealDrill });
        Assert.Contains(s.LastGameGrowth, g => g.Id == RatingId.Three); // 이미 치른 경기는 그대로
        PlayUntilMyGame(s, entry.Player.Id);
        Assert.Contains(s.LastGameGrowth, g => g.Id == RatingId.Steal);
        if (!TrainingPlan.StyleRatingsFor(s.TeamStyle(entry.TeamId)).Contains(RatingId.Three)) Assert.DoesNotContain(s.LastGameGrowth, g => g.Id == RatingId.Three);
        PlayUntilMyGame(s, entry.Player.Id);
        Assert.Contains(s.LastGameGrowth, g => g.Id == RatingId.Steal);
        Assert.Equal(new[] { TrainingDrill.OnBallDefense, TrainingDrill.PerimeterDrill, TrainingDrill.StealDrill }, s.MyDrills);

        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() };
        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, league.Rules);
        Assert.Equal(new[] { TrainingDrill.OnBallDefense, TrainingDrill.PerimeterDrill, TrainingDrill.StealDrill }, restored.MyDrills);
        Assert.Equal(s.MyPlayer!.Ratings.ToArray(), restored.MyPlayer!.Ratings.ToArray());
        Assert.Equal(s.MyGrowthCarry, restored.MyGrowthCarry);
    }

    [Fact]
    public void OldSave_WithATrainingFocus_StillLoads_AsTheMatchingTotalDrill()
    {
        var (league, entry) = NewCareer();
        Season s = NewSeason(league, entry.Player.Id);
        s.Start();
        for (int i = 0; i < 5; i++) s.SimulateDay();
        SeasonSave save = s.CreateSave();
        // 옛 세이브: 내 선수 훈련 분야를 선수별 훈련 기록(PlayerTraining)으로 남겼고 MyDrill 칸·저장 시점 상태가 없었다
        save.State = null;
        save.MyDrill = null;
        save.MyDrills = Array.Empty<TrainingDrill>();
        save.Actions = save.Actions.Append(new SeasonActionSave
        {
            Day = save.Day, Kind = SeasonActionKind.PlayerTraining, PlayerId = entry.Player.Id, Focus = TrainingFocus.Rebounding,
        }).ToArray();

        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = save })).Season,
            league.Rules);

        Assert.Equal(new[] { TrainingDrill.ReboundingTotal, TrainingDrill.ReboundingTotal, TrainingDrill.ReboundingTotal }, restored.MyDrills);
        Assert.Equal(s.MyPlayer!.Ratings.ToArray(), restored.MyPlayer!.Ratings.ToArray());
        PlayUntilMyGame(restored, entry.Player.Id);
        Assert.Contains(restored.LastGameGrowth, g => g.Id == RatingId.OffReb);
    }

    [Fact]
    public void Drill_CarriesIntoTheNextSeason_ThroughOptionsAndSave()
    {
        var (league, entry) = NewCareer(905);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id), 905);
        var clutch = new[] { TrainingDrill.ClutchDrill, TrainingDrill.MentalToughness, TrainingDrill.GameManagement };
        s.SetMyDrills(clutch);
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 7);
        off.RunToEnd();

        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20, myPlayerId: entry.Player.Id, myDrills: s.MyDrills));
        Assert.Equal(clutch, next.MyDrills);
        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = next.CreateSave() };
        Assert.Equal(clutch, Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, league.Rules).MyDrills);
    }

    [Fact]
    public void ManagerMode_HasNoDrill()
    {
        Season s = Season.Create(TestLeagues.GenerateWithContracts(903), new SeasonOptions(gamesPerTeam: 20, humanTeamId: 0), 903);
        Assert.Throws<InvalidOperationException>(() => s.SetMyDrills(new[] { TrainingDrill.ThreeShot, TrainingDrill.ThreeShot, TrainingDrill.ThreeShot }));
    }

    [Fact]
    public void EveryBuildAndPosition_StartsAtOvr62_WithPotentialPlus22()
    {
        foreach (PlayerBuild build in Enum.GetValues<PlayerBuild>())
        {
            foreach (Position pos in Enum.GetValues<Position>())
            {
                for (ulong seed = 1; seed <= 8; seed++)
                {
                    var spec = new MyPlayerSpec("", "테스트", pos, build, seed % 2 == 0 ? null : 200);
                    Player p = PlayerCareer.Preview(spec, seed);
                    Assert.InRange(p.Ovr, PlayerCareer.StartOvr - 1, PlayerCareer.StartOvr + 1);
                    Assert.Equal(p.Ovr + 22, p.Potential);
                    Assert.Equal(PlayerCareer.StartAge, p.Age);
                }
            }
        }
    }

    private static void PlayUntilMyGame(Season s, int myId)
    {
        while (!s.SimulateDay().Any(r => r.Home.Lines.Concat(r.Away.Lines).Any(l => l.Player.Id == myId))) { }
    }

    [Fact]
    public void TeamStyles_CarryIntoTheNextSeason_AndThroughASave()
    {
        var (league, entry) = NewCareer(905);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id), 905);
        var styles = s.TeamStyles.ToArray();
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 7);
        off.RunToEnd();

        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20, myPlayerId: entry.Player.Id, teamStyles: s.TeamStyles, rulesVersion: SeasonRules.PlayStyles));
        Assert.Equal(styles, next.TeamStyles);
        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = next.CreateSave() };
        Assert.Equal(styles, Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, league.Rules).TeamStyles);
    }

    [Fact]
    public void TeamStyles_AreReviewedForTheNewRoster_AndStayTheSameThroughASave()
    {
        var (league, entry) = NewCareer(905);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id), 905);
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 7);
        off.RunToEnd();
        var expected = league.Teams.Select(t => AiCoach.RefreshStyle(t, league.Teams, s.TeamStyles[t.Id], true)).ToArray();

        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20, myPlayerId: entry.Player.Id, teamStyles: s.TeamStyles));

        Assert.Equal(expected, next.TeamStyles);
        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = next.CreateSave() };
        Assert.Equal(expected, Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, league.Rules).TeamStyles);
    }

    [Fact]
    public void GrowthPerGame_FollowsAgeAndPlayingTime_NotPotential()
    {
        Player young = PlayerCareer.Preview(Shooter, 1);
        int unit = GameGrowth.StyleExp * GameGrowth.ExpUnit;
        Assert.Equal(unit * 150 / 100, GameGrowth.PerGame(GameGrowth.StyleExp, young, played: true, 100));
        Assert.Equal(unit * 150 / 100 * GameGrowth.DidNotPlayPct / 100, GameGrowth.PerGame(GameGrowth.StyleExp, young, played: false, 100));
        Player capped = young.Developed(30, young.Ratings, young.Ovr);
        Assert.Equal(unit * 35 / 100, GameGrowth.PerGame(GameGrowth.StyleExp, capped, true, 100)); // 육성 모드는 잠재력 제한이 없다
        Assert.Equal(unit * 50 / 100, GameGrowth.PerGame(GameGrowth.StyleExp, capped, true, 100, legacy: true));
        Assert.Equal(2 * GameGrowth.PerGame(TrainingDrills.SingleExp, young, true, 100), GameGrowth.PerGame(TrainingDrills.SingleExp, young, true, 200));
    }

    [Theory]
    [InlineData(19, 150)]
    [InlineData(25, 150)]
    [InlineData(26, 100)]
    [InlineData(27, 100)]
    [InlineData(28, 70)]
    [InlineData(30, 70)]
    [InlineData(31, 40)]
    [InlineData(37, 40)]
    public void GentleAgeCurve_SlowsDownStepByStep(int age, int expectedPct)
    {
        Assert.Equal(expectedPct, GameGrowth.AgePct(age, curve: AgeCurve.Gentle));
    }

    [Theory]
    [InlineData(SeasonRules.RoleBasedPlay, AgeCurve.Standard, 60)]
    [InlineData(SeasonRules.PlayStyles, AgeCurve.FastYouth, 60)]
    [InlineData(SeasonRules.QuarterlyCoaching, AgeCurve.FastYouth, 60)]
    [InlineData(SeasonRules.GrowthBoost, AgeCurve.Gentle, 100)]
    public void AgeCurve_FollowsTheSeasonRules_SoOldSavesKeepTheirGrowth(int rules, AgeCurve expected, int pctAt26)
    {
        var options = new SeasonOptions(rulesVersion: rules);

        Assert.Equal(expected, options.AgeCurve);
        Assert.Equal(pctAt26, GameGrowth.AgePct(26, curve: options.AgeCurve));
    }

    [Fact]
    public void GentleAgeCurve_RaisesAVeteransStyleAndDrillExp()
    {
        Player young = PlayerCareer.Preview(Shooter, 1);
        Player veteran = young.Developed(30, young.Ratings, young.Ovr);
        var drills = new[] { TrainingDrill.MidRangeShot, TrainingDrill.BoxOut, TrainingDrill.OffRebDrill };
        int style = (int)TrainingPlan.StyleRatingsFor(TacticCardId.ThreePointFocus)[0];
        int drill = (int)RatingId.MidRange;

        Assert.Equal(GameGrowth.BoostedStyleExp * GameGrowth.ExpUnit * 70 / 100, GameGrowth.StyleExpPerGame(veteran, TacticCardId.ThreePointFocus, true, 100, SeasonRules.GrowthBoost)[style]);
        Assert.Equal(GameGrowth.StyleExp * GameGrowth.ExpUnit * 35 / 100, GameGrowth.StyleExpPerGame(veteran, TacticCardId.ThreePointFocus, true, 100, SeasonRules.QuarterlyCoaching)[style]);
        Assert.True(GameGrowth.DrillExpPerDay(veteran, drills, 100, 100, null, AgeCurve.Gentle)[drill] > GameGrowth.DrillExpPerDay(veteran, drills, 100, 100, null, AgeCurve.FastYouth)[drill]);
    }

    [Fact]
    public void TeamStyleExp_IsTwelveFromRuleSeven_AndStaysSixForOldSaves()
    {
        Assert.Equal(12, GameGrowth.StyleExpFor(SeasonRules.GrowthBoost));
        Assert.Equal(6, GameGrowth.StyleExpFor(SeasonRules.QuarterlyCoaching));
    }

    [Fact]
    public void TwoManGame_GrowsDribbleAndPass_OnlyFromRuleSeven()
    {
        Assert.Equal(new[] { RatingId.Dribble, RatingId.Pass }, TrainingPlan.StyleRatingsFor(TacticCardId.TwoManGame, SeasonRules.GrowthBoost));
        Assert.Empty(TrainingPlan.StyleRatingsFor(TacticCardId.TwoManGame, SeasonRules.QuarterlyCoaching));

        Player me = PlayerCareer.Preview(Shooter, 1);
        Assert.True(GameGrowth.StyleExpPerGame(me, TacticCardId.TwoManGame, true, 100, SeasonRules.GrowthBoost)[(int)RatingId.Pass] > 0);
        Assert.All(GameGrowth.StyleExpPerGame(me, TacticCardId.TwoManGame, true, 100, SeasonRules.QuarterlyCoaching), e => Assert.Equal(0, e));
    }

    [Fact]
    public void SaveAndRestore_ReplaysMyPlayersGrowth()
    {
        var (league, entry) = NewCareer();
        Season s = NewSeason(league, entry.Player.Id);
        s.Start();
        s.SetMyDrills(new[] { TrainingDrill.BoxOut, TrainingDrill.OffRebDrill, TrainingDrill.DefRebDrill });
        for (int i = 0; i < 25; i++) s.SimulateDay();

        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() };
        Season restored = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season, league.Rules);

        Assert.Equal(entry.Player.Id, restored.MyPlayerId);
        Assert.Equal(new[] { TrainingDrill.BoxOut, TrainingDrill.OffRebDrill, TrainingDrill.DefRebDrill }, restored.MyDrills);
        Assert.Equal(s.MyPlayer!.Ratings.ToArray(), restored.MyPlayer!.Ratings.ToArray());
        Assert.Equal(s.MyGrowthCarry, restored.MyGrowthCarry);
        Assert.Equal(s.RegularSeasonScores, restored.RegularSeasonScores);
    }

    [Fact]
    public void Offseason_AgesMyPlayer_WithoutAgeGrowth_AndKeepsHimInTheLeague()
    {
        var (league, entry) = NewCareer(905);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id), 905);
        s.SimulateToEnd();
        Player before = league.FindPlayer(entry.Player.Id)!;

        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 7);
        off.RunToEnd();

        Player after = league.FindPlayer(entry.Player.Id)!;
        Assert.Equal(before.Age + 1, after.Age);
        Assert.Equal(before.Ratings.ToArray(), after.Ratings.ToArray());
        Assert.NotNull(league.TeamOf(after.Id));
        Assert.False(off.MyPlayerShouldRetire);

        Season next = off.StartNextSeason(new SeasonOptions(gamesPerTeam: 20, myPlayerId: after.Id, myGrowthCarry: s.MyGrowthCarry));
        Assert.Equal(s.MyGrowthCarry, next.MyGrowthCarry);
    }

    [Fact]
    public void Retirement_ComesWithAgeOrDecline()
    {
        Player p = PlayerCareer.Preview(Shooter, 3);
        Assert.False(PlayerCareer.ShouldRetire(p));
        Assert.True(PlayerCareer.ShouldRetire(p.Developed(PlayerCareer.RetireAge, p.Ratings, p.Potential)));
        Assert.Equal(p.Ovr < PlayerCareer.RetireOvr, PlayerCareer.ShouldRetire(p.Developed(PlayerCareer.DeclineRetireAge, p.Ratings, p.Potential)));
    }

    [Fact]
    public void TeamStyles_AreFixedFromTheRoster_AndTheHumanStyleWins()
    {
        League league = TestLeagues.GenerateWithContracts(903);
        var a = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, humanTeamId: 0), 903);
        var b = Season.Create(TestLeagues.GenerateWithContracts(903), new SeasonOptions(gamesPerTeam: 20), 1);

        Assert.Equal(league.Teams.Select(t => a.TeamStyle(t.Id)), league.Teams.Select(t => b.TeamStyle(t.Id)));
        Assert.True(league.Teams.Select(t => a.TeamStyle(t.Id)).Distinct().Count() > 1, "teams have different styles");
        a.HumanPlan = TacticPlan.WholeGame(TacticCardId.SwitchDefense);
        Assert.Equal(TacticCardId.SwitchDefense, a.TeamStyle(0));
    }

    [Fact]
    public void ManagerMode_RefusesAPlayerModeOptionMix()
    {
        Assert.Throws<ArgumentException>(() => new SeasonOptions(humanTeamId: 0, myPlayerId: 5));
    }

    [Fact]
    public void CareerSeasonLine_MinutesPerGame_IsInTenthsOfAMinute()
    {
        // 10경기 152분 = 경기당 15.2분 (TimeDs는 0.1초 단위)
        var line = new CareerSeasonLine { Games = 10, TimeDs = 152 * 600 };

        Assert.Equal(152, line.MinutesTenths);
    }
}
