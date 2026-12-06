using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 자동 저장: 경기가 끝날 때마다 autosave.sav(메시지팩)에 쓰고, 이어 하기 맨 위 "자동 저장" 칸에서 불러온다
    public sealed class AutoSaveTests
    {
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-autosave-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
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

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);

        [Test]
        public void AutoSlot_HasItsOwnFile_AndName()
        {
            Assert.That(Path.GetFileName(SaveSlots.PathOf(SaveSlots.Auto)), Is.EqualTo("autosave.sav"));
            Assert.That(SaveSlots.NameOf(SaveSlots.Auto), Is.EqualTo("자동 저장"));
            Assert.That(SaveSlots.NameOf(2), Is.EqualTo("슬롯 2"));
            Assert.That(SaveSlots.Peek(SaveSlots.Auto), Is.Null, "nothing yet");
        }

        [Test]
        public void EveryFinishedGame_WritesTheAutosave_ThatLoadsBackTheSameDay()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            Assert.That(shell.AutoSaves, Is.False, "off in editor tests unless asked");
            shell.AutoSaves = true;

            shell.ShowResult(p.PlayNextGame(), 0);
            Assert.That(File.Exists(SaveSlots.PathOf(SaveSlots.Auto)), Is.True);
            Assert.That(shell.LastAutoSaveError, Is.Null);
            int firstDay = p.Season.Day;

            shell.ShowResult(p.PlayNextGame(), 0);
            Assert.That(p.Season.Day, Is.GreaterThan(firstDay));
            Assert.That(SaveSlots.IsPlayerSave(SaveSlots.Auto), Is.True);
            PlayerCareerSession loaded = SaveSlots.LoadPlayer(SaveSlots.Auto);
            Assert.That(loaded.Season.Day, Is.EqualTo(p.Season.Day), "the latest game overwrites the autosave");
            Assert.That(loaded.MyId, Is.EqualTo(p.MyId));
        }

        [Test]
        public void Title_PutsTheAutosaveFirst_AndLoadsIt()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.ShowTitle();
            Assert.That(bootstrap.Title.Canvas.GetComponentsInChildren<Button>().Any(b => b.name == "Load 0"), Is.False, "no autosave, no row");

            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 3; i++) p.PlayNextGame();
            SaveSlots.Save(SaveSlots.Auto, p);
            bootstrap.Title.Rebuild();

            Transform[] rows = bootstrap.Title.Canvas.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Slot ")).ToArray();
            Assert.That(rows.Select(t => t.name), Is.EqualTo(new[] { "Slot 0", "Slot 1", "Slot 2", "Slot 3" }));
            Assert.That(rows[0].GetComponentsInChildren<Text>().Any(t => t.text == "자동 저장"), Is.True);
            Assert.That(rows[0].position.y, Is.GreaterThan(rows[1].position.y), "on top");

            bootstrap.Title.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Load 0").onClick.Invoke();
            Assert.That(bootstrap.Title == null, Is.True);
            Assert.That(bootstrap.View.IsPlayerMode, Is.True);
            Assert.That(bootstrap.View.Player.Season.Day, Is.EqualTo(p.Season.Day));
        }
    }
}
