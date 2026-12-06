using Basketball.Sim.Game;
using Basketball.Sim.Generation;

namespace Basketball.Sim.Tests.Game;

public sealed class GameSessionTests
{
    private static readonly League League = TestLeagues.Generate(606, teamCount: 4);

    private static GameSetup Setup(ulong seed, TacticPlan? home = null) =>
        new GameSetup(League.Teams[0], League.Teams[1], seed, homePlan: home);

    // 지정한 쿼터·남은 시간 이하가 되는 첫 시점까지 진행
    private static void StepUntil(GameSession s, int period, int remainingDs)
    {
        while (!s.IsFinished && (s.Period < period || (s.Period == period && s.RemainingDs > remainingDs)))
        {
            s.Step();
        }
    }

    [Fact]
    public void SteppingToEnd_EqualsSkip()
    {
        GameResult skipped = GameSimulator.Simulate(Setup(11));
        var session = new GameSession(Setup(11));
        while (!session.IsFinished) session.Step();

        Assert.Equal(skipped.Hash, session.Result.Hash);
    }

    [Fact]
    public void LiveCard_CanBeUsedOncePerTeam()
    {
        var s = new GameSession(Setup(3));
        StepUntil(s, 2, 3000);

        Assert.True(s.CanPlayLiveCard(0));
        Assert.Equal(LiveCardResult.Played, s.PlayLiveCard(0, TacticCardId.RunAndGun));
        Assert.False(s.CanPlayLiveCard(0));
        Assert.Equal(LiveCardResult.AlreadyUsed, s.PlayLiveCard(0, TacticCardId.ThreePointFocus));
        Assert.Equal(LiveCardResult.Played, s.PlayLiveCard(1, TacticCardId.ThreePointFocus)); // 상대 팀은 별도

        GameEvent e = s.Events.Last(x => x.Type == GameEventType.TacticCard && x.Team == 0);
        Assert.True(e.IsLive);
        Assert.Equal(TacticCardId.RunAndGun, e.Card);
        Assert.Equal(2, e.Period);
    }

    [Fact]
    public void LiveCard_IsRejectedWhenAlreadyInThisHalfsPlan()
    {
        TacticPlan plan = TacticPlan.ByHalf(new[] { TacticCardId.RunAndGun }, Array.Empty<TacticCardId>());
        var s = new GameSession(Setup(4, plan));
        StepUntil(s, 1, 6000);

        Assert.Equal(LiveCardResult.AlreadyActive, s.PlayLiveCard(0, TacticCardId.RunAndGun));
        Assert.True(s.CanPlayLiveCard(0)); // 거절되면 사용 횟수를 소모하지 않는다

        StepUntil(s, 3, 7000);
        Assert.Equal(LiveCardResult.Played, s.PlayLiveCard(0, TacticCardId.RunAndGun)); // 후반 계획에는 없다
    }

    [Fact]
    public void LiveCard_AfterGameEnds_IsGameOver()
    {
        var s = new GameSession(Setup(5));
        s.RunToEnd();

        Assert.Equal(LiveCardResult.GameOver, s.PlayLiveCard(0, TacticCardId.RunAndGun));
        Assert.Throws<InvalidOperationException>(() => s.Step());
    }

    [Fact]
    public void SameSeedSameCardSameMoment_GivesSameGame()
    {
        GameResult Play()
        {
            var s = new GameSession(Setup(21));
            StepUntil(s, 3, 4000);
            s.PlayLiveCard(0, TacticCardId.ThreePointFocus);
            return s.RunToEnd();
        }

        GameResult a = Play();
        GameResult b = Play();
        GameResult none = GameSimulator.Simulate(Setup(21));

        Assert.Equal(a.Hash, b.Hash);
        Assert.NotEqual(none.Hash, a.Hash);
    }

    [Fact]
    public void LiveCard_LastsUntilEndOfItsHalfOnly()
    {
        var setup = Setup(1);
        var team = new TeamState(0, League.Teams[0], TacticPlan.None, setup)
        {
            LiveCard = TacticCardId.ThreePointFocus,
            LiveHalf = TacticPlan.HalfOf(2),
        };

        Assert.Contains(TacticCardId.ThreePointFocus, team.ActiveCards(2));
        Assert.DoesNotContain(TacticCardId.ThreePointFocus, team.ActiveCards(3));
    }

    [Fact]
    public void LiveCard_InThirdQuarter_RaisesSecondHalfThrees()
    {
        long baseline = 0, withCard = 0;
        for (int i = 0; i < 300; i++)
        {
            GameResult b = GameSimulator.Simulate(Setup((ulong)i));
            var s = new GameSession(Setup((ulong)i));
            StepUntil(s, 3, 7200);
            s.PlayLiveCard(0, TacticCardId.ThreePointFocus);
            GameResult c = s.RunToEnd();

            baseline += SecondHalfHomeThrees(b);
            withCard += SecondHalfHomeThrees(c);
        }

        Assert.True(withCard > baseline * 11 / 10, $"2nd half home 3PA {baseline} -> {withCard}");
    }

    [Fact]
    public void InvalidSide_Throws()
    {
        var s = new GameSession(Setup(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.PlayLiveCard(2, TacticCardId.RunAndGun));
    }

    private static long SecondHalfHomeThrees(GameResult r) =>
        r.Events.Count(e => e.Type == GameEventType.Shot && e.Team == 0 && e.Shot == ShotKind.Three && e.Period >= 3);
}
