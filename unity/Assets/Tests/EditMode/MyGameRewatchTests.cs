using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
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
    // 경기 화면 확정 시안 (2026-11-15 인계 1 · 2 · 3): 내 기록 한 줄 큰 숫자, 촘촘한 문자 중계, 지나간 내 장면 다시 보기 (흐름 점 · 내 장면 탭)
    public sealed class MyGameRewatchTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;
        private int _highlightsBefore;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-rewatch-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _highlightsBefore = PlayerPrefs.GetInt(MyGameScreen.HighlightsKey, -1);
            PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (_highlightsBefore < 0) PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
            else PlayerPrefs.SetInt(MyGameScreen.HighlightsKey, _highlightsBefore);
            PlayerPrefs.Save();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static PlayerCareerSession NewCareer(ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static Transform Named(Component root, string name) => root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);

        // 내 장면이 count개 이상인 경기 (스타팅 소개는 닫는다)
        private MyGameScreen GameWithScenes(int count = 2)
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            MyGameScreen game = shell.PlayerPlayNextGame();
            for (int i = 0; i < 30 && MyScenes.Find(ReplayTimeline.Build(game.Result), p.MyId).Count < count; i++)
            {
                game.SkipToEnd();
                Find(shell.Canvas, "Home").onClick.Invoke();
                game = shell.PlayerPlayNextGame();
            }
            Assert.That(game.Scenes.Count, Is.GreaterThanOrEqualTo(count), "found a game with my scenes");
            game.DismissIntro();
            return game;
        }

        // 첫 내 장면이 끝난 직후 (둘째 장면 전 장면 사이)로 간다
        private static void AfterFirstScene(MyGameScreen game)
        {
            game.View.Seek(game.Scenes[0].EndDs + 5);
            if (game.HighlightsOnly) game.Advance(0.01f);
            else
            {
                game.WatchFromBench();
                game.Advance(0.01f);
                if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            }
            Assert.That(game.PastSceneCount, Is.EqualTo(1), "the first scene has played");
        }

        [Test]
        public void MyLine_ShowsPointsReboundsAssistsAsBigNumbers_AndTheRestInATwoRowTable()
        {
            MyGameScreen game = GameWithScenes(1);
            game.WatchFromBench();
            game.Advance(0.1f);
            Transform card = Named(game.Hud, "MyLine");
            foreach (string big in new[] { "득점", "리바", "어시" })
            {
                Transform cell = card.GetComponentsInChildren<Transform>().First(x => x.name == $"Cell {big}");
                Assert.That(cell.GetComponent<Image>(), Is.Null, $"{big}: no ink cell, the number sits on the panel");
                Assert.That(cell.GetComponentsInChildren<Text>().First(x => x.name == "Value").fontSize, Is.EqualTo(56));
            }
            Transform table = card.GetComponentsInChildren<Transform>().First(x => x.name == "MyLineTable");
            string[] small = table.GetComponentsInChildren<Transform>().Where(x => x.name.StartsWith("Cell ")).Select(x => x.name.Substring(5)).ToArray();
            Assert.That(small, Is.EquivalentTo(new[] { "포지션", "야투", "3점", "자유투", "스틸", "블록", "턴오버", "파울", "+/-" }));
            Assert.That(table.GetComponentsInChildren<Text>().Where(x => x.name == "Value").All(x => x.fontSize == 22), Is.True);
            game.SkipToEnd();
        }

        [Test]
        public void Feed_RowsAreDenser_SoMoreLinesFit()
        {
            MyGameScreen game = GameWithScenes(1);
            game.WatchFromBench();
            Find(game.Hud, "SkipTo 2").onClick.Invoke();   // 중계가 충분히 쌓인 자리
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            game.Advance(0.1f);
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            Transform rows = Named(game.Hud, "Rows");
            Assert.That(rows, Is.Not.Null);
            Text[] lines = rows.GetComponentsInChildren<Text>().Where(x => x.name == "Row").ToArray();
            Assert.That(lines.Length, Is.GreaterThan(13), "the full-game feed showed 13 rows before; now about 19");
            Assert.That(lines.All(x => x.fontSize == 14), Is.True);
            Assert.That(lines.Min(x => x.rectTransform.sizeDelta.y), Is.EqualTo(34f).Within(0.5f), "a one-line row is 34 high");
            Text clock = rows.GetComponentsInChildren<Text>().First(x => x.name == "RowClock");
            Assert.That(clock.fontSize, Is.EqualTo(12));
            Assert.That(clock.fontStyle, Is.EqualTo(FontStyle.Normal));
            game.SkipToEnd();
        }

        [Test]
        public void FlowDot_PastSceneShowsATip_AndReplaysFromItsStart_ResumeGoesBack()
        {
            MyGameScreen game = GameWithScenes();
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            game.SetHighlightsOnly(true);
            AfterFirstScene(game);
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Skip));
            Assert.That(game.Hud.GetComponentsInChildren<Text>().Any(x => x.name == "FlowHint" && x.text == MyGameScreen.FlowHint), Is.True);

            // 아직 안 나온 점은 누를 것도, 말풍선도 없다. 직접 불러도 무시한다
            Assert.That(Named(game.Hud, "SceneDot 1"), Is.Null, "a future dot has no button");
            Assert.That(Named(game.Hud, "SceneTip 1"), Is.Null, "nor a tip");
            float live = game.TimeDs;
            game.ReplayScene(1);
            Assert.That(game.Replaying, Is.False, "a future scene cannot be replayed");
            Assert.That(game.TimeDs, Is.EqualTo(live));

            // 지나간 점: 마우스를 올리면 말풍선, 누르면 그 장면 처음부터
            var hover = Named(game.Hud, "SceneDot 0").GetComponent<FlowDotHover>();
            Assert.That(hover.Shown, Is.False);
            hover.Show(true);
            Assert.That(hover.Shown, Is.True);
            Assert.That(hover.Target.GetComponentsInChildren<Text>().Any(x => x.text == game.SceneTipText(0)), Is.True, "the tip names the clock and the play");
            hover.Show(false);

            Find(game.Hud, "SceneDot 0").onClick.Invoke();
            Assert.That(game.Replaying, Is.True);
            Assert.That(game.ReplayingScene, Is.EqualTo(0));
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Court));
            Assert.That(MyScenes.At(game.Scenes, (int)game.TimeDs), Is.EqualTo(0), "plays scene 0 again");
            Assert.That(game.TimeDs, Is.GreaterThanOrEqualTo((float)game.Scenes[0].StartDs));
            Assert.That(game.LiveDs, Is.EqualTo(live), "the game position (and the playhead) stays where it was");
            Text lead = Named(game.Hud, "SceneBanner").GetComponentsInChildren<Text>().First(x => x.name == "Lead");
            Assert.That(lead.text, Does.StartWith("다시 보는 중 · "));
            Assert.That(Named(game.Hud, "FlowStrip").GetComponentsInChildren<Text>().First(x => x.name == "NextScene").text, Does.StartWith("다시 보는 장면 · "));

            game.Advance(0.25f);
            Find(game.Hud, "ResumeLive").onClick.Invoke();
            Assert.That(game.Replaying, Is.False);
            Assert.That(game.TimeDs, Is.EqualTo(live).Within(5f), "resume goes straight back");
            Assert.That(Named(game.Hud, "ResumeLive"), Is.Null);
            game.SkipToEnd();
        }

        [Test]
        public void Replay_WhenTheSceneEnds_JumpsToTheNextUnseenScene_NotTheSeenOnes()
        {
            MyGameScreen game = GameWithScenes();
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            game.SetHighlightsOnly(true);
            AfterFirstScene(game);
            int next = MyScenes.Next(game.Scenes, (int)game.TimeDs);
            Assert.That(next, Is.EqualTo(1));

            game.ReplayScene(0);
            for (int i = 0; i < 4000 && game.Replaying; i++) game.Advance(0.25f);
            Assert.That(game.Replaying, Is.False, "the replay ends when my scene is over");
            Assert.That(MyScenes.At(game.Scenes, (int)game.TimeDs), Is.EqualTo(next), "goes on to the scene I had not seen, without the skip window");
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Court));
            game.SkipToEnd();
        }

        [Test]
        public void ScenesTab_ListsPastScenesNewestFirst_AndReplaysInTheFullGame()
        {
            MyGameScreen game = GameWithScenes();
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            Assert.That(game.HighlightsOnly, Is.False);
            AfterFirstScene(game);

            // 탭 순서: 문자 중계 · 양 팀 기록 · 내 장면 (맨 뒤)
            Transform bar = Named(game.Hud, "SideTabs");
            string[] tabs = bar.GetComponentsInChildren<Button>().Select(b => b.name).ToArray();
            Assert.That(tabs, Is.EqualTo(new[] { "SideTab Mine", "SideTab Box", "SideTab Scenes" }));
            Find(game.Hud, "SideTab Scenes").onClick.Invoke();
            Assert.That(game.ScenesShown, Is.True);
            Assert.That(Named(game.Hud, "Feed"), Is.Null, "the list replaces the feed");
            Assert.That(Named(game.Hud, "SceneRow 0"), Is.Not.Null);
            Assert.That(Named(game.Hud, "SceneRow 1"), Is.Null, "a scene still to come is not listed");
            string[] texts = Named(game.Hud, "MyScenes").GetComponentsInChildren<Text>().Select(x => x.text).ToArray();
            Assert.That(texts, Does.Contain(MyGameScreen.SceneListNote));
            Assert.That(texts, Does.Contain("지나간 내 장면 1개 · 최근 것이 위"));

            float live = game.TimeDs;
            Find(game.Hud, "Replay 0").onClick.Invoke();
            Assert.That(game.Replaying, Is.True);
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Court));
            Assert.That(MyScenes.At(game.Scenes, (int)game.TimeDs), Is.EqualTo(0));
            Transform row = Named(game.Hud, "SceneRow 0");
            Assert.That(row.GetComponentsInChildren<Transform>().Any(x => x.name == "WatchingTag"), Is.True, "the row says it is being watched");
            Assert.That(row.GetComponentsInChildren<Button>().Any(b => b.name == "Replay 0"), Is.False);
            Assert.That(Named(game.Hud, "SceneBanner"), Is.Not.Null, "the court shows the replay banner in the full game too");

            Find(game.Hud, "ResumeLive").onClick.Invoke();
            Assert.That(game.Replaying, Is.False);
            Assert.That(game.TimeDs, Is.EqualTo(live).Within(5f));

            // 다시 보던 장면이 끝나면 전체 경기 보기는 다시 보기 전 자리로 돌아간다
            game.ReplayScene(0);
            for (int i = 0; i < 4000 && game.Replaying; i++) game.Advance(0.25f);
            Assert.That(game.Replaying, Is.False);
            Assert.That(game.TimeDs, Is.EqualTo(live).Within(5f));
            game.SkipToEnd();
        }
    }
}
