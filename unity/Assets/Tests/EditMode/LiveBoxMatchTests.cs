using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 경기 중 실시간 기록판(LiveBox)을 경기 끝까지 세면 최종 박스 스코어와 모든 칸이 같다 (2026-11-13 버그: 파울 6개인데 퇴장 안 됨, 어시스트가 경기 중에 더 많음)
    public sealed class LiveBoxMatchTests
    {
        private const int CareerGames = 4;

        private static PlayerCareerSession NewCareer(ulong seed) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 10);

        // 최신 규칙 판의 위치 기반 시뮬 (육성 모드 경기와 같은 규칙)
        private static GameResult LatestSpatialGame(League league, ulong seed)
        {
            int n = league.Teams.Count;
            var setup = new GameSetup(league.Teams[(int)(seed % (ulong)n)], league.Teams[(int)((seed + 1) % (ulong)n)], seed,
                homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
                inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
                passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
                matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
                coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true, heaveStats: true);
            return SpatialSimulator.Run(setup, new SpatialOptions()).Result;
        }

        private static IEnumerable<GameResult> Games()
        {
            for (ulong seed = 1; seed <= 2; seed++)
            {
                PlayerCareerSession p = NewCareer(seed);
                for (int i = 0; i < CareerGames; i++)
                {
                    GameResult r = p.PlayNextGame();
                    if (r == null) break;
                    yield return r;
                }
            }
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 5);
            for (ulong seed = 11; seed <= 14; seed++) yield return LatestSpatialGame(league, seed);
        }

        [Test]
        public void LiveBoxAtTheEnd_MatchesEveryBoxScoreColumn()
        {
            int games = 0, assists = 0, fouls = 0;
            foreach (GameResult r in Games())
            {
                games++;
                ReplayTimeline tl = ReplayTimeline.Build(r);
                Dictionary<int, LiveLine> live = LiveBox.At(tl, tl.LengthDs);
                foreach (PlayerLine l in r.Home.Lines.Concat(r.Away.Lines))
                {
                    LiveLine v = live[l.Player.Id];
                    string who = $"game {games} {l.Player.KoreanName}";
                    Assert.That(v.Points, Is.EqualTo(l.Points), who + " PTS");
                    Assert.That(v.Reb, Is.EqualTo(l.Orb + l.Drb), who + " REB");
                    Assert.That(v.Orb, Is.EqualTo(l.Orb), who + " OREB");
                    Assert.That(v.Drb, Is.EqualTo(l.Drb), who + " DREB");
                    Assert.That(v.Ast, Is.EqualTo(l.Ast), who + " AST");
                    Assert.That(v.Stl, Is.EqualTo(l.Stl), who + " STL");
                    Assert.That(v.Blk, Is.EqualTo(l.Blk), who + " BLK");
                    Assert.That(v.Tov, Is.EqualTo(l.Tov), who + " TOV");
                    Assert.That(v.Pf, Is.EqualTo(l.Pf), who + " PF");
                    Assert.That(v.Fgm, Is.EqualTo(l.Fgm), who + " FGM");
                    Assert.That(v.Fga, Is.EqualTo(l.Fga), who + " FGA");
                    Assert.That(v.Tpm, Is.EqualTo(l.Tpm), who + " 3PM");
                    Assert.That(v.Tpa, Is.EqualTo(l.Tpa), who + " 3PA");
                    Assert.That(v.Ftm, Is.EqualTo(l.Ftm), who + " FTM");
                    Assert.That(v.Fta, Is.EqualTo(l.Fta), who + " FTA");
                    Assert.That(v.PlusMinus, Is.EqualTo(l.PlusMinus), who + " +/-");
                    Assert.That(v.TimeDs, Is.EqualTo(l.TimeDs), who + " MIN");
                    assists += l.Ast;
                    fouls += l.Pf;
                }
            }
            Assert.That(games, Is.GreaterThanOrEqualTo(6));
            Assert.That(assists, Is.GreaterThan(0));
            Assert.That(fouls, Is.GreaterThan(0));
        }

        // 규칙 판 33: 빗나간 장거리 버저 헤이브는 기록판에서도 슈터의 야투 시도가 아니다 (팀 합계 = 선수 합 + 팀 헤이브)
        [Test]
        public void LiveBox_LeavesMissedHeavesToTheTeam()
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 5);
            for (ulong seed = 11; seed <= 60; seed++)
            {
                GameResult r = LatestSpatialGame(league, seed);
                GameEvent[] heaves = r.Events.Where(e => e.TeamShot).ToArray();
                if (heaves.Length == 0) continue;
                ReplayTimeline tl = ReplayTimeline.Build(r);
                Dictionary<int, LiveLine> live = LiveBox.At(tl, tl.LengthDs);
                foreach (TeamBox box in new[] { r.Home, r.Away })
                {
                    int liveFga = box.Lines.Sum(l => live[l.Player.Id].Fga);
                    foreach (PlayerLine l in box.Lines) Assert.That(live[l.Player.Id].Fga, Is.EqualTo(l.Fga), l.Player.KoreanName + " FGA");
                    Assert.That(liveFga + box.TeamFga, Is.EqualTo(box.Fga), "team FGA");
                }
                Assert.That(r.Home.TeamFga + r.Away.TeamFga, Is.EqualTo(heaves.Length));
                return;
            }
            Assert.Fail("no missed heave in the sample games");
        }

        // 경기 중 어느 순간에도 기록은 최종 기록을 넘지 않는다 (어시스트가 경기 중에 더 많이 보이던 버그). 파울은 6개를 넘지 않는다
        [Test]
        public void LiveBoxDuringTheGame_NeverRunsAheadOfTheFinalBox()
        {
            foreach (GameResult r in Games().Take(3))
            {
                ReplayTimeline tl = ReplayTimeline.Build(r);
                var final = r.Home.Lines.Concat(r.Away.Lines).ToDictionary(l => l.Player.Id);
                for (int t = 0; t <= tl.LengthDs; t += 1200)
                {
                    foreach (KeyValuePair<int, LiveLine> kv in LiveBox.At(tl, t))
                    {
                        PlayerLine l = final[kv.Key];
                        Assert.That(kv.Value.Ast, Is.LessThanOrEqualTo(l.Ast), $"{l.Player.KoreanName} AST at {t}");
                        Assert.That(kv.Value.Pf, Is.LessThanOrEqualTo(l.Pf), $"{l.Player.KoreanName} PF at {t}");
                        Assert.That(kv.Value.Pf, Is.LessThanOrEqualTo(6), $"{l.Player.KoreanName} PF at {t}");
                        Assert.That(kv.Value.Fga, Is.LessThanOrEqualTo(l.Fga), $"{l.Player.KoreanName} FGA at {t}");
                    }
                }
            }
        }
    }
}
