using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Saves;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Saves;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class SaveTests
    {
        private string _root;
        private Shell _shell;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-save-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            // 짧은 시즌 (팀당 6경기)
            var pages = new Dictionary<Page, IPage> { [Page.Home] = new HomePage(), [Page.Saves] = new SavePage() };
            _shell = Shell.Build(new GameObject("Camera").AddComponent<Camera>(), NewSession(), pages);
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static CareerSession NewSession() =>
            CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 6);

        private SavePage SavesPage => (SavePage)_shell.PageOf(Page.Saves);
        private CareerSession Session => _shell.Session;

        private Button Find(string name) => _shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == name);

        private IEnumerable<string> Texts() => _shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text);

        private static string Records(CareerSession s) =>
            string.Join(",", s.Season.Standings.All.OrderBy(r => r.TeamId).Select(r => $"{r.TeamId}:{r.Wins}-{r.Losses}/{r.PointsFor}-{r.PointsAgainst}"));

        [Test]
        public void SaveThenLoad_RestoresTeamDayAndStandings()
        {
            for (int i = 0; i < 3; i++) Session.SimulateDay();
            CareerSession original = Session;
            _shell.Navigate(Page.Saves);

            Find("Save 1").onClick.Invoke();
            Find("Load 1").onClick.Invoke();
            Find("Load 1").onClick.Invoke();

            Assert.That(Session, Is.Not.SameAs(original));
            Assert.That(Session.TeamId, Is.EqualTo(original.TeamId));
            Assert.That(Session.Season.Day, Is.EqualTo(original.Season.Day));
            Assert.That(Records(Session), Is.EqualTo(Records(original)));
            Assert.That(_shell.Current, Is.EqualTo(Page.Home));
        }

        [Test]
        public void LoadedCareer_ContinuesExactlyLikeTheOriginal()
        {
            CareerSession original = Session;
            for (int i = 0; i < 2; i++) original.SimulateDay();
            SaveSlots.Save(2, original);

            CareerSession loaded = SaveSlots.Load(2);
            while (!original.IsFinished) original.SimulateDay();
            while (!loaded.IsFinished) loaded.SimulateDay();

            Assert.That(Records(loaded), Is.EqualTo(Records(original)));
            Assert.That(loaded.Verdict?.Summary, Is.EqualTo(original.Verdict?.Summary));
        }

        [Test]
        public void Offseason_DisablesSaving()
        {
            while (!Session.IsFinished) Session.SimulateDay();
            Session.BeginOffseason();
            _shell.Navigate(Page.Saves);

            Assert.That(Session.CanSave, Is.False);
            Assert.That(Find("Save 1").interactable, Is.False);
            Assert.That(Texts().Any(t => t.StartsWith("오프시즌 중에는 저장할 수 없다")), Is.True);
        }

        [Test]
        public void Overwrite_NeedsASecondClick()
        {
            _shell.Navigate(Page.Saves);
            Find("Save 1").onClick.Invoke();
            Session.SimulateDay();
            int day = Session.Season.Day;

            Find("Save 1").onClick.Invoke();
            Assert.That(SavesPage.Message, Does.Contain("한 번 더 누르면 덮어씁니다"));
            Assert.That(UnitySaveFile.Read(SaveSlots.PathOf(1)).Season.Day, Is.EqualTo(0));

            Find("Save 1").onClick.Invoke();
            Assert.That(UnitySaveFile.Read(SaveSlots.PathOf(1)).Season.Day, Is.EqualTo(day));
            Assert.That(SavesPage.Message, Is.EqualTo("슬롯 1에 저장했습니다."));
        }

        [Test]
        public void Load_NeedsASecondClick()
        {
            SaveSlots.Save(1, Session);
            CareerSession original = Session;
            _shell.Navigate(Page.Saves);

            Find("Load 1").onClick.Invoke();

            Assert.That(Session, Is.SameAs(original));
            Assert.That(SavesPage.Message, Does.Contain("한 번 더 누르면 불러옵니다"));
            Assert.That(Find("Load 1").GetComponentInChildren<Text>().text, Is.EqualTo("불러오기 확인"));
        }

        [Test]
        public void CorruptSlot_IsShownAndCannotBeLoaded()
        {
            Directory.CreateDirectory(_root);
            File.WriteAllText(SaveSlots.PathOf(3), "{ not json");
            _shell.Navigate(Page.Saves);

            Assert.That(SaveSlots.Peek(3).IsReadable, Is.False);
            Assert.That(Find("Load 3").interactable, Is.False);
            Assert.That(Texts().Any(t => t.StartsWith("읽을 수 없는 세이브")), Is.True);
        }

        [Test]
        public void SaveJson_UsesTheCliShape()
        {
            Session.SimulateDay();
            string json = UnitySaveFile.ToJson(Session.ToSave());

            Assert.That(json, Does.Contain("\"packId\""));
            Assert.That(json, Does.Contain("\"humanTeamId\""));
            Assert.That(json, Does.Contain("\"RegularSeason\""), "enums are written by name");
            Assert.That(json, Does.Not.Contain("\"PackId\""));
            SaveGame back = UnitySaveFile.FromJson(json);
            Assert.That(back.Season.Day, Is.EqualTo(Session.Season.Day));
        }

        [Test]
        public void SavePage_ExitToTitle_ShowsTheTitleScreen()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            bootstrap.View.Navigate(Page.Saves);

            bootstrap.View.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "ToTitle").onClick.Invoke();

            Assert.That(bootstrap.View == null, Is.True);
            Assert.That(bootstrap.Title != null, Is.True);
        }
    }
}
