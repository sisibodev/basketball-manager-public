using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 규칙 판 18: 육성 모드에서 내 선수가 부상으로 빠진 날은 그날 경기를 모두 기존 시뮬로 빠르게 치른다.
// 내 팀 경기는 좌표 기록이 없는 기존 시뮬 결과가 되고, 다 나으면 다시 위치 기반 시뮬로 돌아간다
public sealed class QuickWhileHurtTests
{
    private const int Games = 10;

    private static (Season season, int me, int team) PlayerSeason(int rules, int gamesOut)
    {
        League league = TestLeagues.GenerateWithContracts(1801);
        Player me = league.Teams[0].Roster[0];
        var options = new SeasonOptions(gamesPerTeam: Games, playoffTeamsPerConference: 4, myPlayerId: me.Id, rulesVersion: rules);
        Season s = Season.Create(league, options, 1801);
        s.Start();
        if (gamesOut == 0) return (s, me.Id, 0);

        // 세이브 상태에 결장 경기 수를 넣어 다시 불러온다 (부상이 나기를 기다리지 않는다)
        SeasonSave save = SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() })).Season;
        save.State!.Injuries = new[] { new IdCountSave { Id = me.Id, Count = gamesOut } };
        return (Season.Restore(save, league.Rules), me.Id, 0);
    }

    private static GameResult NextTeamGame(Season s, int team)
    {
        while (s.Phase != SeasonPhase.Completed)
        {
            foreach (GameResult r in s.SimulateDay())
            {
                if (r.Home.Team.Id == team || r.Away.Team.Id == team) return r;
            }
        }
        throw new InvalidOperationException("no team game left");
    }

    [Fact]
    public void Rules18_MyTeamGame_WhileIAmHurt_IsTheOldEngine()
    {
        var (s, me, team) = PlayerSeason(SeasonRules.QuickWhileHurt, gamesOut: 3);
        GameResult r = NextTeamGame(s, team);
        Assert.Null(r.Trace);
        Assert.DoesNotContain(r.Box(r.Home.Team.Id == team ? GameResult.HomeSide : GameResult.AwaySide).Lines, l => l.Player.Id == me && l.Played);
    }

    [Fact]
    public void Rules18_Healthy_StaysOnTheSpatialEngine()
    {
        var (s, _, team) = PlayerSeason(SeasonRules.QuickWhileHurt, gamesOut: 0);
        Assert.NotNull(NextTeamGame(s, team).Trace);
    }

    [Fact]
    public void Rules17_Hurt_StaysOnTheSpatialEngine()
    {
        var (s, _, team) = PlayerSeason(SeasonRules.VeteranCare, gamesOut: 3);
        Assert.NotNull(NextTeamGame(s, team).Trace);
    }

    [Fact]
    public void Rules18_BackToSpatial_OnceHealed()
    {
        var (s, me, team) = PlayerSeason(SeasonRules.QuickWhileHurt, gamesOut: 1);
        Assert.Null(NextTeamGame(s, team).Trace);
        Assert.Equal(0, s.InjuryGamesRemaining(me));
        Assert.NotNull(NextTeamGame(s, team).Trace);
    }

    [Fact]
    public void Rules18_IsInPlayerModeRules()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.QuickWhileHurt);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.QuickWhileHurt).UsesQuickWhileHurt);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.QuickWhileHurt).UsesQuickWhileHurt);   // 감독 모드는 아니다
    }
}
