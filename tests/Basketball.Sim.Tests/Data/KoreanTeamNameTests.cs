using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;

namespace Basketball.Sim.Tests.Data;

// 팩의 팀 한글 이름 (Unity 화면용). CLI는 영어 FullName을 그대로 쓴다
public sealed class KoreanTeamNameTests
{
    public static TheoryData<string> Packs => new() { "fictional", "parody" };

    [Theory]
    [MemberData(nameof(Packs))]
    public void EveryTeam_HasAUniqueKoreanName(string packId)
    {
        DataPack pack = DataPackLoader.LoadFile(TestPaths.Pack(packId));   // 배포하는 팩 그대로

        Assert.All(pack.Teams, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.NicknameKo), $"{t.Abbr} has no Korean nickname");
            Assert.False(string.IsNullOrWhiteSpace(t.CityKo), $"{t.Abbr} has no Korean city");
            Assert.Equal($"{t.CityKo} {t.NicknameKo}", t.KoreanName);
            Assert.DoesNotMatch("[A-Za-z]", t.KoreanName);
        });
        Assert.Equal(pack.Teams.Count, pack.Teams.Select(t => t.KoreanName).Distinct().Count());
    }

    [Fact]
    public void KoreanName_FallsBackToTheEnglishName()
    {
        var team = new TeamIdentity("TST", "Test", "Testers", Conference.East);

        Assert.Equal("Test Testers", team.KoreanName);
    }

    [Fact]
    public void SaveSnapshot_KeepsKoreanNames()
    {
        League league = TestLeagues.GenerateWithContracts(51);
        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), league.Rules);

        Assert.Equal(league.Teams.Select(t => t.Identity.KoreanName), restored.Teams.Select(t => t.Identity.KoreanName));
        Assert.Equal("피츠버그 아이언맨", league.Find("PIT").Identity.KoreanName);
        Assert.Equal(league.Teams.Select(t => t.Identity.PrimaryColor + t.Identity.SecondaryColor),
            restored.Teams.Select(t => t.Identity.PrimaryColor + t.Identity.SecondaryColor));
        Assert.Equal("#3A3F47", restored.Find("PIT").Identity.PrimaryColor);
    }
}
