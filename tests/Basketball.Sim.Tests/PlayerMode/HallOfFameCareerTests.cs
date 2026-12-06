using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.PlayerMode;

// 육성 모드 명예의 전당: 여러 시즌을 저장→불러오기(상태 있음 / 옛 방식 다시 진행)로 이어 가도 명단이 그대로 남는다
// (PlayerCareerSession.FinishSeason과 같은 흐름: Offseason.Begin(-1) → RunToEnd → StartNextSeason(PlayerModeCurrent))
public sealed class HallOfFameCareerTests
{
    private const int Games = 4;
    private const int Seasons = 4;
    private const int MidSeasonDays = 3;
    private readonly ITestOutputHelper _output;

    public HallOfFameCareerTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string Hall(League league) => string.Join(";", league.HallOfFame.Select(e =>
        $"{e.PlayerId}|{e.LastName}|{e.RetiredSeason}|{e.Seasons}|{e.PeakOvr}|{e.Mvps}|{e.Reborn}|{string.Join(",", e.Skills)}"));

    private static SeasonOptions Options(int me, int rules) =>
        new SeasonOptions(gamesPerTeam: Games, playoffTeamsPerConference: 2, myPlayerId: me, rulesVersion: rules);

    // 저장했다 불러온 시즌 (withState = false면 State를 지워 옛 세이브처럼 시즌 시작 리그부터 다시 진행한다)
    private static Season Reload(Season s, bool withState)
    {
        var save = new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() };
        SeasonSave saved = SaveGameFile.FromJson(SaveGameFile.ToJson(save)).Season;
        if (!withState) saved.State = null;
        Season loaded = Season.Restore(saved, s.League.Rules);

        Assert.Equal(Hall(s.League), Hall(loaded.League));
        Assert.Equal(s.League.SeasonsSinceRebirth, loaded.League.SeasonsSinceRebirth);
        Assert.Equal(s.League.Careers.Count, loaded.League.Careers.Count);
        return loaded;
    }

    // 상위 선수 몇 명을 노장으로 만들어 첫 오프시즌부터 명예의 전당에 오르게 한다
    private static (League league, int me) NewCareer(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        foreach (Player p in league.Teams.SelectMany(t => t.Roster).OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).Take(6).ToList())
        {
            league.TeamOf(p.Id)!.Replace(p.Developed(38, p.Ratings, p.Potential));
        }
        Player me = league.Teams[0].Roster.OrderBy(p => p.Age).ThenBy(p => p.Id).First();
        return (league, me.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HallOfFame_SurvivesSaveAndLoad_AcrossPlayerModeSeasons(bool withState)
    {
        const ulong seed = 515;
        var (league, me) = NewCareer(seed);
        Season season = Season.Create(league, Options(me, SeasonRules.PlayerModeCurrent), seed);
        var seen = new List<int>();
        for (int year = 1; year <= Seasons; year++)
        {
            season = Reload(season, withState);                                   // 시즌 시작 저장
            for (int d = 0; d < MidSeasonDays; d++) season.SimulateDay();
            season = Reload(season, withState);                                   // 시즌 중 저장
            season.SimulateToEnd();
            season = Reload(season, withState);                                   // 시즌 끝 저장 (오프시즌 전)

            Offseason off = Offseason.Begin(season, TestLeagues.Fictional, -1, seed * 1000 + (ulong)year);
            off.RunToEnd(true);
            var ids = off.League.HallOfFame.Select(e => e.PlayerId).ToList();
            Assert.Equal(seen, ids.Take(seen.Count));                            // 명단은 늘기만 한다 (지난 시즌 입성자가 사라지지 않는다)
            Assert.All(off.League.HallOfFame, e => Assert.InRange(e.RetiredSeason, 1, year));
            seen = ids;
            _output.WriteLine($"after season {year}: hall {ids.Count}, reborn {off.RebornRookie?.Name ?? "-"}, since rebirth {off.League.SeasonsSinceRebirth}");

            season = off.StartNextSeason(Options(me, SeasonRules.PlayerModeCurrent));
            Assert.Equal(Hall(off.League), Hall(season.League));                 // 다음 시즌이 같은 명단을 이어 간다
        }
        Assert.NotEmpty(season.League.HallOfFame);
    }
}
