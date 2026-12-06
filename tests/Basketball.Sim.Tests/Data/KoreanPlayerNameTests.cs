using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Data;

// 선수 한글 이름 (Unity 화면·중계용). 팩의 이름 단어가 모두 한글 표기를 가진다 (역대 실제 선수 이름은 KoreanPlayerNameTests.Real.cs)
public sealed partial class KoreanPlayerNameTests
{
    public static TheoryData<string> Packs => new() { "fictional", "parody" };

    [Theory]
    [MemberData(nameof(Packs))]
    public void EveryNameWordInThePack_HasAKoreanSpelling(string packId)
    {
        DataPack pack = DataPackLoader.LoadFile(TestPaths.Pack(packId));   // 배포하는 팩 그대로
        var words = pack.FirstNames.Concat(pack.LastNames).Concat(pack.FeaturedPlayers.SelectMany(p => p.Name.Split(' ')));

        Assert.All(words, w => Assert.True(KoreanNames.Has(w), $"'{w}' has no Korean spelling"));
    }

    [Fact]
    public void GeneratedPlayers_ShowOnlyKoreanNames()
    {
        League league = TestLeagues.GenerateWithContracts(51);

        Assert.All(league.Teams.SelectMany(t => t.Roster), p => Assert.DoesNotMatch("[A-Za-z]", p.KoreanName));
    }

    [Fact]
    public void ShortName_IsTheInitialAndTheKoreanLastName()
    {
        var p = new Player(1, "Marcus", "Porter", 24, 198, 99, Position.PG, null, new Ratings(Enumerable.Repeat(50, RatingIds.Count).ToArray()), 60);

        Assert.Equal("마커스 포터", p.KoreanName);
        Assert.Equal("M.포터", p.ShortKoreanName);
    }

    [Fact]
    public void UnknownWords_StayInEnglish()
    {
        Assert.Equal("Zzyzx 포터 주니어", KoreanNames.Of("Zzyzx Porter Jr."));
    }
}
