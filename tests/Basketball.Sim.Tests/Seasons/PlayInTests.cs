using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 플레이인: 컨퍼런스 7~10위가 단판으로 7·8번 시드를 다툰다
public class PlayInTests
{
    private static Season NewSeason(ulong seed)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        return Season.Create(league, new SeasonOptions(gamesPerTeam: 20), seed);
    }

    [Fact]
    public void PlayIn_DecidesSeedsSevenAndEight_InEachConference()
    {
        Season s = NewSeason(601);
        s.SimulateToEnd();
        PlayInTournament playIn = s.PlayIn!;
        Assert.True(playIn.IsComplete);
        Assert.Equal(6, playIn.Games.Count);

        for (int pool = 0; pool < 2; pool++)
        {
            IReadOnlyList<int> teams = playIn.PoolTeams(pool);
            PlayInGame a = playIn.Game(pool, PlayInKind.SevenEight)!;
            PlayInGame b = playIn.Game(pool, PlayInKind.NineTen)!;
            PlayInGame f = playIn.Game(pool, PlayInKind.Final)!;
            Assert.Equal((teams[6], teams[7]), (a.HomeId, a.AwayId));
            Assert.Equal((teams[8], teams[9]), (b.HomeId, b.AwayId));
            Assert.Equal((a.LoserId, b.WinnerId), (f.HomeId, f.AwayId));

            List<PlayoffSeries> first = s.Playoffs!.Rounds[0].Where(x => x.Pool == pool).ToList();
            Assert.Contains(first, x => x.HighSeed == 2 && x.LowSeed == 7 && x.LowId == a.WinnerId);
            Assert.Contains(first, x => x.HighSeed == 1 && x.LowSeed == 8 && x.LowId == f.WinnerId);
            Assert.Contains(first, x => x.HighSeed == 1 && x.HighId == teams[0]);
            Assert.True(playIn.IsEliminated(b.LoserId));
            Assert.True(playIn.IsEliminated(f.LoserId));
            Assert.False(playIn.IsEliminated(a.WinnerId));
        }
    }

    [Fact]
    public void PlayIn_ComesBeforeRoundOne_AndIsNotCountedAsPlayoffStats()
    {
        Season s = NewSeason(602);
        s.SimulateUntil(SeasonPhase.Playoffs);
        Assert.Null(s.Playoffs);
        Assert.Equal(4, s.PlayIn!.Pending.Count());

        while (s.Playoffs == null) s.SimulateDay();
        Assert.True(s.PlayIn.IsComplete);
        Assert.Equal(6, s.PlayoffGames.Count);
        Assert.All(s.PlayoffGames, g => Assert.Equal(0, g.Round));
        Assert.Equal(0, s.PlayoffStats.All.Sum(l => l.Games));
    }

    [Fact]
    public void PlayIn_ReplaysTheSame_FromASaveMadeBetweenItsGames()
    {
        Season s = NewSeason(603);
        s.SimulateUntil(SeasonPhase.Playoffs);
        while (s.PlayoffGames.Count == 0) s.SimulateDay();
        Assert.Equal(4, s.PlayoffGames.Count);

        Season restored = Season.Restore(s.CreateSave(), s.League.Rules!);
        Assert.Null(restored.Playoffs);
        Assert.Equal(s.PlayoffGames.Select(g => (g.HomeId, g.HomeScore, g.AwayScore)), restored.PlayoffGames.Select(g => (g.HomeId, g.HomeScore, g.AwayScore)));
        Assert.Equal(s.PlayIn!.Pending.Select(g => g.HomeId), restored.PlayIn!.Pending.Select(g => g.HomeId));
    }
}
