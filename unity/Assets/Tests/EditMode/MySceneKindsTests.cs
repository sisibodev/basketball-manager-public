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
    // 내 플레이 보기 · 장면 종류 체크 (작업 목록 66, 확정 시안 B안 P66FlowAll · P66FlowSome · P66Zero)
    public sealed class MySceneKindsTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;
        private int _highlightsBefore, _kindsBefore;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-scenekinds-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _highlightsBefore = PlayerPrefs.GetInt(MyGameScreen.HighlightsKey, -1);
            _kindsBefore = PlayerPrefs.GetInt(MyGameScreen.SceneKindsKey, -1);
            PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
            PlayerPrefs.DeleteKey(MyGameScreen.SceneKindsKey);
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            Restore(MyGameScreen.HighlightsKey, _highlightsBefore);
            Restore(MyGameScreen.SceneKindsKey, _kindsBefore);
            PlayerPrefs.Save();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static void Restore(string key, int value)
        {
            if (value < 0) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetInt(key, value);
        }

        private static PlayerCareerSession NewCareer(ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static Transform Named(Component root, string name) => root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);

        // 내 장면이 count개 이상인 경기를 내 플레이 보기로 (스타팅 소개는 닫는다)
        private MyGameScreen HighlightsGame(int count = 3)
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
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            game.SetHighlightsOnly(true);
            return game;
        }

        // 장면 이름 한 토막이 어떤 종류인가 (모르면 None)
        private static MySceneKind KindOfLabel(string part)
        {
            if (part == "어시스트") return MySceneKind.Assist;
            if (part.Contains("리바운드")) return MySceneKind.Rebound;
            if (part == "스틸") return MySceneKind.Steal;
            if (part == "턴오버") return MySceneKind.Turnover;
            if (part.EndsWith("블록 당함")) return MySceneKind.Miss;
            if (part == "블록") return MySceneKind.Block;
            if (part.Contains("파울") || part.Contains("유도") || part == "테크니컬 자유투") return MySceneKind.Foul;
            if (part.Contains("실패")) return MySceneKind.Miss;
            if (part.Contains("성공") || part.StartsWith("버저비터 ")) return MySceneKind.Score;
            return MySceneKind.None;
        }

        [Test]
        public void Find_GivesEveryScene_TheKindsOfItsPlays()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            int checkedParts = 0;
            for (int g = 0; g < 6; g++)
            {
                MyGameScreen game = shell.PlayerPlayNextGame();
                foreach (MyScene scene in game.Scenes)
                {
                    Assert.That(scene.Kinds, Is.Not.EqualTo(MySceneKind.None), scene.Label);
                    Assert.That(scene.Kinds & ~MySceneKind.All, Is.EqualTo(MySceneKind.None));
                    foreach (string part in scene.Label.Split(new[] { " → " }, System.StringSplitOptions.None))
                    {
                        MySceneKind kind = KindOfLabel(part);
                        if (kind == MySceneKind.None) continue;
                        checkedParts++;
                        Assert.That(scene.Kinds & kind, Is.EqualTo(kind), $"{scene.Label}: {part} is {kind}");
                    }
                }
                game.SkipToEnd();
                Find(shell.Canvas, "Home").onClick.Invoke();
            }
            Assert.That(checkedParts, Is.GreaterThan(5));
        }

        [Test]
        public void KindChecks_EightKindsInTwoRows_PlusCheckAllAndClearAll_OnlyInMyPlays()
        {
            MyGameScreen game = HighlightsGame();
            Assert.That(game.SceneKinds, Is.EqualTo(MySceneKind.All), "every kind is on at first");
            Assert.That(((RectTransform)Named(game.Hud, "FlowStrip")).sizeDelta.y, Is.EqualTo(214f), "the flow strip grows 128 → 214");

            string[] names = { "득점", "슛 실패", "어시스트", "리바운드", "스틸", "블록", "턴오버", "파울" };
            Assert.That(MySceneKinds.Order.Select(MySceneKinds.Name).ToArray(), Is.EqualTo(names));
            float[] ys = names.Select(n => ((RectTransform)Named(game.Hud, $"SceneKind {n}")).anchoredPosition.y).ToArray();
            Assert.That(ys.Take(5).Distinct().Count(), Is.EqualTo(1), "first row: 득점 … 스틸");
            Assert.That(ys.Skip(5).Distinct().Count(), Is.EqualTo(1), "second row: 블록 · 턴오버 · 파울");
            Assert.That(ys[0], Is.Not.EqualTo(ys[5]));
            Assert.That(Find(game.Hud, "SceneKinds All").interactable, Is.False, "everything is already on");
            Assert.That(Find(game.Hud, "SceneKinds None").interactable, Is.True);
            Assert.That(Named(game.Hud, "LegendOffText"), Is.Null, "no 'off' legend while every kind is on");

            Find(game.Hud, "SceneKind 득점").onClick.Invoke();
            Assert.That(game.SceneKinds, Is.EqualTo(MySceneKind.All & ~MySceneKind.Score));
            Assert.That(Find(game.Hud, "SceneKinds All").interactable, Is.True);
            Assert.That(Named(game.Hud, "LegendOffText"), Is.Not.Null, "filtering: the hollow-dot legend shows");
            Assert.That(PlayerPrefs.GetInt(MyGameScreen.SceneKindsKey), Is.EqualTo((int)(MySceneKind.All & ~MySceneKind.Score)), "kept for the next game");

            game.SetHighlightsOnly(false);
            Assert.That(Named(game.Hud, "SceneKind 득점"), Is.Null, "the full game has no kind checks");
            game.SkipToEnd();
        }

        [Test]
        public void UncheckedKinds_AreSkippedLikeTheGapsBetweenScenes()
        {
            MyGameScreen game = HighlightsGame();
            MySceneKind keep = MySceneKind.All & ~game.Scenes[0].Kinds;
            Assume.That(game.Scenes.Skip(1).Any(s => (s.Kinds & keep) != 0), "a later scene of another kind");
            game.SetSceneKinds(keep);

            game.View.Seek(game.Scenes[0].StartDs + 1);
            game.Advance(0f);
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Skip), "scene 0 is only of an unchecked kind");
            for (int i = 0; i < 2000 && game.Mode != MyGameView.Court && !game.Finished; i++) game.Advance(0.1f);
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Court));
            int at = MyScenes.At(game.Scenes, (int)game.TimeDs);
            Assert.That(at, Is.GreaterThan(0));
            Assert.That(game.Scenes[at].Kinds & keep, Is.Not.EqualTo(MySceneKind.None), "plays only a checked kind");
            game.SkipToEnd();
        }

        [Test]
        public void NoKindChecked_StopsInPlace_WithACard_UntilCheckAll()
        {
            MyGameScreen game = HighlightsGame();
            game.View.Seek(game.Scenes[0].EndDs + 5);
            game.Advance(0.01f);
            Find(game.Hud, "SceneKinds None").onClick.Invoke();
            Assert.That(game.SceneKinds, Is.EqualTo(MySceneKind.None));
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Skip));
            float stopped = game.TimeDs;
            for (int i = 0; i < 20; i++) game.Advance(0.25f);
            Assert.That(game.TimeDs, Is.EqualTo(stopped), "does not skip to the end: it waits here");
            Assert.That(game.Done, Is.False);

            Transform card = Named(game.Hud, "ZeroCard");
            Assert.That(card, Is.Not.Null);
            string[] texts = card.GetComponentsInChildren<Text>().Select(x => x.text).ToArray();
            Assert.That(texts, Does.Contain("볼 장면 종류 없음"));
            Assert.That(texts, Does.Contain(MyGameScreen.ZeroTitle));
            Assert.That(Named(game.Hud, "SkipCard"), Is.Null);
            Assert.That(Named(game.Hud, "Fast").GetComponent<Text>().text, Is.EqualTo("볼 장면 종류 없음 · 멈춤"));
            Assert.That(Named(game.Hud, "FlowStrip").GetComponentsInChildren<Text>().First(x => x.name == "NextScene").text, Is.EqualTo(MyGameScreen.NoKindsLine));
            Assert.That(Find(game.Hud, "SceneKinds None").interactable, Is.False);
            Assert.That(Find(game.Hud, "ZeroFullGame"), Is.Not.Null);

            Find(game.Hud, "ZeroCheckAll").onClick.Invoke();
            Assert.That(game.SceneKinds, Is.EqualTo(MySceneKind.All));
            Assert.That(Named(game.Hud, "ZeroCard"), Is.Null);
            game.Advance(0.25f);
            Assert.That(game.TimeDs, Is.GreaterThan(stopped), "plays on again");
            game.SkipToEnd();
        }

        [Test]
        public void ZeroCard_FullGameButton_LeavesMyPlays()
        {
            MyGameScreen game = HighlightsGame();
            game.SetSceneKinds(MySceneKind.None);
            game.View.Seek(game.Scenes[0].EndDs + 5);
            game.Advance(0.01f);
            Find(game.Hud, "ZeroFullGame").onClick.Invoke();
            Assert.That(game.HighlightsOnly, Is.False);
            game.SkipToEnd();
        }
    }
}
