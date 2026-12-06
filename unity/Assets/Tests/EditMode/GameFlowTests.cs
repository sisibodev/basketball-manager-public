using System.IO;
using System.Linq;
using Basketball.Sim.Saves;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Results;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 홈 → 경기 준비 → 경기 진행(점수가 올라가는 화면, 건너뛰기) → 결과 → 홈
    public sealed class GameFlowTests
    {
        private Shell _shell;
        private string _root;

        [SetUp]
        public void SetUp()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            _shell = bootstrap.View;
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            if (_root != null && Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static Button Find(Canvas canvas, string name) => canvas.GetComponentsInChildren<Button>().First(b => b.name == name);

        private string[] Texts() => _shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        [Test]
        public void Home_StartGame_OpensGamePlan_AndQuickPlayShowsTheResult()
        {
            Find(_shell.Canvas, "Start").onClick.Invoke();
            Assert.That(_shell.Current, Is.EqualTo(Page.GamePlan));

            _shell.Navigate(Page.Home);
            Find(_shell.Canvas, "QuickPlay").onClick.Invoke();

            Assert.That(_shell.Current, Is.EqualTo(Page.Result));
            Assert.That(_shell.Session.Record.Games, Is.EqualTo(1));
            bool won = _shell.Session.Record.Wins == 1;
            Assert.That(Texts(), Does.Contain(won ? "승리" : "패배"));
            Assert.That(Texts(), Does.Contain(_shell.LastResult.HomeScore.ToString()));
            Assert.That(Texts(), Does.Contain(_shell.Session.Team.Identity.KoreanName));

            Find(_shell.Canvas, "Home").onClick.Invoke();
            Assert.That(_shell.Current, Is.EqualTo(Page.Home));
        }

        [Test]
        public void GameProgress_RaisesTheScore_ThenSkipsToTheResult()
        {
            _shell.Navigate(Page.GamePlan);
            Find(_shell.Canvas, "Play").onClick.Invoke();
            GameProgress progress = Object.FindAnyObjectByType<GameProgress>();

            Assert.That(progress, Is.Not.Null);
            Assert.That(_shell.Canvas.gameObject.activeSelf, Is.False);
            Assert.That(_shell.Session.Record.Games, Is.EqualTo(1), "the game is already recorded; the screen only replays it");
            int Total() => int.Parse(progress.AwayScoreText) + int.Parse(progress.HomeScoreText);
            int start = Total();
            progress.Advance(GameProgress.DurationSeconds / 2f);
            int half = Total();
            Assert.That(half, Is.GreaterThan(start));
            Assert.That(half, Is.LessThan(progress.Result.HomeScore + progress.Result.AwayScore));
            Assert.That(progress.Done, Is.False);

            progress.Skip();

            Assert.That(progress.Done, Is.True);
            Assert.That(_shell.Canvas.gameObject.activeSelf, Is.True);
            Assert.That(_shell.Current, Is.EqualTo(Page.Result));
        }

        [Test]
        public void GameProgress_FinishesOnItsOwn()
        {
            GameProgress progress = _shell.ProgressNextGame();
            for (int i = 0; i < 10 && !progress.Done; i++) progress.Advance(GameProgress.DurationSeconds / 8f);

            Assert.That(progress.Done, Is.True);
            Assert.That(_shell.Current, Is.EqualTo(Page.Result));
        }

        [Test]
        public void OldSave_WithoutKoreanNames_LoadsWithKoreanNames()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-flow-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            SaveGame save = _shell.Session.ToSave();
            foreach (TeamSave t in save.Season.StartLeague.Teams)
            {
                t.CityKo = "";
                t.NicknameKo = "";
            }
            UnitySaveFile.Write(SaveSlots.PathOf(1), save);

            CareerSession loaded = SaveSlots.Load(1);

            Assert.That(loaded.Team.Identity.KoreanName, Is.EqualTo(_shell.Session.Team.Identity.KoreanName));
            Assert.That(SaveSlots.Peek(1).Team, Is.EqualTo(_shell.Session.Team.Identity.KoreanName));
        }
    }
}
