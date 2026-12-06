using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Records;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // NBA 기록판: 새 커리어는 실제 NBA 기록으로 시작하고, 리그 선수가 넘으면 선수·시즌과 이력이 남고 세이브에 유지된다
    public sealed class LeagueRecordsPageTests
    {
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-records-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
                Object.DestroyImmediate(go);
        }

        private static PlayerCareerSession NewCareer(string packId = "fictional") =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(packId), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20, packId: packId);

        // 실제 기록은 짧은 시즌에 넘을 수 없으니 값을 0으로 낮춘다
        private static void Lower(PlayerCareerSession p)
        {
            foreach (LeagueRecord r in p.RecordBook.Records) r.Value = 0;
        }

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        [Test]
        public void NewCareer_ShowsTheRealNbaRecords_InBothLeagues()
        {
            foreach (string pack in new[] { "fictional", "real" }.Where(UnityPackLoader.Exists))   // 공개판에는 실제 리그 팩이 없다
            {
                PlayerCareerSession p = NewCareer(pack);
                Assert.That(p.RecordBook.History, Is.Empty);
                Shell shell = Build(p);
                shell.Navigate(Page.LeagueRecords);

                Assert.That(Texts(shell.Canvas), Does.Contain("NBA 기록판"));
                Assert.That(Texts(shell.Canvas), Does.Contain(NbaRecords.Baseline("career-pts").Holder));
                Assert.That(Texts(shell.Canvas), Does.Contain("43,440"), "the number and its unit are drawn apart");
                Assert.That(Texts(shell.Canvas), Does.Contain("점"));
                Assert.That(Texts(shell.Canvas), Does.Contain("게임 속 경신 0개 · 지금 2026-27 (시즌 1)"));
                Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Empty"), Is.True, "no changes yet");

                Find(shell.Canvas, "RecordTab Game").onClick.Invoke();
                Assert.That(Texts(shell.Canvas), Does.Contain("100"));
                string gameDetail = NbaRecords.Baseline("game-pts").Detail;   // 공개판 대체 기록에는 경기 설명이 없다
                if (gameDetail.Length > 0) Assert.That(Texts(shell.Canvas), Does.Contain(gameDetail));
                Find(shell.Canvas, "RecordTab Season").onClick.Invoke();
                Assert.That(Texts(shell.Canvas), Does.Contain("50.4"), pack);
                Object.DestroyImmediate(shell.gameObject);
            }
        }

        [Test]
        public void PlayingGames_BreaksLoweredRecords_WithTheSeasonYearAndHistory()
        {
            PlayerCareerSession p = NewCareer();
            Lower(p);
            PendingGame pending = p.BeginNextGame();   // 경기 화면 경로: 소속 팀 경기를 먼저 치르고 Finish로 그날을 마친다
            pending.Finish();
            p.PlayNextGame();                          // 빠른 진행 경로

            LeagueRecord game = p.RecordBook.Get("game-pts");
            Assert.That(game.InGame, Is.True);
            Assert.That(game.When, Is.EqualTo("2026-27"));
            Assert.That(game.Detail, Does.StartWith("vs "));
            Assert.That(p.RecordBook.ChangesOf("game-pts").First().Previous.Holder, Is.EqualTo(NbaRecords.Baseline("game-pts").Holder));
            Assert.That(p.RecordBook.Get("career-gp").Value, Is.InRange(1, 2));

            Shell shell = Build(p);
            shell.Navigate(Page.LeagueRecords);
            ((LeagueRecordsPage)shell.PageOf(Page.LeagueRecords)).Pick(RecordScope.Game);
            Assert.That(Texts(shell.Canvas), Does.Contain("게임 속 경신"));
            Assert.That(Texts(shell.Canvas), Does.Contain("2026-27 (시즌 1)"));
            Assert.That(Texts(shell.Canvas).Any(x => x.StartsWith("이전: ")), Is.True, "history cards name who held it before");

            // 기록 줄을 누르면 그 기록의 경신 이력만, 다시 누르면 탭 전체로
            var page = (LeagueRecordsPage)shell.PageOf(Page.LeagueRecords);
            int all = p.RecordBook.History.Count(ch => NbaRecords.Def(ch.Id).Scope == RecordScope.Game);
            Assert.That(HistoryCards(shell), Is.EqualTo(all));
            RowButton(shell, "game-pts").onClick.Invoke();
            Assert.That(page.PickedRecord, Is.EqualTo("game-pts"));
            Assert.That(HistoryCards(shell), Is.EqualTo(p.RecordBook.ChangesOf("game-pts").Count()));
            Assert.That(Texts(shell.Canvas), Does.Contain("한 경기 득점 기록이 바뀐 순간 · 최근 것부터"));
            RowButton(shell, "game-pts").onClick.Invoke();
            Assert.That(page.PickedRecord, Is.Null);
            Assert.That(HistoryCards(shell), Is.EqualTo(all));
        }

        private static Button RowButton(Shell shell, string id) =>
            shell.Canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Pick" && b.transform.parent.name == $"Record {id}");

        private static int HistoryCards(Shell shell) =>
            shell.Canvas.GetComponentsInChildren<RectTransform>(true).Count(r => r.name.StartsWith("Change "));

        [Test]
        public void RecordBook_SurvivesSaveAndLoad()
        {
            PlayerCareerSession p = NewCareer();
            Lower(p);
            for (int i = 0; i < 3; i++) p.PlayNextGame();
            int changes = p.RecordBook.History.Count;
            Assert.That(changes, Is.GreaterThan(0));

            SaveSlots.Save(1, p);
            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);

            Assert.That(loaded.RecordBook.History.Count, Is.EqualTo(changes));
            Assert.That(loaded.RecordBook.Get("game-pts").Holder, Is.EqualTo(p.RecordBook.Get("game-pts").Holder));
            Assert.That(loaded.RecordBook.Get("game-pts").Value, Is.EqualTo(p.RecordBook.Get("game-pts").Value));
            Assert.That(loaded.RecordBook.History[0].Previous.Holder, Is.EqualTo(p.RecordBook.History[0].Previous.Holder));
        }

        [Test]
        public void OldSave_WithoutTheRecordBook_StartsFromTheRealNbaRecords()
        {
            PlayerCareerSession p = NewCareer();
            p.PlayNextGame();
            p.Data.LeagueRecords = null;   // 이 기능 전의 세이브
            PlayerSaveData old = MsgPackMapper.Unpack<PlayerSaveData>(MsgPackMapper.Pack(p.Data));
            Assert.That(old.LeagueRecords, Is.Null);

            SaveSlots.Save(1, p);
            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);

            Assert.That(loaded.RecordBook.Records.Count, Is.EqualTo(NbaRecords.Defs.Count));
            Assert.That(loaded.RecordBook.Get("game-pts").Value, Is.EqualTo(100));
            loaded.PlayNextGame();
            Assert.That(loaded.RecordBook.Get("game-pts").InGame, Is.False, "the real records stand");
        }
    }
}
