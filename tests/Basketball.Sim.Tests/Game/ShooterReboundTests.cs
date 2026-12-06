using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Seasons;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.Game;

// 놓친 슛을 슈터 본인이 다시 잡는 비율: 3점은 드물고(긴 리바운드), 골밑은 풋백으로 잦다
public sealed class ShooterReboundTests(ITestOutputHelper output)
{
    [Fact]
    public void Shooters_RarelyReboundTheirOwnMissedThree_ButOftenPutBackALayup()
    {
        League league = TestLeagues.GenerateWithContracts(5);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20), 5);
        var orb = new Dictionary<ShotKind, int>();
        var self = new Dictionary<ShotKind, int>();
        int misses = 0, offensive = 0;
        while (s.Phase != SeasonPhase.Playoffs && s.Phase != SeasonPhase.Completed)
        {
            foreach (GameResult r in s.SimulateDay())
            {
                IReadOnlyList<GameEvent> ev = r.Events;
                for (int i = 0; i < ev.Count; i++)
                {
                    GameEvent e = ev[i];
                    if (e.Type != GameEventType.Shot || e.Made) continue;
                    int k = i + 1;
                    while (k < ev.Count && ev[k].Type == GameEventType.Block) k++;
                    if (k >= ev.Count || ev[k].Type != GameEventType.Rebound) continue;
                    misses++;
                    if (!ev[k].Offensive) continue;
                    offensive++;
                    orb[e.Shot] = orb.GetValueOrDefault(e.Shot) + 1;
                    if (ev[k].PlayerId == e.PlayerId) self[e.Shot] = self.GetValueOrDefault(e.Shot) + 1;
                }
            }
        }
        double Share(ShotKind kind) => 100.0 * self.GetValueOrDefault(kind) / Math.Max(1, orb.GetValueOrDefault(kind));
        output.WriteLine($"team ORB rate {100.0 * offensive / misses:0.0}% · shooter's own share of ORB: three {Share(ShotKind.Three):0.0}%, mid {Share(ShotKind.Mid):0.0}%, rim {Share(ShotKind.Rim):0.0}%");

        Assert.InRange(Share(ShotKind.Three), 1.0, 8.0);
        Assert.InRange(Share(ShotKind.Mid), 5.0, 15.0);
        Assert.InRange(Share(ShotKind.Rim), 20.0, 35.0);
        Assert.InRange(100.0 * offensive / misses, 18.0, 27.0);   // 팀 공격 리바운드 비율은 그대로
    }
}
