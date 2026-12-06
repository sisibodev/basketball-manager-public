using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 플레이오프 라운드 진출 알림은 시리즈를 이긴 바로 그 경기 뒤에 뜬다 (다음 라운드 대진이 생길 때까지 기다리지 않는다)
    public sealed class PlayoffAlertTimingTests
    {
        private const int Games = 20;

        [TearDown]
        public void TearDown()
        {
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        // "다음 경기 진행"은 정규 시즌이 끝난 날 멈춘다: 시상식·플레이오프 시작 알림이 1차전보다 먼저 뜬다
        [Test]
        public void NextGame_StopsWhenTheRegularSeasonEnds_BeforePlayoffGameOne()
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, Games);
            while (p.Season.Phase < SeasonPhase.Playoffs)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();   // 휴식기는 캠프 화면이 진행한다
                else p.PlayNextGame();
            }
            Assert.That(p.Season.Phase, Is.EqualTo(SeasonPhase.Playoffs));
            Assert.That(p.Season.PlayoffGames, Is.Empty, "no playoff game is played before the alerts");
            Assert.That(p.PendingAwards.Count, Is.GreaterThan(0), "the awards wait on the home screen");
        }

        // 2026-11-18 사용자: 부상으로 빠진 채 끝까지 넘기니 우승 팀 시상식이 내 탈락 알림보다 먼저 떴다 → 탈락 알림이 먼저
        [Test]
        public void Elimination_ShowsBeforeTheChampionsCeremony_WhenBothWait()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                    new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);
                while (p.Season.Phase < SeasonPhase.Playoffs)
                {
                    if (p.AtWinterCamp) p.RunWinterCamp();
                    else p.SimulateDay();
                }
                p.SeeAwards(p.PendingAwards);   // 정규 시즌 상은 1라운드 전에 본다
                if (p.CurrentPlayoffAlert is { } start && !PlayerHomePage.IsOut(start)) p.SeePlayoffAlert();
                while (!p.IsFinished) p.SimulateDay();   // 그 뒤로는 알림을 안 보고 끝까지 (스킵)
                if (!(p.CurrentPlayoffAlert is { } alert) || !PlayerHomePage.IsOut(alert) || p.PendingAwards.Count == 0) continue;

                var camera = new GameObject("Camera").AddComponent<Camera>();
                Shell shell = Shell.BuildPlayer(camera, p, PlayerModeTests.Pages());
                shell.Navigate(Page.PlayerHome);
                Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "PlayoffShade"), Is.True, "the elimination comes first");
                return;
            }
            Assert.Inconclusive("no season ended with both an elimination and the playoff MVP waiting");
        }

        // 플레이인 팀: 시작 알림 → 경기마다 결과 알림(결정전으로·진출·탈락). 진출하면 1라운드 시작 알림은 건너뛴다
        [Test]
        [Timeout(600000)]   // 플레이인 팀이 나오는 시드를 찾을 때까지 시즌을 굴린다 (규칙 판 35로 결과가 바뀌어 기본 3분을 넘었다)
        public void PlayInTeam_SeesEachStep_AndTheBracketShowsThePlayIn()
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                    new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);
                while (!p.IsFinished && p.Season.Phase != SeasonPhase.Playoffs) p.SimulateDay();
                if (p.Season.PlayIn == null || p.Season.PlayIn.SeedOf(p.TeamId) == 0) continue;

                Assert.That(p.StillInPlayoffs, Is.True);
                Assert.That(p.CurrentPlayoffAlert?.Kind, Is.EqualTo(PlayoffAlertKind.PlayInStart));
                DialogTexts(p);
                p.SeePlayoffAlert();

                while (p.MyPlayInGame != null)
                {
                    Assert.That(p.PlayNextGame(), Is.Not.Null, "one click plays my play-in game");
                    PlayoffAlert? alert = p.CurrentPlayoffAlert;
                    Assert.That(alert.HasValue, Is.True, "every play-in game raises an alert");
                    Assert.That(alert.Value.Kind >= PlayoffAlertKind.PlayInNext, Is.True, alert.Value.Kind.ToString());
                    string[] texts = DialogTexts(p);
                    if (alert.Value.Kind == PlayoffAlertKind.PlayInWon) Assert.That(texts.Any(t => t.EndsWith("번 시드로 플레이오프 진출")), Is.True);
                    if (alert.Value.Kind == PlayoffAlertKind.PlayInOut) Assert.That(texts, Does.Contain("플레이인 탈락"));
                    p.SeePlayoffAlert();
                }
                bool out_ = p.Season.PlayIn.IsEliminated(p.TeamId);
                while (!p.IsFinished && p.Season.Playoffs == null) p.SimulateDay();
                Assert.That(p.StillInPlayoffs, Is.EqualTo(!out_));
                Assert.That(p.MySeries != null, Is.EqualTo(!out_), "a play-in winner has a first-round series");
                Assert.That(p.CurrentPlayoffAlert, Is.Null, "no second start alert after the play-in one");
                return;
            }
            Assert.Inconclusive("my team never finished 7th-10th");
        }

        private static string[] DialogTexts(PlayerCareerSession p)
        {
            Canvas canvas = Ui.Root("AlertCanvas", null);
            RectTransform stage = Ui.Stage(canvas.transform, "Stage");
            PlayoffAlertDialog.Draw(stage, p, p.CurrentPlayoffAlert.Value, ThemeSettings.Current, () => { }, () => { });
            string[] texts = stage.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
            Object.DestroyImmediate(canvas.gameObject);
            return texts;
        }

        [Test]
        public void SeriesWin_RaisesTheNextRoundAlert_RightAfterTheClinchingGame()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                // 새 커리어(가상 리그)를 플레이인이 끝나 1라운드 대진이 나올 때까지 SimulateDay. 한 번만 굴리고 복사본을 쓴다 (TestCareers)
                PlayerCareerSession p = TestCareers.AtPlayoffBracket(seed, Games);
                if (p.MySeries == null) continue;   // 플레이오프에 못 올랐다
                p.SeePlayoffAlert();

                while (p.StillInPlayoffs)
                {
                    if (p.PlayNextGame() == null) break;
                    PlayoffSeries s = p.MyLastSeries(out int round);
                    if (!s.IsOver || s.WinnerId != p.TeamId || round + 1 >= PlayerCareerSession.TotalRounds(p.Season.Playoffs)) continue;

                    PlayoffAlert? alert = p.CurrentPlayoffAlert;
                    Assert.That(alert.HasValue, Is.True, "the clinching game raises the alert");
                    Assert.That(alert.Value.Kind, Is.EqualTo(PlayoffAlertKind.Advanced));
                    Assert.That(alert.Value.Round, Is.EqualTo(round + 1));
                    bool waiting = p.Season.Playoffs.Rounds.Count <= round + 1;
                    TestContext.WriteLine($"seed {seed}: won round {round + 1}, next round {(waiting ? "not set yet" : "already set")}");

                    Canvas canvas = Ui.Root("AlertCanvas", null);
                    RectTransform stage = Ui.Stage(canvas.transform, "Stage");
                    PlayoffAlertDialog.Draw(stage, p, alert.Value, ThemeSettings.Current, () => { }, () => { });
                    string[] texts = stage.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
                    Assert.That(texts.Any(t => t.EndsWith("진출")), Is.True);
                    if (waiting) Assert.That(texts.Any(t => t.Contains("다른 시리즈가 끝나면 정해집니다")), Is.True);

                    p.SeePlayoffAlert();
                    while (p.Season.Playoffs.Rounds.Count <= round + 1 && p.StillInPlayoffs) p.SimulateDay();
                    Assert.That(p.CurrentPlayoffAlert, Is.Null, "the same round is not announced again when its bracket is set");
                    return;
                }
            }
            Assert.Fail("my team never won a playoff series");
        }
    }
}
