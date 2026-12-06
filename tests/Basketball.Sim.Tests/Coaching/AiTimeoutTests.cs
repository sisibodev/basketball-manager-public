using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Tests.Game;

namespace Basketball.Sim.Tests.Coaching;

// AI 감독 작전 타임: 상대 연속 득점·막판 접전에 부르고, 쿼터·경기당 한도를 지키며, 사람 팀은 부르지 않는다.
// 작전 타임은 양 팀 코트 위 선수의 체력을 조금 채운다. 경기 전 작전은 경기마다 조금씩 다르다
public sealed class AiTimeoutTests
{
    private static List<(GameResult r, bool humanHome)> Games(int count)
    {
        League league = TestLeagues.Generate(31);
        var list = new List<(GameResult, bool)>();
        for (int i = 0; i < count; i++)
        {
            GameSetup basic = CalibrationTests.RandomMatchup(league, 31, i);
            bool humanHome = i % 2 == 0;
            var setup = new GameSetup(basic.Home, basic.Away, basic.Seed, homeAiCoach: !humanHome, awayAiCoach: humanHome);
            list.Add((GameSimulator.Simulate(setup), humanHome));
        }
        return list;
    }

    [Fact]
    public void AiCallsTimeouts_WithinItsLimits_AndTheHumanSideNever()
    {
        int total = 0, late = 0;
        foreach ((GameResult r, bool humanHome) in Games(200))
        {
            int human = humanHome ? GameResult.HomeSide : GameResult.AwaySide;
            var timeouts = r.Events.Where(e => e.Type == GameEventType.Timeout).ToList();
            Assert.DoesNotContain(timeouts, e => e.Team == human);
            Assert.True(timeouts.Count <= AiCoach.MaxTimeoutsPerGame);
            foreach (var perPeriod in timeouts.GroupBy(e => e.Period))
            {
                Assert.True(perPeriod.Count() <= AiCoach.TimeoutsPerPeriod(perPeriod.Key), $"period {perPeriod.Key}: {perPeriod.Count()}");
            }
            total += timeouts.Count;
            late += timeouts.Count(e => e.Card == TacticCardId.AceIsolation && e.Period >= 4);
        }
        Assert.InRange(total / 200.0, 0.5, 4.0);
        Assert.True(late > 0, "close games end with a late timeout now and then");
    }

    [Fact]
    public void RunAgainstTheAi_IsWhatTriggersAnEarlyTimeout()
    {
        foreach ((GameResult r, bool humanHome) in Games(120))
        {
            int ai = humanHome ? GameResult.AwaySide : GameResult.HomeSide;
            var events = r.Events.ToList();
            for (int i = 0; i < events.Count; i++)
            {
                GameEvent t = events[i];
                if (t.Type != GameEventType.Timeout || t.Period >= 4) continue;
                // 그 시점까지 이 쿼터 최근 3분 동안 상대가 8점 이상 더 냈다
                int diff = 0;
                for (int k = i - 1; k >= 0; k--)
                {
                    GameEvent e = events[k];
                    if (e.Period != t.Period || e.TimeDs < t.TimeDs - AiCoach.RunWindowDs) break;
                    if (e.Type == GameEventType.Timeout && e.Team == ai) break;
                    int pts = e.Type == GameEventType.Shot && e.Made ? (e.Shot == ShotKind.Three ? 3 : 2) : e.Type == GameEventType.FreeThrow && e.Made ? 1 : 0;
                    diff += e.Team == ai ? -pts : pts;
                }
                Assert.True(diff >= AiCoach.RunMargin, $"timeout after a {diff}-point run");
            }
        }
    }

    [Fact]
    public void Timeout_GivesBothTeamsABreather()
    {
        League league = TestLeagues.Generate(32, teamCount: 2);
        var session = new GameSession(new GameSetup(league.Teams[0], league.Teams[1], 5));
        while (!session.HasReached(2, 3000)) session.Step();
        int Energy(int side) => session.Players(side).Where(p => p.OnCourt).Sum(p => p.EnergyPct);
        int home = Energy(0), away = Energy(1);
        Assert.True(session.Apply(GameResult.HomeSide, CoachCommand.Timeout(2, 3000, null)));
        Assert.True(Energy(0) > home && Energy(1) > away, $"home {home}→{Energy(0)}, away {away}→{Energy(1)}");
    }

    [Fact]
    public void PregamePlan_VariesFromGameToGame()
    {
        League league = TestLeagues.Generate(33, teamCount: 4);
        var firstHalf = new HashSet<TacticCardId>();
        for (ulong seed = 1; seed <= 50; seed++)
        {
            foreach (TacticCardId c in AiCoach.PlanFor(league.Teams[0], league.Teams[1], seed: seed).CardsFor(1)) firstHalf.Add(c);
        }
        Assert.True(firstHalf.Count >= 2, $"the same matchup always opened with {string.Join(", ", firstHalf)}");
    }
}
