using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 규칙 판 35 (2026-11-16 사용자): 홈·원정 강세 컨디션 ±3%p, 통증(결장 없이 3경기 능력치 −5%), 종합 75 이상 은퇴 배수 완화
public sealed class HomeAwayFormTests
{
    private const int Seed = 412;
    private const int Games = 40;

    private static Season NewSeason(int rules) =>
        Season.Create(TestLeagues.GenerateWithContracts(Seed), new SeasonOptions(gamesPerTeam: Games, rulesVersion: rules), Seed);

    private static Season Played(int rules, int days)
    {
        Season s = NewSeason(rules);
        for (int d = 0; d < days && s.Phase <= SeasonPhase.RegularSeason; d++) s.SimulateDay();
        return s;
    }

    // ── 은퇴 ──

    [Theory]
    [InlineData(33, 87, false, 120)]      // 8% × 0.15 (판 34는 4%)
    [InlineData(37, 92, false, 360)]      // 36% × 0.1
    [InlineData(37, 78, false, 1440)]     // 36% × 0.4
    [InlineData(37, 72, false, 5040)]     // 70~74는 그대로 ×1.4
    [InlineData(37, 82, true, 450)]       // 36% × 0.25, 계약이 남으면 절반
    [InlineData(43, 99, false, 10000)]    // 43세 이상은 그대로 은퇴
    public void StarLongevity_LowersOnlyStarterLevelOdds(int age, int ovr, bool underContract, int expected)
    {
        Assert.Equal(expected, RetirementOdds.ChanceBp(age, ovr, underContract, starLongevity: true));
    }

    [Fact]
    public void OldRules_KeepTheirRetirementOdds()
    {
        Assert.Equal(400, RetirementOdds.ChanceBp(33, 87, false));
        Assert.Equal(1080, RetirementOdds.ChanceBp(37, 92, false, starLongevity: false));
    }

    // ── 홈·원정 강세 ──

    private static TeamRecord Record(int homeW, int homeL, int awayW, int awayL)
    {
        var standings = new Standings(TestLeagues.Generate(3));
        const int us = 0, them = 1;
        for (int i = 0; i < homeW; i++) standings.Record(us, them, 100, 90);
        for (int i = 0; i < homeL; i++) standings.Record(us, them, 90, 100);
        for (int i = 0; i < awayW; i++) standings.Record(them, us, 90, 100);
        for (int i = 0; i < awayL; i++) standings.Record(them, us, 100, 90);
        return standings.Of(us);
    }

    [Fact]
    public void Strength_NeedsTwentyGames_HomeNeedsAGapOf250_AwayJustNeedsToMatchHome()
    {
        Assert.Equal(HomeAwayStrength.None, HomeAwayForm.Of(Record(10, 0, 0, 9)));   // 19경기: 아직
        Assert.Equal(HomeAwayStrength.Home, HomeAwayForm.Of(Record(8, 2, 5, 5)));    // .800 vs .500
        Assert.Equal(HomeAwayStrength.Away, HomeAwayForm.Of(Record(4, 6, 7, 3)));    // .400 vs .700
        Assert.Equal(HomeAwayStrength.None, HomeAwayForm.Of(Record(6, 4, 5, 5)));    // .600 vs .500
        Assert.Equal(HomeAwayStrength.None, HomeAwayForm.Of(Record(7, 3, 5, 5)));    // .700 vs .500: 홈 .200 차이는 아직
        Assert.Equal(HomeAwayStrength.Away, HomeAwayForm.Of(Record(5, 5, 5, 5)));    // 원정이 홈과 같으면 원정 강세
        Assert.Equal(300, HomeAwayForm.ConditionDeltaBp(HomeAwayStrength.Home, atHome: true));
        Assert.Equal(-300, HomeAwayForm.ConditionDeltaBp(HomeAwayStrength.Home, atHome: false));
        Assert.Equal(300, HomeAwayForm.ConditionDeltaBp(HomeAwayStrength.Away, atHome: false));
        Assert.Equal(0, HomeAwayForm.ConditionDeltaBp(HomeAwayStrength.None, atHome: true));
    }

    [Fact]
    public void Season_HasStrongTeams_OnlyWithTheNewRules()
    {
        Season now = Played(SeasonRules.HomeAwayForm, 60);
        Season old = Played(SeasonRules.AbilityRetirement, 60);
        Assert.Contains(now.League.Teams, t => now.StrengthOf(t.Id) != HomeAwayStrength.None);
        Assert.All(old.League.Teams, t => Assert.Equal(HomeAwayStrength.None, old.StrengthOf(t.Id)));
    }

    // ── 통증 ──

    [Fact]
    public void Pain_ShowsUp_IsNotAnAbsence_AndIsSavedWithTheSeason()
    {
        Season s = NewSeason(SeasonRules.HomeAwayForm);
        int hurtId = -1;
        for (int d = 0; d < 200 && hurtId < 0 && s.Phase <= SeasonPhase.RegularSeason; d++)
        {
            s.SimulateDay();
            hurtId = s.League.Teams.SelectMany(t => s.HurtPlayers(t.Id)).DefaultIfEmpty(-1).First();
        }
        Assert.True(hurtId >= 0, "a pain within the season");
        Assert.InRange(s.PainGamesLeft(hurtId), 1, PlayingHurt.Games);
        Assert.DoesNotContain(hurtId, s.InjuredPlayers(s.League.TeamOf(hurtId)!.Id));   // 결장 명단에는 없다

        string json = SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() });
        SeasonSave withState = SaveGameFile.FromJson(json).Season;
        SeasonSave legacy = SaveGameFile.FromJson(json).Season;
        legacy.State = null;
        foreach (Season restored in new[] { Season.Restore(withState, s.League.Rules), Season.Restore(legacy, s.League.Rules) })
        {
            Assert.Equal(s.PainGamesLeft(hurtId), restored.PainGamesLeft(hurtId));
        }
    }

    [Fact]
    public void OldRules_HaveNoPain()
    {
        Season old = Played(SeasonRules.AbilityRetirement, 80);
        Assert.All(old.League.Teams, t => Assert.Empty(old.HurtPlayers(t.Id)));
    }

    [Fact]
    public void Pain_LowersTheShownOvr_ByAboutFivePercent()
    {
        Player p = TestLeagues.Generate(5).Teams[0].Roster.OrderByDescending(x => x.DisplayOvr).First();
        Assert.InRange(p.DisplayOvr - PlayingHurt.DisplayOvr(p), 2, 8);
    }

    [Fact]
    public void NewRules_AreTheSameEachTime()
    {
        Season a = Played(SeasonRules.HomeAwayForm, 50), b = Played(SeasonRules.HomeAwayForm, 50);
        Assert.Equal(string.Join(",", a.Standings.All.Select(r => $"{r.Wins}-{r.Losses}")), string.Join(",", b.Standings.All.Select(r => $"{r.Wins}-{r.Losses}")));
        Assert.Equal(string.Join(",", a.League.Teams.SelectMany(t => a.HurtPlayers(t.Id))), string.Join(",", b.League.Teams.SelectMany(t => b.HurtPlayers(t.Id))));
    }
}
