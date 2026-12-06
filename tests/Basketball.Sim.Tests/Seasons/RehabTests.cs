using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

// 육성 모드 부상 재활 (2026-11-19 사용자): 내 선수의 남은 결장 경기를 줄이고, 적어도 한 경기는 남긴다
public sealed class RehabTests
{
    [Fact]
    public void ShortenInjury_CutsMyGamesOut_ButLeavesOne()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            League league = TestLeagues.GenerateWithContracts(seed);
            Player me = league.Teams[0].Roster.OrderByDescending(p => p.Ovr).First();
            Season season = Season.Create(league, new SeasonOptions(gamesPerTeam: 40, playoffTeamsPerConference: 2, myPlayerId: me.Id), seed);
            while (season.Phase != SeasonPhase.Completed && season.InjuryGamesRemaining(me.Id) < 3) season.SimulateDay();
            int n = season.InjuryGamesRemaining(me.Id);
            if (n < 3) continue;
            season.ShortenInjury(me.Id, 1);
            Assert.Equal(n - 1, season.InjuryGamesRemaining(me.Id));
            season.ShortenInjury(me.Id, 100);
            Assert.Equal(1, season.InjuryGamesRemaining(me.Id));
            Player other = league.Teams[1].Roster.First();
            Assert.Throws<ArgumentException>(() => season.ShortenInjury(other.Id, 1));
            return;
        }
        Assert.Fail("no injury of 3+ games in 12 seasons");
    }
}
