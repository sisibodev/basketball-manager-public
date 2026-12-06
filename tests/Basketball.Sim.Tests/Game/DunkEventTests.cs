using Basketball.Sim.Game;
using Basketball.Sim.Generation;

namespace Basketball.Sim.Tests.Game;

// 덩크 표시(소리·연출·중계가 쓴다): 들어간 앨리웁은 항상 덩크, 풋백도 키와 점프가 되면 덩크
public sealed class DunkEventTests
{
    [Fact]
    public void MadeAlleyOops_AreAlwaysDunks_AndSomePutbacksAreToo()
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), 7);
        int alleyOops = 0, putbacks = 0, putbackDunks = 0;
        for (int i = 0; i < 300; i++)
        {
            int n = league.Teams.Count, home = i % n, away = (home + 1) % n;
            GameResult r = GameSimulator.Simulate(new GameSetup(league.Teams[home], league.Teams[away], 7UL + (ulong)i, roleBasedPlay: true));
            var events = r.Events;
            for (int k = 0; k < events.Count; k++)
            {
                GameEvent e = events[k];
                if (e.Type != GameEventType.Shot || !e.Made || e.Shot != ShotKind.Rim) continue;
                if (e.Style == PlayStyle.AlleyOop)
                {
                    alleyOops++;
                    Assert.True(e.Dunk);
                }
                // 풋백: 바로 앞 기록(패스·교체를 빼고)이 같은 선수의 공격 리바운드
                int before = k - 1;
                while (before >= 0 && events[before].Type != GameEventType.Rebound && events[before].Type != GameEventType.Shot && events[before].Type != GameEventType.Pass) before--;
                if (before >= 0 && events[before].Type == GameEventType.Rebound && events[before].Offensive && events[before].PlayerId == e.PlayerId)
                {
                    putbacks++;
                    if (e.Dunk) putbackDunks++;
                }
            }
        }
        Assert.True(alleyOops > 0);
        Assert.True(putbackDunks > 0, $"putbacks {putbacks}, dunks {putbackDunks}");
        Assert.True(putbackDunks < putbacks, $"alley-oops {alleyOops}, putbacks {putbacks}, putback dunks {putbackDunks}");
    }
}
