using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.PlayerMode;

// 육성 모드 계약: 계약이 끝나면 소속팀 재계약 + 다른 팀 4개 오퍼, 고른 팀과 계약, 시즌 수입(연봉 + 보너스)
public sealed class MyContractOffersTests
{
    private static readonly MyPlayerSpec Shooter = new("민준", "김", Position.SG, PlayerBuild.Shooter);

    // 계약이 이번 시즌으로 끝나는 내 선수의 끝난 시즌
    private static (Season season, int me) ExpiringSeason(ulong seed = 41)
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0, TestLeagues.Rules), seed);
        PlayerEntry entry = PlayerCareer.Enter(league, Shooter, seed);
        league.Contracts.Set(entry.Player.Id, new Contract(new[] { 2_000_000L }, ContractKind.Standard), 0);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, myPlayerId: entry.Player.Id, myBuild: Shooter.Build), seed);
        s.SimulateToEnd();
        return (s, entry.Player.Id);
    }

    [Fact]
    public void ExpiringContract_BringsTheOwnTeamAndFourOthers()
    {
        (Season s, int me) = ExpiringSeason();
        Assert.True(MyContractOffers.Expiring(s, me));
        var offers = MyContractOffers.For(s, me, 7);

        Assert.Equal(1 + MyContractOffers.OtherTeams, offers.Count);
        Assert.True(offers[0].Own);
        Assert.Equal(s.League.TeamOf(me)!.Id, offers[0].TeamId);
        Assert.Equal(offers.Count, offers.Select(o => o.TeamId).Distinct().Count());
        Assert.All(offers.Skip(1), o => Assert.False(o.Own));

        LeagueRules r = s.League.Rules!;
        Player my = s.League.FindPlayer(me)!;
        long market = MyContractOffers.MarketValue(s, my);
        foreach (MyContractOffer o in offers)
        {
            Assert.InRange(o.FirstYear, CapMath.MinSalary(r, my.YearsPro), CapMath.MaxSalary(r, my.YearsPro));
            Assert.InRange(o.Years, 1, 4);
            int permille = s.Standings.Of(o.TeamId).WinPctPermille;
            int pct = (permille >= MyContractOffers.ContenderPermille ? 90 : permille < MyContractOffers.RebuildPermille ? 110 : 100) + (o.Own ? 5 : 0);
            long expected = Math.Min(CapMath.MaxSalary(r, my.YearsPro), Math.Max(CapMath.MinSalary(r, my.YearsPro), market * pct / 100));
            Assert.InRange(o.FirstYear, expected - 2_000, expected + 2_000);
            Assert.Equal(permille >= MyContractOffers.ContenderPermille, o.Contender);
            Assert.Equal(MyContractOffers.RoleIn(s.League.Teams[o.TeamId], my), o.Role);
        }
        Assert.Equal(offers.Select(o => o.TeamId), MyContractOffers.For(s, me, 7).Select(o => o.TeamId));
    }

    [Fact]
    public void ChosenOffer_IsTheContractAfterTheOffseason()
    {
        (Season s, int me) = ExpiringSeason();
        MyContractOffer pick = MyContractOffers.For(s, me, 7)[2];
        Offseason off = Offseason.Begin(s, TestLeagues.Parody, -1, 9);
        off.ChooseMyContract(pick);
        off.RunToEnd(true);

        Assert.Equal(pick.TeamId, off.League.TeamOf(me)!.Id);
        Contract c = off.League.Contracts.Of(me)!;
        Assert.Equal(pick.FirstYear, c.CurrentSalary);
        Assert.Equal(pick.Years, c.YearsRemaining);
    }

    [Fact]
    public void WithoutAChoice_TheMarketStillPlacesMe()
    {
        (Season s, int me) = ExpiringSeason();
        Offseason off = Offseason.Begin(s, TestLeagues.Parody, -1, 9);
        off.RunToEnd(true);
        Assert.NotNull(off.League.TeamOf(me));
    }

    [Fact]
    public void SeasonIncome_IsTheSalaryPlusBonuses()
    {
        (Season s, int me) = ExpiringSeason();
        (long salary, long bonus) = MyContractOffers.SeasonIncome(s, me);
        Assert.Equal(2_000_000, salary);
        long expected = 0;
        foreach (SeasonAward a in SeasonAwards.Regular(s).Where(a => a.Winner?.Player.Id == me))
        {
            expected += a.Kind == AwardKind.Mvp ? MyContractOffers.MvpBonus : MyContractOffers.AwardBonus;
        }
        if (SeasonAwards.PlayoffMvp(s)?.Winner?.Player.Id == me) expected += MyContractOffers.PlayoffMvpBonus;
        if (s.ChampionId == s.League.TeamOf(me)!.Id) expected += MyContractOffers.ChampionBonus;
        Assert.Equal(expected, bonus);
    }
}
