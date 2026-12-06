using System.Collections.Generic;
using System.Linq;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Rankings;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class StandingsTests
    {
        private string _previousTheme;

        [SetUp]
        public void SetUp() => _previousTheme = ThemeSettings.Current.Name;

        [TearDown]
        public void TearDown()
        {
            ThemeSettings.Set(_previousTheme);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static Shell FullSeasonShell()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            return bootstrap.View;
        }

        // 짧은 시즌 (플레이오프·시즌 끝까지 빨리 가 보려고)
        private static Shell ShortSeasonShell()
        {
            CareerSession session = CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 6);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            var pages = new Dictionary<Page, IPage> { [Page.Home] = new HomePage(), [Page.Standings] = new StandingsPage() };
            return Shell.Build(camera, session, pages);
        }

        private static StandingsPage PageOf(Shell shell) => (StandingsPage)shell.PageOf(Page.Standings);

        private static string[] Names<T>(Shell shell) where T : Component => shell.Canvas.GetComponentsInChildren<T>().Select(c => c.name).ToArray();

        private static string[] Texts(Shell shell) => shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        [Test]
        public void Menu_OpensBothConferenceTables_WithEveryTeam()
        {
            Shell shell = FullSeasonShell();
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Menu 순위").onClick.Invoke();

            Assert.That(shell.Current, Is.EqualTo(Page.Standings));
            string[] images = Names<Image>(shell);
            Assert.That(images, Does.Contain("Conf East"));
            Assert.That(images, Does.Contain("Conf West"));
            Assert.That(Names<Text>(shell).Count(n => n.StartsWith("Cell") && n.EndsWith(" 팀")), Is.EqualTo(shell.Session.League.Teams.Count));
        }

        [Test]
        public void HomeStandingsLink_OpensStandings()
        {
            Shell shell = FullSeasonShell();
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "StandingsLink").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Standings));
        }

        [Test]
        public void PlayoffTab_BeforeThePlayoffs_ShowsProjectedFirstRound()
        {
            Shell shell = FullSeasonShell();
            shell.Navigate(Page.Standings);
            PageOf(shell).SelectTab(StandingsTab.Playoffs);

            int spots = shell.Session.Season.Options.PlayoffTeamsPerConference;
            // 서부·동부 라운드마다 칸 (spots/2 + spots/4 + … + 1) + 파이널 1칸 = 2 × spots − 1. 1라운드만 예상 대진, 나머지는 "미정"
            Assert.That(Names<Image>(shell).Count(n => n.StartsWith("Series ")), Is.EqualTo(2 * spots - 1));
            Assert.That(Texts(shell).Count(t => t == "미정"), Is.EqualTo(spots - 1));
            Assert.That(Names<Image>(shell).Any(n => n.StartsWith("LineW")), Is.True, "lines connect the rounds");
            Assert.That(Texts(shell), Does.Contain("동부 1라운드"));
            Assert.That(Texts(shell), Does.Contain("서부 1라운드"));
            Assert.That(Texts(shell).Any(t => t.Contains("예상 대진")), Is.True);

            // 플레이인은 별도 탭: 컨퍼런스마다 7·8위전·9·10위전·결정전 3칸 + 결과 4칸
            PageOf(shell).SelectTab(StandingsTab.PlayIn);
            Assert.That(Names<Image>(shell).Count(n => n.StartsWith("PlayInGame ")), Is.EqualTo(6));
            Assert.That(Names<Image>(shell).Count(n => n.StartsWith("PlayInResult ")), Is.EqualTo(8));
            Assert.That(Texts(shell), Does.Contain("서부 플레이인"));
            Assert.That(Texts(shell), Does.Contain("7·8위전"));
            Assert.That(Texts(shell), Does.Contain("8번 시드 결정전"));
        }

        [Test]
        public void PlayoffTab_AfterTheSeason_ShowsEveryRoundAndTheChampion()
        {
            Shell shell = ShortSeasonShell();
            while (!shell.Session.IsFinished) shell.Session.SimulateDay();
            shell.Navigate(Page.Standings);
            PageOf(shell).SelectTab(StandingsTab.Playoffs);

            Assert.That(Texts(shell).Any(t => t.StartsWith("서부 ")), Is.True, "west on one side");
            Assert.That(Texts(shell).Any(t => t.StartsWith("동부 ")), Is.True, "east on the other");
            Assert.That(Texts(shell), Does.Contain("파이널"));
            Assert.That(Texts(shell), Does.Not.Contain("미정"), "every round is set once the season is over");
            Assert.That(Texts(shell).Any(t => t.StartsWith("우승: ")), Is.True);
        }

        [Test]
        public void LeadersTab_ShowsSixCategories_WithMadeThrees_AfterSomeGames()
        {
            Shell shell = ShortSeasonShell();
            for (int i = 0; i < 3; i++) shell.Session.PlayNextGame();
            shell.Navigate(Page.Standings);
            PageOf(shell).SelectTab(StandingsTab.Leaders);

            Assert.That(Names<Image>(shell).Count(n => n.StartsWith("Leaders ")), Is.EqualTo(6));
            Assert.That(Names<Image>(shell), Does.Contain("Leaders 3점슛 성공"));
            Assert.That(Names<Text>(shell), Does.Contain("Value0"));
        }
    }
}
