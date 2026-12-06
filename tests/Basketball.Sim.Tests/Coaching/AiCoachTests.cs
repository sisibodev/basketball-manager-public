using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Coaching;

public sealed class AiCoachTests
{
    private readonly ITestOutputHelper _output;

    public AiCoachTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void Plans_AreValid_AndVaryAcrossTheLeague()
    {
        League league = TestLeagues.Generate(501);
        var counts = new Dictionary<TacticCardId, int>();
        foreach (Team t in league.Teams)
        {
            TacticPlan plan = AiCoach.PlanFor(t, league.Teams[(t.Id + 1) % league.Teams.Count]);
            Assert.InRange(plan.CardsFor(1).Count, 0, TacticPlan.MaxCardsPerHalf);
            foreach (TacticCardId c in plan.CardsFor(1)) counts[c] = counts.GetValueOrDefault(c) + 1;
        }
        _output.WriteLine(string.Join(", ", counts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}")));
        Assert.True(counts.Count >= 3, "AI should use at least 3 different cards across 30 teams");
    }

    [Fact]
    public void TiredTeam_AddsRotationExpansionInSecondHalf()
    {
        League league = TestLeagues.Generate(502, teamCount: 4);
        TacticPlan fresh = AiCoach.PlanFor(league.Teams[0], league.Teams[1]);
        TacticPlan tired = AiCoach.PlanFor(league.Teams[0], league.Teams[1], _ => 8000);

        Assert.DoesNotContain(TacticCardId.RotationExpansion, fresh.CardsFor(3));
        Assert.Contains(TacticCardId.RotationExpansion, tired.CardsFor(3));
    }

    [Theory]
    [InlineData(TacticCardId.FullCourtPress, TacticCardId.RunAndGun)]
    [InlineData(TacticCardId.ZoneDefense, TacticCardId.ThreePointFocus)]
    [InlineData(TacticCardId.AceIsolation, TacticCardId.ZoneDefense)]
    [InlineData(TacticCardId.BoxAndOne, TacticCardId.ThreePointFocus)]
    [InlineData(TacticCardId.SwitchDefense, TacticCardId.PostUpFocus)]
    [InlineData(TacticCardId.PostUpFocus, TacticCardId.ZoneDefense)]
    public void LiveCounter_AnswersTheOpponentsCard(TacticCardId theirs, TacticCardId expected)
    {
        Assert.Equal(expected, AiCoach.LiveCounter(Array.Empty<TacticCardId>(), new[] { theirs }));
        Assert.Null(AiCoach.LiveCounter(new[] { expected }, new[] { theirs })); // 이미 쓰고 있으면 안 낸다
    }

    [Fact]
    public void AiSide_PlaysALiveCardWhenTrailing_AndStepEqualsSkip()
    {
        League league = TestLeagues.Generate(503, teamCount: 4);
        var press = TacticPlan.WholeGame(TacticCardId.FullCourtPress);
        int played = 0;
        for (int i = 0; i < 60; i++)
        {
            var setup = new GameSetup(league.Teams[0], league.Teams[1], (ulong)i, awayPlan: press, homeAiCoach: true);
            GameResult skip = GameSimulator.Simulate(setup);
            var session = new GameSession(setup);
            while (!session.IsFinished) session.Step();
            Assert.Equal(skip.Hash, session.Result.Hash);

            var live = skip.Events.Where(e => e.Type == GameEventType.TacticCard && e.IsLive).ToList();
            if (live.Count == 0) continue;
            played++;
            Assert.All(live, e => Assert.Equal(0, e.Team));                     // AI 쪽(홈)만
            Assert.All(live, e => Assert.Equal(TacticCardId.RunAndGun, e.Card)); // 프레스에는 런 앤 건
        }
        Assert.True(played > 0, "the AI should have trailed and answered at least once in 60 games");
    }

    [Fact]
    public void Season_AiTeamsTradeWithEachOther_BeforeTheDeadlineOnly()
    {
        League league = TestLeagues.GenerateWithContracts(504);
        int human = 0;
        var humanRoster = league.Teams[human].Roster.Select(p => p.Id).ToHashSet();
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 82, humanTeamId: human), 504);

        s.SimulateToEnd();

        _output.WriteLine(string.Join("\n", s.Transactions));
        Assert.NotEmpty(s.Transactions);
        Assert.True(league.Teams[human].Roster.Select(p => p.Id).ToHashSet().SetEquals(humanRoster)); // 사람 팀은 건드리지 않는다
        Assert.All(s.Transactions, t => Assert.True(int.Parse(t.Split(' ')[1].TrimEnd(':')) <= s.TradeDeadlineDay));
        Assert.All(league.Teams, t => Assert.InRange(t.Roster.Count, league.Rules!.MinRoster, league.Rules!.MaxRoster));
    }

    [Fact]
    public void Season_AiTradesAndTraining_AreDeterministic()
    {
        (string[] news, int[][] rosters, int[][] ratings) Run()
        {
            League league = TestLeagues.GenerateWithContracts(506);
            Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 82, humanTeamId: 0), 506);
            s.SetTraining(0, new TrainingPlan(TrainingFocus.Shooting, TrainingIntensity.Hard));
            s.SimulateUntil(SeasonPhase.Playoffs);
            return (s.Transactions.ToArray(),
                league.Teams.Select(t => t.Roster.Select(p => p.Id).ToArray()).ToArray(),
                league.Teams[0].Roster.Select(p => p.Ratings.ToArray()).ToArray());
        }

        var a = Run();
        var b = Run();
        Assert.NotEmpty(a.news);
        Assert.Equal(a.news, b.news);
        Assert.Equal(a.rosters, b.rosters);
        Assert.Equal(a.ratings, b.ratings);
    }

    [Fact]
    public void Season_HumanPlanIsUsedForTheHumanTeam()
    {
        League league = TestLeagues.Generate(505, teamCount: 8);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, playoffTeamsPerConference: 4, humanTeamId: 2), 1);
        s.HumanPlan = TacticPlan.WholeGame(TacticCardId.ZoneDefense);

        var results = new List<GameResult>();
        s.SimulateUntil(SeasonPhase.Playoffs, results.Add);

        var humanGames = results.Where(r => r.Home.Team.Id == 2 || r.Away.Team.Id == 2).ToList();
        Assert.All(humanGames, r =>
        {
            int side = r.Home.Team.Id == 2 ? 0 : 1;
            var planCards = r.Events.Where(e => e.Type == GameEventType.TacticCard && !e.IsLive && e.Team == side).Select(e => e.Card).ToList();
            Assert.All(planCards, c => Assert.Equal(TacticCardId.ZoneDefense, c));
            Assert.DoesNotContain(r.Events, e => e.Type == GameEventType.TacticCard && e.IsLive && e.Team == side); // 사람 팀은 AI가 대신 안 쓴다
        });
    }

    // ── 적응형: 전·후반 다른 카드, 사람 작전 받아치기 ──

    [Fact]
    public void Halves_UseDifferentCards_ForMostMatchups()
    {
        League league = TestLeagues.Generate(506);
        int split = 0, total = 0;
        foreach (Team me in league.Teams)
        {
            foreach (Team opp in league.Teams.Where(t => t.Id != me.Id))
            {
                TacticPlan plan = AiCoach.PlanFor(me, opp);
                total++;
                if (!plan.CardsFor(1).SequenceEqual(plan.CardsFor(3))) split++;
            }
        }
        _output.WriteLine($"different halves: {split}/{total}");
        Assert.True(split * 2 > total, "more than half of the matchups use a different card after halftime");
    }

    [Fact]
    public void HumanPlan_IsCounteredAboutFortyPercentOfTheTime()
    {
        League league = TestLeagues.Generate(507, teamCount: 4);
        TacticPlan human = TacticPlan.WholeGame(TacticCardId.FullCourtPress);
        int countered = 0, halves = 0;
        for (ulong seed = 1; seed <= 1000; seed++)
        {
            // 경기마다 고르는 카드가 달라질 수 있어, 같은 seed로 사람 작전을 모를 때 이미 런앤건을 고른 하프는 뺀다
            TacticPlan plain = AiCoach.PlanFor(league.Teams[1], league.Teams[0], seed: seed);
            TacticPlan plan = AiCoach.PlanFor(league.Teams[1], league.Teams[0], opponentPlan: human, seed: seed);
            foreach (int period in new[] { 1, 3 }.Where(p => !plain.CardsFor(p).Contains(TacticCardId.RunAndGun)))
            {
                halves++;
                if (plan.CardsFor(period).Contains(TacticCardId.RunAndGun)) countered++;
            }
        }
        double rate = (double)countered / halves;
        _output.WriteLine($"countered halves: {rate:P1}");
        Assert.InRange(rate, AiCoach.CounterChanceBp / 10000.0 - 0.05, AiCoach.CounterChanceBp / 10000.0 + 0.05);
    }

    [Fact]
    public void Season_AiPlanAgainstTheHuman_MatchesThePreviewFormula()
    {
        League league = TestLeagues.Generate(508, teamCount: 8);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 10, playoffTeamsPerConference: 4, humanTeamId: 0, rulesVersion: SeasonRules.PlayStyles), 3);
        s.HumanPlan = TacticPlan.ByHalf(new[] { TacticCardId.AceIsolation }, new[] { TacticCardId.ZoneDefense });
        int checkedGames = 0;
        while (s.Phase != SeasonPhase.Playoffs && checkedGames < 5)
        {
            GameSetup? today = s.HumanGameToday();
            if (today != null)
            {
                Team opp = today.Home.Id == 0 ? today.Away : today.Home;
                TacticPlan aiPlan = today.Home.Id == 0 ? today.AwayPlan : today.HomePlan;
                TacticPlan preview = AiCoach.PlanFor(opp, league.Teams[0], s.ConditionOf, id => s.InjuryGamesRemaining(id) == 0, s.HumanPlan,
                    s.AiPlanSeed(s.Day, opp.Id), s.Options.RoleBasedPlay);
                Assert.Equal(preview.CardsFor(1), aiPlan.CardsFor(1));
                Assert.Equal(preview.CardsFor(3), aiPlan.CardsFor(3));
                checkedGames++;
            }
            s.SimulateDay();
        }
        Assert.Equal(5, checkedGames);
    }
}
