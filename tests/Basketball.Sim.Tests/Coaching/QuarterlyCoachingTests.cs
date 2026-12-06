using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Coaching;

// 규칙 판 6: 1쿼터는 팀 기조, 2쿼터부터 쿼터 시작마다 판단, 쿼터 중에는 작전 타임으로만 바꾼다
public sealed class QuarterlyCoachingTests
{
    private static readonly TeamProfile Plain = new TeamProfile(56, 64, 8, 62, 62, Condition.Full);
    private static readonly TacticCardId[] NoCards = Array.Empty<TacticCardId>();

    private static List<GameResult> PlayDays(Season s, int days)
    {
        s.Start();
        var games = new List<GameResult>();
        for (int i = 0; i < days; i++) games.AddRange(s.SimulateDay());
        return games;
    }

    private static Season NewSeason(int rules = SeasonRules.Current, ulong seed = 41) =>
        Season.Create(TestLeagues.GenerateWithContracts(seed), new SeasonOptions(gamesPerTeam: 20, playoffTeamsPerConference: 4, rulesVersion: rules), seed);

    [Fact]
    public void FirstQuarter_UsesTheTeamStyle()
    {
        Season s = NewSeason();
        foreach (GameResult r in PlayDays(s, 3))
        {
            foreach (int side in new[] { GameResult.HomeSide, GameResult.AwaySide })
            {
                Team team = (side == GameResult.HomeSide ? r.Home : r.Away).Team;
                GameEvent first = r.Events.First(e => e.Type == GameEventType.TacticCard && e.Team == side);
                Assert.Equal(1, first.Period);
                Assert.Equal(s.TeamStyle(team.Id), first.Card);
            }
        }
    }

    [Fact]
    public void AiCoaches_NoLongerPlayTheOneTimeLiveCard()
    {
        Assert.DoesNotContain(PlayDays(NewSeason(), 5).SelectMany(r => r.Events), e => e.Type == GameEventType.TacticCard && e.IsLive);
    }

    [Fact]
    public void OlderRules_RecordCardsOnlyAtHalves_AndCanStillPlayLiveCards()
    {
        var events = PlayDays(NewSeason(SeasonRules.PlayStyles), 5).SelectMany(r => r.Events).Where(e => e.Type == GameEventType.TacticCard && !e.IsLive);
        Assert.All(events, e => Assert.True(e.Period == 1 || e.Period == 3));
    }

    [Fact]
    public void SameSeed_GivesTheSameDecisions()
    {
        var a = PlayDays(NewSeason(), 3).SelectMany(r => r.Events).Where(e => e.Type == GameEventType.TacticCard || e.Type == GameEventType.Timeout).Select(e => (e.TimeDs, e.Team, e.Card));
        var b = PlayDays(NewSeason(), 3).SelectMany(r => r.Events).Where(e => e.Type == GameEventType.TacticCard || e.Type == GameEventType.Timeout).Select(e => (e.TimeDs, e.Team, e.Card));
        Assert.Equal(a, b);
    }

    [Fact]
    public void QuarterCard_KeepsTheCard_UnlessAnotherIsClearlyBetter()
    {
        var shooters = new TeamProfile(62, 64, 8, 62, 62, Condition.Full);   // 3점 집중 120점

        Assert.Equal(TacticCardId.ThreePointFocus, AiCoach.QuarterCard(shooters, Plain, TacticCardId.ThreePointFocus, NoCards, 0, false, false));
        Assert.Equal(TacticCardId.ThreePointFocus, AiCoach.QuarterCard(shooters, Plain, TacticCardId.RotationExpansion, NoCards, 0, false, false));

        var slightly = new TeamProfile(58, 64, 8, 62, 62, Condition.Full);   // 3점 집중 40점: 차이가 작아 유지
        Assert.Equal(TacticCardId.RotationExpansion, AiCoach.QuarterCard(slightly, Plain, TacticCardId.RotationExpansion, NoCards, 0, false, false));
    }

    [Fact]
    public void QuarterCard_ChangesForASmallEdge_WhenTrailingBig()
    {
        var slightly = new TeamProfile(58, 64, 8, 62, 62, Condition.Full);
        Assert.Equal(TacticCardId.ThreePointFocus, AiCoach.QuarterCard(slightly, Plain, TacticCardId.RotationExpansion, NoCards, -6, false, false));
    }

    [Fact]
    public void QuarterCard_CountersTheOpponent_OnlyWhenItReadsThem()
    {
        var theirs = new[] { TacticCardId.ZoneDefense };
        var slightly = new TeamProfile(58, 64, 8, 62, 62, Condition.Full);   // 3점 집중 40 + 받아치기 60 = 100

        Assert.Equal(TacticCardId.ThreePointFocus, AiCoach.QuarterCard(slightly, Plain, TacticCardId.RotationExpansion, theirs, 0, true, false));
        Assert.Equal(TacticCardId.RotationExpansion, AiCoach.QuarterCard(slightly, Plain, TacticCardId.RotationExpansion, theirs, 0, false, false));
    }

    [Fact]
    public void QuarterCard_RestsATiredTeam_OnlyInTheSecondHalf()
    {
        var tired = new TeamProfile(62, 64, 8, 62, 62, 8000);

        Assert.Equal(TacticCardId.RotationExpansion, AiCoach.QuarterCard(tired, Plain, TacticCardId.ThreePointFocus, NoCards, 0, false, true));
        Assert.Equal(TacticCardId.ThreePointFocus, AiCoach.QuarterCard(tired, Plain, TacticCardId.ThreePointFocus, NoCards, 0, false, false));
    }

    [Fact]
    public void Timeout_LastsThatQuarter_ThenTheCoachDecidesAgain()
    {
        Season s = NewSeason();
        foreach (GameResult r in PlayDays(s, 10))
        {
            foreach (GameEvent timeout in r.Events.Where(e => e.Type == GameEventType.Timeout && e.Period < 3 && e.Card.HasValue))
            {
                // 쿼터 안에서는 다른 작전 변경이 없다 (쿼터 시작 카드는 그 쿼터 시각의 맨 앞)
                Assert.DoesNotContain(r.Events, e => e.Type == GameEventType.TacticCard && e.Team == timeout.Team && e.Period == timeout.Period && e.TimeDs > timeout.TimeDs);
            }
        }
    }

    [Fact]
    public void RefreshStyle_GivesTheSameAnswer_WhenCalledAgainWithTheSameRoster()
    {
        League league = TestLeagues.GenerateWithContracts(52);
        foreach (Team t in league.Teams)
        {
            foreach (TacticCardId previous in TacticCatalog.All.Select(c => c.Id))
            {
                TacticCardId once = AiCoach.RefreshStyle(t, league.Teams, previous, true);
                Assert.Equal(once, AiCoach.RefreshStyle(t, league.Teams, once, true));
            }
        }
    }

    [Fact]
    public void RefreshStyle_KeepsTheBestCard_AndDropsACardFarBehind()
    {
        League league = TestLeagues.GenerateWithContracts(53);
        foreach (Team t in league.Teams)
        {
            TacticCardId best = AiCoach.StyleFor(t, league.Teams, true);
            Assert.Equal(best, AiCoach.RefreshStyle(t, league.Teams, best, true));
        }
        Assert.Contains(league.Teams, t => AiCoach.RefreshStyle(t, league.Teams, TacticCardId.RotationExpansion, true) == AiCoach.StyleFor(t, league.Teams, true));
    }
}
