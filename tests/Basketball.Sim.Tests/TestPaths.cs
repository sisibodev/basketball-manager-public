using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;

namespace Basketball.Sim.Tests;

internal static class TestPaths
{
    // data/packs/*.json은 csproj에서 출력 폴더의 packs/로 복사된다
    public static string Pack(string id) => Path.Combine(AppContext.BaseDirectory, "packs", id + ".json");

    public static string Rules(string id) => Path.Combine(AppContext.BaseDirectory, "rules", id + ".json");
}

internal static class TestLeagues
{
    // 테스트 기준 리그: 예전 가상 리그 팩 (Fixtures/packs, 선수를 모두 생성). 시뮬·밸런스 테스트의 기준값이 여기에 맞춰져 있다.
    // 배포하는 가상 리그(data/packs/fictional.json)는 TestPaths.Pack("fictional")로 따로 검사한다
    private static readonly Lazy<DataPack> FictionalPack = new(() => DataPackLoader.LoadFile(TestPaths.Pack("generated-fictional")));
    private static readonly Lazy<DataPack> ParodyPack = new(() => DataPackLoader.LoadFile(TestPaths.Pack("parody")));

    public static DataPack Fictional => FictionalPack.Value;
    public static DataPack Parody => ParodyPack.Value;

    private static readonly Lazy<LeagueRules> NbaRules = new(() => LeagueRulesLoader.LoadFile(TestPaths.Rules("nba-2025-26")));

    public static LeagueRules Rules => NbaRules.Value;

    public static League Generate(ulong seed, int teamCount = 0) =>
        LeagueGenerator.Generate(Fictional, new LeagueOptions(teamCount), seed);

    // 계약이 붙은 리그 (트레이드·페이롤 테스트용)
    public static League GenerateWithContracts(ulong seed, int teamCount = 0, DataPack? pack = null) =>
        LeagueGenerator.Generate(pack ?? Fictional, new LeagueOptions(teamCount, Rules), seed);
}
