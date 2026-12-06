using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class HomeTests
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

        [Test]
        public void Rules_LoadFromStreamingAssets()
        {
            LeagueRules r = UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId);
            Assert.That(r.SalaryCap, Is.GreaterThan(0));
            Assert.That(r.TaxLine, Is.GreaterThan(r.SalaryCap));
        }

        [Test]
        public void Rules_UnknownKeyIsRejected()
        {
            Assert.Throws<LeagueRulesException>(() => UnityRulesLoader.Parse("{\"salaryCapp\":1}", "inline"));
        }

        [Test]
        public void ThemeCatalog_HasFourNamedThemes_WithTeamColorAsDefault()
        {
            Assert.That(ThemeCatalog.All.Select(t => t.Name), Is.EqualTo(new[] { "팀 색", "코트 우드", "다크", "레트로 중계" }));
            Assert.That(ThemeCatalog.Default, Is.EqualTo("팀 색"));
            Assert.That(ThemeCatalog.Exists("라이트 매거진"), Is.False);
            Assert.That(ThemeCatalog.Exists("아레나 화이트"), Is.False);
        }

        [Test]
        public void ThemeSettings_Set_ChangesCurrentAndNotifies()
        {
            string other = ThemeCatalog.All.First(t => t.Name != ThemeSettings.Current.Name).Name;
            Theme notified = null;
            void OnChanged(Theme t) => notified = t;
            ThemeSettings.Changed += OnChanged;
            try
            {
                ThemeSettings.Set(other);
            }
            finally
            {
                ThemeSettings.Changed -= OnChanged;
            }
            Assert.That(ThemeSettings.Current.Name, Is.EqualTo(other));
            Assert.That(notified, Is.SameAs(ThemeSettings.Current));
        }

        [Test]
        public void Career_PlayNextGame_PlaysOneOfOurGames_AndIsDeterministic()
        {
            CareerSession a = NewSession();
            CareerSession b = NewSession();

            GameResult ra = a.PlayNextGame();
            GameResult rb = b.PlayNextGame();

            Assert.That(ra, Is.Not.Null);
            Assert.That(ra.Home.Team.Id == a.TeamId || ra.Away.Team.Id == a.TeamId, Is.True);
            Assert.That(a.Record.Games, Is.EqualTo(1));
            Assert.That(rb.HomeScore, Is.EqualTo(ra.HomeScore));
            Assert.That(rb.AwayScore, Is.EqualTo(ra.AwayScore));
            Assert.That(a.RecentGames[0], Is.SameAs(ra));
        }

        [Test]
        public void Career_ShortSeason_FinishesWithOwnerVerdict()
        {
            CareerSession s = NewSession(gamesPerTeam: 6);
            while (!s.IsFinished) s.SimulateDay();

            Assert.That(s.Verdict, Is.Not.Null);
            Assert.That(s.NextScheduledGame(), Is.Null);
            Assert.That(s.PlayNextGame(), Is.Null);
        }

        [Test]
        public void Career_Playoffs_PlayNextGame_AdvancesOneDayAtATime()
        {
            CareerSession s = NewSession(gamesPerTeam: 6);
            while (s.Season.Phase != SeasonPhase.Playoffs) s.SimulateDay();

            int day = s.Season.Day;
            s.PlayNextGame();

            Assert.That(s.Season.Day, Is.EqualTo(day + 1));
        }

        [Test]
        public void HomeScreen_Builds_AndRebuildsOnThemeChange()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            Shell screen = bootstrap.View;
            Assert.That(Texts(screen).Any(t => t.StartsWith("경기 시작:")), Is.True, "primary button names the next opponent");

            string other = ThemeCatalog.All.First(t => t.Name != ThemeSettings.Current.Name).Name;
            screen.PickTheme(other);

            Image background = screen.Canvas.GetComponentsInChildren<Image>().First(i => i.name == "Background");
            Assert.That(background.color, Is.EqualTo(ThemeCatalog.Get(other).Bg));
            Assert.That(bootstrap.Camera.backgroundColor, Is.EqualTo(ThemeCatalog.Get(other).Bg));
        }

        [Test]
        public void HomeScreen_PlayNextGame_ShowsTheResultInRecentGames()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();

            bootstrap.View.PlayNextGame();
            Assert.That(bootstrap.View.Current, Is.EqualTo(Page.Result));
            bootstrap.View.Navigate(Page.Home);

            Assert.That(Texts(bootstrap.View).Any(t => t.StartsWith("1승 0패") || t.StartsWith("0승 1패")), Is.True);
            Transform recent = bootstrap.View.Canvas.GetComponentsInChildren<Image>().First(i => i.name == "Recent").transform;
            string[] tags = recent.GetComponentsInChildren<Text>().Select(t => t.text).Where(t => t == "승" || t == "패").ToArray();
            Assert.That(tags.Length, Is.EqualTo(1), "one recent-game tag");
        }

        private static CareerSession NewSession(int gamesPerTeam = 82) =>
            CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, gamesPerTeam);

        private static string[] Texts(Shell screen) =>
            screen.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
    }
}
