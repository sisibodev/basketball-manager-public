using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Offseasons;

// 규칙 판 15: 오프시즌 성장을 선수마다 따로 굴려서, 오프시즌 전에(이적 화면) 다음 시즌 오버롤을 똑같이 미리 볼 수 있다
public sealed class OffseasonPreviewTests
{
    private static Season Completed(int rules, ulong seed = 21)
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0, TestLeagues.Rules), seed);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: rules), seed);
        s.SimulateToEnd();
        return s;
    }

    [Fact]
    public void Preview_MatchesTheOffseason_FromRules15()
    {
        Season s = Completed(SeasonRules.CatchFirst);
        var preview = s.League.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id, p => Offseason.PreviewNextSeason(s, 9, p)!);
        Assert.Contains(preview, kv => kv.Value.DisplayOvr != s.League.FindPlayer(kv.Key)!.DisplayOvr);

        Offseason off = Offseason.Begin(s, TestLeagues.Parody, -1, 9);
        off.RunToEnd(true);

        int checkedPlayers = 0;
        foreach ((int id, Player next) in preview)
        {
            Player? now = off.League.FindPlayer(id);
            if (now == null) continue;   // 은퇴
            Assert.Equal(next.Ratings.ToArray(), now.Ratings.ToArray());
            checkedPlayers++;
        }
        Assert.True(checkedPlayers > 100);
    }

    [Fact]
    public void Preview_IsUnknown_OnOlderRules()
    {
        Season s = Completed(SeasonRules.QuarterSpread);
        Assert.Null(Offseason.PreviewNextSeason(s, 9, s.League.Teams[0].Roster[0]));
    }
}
