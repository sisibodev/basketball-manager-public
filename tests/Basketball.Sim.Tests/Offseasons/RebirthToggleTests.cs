using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Offseasons;

// 환생 켜기/끄기 (2026-11-13): 끄면 오프시즌에 환생(황금 세대) 신인이 없고 환생 카운터도 그대로.
// 시즌 중에 바꾸면 그 시즌 뒤 오프시즌부터 적용되고, 세이브에 남는다 (필드가 없는 옛 세이브 = 켜짐)
public sealed class RebirthToggleTests
{
    private const int Seed = 71;
    private const int SureRebirth = 40;   // 이만큼 환생이 없었으면 다음 오프시즌은 100%

    private static League LeagueWithLegends()
    {
        League league = TestLeagues.GenerateWithContracts(Seed);
        for (int i = 0; i < 12; i++)
        {
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = 100000 + i, FirstName = "Legend" + i, LastName = "Old", Primary = (Position)(i % 5), HeightCm = 200, PeakOvr = 95,
                Strengths = new[] { RatingId.Three, RatingId.Pass, RatingId.Speed },
            });
        }
        league.SeasonsSinceRebirth = SureRebirth;
        return league;
    }

    private static Season NewSeason(League league, bool rebirth) =>
        Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.GoldenGenerations, rebirth: rebirth), Seed);

    private static Offseason RunOffseason(Season s)
    {
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: Seed);
        off.RunToEnd();
        return off;
    }

    [Fact]
    public void Rebirth_IsOnByDefault()
    {
        Assert.True(new SeasonOptions().Rebirth);
        Assert.True(new SeasonSave().Rebirth);
        Assert.True(Season.Create(TestLeagues.Generate(1, teamCount: 2), new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2), 1).Rebirth);
    }

    [Fact]
    public void RebirthOff_BringsNobodyBack_AndKeepsTheCounter()
    {
        League league = LeagueWithLegends();
        Offseason off = RunOffseason(NewSeason(league, rebirth: false));

        Assert.Empty(off.RebornRookies);
        Assert.Null(off.RebornRookie);
        Assert.DoesNotContain(off.DraftResults, d => d.Reborn);
        Assert.DoesNotContain(league.HallOfFame, e => e.Reborn);
        Assert.Equal(SureRebirth, league.SeasonsSinceRebirth);   // 꺼져 있는 동안은 환생 확률이 쌓이지 않는다
        OffseasonHelpers.AssertLeagueIsValid(league);
    }

    [Fact]
    public void RebirthOn_StillBringsLegendsBack()
    {
        League league = LeagueWithLegends();
        Offseason off = RunOffseason(NewSeason(league, rebirth: true));

        Assert.InRange(off.RebornRookies.Count, 2, 5);
        Assert.Equal(0, league.SeasonsSinceRebirth);
    }

    [Fact]
    public void TurningRebirthOff_DuringTheSeason_AppliesAtTheNextOffseason()
    {
        League league = LeagueWithLegends();
        Season s = NewSeason(league, rebirth: true);
        s.SimulateDay();
        s.SetRebirth(false);

        Offseason off = RunOffseason(s);

        Assert.Empty(off.RebornRookies);
        Assert.Equal(SureRebirth, league.SeasonsSinceRebirth);
    }

    private static string Json(Season s) => SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RebirthChoice_SurvivesASaveRoundTrip(bool withState)
    {
        League league = TestLeagues.GenerateWithContracts(Seed);
        Season s = NewSeason(league, rebirth: true);
        s.SimulateDay();
        s.SetRebirth(false);   // 시즌 중에 끈 값이 저장된다

        SeasonSave save = SaveGameFile.FromJson(Json(s)).Season;
        if (!withState) save.State = null;   // 옛 방식(다시 진행해서 불러오기)도 같은 값
        Season loaded = Season.Restore(save, league.Rules);

        Assert.False(loaded.Rebirth);
        Assert.False(loaded.Options.Rebirth);
    }

    [Fact]
    public void OldSave_WithoutTheField_LoadsWithRebirthOn()
    {
        League league = TestLeagues.GenerateWithContracts(Seed);
        Season s = NewSeason(league, rebirth: false);
        string json = Json(s);
        Assert.Contains("\"rebirth\":false", json);

        SeasonSave old = SaveGameFile.FromJson(json.Replace("\"rebirth\":false,", "")).Season;
        Assert.True(Season.Restore(old, league.Rules).Rebirth);
    }
}
