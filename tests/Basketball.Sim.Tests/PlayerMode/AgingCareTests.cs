using Basketball.Sim.Core;
using Basketball.Sim.Development;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.PlayerMode;

// 노화 관리 (회복 관리 ×85% max($3M, 연봉 8%), 전담 의료진 ×70% max($8M, 20%))와 슈퍼맥스 (소속팀 재계약, 8년 이상, 최근 3시즌 MVP·수비수·파이널 MVP → 캡의 35%)
public sealed class AgingCareTests
{
    private static readonly MyPlayerSpec Wing = new("민준", "김", Position.SF, PlayerBuild.AllAround);

    private static Player Make(int age, int rating = 70)
    {
        var values = Enumerable.Repeat(rating, RatingIds.Count).ToArray();
        return new Player(1, "Test", "Player", age, 200, 100, Position.SF, null, new Ratings(values), rating);
    }

    private static int TotalDrop(Player before, Player after) =>
        Enumerable.Range(0, RatingIds.Count).Sum(i => Math.Max(0, before.Ratings[(RatingId)i] - after.Ratings[(RatingId)i]));

    [Fact]
    public void DeclinePct_ScalesOnlyTheDrop()
    {
        Player old = Make(33);
        Player full = Progression.Develop(old, new Rng(1), ageGrowth: false);
        Player half = Progression.Develop(old, new Rng(1), ageGrowth: false, declinePct: 50);
        Player care = Progression.Develop(old, new Rng(1), ageGrowth: false, declinePct: AgingCare.DeclinePct(AgingCareTier.Recovery));

        int f = TotalDrop(old, full), h = TotalDrop(old, half), c = TotalDrop(old, care);
        Assert.True(f > 0);
        Assert.InRange(h, f / 2 - RatingIds.Count, f / 2 + RatingIds.Count);   // 능력치마다 반올림 한 번
        Assert.InRange(c, f * 85 / 100 - RatingIds.Count, f * 85 / 100 + RatingIds.Count);
        Assert.True(h < c && c < f);
        Assert.Equal(full.Age, half.Age);

        // 하락이 없는 나이(성장 없는 내 선수)는 그대로
        Player young = Make(22);
        Assert.Equal(Progression.Develop(young, new Rng(2), ageGrowth: false).Ratings.ToArray(),
            Progression.Develop(young, new Rng(2), ageGrowth: false, declinePct: 50).Ratings.ToArray());
    }

    [Fact]
    public void DeclinePct_OutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Progression.Develop(Make(30), new Rng(1), declinePct: 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => Progression.Develop(Make(30), new Rng(1), declinePct: -1));
    }

    [Fact]
    public void Tiers_HaveApprovedPricesAndEffects()
    {
        Assert.Equal(85, AgingCare.DeclinePct(AgingCareTier.Recovery));
        Assert.Equal(70, AgingCare.DeclinePct(AgingCareTier.MedicalStaff));
        Assert.Equal(100, AgingCare.DeclinePct(AgingCareTier.None));
        Assert.Equal(28, AgingCare.MinAge);
    }

    [Theory]
    [InlineData(0L, 3_000_000L, 8_000_000L)]              // 연봉 없음: 바닥값
    [InlineData(10_000_000L, 3_000_000L, 8_000_000L)]     // 8% = $0.8M, 20% = $2M < 바닥값
    [InlineData(40_000_000L, 3_200_000L, 8_000_000L)]     // 8% = $3.2M, 20% = $8M (바닥값과 같다)
    [InlineData(50_000_000L, 4_000_000L, 10_000_000L)]    // 연봉 따라 오른다
    public void Prices_ScaleWithSalary_AndRespectTheFloors(long salary, long recovery, long medical)
    {
        Assert.Equal(recovery, AgingCare.Price(AgingCareTier.Recovery, salary));
        Assert.Equal(medical, AgingCare.Price(AgingCareTier.MedicalStaff, salary));
        Assert.Equal(0, AgingCare.Price(AgingCareTier.None, salary));
    }

    // 32세 내 선수의 끝난 시즌 (오프시즌에 33세가 되며 깎인다)
    private static (Season season, int me) VeteranSeason()
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0, TestLeagues.Rules), 41);
        PlayerEntry entry = PlayerCareer.Enter(league, Wing, 41);
        Player p = league.FindPlayer(entry.Player.Id)!;
        var values = Enumerable.Repeat(75, RatingIds.Count).ToArray();
        league.ReplacePlayer(p.Developed(32, new Ratings(values), 75));
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id, myBuild: Wing.Build,
            rulesVersion: SeasonRules.PlayerModeCurrent), 41);
        s.SimulateToEnd();
        return (s, entry.Player.Id);
    }

    [Fact]
    public void Offseason_UsesMyDeclinePct_AndThePreviewMatches()
    {
        (Season s1, int me) = VeteranSeason();
        Player before = s1.League.FindPlayer(me)!;
        Player preview = Offseason.PreviewNextSeason(s1, 9, before, 50)!;
        Offseason off1 = Offseason.Begin(s1, TestLeagues.Parody, -1, 9);
        off1.MyDeclinePct = 50;
        off1.RunToEnd(true);
        Player cared = off1.League.FindPlayer(me)!;

        (Season s2, int me2) = VeteranSeason();
        Offseason off2 = Offseason.Begin(s2, TestLeagues.Parody, -1, 9);
        off2.RunToEnd(true);
        Player plain = off2.League.FindPlayer(me2)!;

        Assert.Equal(preview.Ratings.ToArray(), cared.Ratings.ToArray());
        Assert.True(TotalDrop(before, cared) < TotalDrop(before, plain), $"{TotalDrop(before, cared)} vs {TotalDrop(before, plain)}");
        // 다른 선수는 그대로
        Player other = s1.League.Teams.SelectMany(t => t.Roster).First(p => p.Id != me);
        Assert.Equal(off2.League.FindPlayer(other.Id)?.Ratings.ToArray(), off1.League.FindPlayer(other.Id)?.Ratings.ToArray());
    }

    [Fact]
    public void Offseason_RejectsBadDeclinePct()
    {
        (Season s, int _) = VeteranSeason();
        Offseason off = Offseason.Begin(s, TestLeagues.Parody, -1, 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => off.MyDeclinePct = 150);
    }

    // ── 슈퍼맥스 ──

    [Fact]
    public void ShippedRules_HaveTheDesignatedVeteranNumbers()
    {
        Assert.Equal(3500, TestLeagues.Rules.DesignatedVeteranPctBp);
        Assert.Equal(8, TestLeagues.Rules.DesignatedVeteranMinYears);
    }

    [Fact]
    public void RulesWithoutTheFields_UseDefaults()
    {
        string json = File.ReadAllText(TestPaths.Rules("nba-2025-26"));
        json = System.Text.RegularExpressions.Regex.Replace(json, @"""birdRightsSeasons"": 3,[^}]*}", "\"birdRightsSeasons\": 3 }");
        Assert.DoesNotContain("designatedVeteran", json);
        LeagueRules r = LeagueRulesLoader.Parse(json, "old.json");
        Assert.Equal(LeagueRules.DefaultDesignatedVeteranPctBp, r.DesignatedVeteranPctBp);
        Assert.Equal(LeagueRules.DefaultDesignatedVeteranMinYears, r.DesignatedVeteranMinYears);
    }

    [Fact]
    public void DesignatedMax_IsThirtyFivePercentRegardlessOfYears()
    {
        LeagueRules r = TestLeagues.Rules;
        long thirtyFive = Contract.RoundToThousand(r.SalaryCap * 3500 / 10000);
        Assert.Equal(thirtyFive, CapMath.MaxSalary(r, 3, true));
        Assert.Equal(thirtyFive, CapMath.MaxSalary(r, 8, true));
        Assert.Equal(CapMath.MaxSalary(r, 3), CapMath.MaxSalary(r, 3, false));
        Assert.True(CapMath.MaxSalary(r, 8) < thirtyFive);
    }

    [Theory]
    [InlineData(8, 8, true)]    // 이번 시즌 수상
    [InlineData(8, 6, true)]    // 2시즌 전
    [InlineData(10, 7, false)]  // 3시즌 전 (창 밖)
    [InlineData(7, 7, false)]   // 7년 차
    public void Eligibility_NeedsEightYearsAndARecentAward(int seasonsPro, int awardSeason, bool eligible)
    {
        Assert.Equal(eligible, Supermax.Eligible(TestLeagues.Rules, seasonsPro, new[] { awardSeason }, seasonsPro));
    }

    [Fact]
    public void AwardLabels_ParseOnlyQualifyingAwards()
    {
        var labels = new[]
        {
            Supermax.AwardLabel(3, AwardKind.Mvp), Supermax.AwardLabel(4, AwardKind.Rookie), Supermax.AwardLabel(5, AwardKind.DefensivePlayer),
            Supermax.AwardLabel(6, AwardKind.PlayoffMvp), Supermax.AwardLabel(7, AwardKind.SixthMan), "시즌 x MVP", "아무 글", "",
        };
        Assert.Equal("시즌 3 MVP", labels[0]);
        Assert.Equal(new[] { 3, 5, 6 }, Supermax.SeasonsFromLabels(labels));
    }

    [Fact]
    public void SupermaxOffer_RaisesOnlyTheOwnTeamCap()
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0, TestLeagues.Rules), 41);
        PlayerEntry entry = PlayerCareer.Enter(league, Wing, 41);
        Player p = league.FindPlayer(entry.Player.Id)!;
        league.ReplacePlayer(p.Developed(29, new Ratings(Enumerable.Repeat(95, RatingIds.Count).ToArray()), 95));   // 최고 시장 가치
        league.Contracts.Set(entry.Player.Id, new Contract(new[] { 2_000_000L }, ContractKind.Standard), 0);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id, myBuild: Wing.Build), 41);
        s.SimulateToEnd();
        int me = entry.Player.Id;
        Player my = s.League.FindPlayer(me)!;
        LeagueRules r = s.League.Rules!;

        List<MyContractOffer> plain = MyContractOffers.For(s, me, 7);
        List<MyContractOffer> super = MyContractOffers.For(s, me, 7, supermax: true);

        Assert.True(super[0].Own && super[0].Supermax);
        Assert.False(plain[0].Supermax);
        Assert.InRange(super[0].FirstYear, plain[0].FirstYear, CapMath.MaxSalary(r, my.YearsPro, true));
        Assert.True(super[0].FirstYear > CapMath.MaxSalary(r, my.YearsPro), $"{super[0].FirstYear} vs tier max {CapMath.MaxSalary(r, my.YearsPro)}");
        Assert.Equal(plain.Skip(1).Select(o => (o.TeamId, o.FirstYear, o.Supermax)), super.Skip(1).Select(o => (o.TeamId, o.FirstYear, o.Supermax)));
    }
}
