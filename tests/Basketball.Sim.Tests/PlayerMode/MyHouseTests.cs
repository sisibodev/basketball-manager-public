using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Offseasons;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.PlayerMode;

// 내 집과 훈련 도구: 집에 놓은 도구의 훈련은 경험치 +25%, 같은 훈련은 한 칸에만
public sealed class MyHouseTests
{
    private static readonly MyPlayerSpec Shooter = new("민준", "김", Position.SG, PlayerBuild.Shooter);

    [Fact]
    public void Skills_Catalog_HasEightLines_AndUniqueNames()
    {
        Assert.Equal(Enum.GetValues<SkillId>().Length, SkillCatalog.All.Count);
        Assert.Equal(SkillCatalog.All.Count, SkillCatalog.All.Select(s => s.Name).Distinct().Count());
        Assert.Equal(TrainingDrills.Lines.Count, SkillCatalog.All.Select(s => s.Line).Distinct().Count());
        Assert.Equal(0, SkillCatalog.PriceOfNext(2));
        Assert.Equal(5_000_000, SkillCatalog.PriceOfNext(3));
        Assert.Equal(60_000_000, SkillCatalog.PriceOfNext(7));
        Assert.Null(SkillCatalog.PriceOfNext(8));
    }

    [Theory]
    [InlineData(90, 5)]
    [InlineData(85, 4)]
    [InlineData(80, 3)]
    [InlineData(75, 2)]
    [InlineData(74, 1)]
    public void LeagueSkillCount_FollowsDisplayOvr(int ovr, int count)
    {
        Assert.Equal(count, SkillCatalog.CountFor(ovr));
    }

    [Fact]
    public void LeagueSkills_AreAssignedOnce_AndStayTheSameAfterASave()
    {
        League league = TestLeagues.GenerateWithContracts(903);
        Player me = PlayerCareer.Enter(league, Shooter, 903).Player;
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, myPlayerId: me.Id, myBuild: Shooter.Build), 903);
        Assert.All(league.Teams.SelectMany(t => t.Roster).Where(p => p.Id != me.Id), p => Assert.Equal(SkillCatalog.CountFor(p.RulesOvr), p.Skills.Count));
        Assert.Empty(league.FindPlayer(me.Id)!.Skills);

        s.SetMySkills(new[] { SkillId.FireThree, SkillId.HotHand });
        s.SimulateDay();
        Season loaded = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() })).Season, league.Rules);
        Assert.Equal(new[] { SkillId.FireThree, SkillId.HotHand }, loaded.MyPlayer!.Skills.ToArray());
        Assert.Equal(s.RegularSeasonScores, loaded.RegularSeasonScores);
        foreach (Player p in league.Teams.SelectMany(t => t.Roster)) Assert.Equal(p.Skills.ToArray(), loaded.League.FindPlayer(p.Id)!.Skills.ToArray());
    }

    [Fact]
    public void Skills_HelpTheirOwner_OnTheCourt()
    {
        double MakePct(ulong seed, params SkillId[] skills)
        {
            League l = TestLeagues.GenerateWithContracts(seed);
            Team t = l.Teams[0];
            Player star = t.Roster.OrderByDescending(p => p.Ovr).First();
            l.ReplacePlayer(star.WithSkills(skills));
            long fg = 0, fga = 0;
            for (int i = 0; i < 200; i++)
            {
                GameResult r = GameSimulator.Simulate(new GameSetup(t, l.Teams[1 + i % (l.Teams.Count - 1)], 5000 + (ulong)i));
                PlayerLine line = r.Home.Lines.First(x => x.Player.Id == star.Id);
                fg += line.Fgm;
                fga += line.Fga;
            }
            return fg * 100.0 / fga;
        }

        // 한 리그는 운의 영향이 커서 세 리그 평균으로 본다
        ulong[] seeds = { 66, 67, 68 };
        double with = seeds.Average(s => MakePct(s, SkillId.FireThree, SkillId.MidRangeMaster, SkillId.InsideFinisher));
        double without = seeds.Average(s => MakePct(s));
        Assert.True(with > without + 1.5, $"{without:0.0}% -> {with:0.0}%");
    }

    [Fact]
    public void HallOfFame_TakesStarsAndMvps_AndARebornRookieKeepsTheLegacy()
    {
        Assert.True(HallOfFame.Qualifies(92, 0));
        Assert.True(HallOfFame.Qualifies(80, 1));
        Assert.False(HallOfFame.Qualifies(91, 0));

        var entry = new HallEntry { FirstName = "Blake", LastName = "Coleman", Primary = Position.SG, HeightCm = 195, Strengths = new[] { RatingId.Three, RatingId.Clutch, RatingId.Speed }, Skills = new[] { SkillId.FireThree, SkillId.HotHand, SkillId.Lockdown, SkillId.IceVeins, SkillId.Leadership } };
        Player rookie = HallOfFame.Rookie(entry, new Rng(5), 777);
        Assert.Equal(HallOfFame.RebirthAge, rookie.Age);
        Assert.Equal("Blake Coleman", rookie.Name);
        Assert.Equal(entry.Skills, rookie.Skills.ToArray());
        Assert.True(Ovr.RulesScale(rookie.Potential) >= HallOfFame.RebirthPotential);
        Assert.True(rookie.Reborn);
        Assert.Equal(entry.Skills, SkillCatalog.Updated(rookie).ToArray());
    }

    [Fact]
    public void Dedupe_ReplacesRepeatsWithinTheSameLine()
    {
        TrainingDrill[] fixedUp = TrainingDrills.Dedupe(new[] { TrainingDrill.ThreeShot, TrainingDrill.ThreeShot, TrainingDrill.ThreeShot });

        Assert.Equal(3, fixedUp.Distinct().Count());
        Assert.Equal(TrainingDrill.ThreeShot, fixedUp[0]);
    }

    [Theory]
    [InlineData(TrainingDrill.ThreeShot)]        // 단일
    [InlineData(TrainingDrill.BallHandling)]     // 복합
    [InlineData(TrainingDrill.ShootingTotal)]    // 종합
    public void Gear_AddsExactlyAQuarter_ForEveryKindOfDrill(TrainingDrill drill)
    {
        League league = TestLeagues.GenerateWithContracts(903);
        Player me = PlayerCareer.Enter(league, Shooter, 903).Player;
        var drills = new[] { drill, TrainingDrill.BlockDrill, TrainingDrill.StrengthDrill };

        int[] plain = GameGrowth.DrillExpPerDay(me, drills, 100, 100);
        int[] geared = GameGrowth.DrillExpPerDay(me, drills, 100, 100, new[] { drill });

        foreach (RatingId id in TrainingDrills.Get(drill).Ratings)
        {
            Assert.True(plain[(int)id] > 0);
            Assert.Equal(plain[(int)id] * 5 / 4, geared[(int)id]);
        }
        Assert.Equal(plain[(int)RatingId.Block], geared[(int)RatingId.Block]);
    }

    [Fact]
    public void EveryDrill_HasItsOwnGearName_AndHousesGetBigger()
    {
        TrainingDrill[] all = Enum.GetValues<TrainingDrill>();

        Assert.Equal(all.Length, all.Select(MyHouse.GearName).Distinct().Count());
        Assert.Equal(0, MyHouse.SlotsAt(0));
        for (int level = 1; level <= MyHouse.Tiers.Count; level++)
        {
            Assert.True(MyHouse.SlotsAt(level) > MyHouse.SlotsAt(level - 1));
        }
        Assert.Equal(all.Length, MyHouse.Tiers[^1].Slots);
    }

    [Fact]
    public void Gear_MakesMyPlayerGrowFaster_AndSurvivesASave()
    {
        var results = new List<(Season season, int rating)>();
        foreach (bool gear in new[] { false, true })
        {
            League league = TestLeagues.GenerateWithContracts(903);
            Player me = PlayerCareer.Enter(league, Shooter, 903).Player;
            Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, myPlayerId: me.Id, myBuild: Shooter.Build), 903);
            s.SetMyDrills(new[] { TrainingDrill.ThreeShot, TrainingDrill.BlockDrill, TrainingDrill.StrengthDrill });
            if (gear) s.SetMyGear(new[] { TrainingDrill.ThreeShot });
            s.SimulateUntil(SeasonPhase.Playoffs);
            results.Add((s, TotalExp(s, RatingId.Three)));
        }

        Season geared = results[1].season;
        Assert.True(results[1].rating > results[0].rating, "gear adds exp");

        Season loaded = Season.Restore(SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = geared.CreateSave() })).Season, geared.League.Rules);
        Assert.Equal(geared.MyGear, loaded.MyGear);
        Assert.Equal(geared.MyGrowthCarry, loaded.MyGrowthCarry);
    }

    // 쌓인 경험치 (능력치 점수 + 남은 누적치를 하나로)
    private static int TotalExp(Season s, RatingId id) => s.MyPlayer!.Ratings[id] * 1_000_000 + s.MyGrowthCarry[(int)id];
}
