using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Offseasons;

// 구단 전설: 실제 리그 팩의 legends를 명예의 전당에 올려 환생 후보로 쓴다 (가상 리그는 그대로).
// 실제 리그 팩을 쓰는 테스트는 LegendsTests.Real.cs에 있다 (공개 저장소로 내보낼 때 빠진다)
public sealed partial class LegendsTests
{
    private readonly ITestOutputHelper _output;

    public LegendsTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [InlineData("fictional")]
    [InlineData("parody")]
    public void VirtualPacks_HaveNoLegends_AndSeedingDoesNothing(string packId)
    {
        DataPack pack = DataPackLoader.LoadFile(TestPaths.Pack(packId));
        League league = LeagueGenerator.Generate(pack, new LeagueOptions(0), 3);

        Assert.Empty(pack.Legends);
        Assert.False(HallOfFame.SeedLegends(league, pack));
        Assert.Empty(league.HallOfFame);
        Assert.False(league.LegendsSeeded);
    }

    // 전설이 없는 가상 리그: 씨앗 API를 불러도 오프시즌 결과가 그대로다
    [Fact]
    public void VirtualLeagueOffseason_IsUnchangedBySeedingCall()
    {
        static string Run(bool callSeed)
        {
            var options = new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.VeteranCare);
            League league = TestLeagues.GenerateWithContracts(31);
            if (callSeed) HallOfFame.SeedLegends(league, TestLeagues.Fictional);
            Season s = Season.Create(league, options, 31);
            s.SimulateToEnd();
            Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 3);
            off.RunToEnd();
            return $"{off.RebornRookie?.Name}|{league.SeasonsSinceRebirth}|" + string.Join(";", league.HallOfFame.Select(e => e.PlayerId + e.LastName))
                + "|" + string.Join(";", off.DraftResults.Select(r => r.PlayerId + r.Name));
        }

        Assert.Equal(Run(false), Run(true));
    }
}
