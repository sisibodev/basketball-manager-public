using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

// 규칙 판 33 (NBA 2025-26 헤이브 기록 규칙): 1~3쿼터 남은 3초 안, 백코트에서 시작한 플레이, 림 36ft 밖에서 던져 빗나간 슛은
// 슈터의 야투·3점 시도가 아니라 팀 야투·3점 시도로 센다. 성공한 헤이브는 평소처럼 슈터 기록이다
public sealed class SpatialHeaveStatsTests
{
    private const int Games = 40;

    private static GameSetup Setup(League league, ulong seed, bool rules33) =>
        new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true,
            heaveStats: rules33);

    private static readonly League League = TestLeagues.Generate(3333, teamCount: 4);

    private static GameResult Play(ulong seed, bool rules33) => SpatialSimulator.Simulate(Setup(League, seed, rules33));

    [Fact]
    public void HeaveStats_IsRules33PlayerMode()
    {
        Assert.Equal(33, SeasonRules.HeaveStats);
        Assert.True(SeasonRules.PlayerModeCurrent >= SeasonRules.HeaveStats);   // 판 34부터도 헤이브 규칙은 그대로
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PlayerModeCurrent).UsesHeaveStats);
        Assert.True(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.HeaveStats).UsesHeaveStats);
        Assert.False(new SeasonOptions(myPlayerId: 1, rulesVersion: SeasonRules.PositionRoles).UsesHeaveStats);
        Assert.False(new SeasonOptions(rulesVersion: SeasonRules.Current).UsesHeaveStats);   // 감독 모드(기존 시뮬)는 위치가 없어 해당 없음
    }

    // 같은 시드에서 판 33은 경기가 똑같이 흘러간다 (득점·이벤트 순서 그대로). 바뀌는 것은 빗나간 헤이브의 기록 주인뿐이다
    [Fact]
    public void Rules33_KeepsThePlayAndScore_MovesMissedHeavesToTheTeam()
    {
        int heaves = 0;
        for (ulong seed = 1; seed <= Games; seed++)
        {
            GameResult old = Play(seed, rules33: false), now = Play(seed, rules33: true);
            Assert.Equal(old.HomeScore, now.HomeScore);
            Assert.Equal(old.AwayScore, now.AwayScore);
            Assert.Equal(old.Events.Count, now.Events.Count);
            Assert.DoesNotContain(old.Events, e => e.TeamShot);

            int[] teamFga = new int[2], teamTpa = new int[2];
            for (int i = 0; i < now.Events.Count; i++)
            {
                GameEvent e = now.Events[i];
                Assert.Equal(old.Events[i].Type, e.Type);
                Assert.Equal(old.Events[i].PlayerId, e.PlayerId);
                if (!e.TeamShot) continue;
                heaves++;
                Assert.Equal(GameEventType.Shot, e.Type);
                Assert.False(e.Made);                                    // 성공한 헤이브는 팀 슛이 아니다
                Assert.True(e.Period < SimTuning.RegulationPeriods);      // 4쿼터·연장은 해당 없음
                Assert.True(PeriodLeft(now, e) <= 30, "남은 3초 안");
                teamFga[e.Team]++;
                if (e.Shot == ShotKind.Three) teamTpa[e.Team]++;
            }

            foreach (int side in new[] { GameResult.HomeSide, GameResult.AwaySide })
            {
                TeamBox o = old.Box(side), n = now.Box(side);
                Assert.Equal(teamFga[side], n.TeamFga);
                Assert.Equal(teamTpa[side], n.TeamTpa);
                Assert.Equal(0, o.TeamFga);
                // 팀 합계(팀 야투율)는 그대로, 슈터 개인 기록에서만 빠진다. 득점·성공 수는 같다
                Assert.Equal(o.Fga, n.Fga);
                Assert.Equal(o.Tpa, n.Tpa);
                Assert.Equal(o.Fgm, n.Fgm);
                Assert.Equal(o.Points, n.Points);
                Assert.Equal(o.Lines.Sum(l => l.Fga) - teamFga[side], n.Lines.Sum(l => l.Fga));
                Assert.Equal(o.Lines.Sum(l => l.Tpa) - teamTpa[side], n.Lines.Sum(l => l.Tpa));
                foreach (PlayerLine l in n.Lines)
                {
                    Assert.InRange(l.Fgm, 0, l.Fga);
                    Assert.InRange(l.Tpm, 0, l.Tpa);
                }
            }
        }
        Assert.True(heaves > 0, "some games end a quarter with a missed heave");
    }

    // 재생·실시간 기록판의 공용 판정(CountsForShooter)으로 다시 세면 판 33 박스 스코어와 같다
    [Fact]
    public void CountsForShooter_RecountsTheRules33BoxScore()
    {
        for (ulong seed = 1; seed <= Games; seed++)
        {
            GameResult r = Play(seed, rules33: true);
            if (!r.Events.Any(e => e.TeamShot)) continue;
            ReplayTimeline t = ReplayTimeline.Build(r);
            var fga = new Dictionary<int, int>();
            var tpa = new Dictionary<int, int>();
            for (int i = 0; i < t.Frames.Count; i++)
            {
                GameEvent e = t.Frames[i].Event;
                if (e.TeamShot) Assert.False(t.CountsForShooter(i));
                if (!t.CountsForShooter(i)) continue;
                fga[e.PlayerId] = fga.GetValueOrDefault(e.PlayerId) + 1;
                if (e.Shot == ShotKind.Three) tpa[e.PlayerId] = tpa.GetValueOrDefault(e.PlayerId) + 1;
            }
            foreach (PlayerLine line in r.Home.Lines.Concat(r.Away.Lines))
            {
                Assert.Equal(line.Fga, fga.GetValueOrDefault(line.Player.Id));
                Assert.Equal(line.Tpa, tpa.GetValueOrDefault(line.Player.Id));
            }
            return;
        }
        Assert.Fail("no missed heave in the sample games");
    }

    // 보관한 경기를 다시 열어도 팀 헤이브와 이벤트 표시가 남고 해시가 같다
    [Fact]
    public void Archive_KeepsTeamHeaves()
    {
        for (ulong seed = 1; seed <= Games; seed++)
        {
            GameResult r = Play(seed, rules33: true);
            if (r.Home.TeamFga + r.Away.TeamFga == 0) continue;
            GameResult back = GameArchive.Restore(GameArchive.Capture(r));
            Assert.Equal(r.Home.TeamFga, back.Home.TeamFga);
            Assert.Equal(r.Away.TeamTpa, back.Away.TeamTpa);
            Assert.Equal(r.Home.Fga, back.Home.Fga);
            Assert.Equal(r.Events.Count(e => e.TeamShot), back.Events.Count(e => e.TeamShot));
            Assert.Equal(SimHash.Of(r), SimHash.Of(back));
            return;
        }
        Assert.Fail("no missed heave in the sample games");
    }

    // 쿼터 시작부터의 경과로 남은 시간을 구한다 (0.1초)
    private static int PeriodLeft(GameResult r, GameEvent e)
    {
        int start = r.Events.Last(p => p.Type == GameEventType.PeriodStart && p.Period == e.Period).TimeDs;
        return SimTuning.PeriodLengthDs(e.Period) - (e.TimeDs - start);
    }
}
