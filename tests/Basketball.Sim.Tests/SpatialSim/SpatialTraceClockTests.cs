using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.SpatialSim;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.SpatialSim;

// 좌표 기록의 시각은 앞으로만 간다 (경기 화면이 시각으로 장면을 찾아 건너뛴다)
public sealed class SpatialTraceClockTests
{
    private readonly ITestOutputHelper _out;

    public SpatialTraceClockTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void TraceTime_NeverGoesBack()
    {
        League league = TestLeagues.Generate(55, teamCount: 6);
        int backs = 0;
        for (int i = 0; i < 40; i++)
        {
            GameResult r = SpatialSimulator.Run(new GameSetup(league.Teams[i % 6], league.Teams[(i + 1) % 6], (ulong)(500 + i), homeAiCoach: true, awayAiCoach: true,
                roleBasedPlay: true, quarterlyCoaching: true, inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true),
                new SpatialOptions { RecordTrace = true }).Result;
            SpatialTrace t = r.Trace!;
            for (int f = 1; f < t.FrameCount; f++)
            {
                if (t.TimeDs(f) >= t.TimeDs(f - 1)) continue;
                backs++;
                if (backs <= 10)
                {
                    var events = Enumerable.Range(t.EventCount(f - 1), t.EventCount(f) - t.EventCount(f - 1)).Select(e => $"{r.Events[e].Type}/{r.Events[e].Style}@{r.Events[e].TimeDs}");
                    _out.WriteLine($"game {i} frame {f}: {t.TimeDs(f - 1)} -> {t.TimeDs(f)} [{string.Join(", ", events)}]");
                }
            }
        }
        Assert.Equal(0, backs);
    }
}
