using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 세트 플레이: 공격마다 대본을 고르고, 아이솔레이션·포스트업은 스타에게 공이 더 간다
public sealed class SpatialPlayTests
{
    private const int Games = 60;
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static readonly Lazy<SpatialDiagnostics> Total = new(() =>
    {
        var d = new SpatialDiagnostics();
        for (int i = 0; i < Games; i++)
        {
            var setup = new GameSetup(League.Teams[i % 8], League.Teams[(i + 3) % 8], (ulong)(15000 + i));
            d.Add(SpatialSimulator.Run(setup).Diagnostics);
        }
        return d;
    });

    [Fact]
    public void EveryPlay_IsCalled_AndMotionStaysTheMostCommon()
    {
        SpatialDiagnostics d = Total.Value;
        foreach (SetPlay play in Enum.GetValues<SetPlay>()) Assert.True(d.Plays(play) > Games, $"{play} {d.Plays(play)}");
        Assert.True(d.Plays(SetPlay.Motion) > d.Plays(SetPlay.PickAndRoll));
        Assert.True(d.Plays(SetPlay.PickAndRoll) > d.Plays(SetPlay.Isolation));
    }

    [Fact]
    public void Isolation_AndPostUp_GiveTheStarMoreShots()
    {
        SpatialDiagnostics d = Total.Value;
        double motion = (double)d.PlayStarShots(SetPlay.Motion) / d.PlayShots(SetPlay.Motion);
        double iso = (double)d.PlayStarShots(SetPlay.Isolation) / d.PlayShots(SetPlay.Isolation);
        double post = (double)d.PlayStarShots(SetPlay.PostUp) / d.PlayShots(SetPlay.PostUp);
        // 모션에서도 주 공격수가 슛의 대부분을 쏘므로(설계), 5%p만 더 몰리면 대본이 먹힌 것이다.
        // 포스트업은 대본의 6%뿐이라 60경기로는 ±3%p쯤 흔들린다 (난수 흐름이 바뀌면 81%·84%를 오간다): 2%p로 본다
        Assert.True(iso >= motion + 0.05, $"iso {iso:P0} motion {motion:P0}");
        Assert.True(post >= motion + 0.02, $"post {post:P0} motion {motion:P0}");
    }

    [Fact]
    public void PlaySpots_StayOnTheCourt_AndNeverSendTheHandler()
    {
        var setup = new GameSetup(League.Teams[0], League.Teams[1], 1);
        var g = new GameState(setup);
        var w = new SpatialWorld(g, new SpatialDiagnostics(), null);
        w.SetupFormation(0);
        foreach (SetPlay play in Enum.GetValues<SetPlay>())
        {
            w.Play = play;
            w.PlayTicks = SpatialTuning.PlayTicks;
            w.Handler = 0;
            w.Star = 4;
            w.Screener = 3;
            for (int m = -1; m <= 1; m += 2)
            {
                w.Mirror = m;
                var taken = new HashSet<(int, int)>();
                for (int slot = 0; slot < 5; slot++)
                {
                    bool has = SetPlayAi.Spot(w, slot, out int x, out int y);
                    if (slot == 0) Assert.False(has);
                    if (!has) continue;
                    Assert.True(Court.InBounds(x, y) && y <= Court.HalfY, $"{play} {slot} {x},{y}");
                    Assert.True(taken.Add((x, y)), $"{play}: 두 선수가 같은 자리 {x},{y}");
                    if (play == SetPlay.PostUp && slot == w.Star) Assert.False(Court.InPaint(x, y), "포스트 자리는 페인트 밖");
                }
            }
        }
        w.PlayTicks = 0;
        Assert.False(SetPlayAi.Spot(w, 1, out _, out _));
    }
}
