using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 13: 쿼터가 공격 시간보다 먼저 끝나면 기존 시뮬처럼 마지막 슛 시점을 정한다 (1~3쿼터는 대개 1~2.5초 전, 8%는 버저와 함께).
// 딥 쓰리 스킬은 3점 자리에서 더 물러서고, 27ft 넘는 3점은 딥 쓰리로 기록한다
public sealed class SpatialLastShotTests
{
    private static List<GameResult> Games(bool rules13, int count = 30)
    {
        League league = TestLeagues.Generate(77, teamCount: 6);
        var games = new List<GameResult>();
        for (int i = 0; i < count; i++)
        {
            Team home = league.Teams[i % 6], away = league.Teams[(i + 1) % 6];
            games.Add(SpatialSimulator.Simulate(new GameSetup(home, away, (ulong)(900 + i), homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true,
                quarterlyCoaching: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: rules13)));
        }
        return games;
    }

    // 1~3쿼터 끝 2.5초 안에 쏜 슛
    private static List<GameEvent> QuarterEndShots(GameResult r)
    {
        var shots = new List<GameEvent>();
        foreach (GameEvent end in r.Events.Where(e => e.Type == GameEventType.PeriodEnd && e.Period <= 3))
        {
            shots.AddRange(r.Events.Where(e => e.Type == GameEventType.Shot && e.Period == end.Period && end.TimeDs - e.TimeDs <= SimTuning.LastShotMaxLeftDs));
        }
        return shots;
    }

    [Fact]
    public void QuarterEnds_UsuallyShootBeforeTheBuzzer_AndSometimesWithIt()
    {
        List<GameEvent> shots = Games(rules13: true).SelectMany(QuarterEndShots).ToList();
        int buzzer = shots.Count(e => e.Style == PlayStyle.BuzzerBeater);
        Assert.True(shots.Count >= 40, $"quarter-end shots {shots.Count}");
        Assert.InRange((double)buzzer / shots.Count, 0.01, 0.35);
        Assert.True(shots.Count - buzzer > buzzer, "most last shots go up with a second or two left");
    }

    [Fact]
    public void DeepThrees_AreLongThrees_OnlyFromRules13()
    {
        List<GameEvent> deep = Games(rules13: true).SelectMany(r => r.Events).Where(e => e.Style == PlayStyle.DeepThree).ToList();
        Assert.NotEmpty(deep);
        Assert.All(deep, e => Assert.Equal(ShotKind.Three, e.Shot));
        Assert.DoesNotContain(Games(rules13: false, count: 6).SelectMany(r => r.Events), e => e.Style == PlayStyle.DeepThree);
    }
}
