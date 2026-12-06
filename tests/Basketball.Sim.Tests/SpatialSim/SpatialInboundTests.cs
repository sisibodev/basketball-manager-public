using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 11: 라인 밖 선수가 동료에게 인바운드 패스를 한다 (득점 뒤 엔드라인, 데드볼 뒤 사이드라인, 2~4쿼터 시작은 하프라인 옆).
// 보너스 전 수비 파울도 멈췄다가 같은 팀이 가까운 사이드라인에서 넣는다
public sealed class SpatialInboundTests
{
    private static GameResult Game(ulong seed, bool inboundPasses)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, inboundPasses: inboundPasses);
        return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
    }

    [Fact]
    public void EveryInboundWait_EndsWithAPassToATeammate()
    {
        GameResult r = Game(5, inboundPasses: true);
        SpatialTrace t = r.Trace!;
        int waits = 0;
        for (int f = 0; f + 1 < t.FrameCount; f++)
        {
            if (t.HandlerMove(f) != SpatialTrace.MoveInbound || t.HandlerMove(f + 1) == SpatialTrace.MoveInbound) continue;
            waits++;
            int inbounder = t.BallHolderId(f);
            // 대기 마지막 프레임 다음 이벤트는 넣는 선수의 패스다
            GameEvent next = r.Events[t.EventCount(f)];
            Assert.Equal(GameEventType.Pass, next.Type);
            Assert.Equal(inbounder, next.PlayerId);
            Assert.NotEqual(inbounder, next.OtherId);
        }
        Assert.True(waits > 100, $"inbound passes {waits}");
    }

    [Fact]
    public void DefensiveFoulBeforeTheBonus_StopsPlay_AndTheSameTeamInboundsToTheFouledPlayer()
    {
        int fouls = 0, kept = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            GameResult r = Game(seed, inboundPasses: true);
            for (int i = 0; i + 1 < r.Events.Count; i++)
            {
                GameEvent e = r.Events[i];
                if (e.Type != GameEventType.Foul || e.Offensive || e.Style != PlayStyle.None) continue;
                GameEvent? after = r.Events.Skip(i + 1).Where(x => x.Type != GameEventType.Substitution).Cast<GameEvent?>().FirstOrDefault();
                if (after == null || after.Value.Type == GameEventType.FreeThrow) continue;   // 보너스: 자유투
                fouls++;
                if (after.Value.Type == GameEventType.Pass && after.Value.Team != e.Team && after.Value.OtherId == e.OtherId) kept++;
            }
        }
        Assert.True(fouls > 10, $"fouls {fouls}");
        Assert.True(kept >= fouls * 9 / 10, $"{kept} of {fouls} fouls restart with an inbound to the fouled player");
    }

    [Fact]
    public void OlderRules_KeepTheInbounderDribblingIn()
    {
        GameResult r = Game(5, inboundPasses: false);
        SpatialTrace t = r.Trace!;
        for (int f = 0; f < t.FrameCount; f++) Assert.NotEqual(SpatialTrace.MoveInbound, t.HandlerMove(f));
    }
}
