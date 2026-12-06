using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Tests.Offseasons;
using Basketball.Sim.Trades;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Coaching;

// 작업 84: 감독 교체 · 기조 변경을 팀마다 기록으로 남긴다 (화면에 쓰려고). 기록만 하고 시뮬 결과는 그대로다
public sealed class CoachChangeRecordTests
{
    private readonly ITestOutputHelper _output;

    public CoachChangeRecordTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static (League league, Offseason off, Dictionary<int, Coach> before, int seasonBefore) WinNowSeason(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.CoachChanges), seed);
        s.SimulateToEnd();
        if (league.Directions.Count == league.Teams.Count) league.SetDirections(league.Teams.Select(_ => TeamDirection.WinNow).ToList());
        var before = league.Coaches.ToDictionary(c => c.TeamId);
        int seasonBefore = league.SeasonNumber;
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: seed);
        off.RunToEnd();
        return (league, off, before, seasonBefore);
    }

    [Fact]
    public void Review_RecordsEveryFiringAndStyleChange_WithTheRightFields()
    {
        var (league, _, before, seasonBefore) = WinNowSeason(64);
        var records = league.CoachChanges.ToList();
        _output.WriteLine(string.Join("\n", records.Select(r => $"{r.TeamId} {r.Kind} {r.OldCoach}->{r.NewCoach} {r.OldStyle}->{r.NewStyle} {r.Reason} t{r.OldTenure}")));

        var fired = league.Teams.Where(t => league.CoachOf(t.Id)!.Name != before[t.Id].Name).Select(t => t.Id).ToHashSet();
        var adapted = league.Teams.Where(t => !fired.Contains(t.Id) && league.CoachOf(t.Id)!.Style != before[t.Id].Style).Select(t => t.Id).ToHashSet();
        Assert.NotEmpty(fired);
        Assert.Equal(fired.Count + adapted.Count, records.Count);
        Assert.All(records, r => Assert.Equal(seasonBefore + 1, r.SeasonNumber));   // 새 감독 · 새 기조로 시작하는 시즌
        Assert.All(records, r => Assert.Equal(league.SeasonNumber, r.SeasonNumber));
        foreach (CoachChange r in records)
        {
            Coach old = before[r.TeamId], now = league.CoachOf(r.TeamId)!;
            Assert.Equal(fired.Contains(r.TeamId) ? CoachChangeKind.Fired : CoachChangeKind.Adapted, r.Kind);
            Assert.Equal(old.Name, r.OldCoach);
            Assert.Equal(now.Name, r.NewCoach);
            Assert.Equal(old.Style, r.OldStyle);
            Assert.Equal(now.Style, r.NewStyle);
            Assert.Equal(old.Tenure + 1, r.OldTenure);
            Assert.Equal(r.Kind == CoachChangeKind.Fired ? CoachFireReason.WinNowMissedPlayoffs : CoachFireReason.None, r.Reason);   // 모두 윈나우 팀
        }
        Assert.Equal(records.OrderBy(r => r.TeamId).Select(r => r.TeamId), records.Select(r => r.TeamId));   // 팀 Id 순
    }

    [Fact]
    public void Review_RecordsAStyleChange_AsAdapted()
    {
        League league = TestLeagues.GenerateWithContracts(61);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 4, rulesVersion: SeasonRules.CoachChanges), 61);
        s.SimulateToEnd();
        Team team = league.Teams[0];
        foreach (Player p in team.Roster.ToList())   // 슛을 못 하는 팀에 3점 기조
        {
            int[] v = p.Ratings.ToArray();
            v[(int)RatingId.Three] = 25;
            v[(int)RatingId.MidRange] = 25;
            team.Replace(p.Developed(p.Age, new Ratings(v), p.Potential));
        }
        league.SetCoaches(league.Coaches.Select(c => c.TeamId == team.Id ? c.WithStyle(TacticCardId.ThreePointFocus).WithRecord(0, 0, 0) : c).ToList());
        league.SetDirections(league.Teams.Select(_ => TeamDirection.Rebuild).ToList());   // 경질 위기 없음 (1시즌 · 부진 0)
        Coach old = league.CoachOf(team.Id)!;

        CoachChanges.Review(league, s, 61, -1, new List<string>());

        CoachChange r = Assert.Single(league.CoachChanges, c => c.TeamId == team.Id);
        Assert.Equal(CoachChangeKind.Adapted, r.Kind);
        Assert.Equal(CoachFireReason.None, r.Reason);
        Assert.Equal(old.Name, r.OldCoach);
        Assert.Equal(old.Name, r.NewCoach);
        Assert.Equal(TacticCardId.ThreePointFocus, r.OldStyle);
        Assert.Equal(league.CoachOf(team.Id)!.Style, r.NewStyle);
        Assert.NotEqual(r.OldStyle, r.NewStyle);
        Assert.Equal(1, r.OldTenure);
        Assert.Equal(league.SeasonNumber + 1, r.SeasonNumber);
    }

    [Theory]
    [InlineData(TeamDirection.WinNow, false, 0, 1, 1, CoachFireReason.WinNowMissedPlayoffs)]
    [InlineData(TeamDirection.WinNow, false, 2, 6, 2, CoachFireReason.WinNowMissedPlayoffs)]   // 여럿이면 앞의 것
    [InlineData(TeamDirection.Rebuild, false, 2, 2, 2, CoachFireReason.LosingSeasons)]
    [InlineData(TeamDirection.Balanced, false, 2, 6, 2, CoachFireReason.LosingSeasons)]
    [InlineData(TeamDirection.Balanced, false, 0, 5, 2, CoachFireReason.LongTenureMissedPlayoffs)]
    [InlineData(TeamDirection.Balanced, false, 1, 4, 2, CoachFireReason.None)]
    [InlineData(TeamDirection.WinNow, true, 0, 1, 0, CoachFireReason.None)]
    public void FireReason_FollowsTheHotSeatRules(TeamDirection direction, bool made, int low, int tenure, int missed, CoachFireReason expected)
    {
        Assert.Equal(expected, CoachChanges.FireReason(direction, made, low, tenure, missed));
        Assert.Equal(expected != CoachFireReason.None, CoachChanges.OnHotSeat(direction, made, low, tenure, missed));
    }

    [Fact]
    public void Records_SurviveASave_AndOldSavesHaveNone()
    {
        var (league, _, _, _) = WinNowSeason(64);
        Assert.NotEmpty(league.CoachChanges);

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), null);

        Assert.Equal(league.CoachChanges.Count, restored.CoachChanges.Count);
        for (int i = 0; i < league.CoachChanges.Count; i++)
        {
            CoachChange a = league.CoachChanges[i], b = restored.CoachChanges[i];
            Assert.Equal((a.SeasonNumber, a.TeamId, a.Kind, a.OldCoach, a.NewCoach, a.OldStyle, a.NewStyle, a.Reason, a.OldTenure),
                (b.SeasonNumber, b.TeamId, b.Kind, b.OldCoach, b.NewCoach, b.OldStyle, b.NewStyle, b.Reason, b.OldTenure));
            Assert.NotSame(a, b);
        }
        Assert.Empty(new LeagueSave().CoachChanges);
        LeagueSave old = LeagueSnapshot.Capture(league);
        old.CoachChanges = null!;   // 옛 세이브 (필드 없음)
        Assert.Empty(LeagueSnapshot.Restore(old, null).CoachChanges);
    }

    // 기록을 더하기 전 코드(63acecf)로 같은 시즌 · 오프시즌을 돌린 결과의 지문 (팀 · 선수 · 계약 · 감독 · 팀 방향 · FA · 영어 소식).
    // 기록이 난수를 더 쓰거나 결과를 바꾸면 달라진다
    private const string ExpectedDigest = "99B72883166F1DBFACF780AB22DCEFAC45F59E14A4730796245D01563479166C";

    [Fact]
    public void Recording_DoesNotChangeTheSimulation()
    {
        var (league, off, _, _) = WinNowSeason(64);
        LeagueSave save = LeagueSnapshot.Capture(league);
        string json = JsonSerializer.Serialize(new object[] { save.Teams, save.FreeAgents, save.Contracts, save.Coaches, save.Directions, off.News });
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        _output.WriteLine(digest);
        Assert.Equal(ExpectedDigest, digest);
    }
}
