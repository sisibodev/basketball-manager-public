using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Offseasons;

// 환생 기록 (2026-11-16): 명예의 전당 줄이 돌아온 신인의 Id를 적고, 그 신인이 다시 은퇴하면 원래 줄에 시즌을 남긴다.
// 환생 알림창의 "n라운드 m순위 지명"은 드래프트 결과(세이브에 남는다)에서 라운드 안 순위로 계산한다
public sealed class RebirthRecordTests
{
    private static League LeagueWithLegends(int legends)
    {
        League league = TestLeagues.Generate(77, teamCount: 2);
        for (int i = 0; i < legends; i++)
        {
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = 100000 + i, FirstName = "Legend" + i, LastName = "Old", Primary = Position.SF, HeightCm = 200, PeakOvr = 95,
                Strengths = new[] { RatingId.Speed, RatingId.Jump, RatingId.Strength }, RetiredSeason = 1, Seasons = 12,
            });
        }
        return league;
    }

    private static List<Player> Prospects(League league) => league.Teams[1].Roster.Take(8).ToList();

    [Fact]
    public void GoldenGeneration_WritesEachRookieIdOnItsHallEntry()
    {
        League league = LeagueWithLegends(6);
        league.SeasonsSinceRebirth = 40;   // 다음 오프시즌은 100%

        List<Player> reborn = HallOfFame.TryGoldenGeneration(league, Prospects(league), new Rng(3));

        Assert.NotEmpty(reborn);
        foreach (Player p in reborn)
        {
            HallEntry entry = Assert.Single(league.HallOfFame, e => e.RebornPlayerId == p.Id);
            Assert.Equal(entry.FirstName, p.FirstName);
            Assert.True(entry.RebornActive);
            Assert.Same(entry, HallOfFame.EntryOf(league, p));
        }
        Assert.All(league.HallOfFame.Where(e => !e.Reborn), e => Assert.Equal(-1, e.RebornPlayerId));
    }

    [Fact]
    public void SingleRebirth_WritesTheRookieId()
    {
        League league = LeagueWithLegends(1);
        league.SeasonsSinceRebirth = 40;

        Player? reborn = HallOfFame.TryRebirth(league, Prospects(league), new Rng(5), pity: true);

        Assert.NotNull(reborn);
        Assert.Equal(reborn!.Id, league.HallOfFame[0].RebornPlayerId);
    }

    [Fact]
    public void RebornRookieRetiringAgain_MarksTheOriginalEntry_NotActiveAnymore()
    {
        League league = LeagueWithLegends(1);
        league.SeasonsSinceRebirth = 40;
        Player rookie = HallOfFame.TryRebirth(league, Prospects(league), new Rng(5), pity: true)!;
        league.Teams[0].Add(rookie);
        HallEntry entry = league.HallOfFame[0];
        Assert.Same(rookie, HallOfFame.RebornPlayer(league, entry));

        league.SeasonNumber = 9;
        league.Teams[0].Remove(rookie.Id);
        HallOfFame.Retire(league, rookie);

        Assert.Equal(9, entry.ReRetiredSeason);
        Assert.False(entry.RebornActive);
        Assert.True(entry.Reborn, "still counts as reborn (no second rebirth from the same entry)");
        Assert.Equal(1, entry.RetiredSeason);
        Assert.Null(HallOfFame.RebornPlayer(league, entry));
    }

    // 다시 은퇴할 때 명예의 전당 기준(MVP 등)을 넘어도 새 줄을 만들지 않고 원래 줄 하나로 남는다 (사용자 2026-11-16)
    [Fact]
    public void RebornRookieRetiringAgain_AsAnMvp_StaysOneHallRow()
    {
        League league = LeagueWithLegends(1);
        league.SeasonsSinceRebirth = 40;
        Player rookie = HallOfFame.TryRebirth(league, Prospects(league), new Rng(5), pity: true)!;
        league.Teams[0].Add(rookie);
        int before = league.HallOfFame.Count;
        league.Careers[rookie.Id] = new CareerPeak { PlayerId = rookie.Id, Mvps = 2, FirstSeason = 1 };

        league.SeasonNumber = 12;
        league.Teams[0].Remove(rookie.Id);
        RetiredPlayer r = HallOfFame.Retire(league, rookie);

        Assert.True(r.HallOfFame, "the retirement news still says Hall-level");
        Assert.Equal(before, league.HallOfFame.Count);
        Assert.Equal(12, league.HallOfFame.Single(e => e.RebornPlayerId == rookie.Id).ReRetiredSeason);
    }

    [Fact]
    public void OrdinaryRetirement_DoesNotTouchRebornEntries()
    {
        League league = LeagueWithLegends(1);
        league.HallOfFame[0].Reborn = true;
        Player someone = league.Teams[0].Roster[0];
        league.Teams[0].Remove(someone.Id);
        HallOfFame.Retire(league, someone);

        Assert.Equal(0, league.HallOfFame[0].ReRetiredSeason);
    }

    [Fact]
    public void OldSave_WithoutTheRookieId_FindsTheRookieByName()
    {
        League league = LeagueWithLegends(1);
        HallEntry entry = league.HallOfFame[0];
        Player rookie = HallOfFame.Rookie(entry, new Rng(2), league.AllocatePlayerId());
        entry.Reborn = true;   // 이 칸이 생기기 전 세이브: RebornPlayerId = -1
        league.Teams[1].Add(rookie);

        Assert.Same(entry, HallOfFame.EntryOf(league, rookie));
        Assert.Same(rookie, HallOfFame.RebornPlayer(league, entry));

        league.SeasonNumber = 6;
        league.Teams[1].Remove(rookie.Id);
        HallOfFame.Retire(league, rookie);
        Assert.Equal(6, entry.ReRetiredSeason);
    }

    [Fact]
    public void Snapshot_KeepsTheRookieIdAndSecondRetirement()
    {
        League league = LeagueWithLegends(2);
        league.HallOfFame[0].Reborn = true;
        league.HallOfFame[0].RebornPlayerId = 4321;
        league.HallOfFame[0].ReRetiredSeason = 7;

        League back = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), league.Rules);

        Assert.Equal(4321, back.HallOfFame[0].RebornPlayerId);
        Assert.Equal(7, back.HallOfFame[0].ReRetiredSeason);
        Assert.Equal(-1, back.HallOfFame[1].RebornPlayerId);
        Assert.Equal(0, back.HallOfFame[1].ReRetiredSeason);
    }

    [Fact]
    public void DraftSlot_IsTheRoundAndThePickInsideTheRound()
    {
        var results = new List<DraftResult>();
        for (int n = 1; n <= 6; n++) results.Add(new DraftResult { Round = n <= 3 ? 1 : 2, Pick = n, TeamId = n % 3, PlayerId = 50 + n });

        DraftSlot first = DraftSlot.Of(results, 53)!.Value;
        DraftSlot second = DraftSlot.Of(results, 55)!.Value;

        Assert.Equal((1, 3, 0), (first.Round, first.PickInRound, first.TeamId));
        Assert.Equal((2, 2, 2), (second.Round, second.PickInRound, second.TeamId));
        Assert.Null(DraftSlot.Of(results, 999));
        Assert.Null(DraftSlot.Of(null, 53));
    }

    [Fact]
    public void RebornRookie_HasADraftSlot_InTheOffseasonDraftResults()
    {
        League league = TestLeagues.GenerateWithContracts(33);
        Player model = league.Teams[0].Roster[0];
        league.HallOfFame.Add(new HallEntry
        {
            PlayerId = 900_000, FirstName = "Legend", LastName = "Returns", Primary = model.Primary, HeightCm = model.HeightCm, PeakOvr = 95,
            Strengths = new[] { RatingId.Speed, RatingId.Jump, RatingId.Strength }, RetiredSeason = 1, Seasons = 12,
        });
        league.SeasonsSinceRebirth = 40;
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 4, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.VeteranCare), 33);
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 11);
        off.RunToEnd();

        Player rookie = Assert.IsType<Player>(off.RebornRookie);
        DraftSlot slot = DraftSlot.Of(off.DraftResults, rookie.Id)!.Value;
        Assert.InRange(slot.PickInRound, 1, off.League.Teams.Count);
        Assert.Equal(rookie.Id, off.League.HallOfFame.Single(e => e.PlayerId == 900_000).RebornPlayerId);
    }
}
