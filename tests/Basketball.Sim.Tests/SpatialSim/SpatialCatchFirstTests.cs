using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 15: 쿼터 막판 상대 슛이 빗나가 리바운드를 잡은 그 순간에 바로 버저비터를 쏘지 않는다 (공을 잡고 한 틱 뒤에 쏜다)
public sealed class SpatialCatchFirstTests
{
    private static GameResult Game(bool catchFirst, int i)
    {
        League league = TestLeagues.Generate(93, teamCount: 6);
        return SpatialSimulator.Simulate(new GameSetup(league.Teams[i % 6], league.Teams[(i + 1) % 6], (ulong)(700 + i), homeAiCoach: true, awayAiCoach: true,
            roleBasedPlay: true, quarterlyCoaching: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true,
            catchFirst: catchFirst));
    }

    // 수비 리바운드와 같은 순간에 그 팀이 쏜 슛 (교체 같은 이벤트는 건너뛴다)
    private static int InstantShots(GameResult r)
    {
        int count = 0;
        for (int i = 1; i < r.Events.Count; i++)
        {
            GameEvent shot = r.Events[i];
            if (shot.Type != GameEventType.Shot) continue;
            int k = i - 1;
            while (k > 0 && r.Events[k].Type == GameEventType.Substitution) k--;
            GameEvent before = r.Events[k];
            bool gained = before.Type == GameEventType.Rebound && !before.Offensive;
            if (gained && before.Team == shot.Team && before.TimeDs == shot.TimeDs) count++;
        }
        return count;
    }

    [Fact]
    public void NoShot_InTheSameInstantAsTheReboundOrSteal_FromRules15()
    {
        int before = 0, after = 0;
        for (int i = 0; i < 40; i++)
        {
            before += InstantShots(Game(catchFirst: false, i));
            after += InstantShots(Game(catchFirst: true, i));
        }
        Assert.True(before > 0, "the old rules did shoot in the same instant (the test sees the case)");
        Assert.Equal(0, after);
    }

    // 규칙 판 15: 필드골이 들어간 뒤 바로 교체하지 않는다 (4쿼터·연장 마지막 2분만 된다). 부상·5반칙 교체는 예외
    [Fact]
    public void NoSubstitution_RightAfterAMadeBasket_FromRules15()
    {
        League league = TestLeagues.Generate(93, teamCount: 6);
        int before = 0, after = 0;
        for (int i = 0; i < 20; i++)
        {
            foreach (bool nba in new[] { false, true })
            {
                GameResult r = SpatialSimulator.Simulate(new GameSetup(league.Teams[i % 6], league.Teams[(i + 1) % 6], (ulong)(800 + i), homeAiCoach: true, awayAiCoach: true,
                    roleBasedPlay: true, quarterlyCoaching: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true,
                    catchFirst: true, nbaSubs: nba));
                int count = SubsAfterMadeBaskets(r);
                if (nba) after += count;
                else before += count;
            }
        }
        Assert.True(before > 0, "the old rules did substitute after made baskets");
        Assert.Equal(0, after);
    }

    // 성공한 필드골 바로 뒤(같은 시각) 교체. 4쿼터·연장 마지막 2분과 부상·5반칙으로 나간 선수 교체는 뺀다
    private static int SubsAfterMadeBaskets(GameResult r)
    {
        var forced = new HashSet<int>(r.Home.Lines.Concat(r.Away.Lines).Where(l => l.Injured || l.Pf >= SimTuning.FoulOutLimit).Select(l => l.Player.Id));
        int count = 0;
        for (int i = 1; i < r.Events.Count; i++)
        {
            GameEvent sub = r.Events[i];
            if (sub.Type != GameEventType.Substitution || forced.Contains(sub.OtherId)) continue;
            int k = i - 1;
            while (k > 0 && r.Events[k].Type == GameEventType.Substitution) k--;
            GameEvent before = r.Events[k];
            bool late = before.Period >= SimTuning.RegulationPeriods && r.Events.Any(e => e.Type == GameEventType.PeriodEnd && e.Period == before.Period && e.TimeDs - before.TimeDs <= 1200);
            if (before.Type == GameEventType.Shot && before.Made && !late) count++;
        }
        return count;
    }

    [Fact]
    public void PlayerMode_StartsOnRules15OrLater()
    {
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.CatchFirst);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.CatchFirst).UsesCatchFirst);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.QuarterSpread).UsesCatchFirst);
    }
}
