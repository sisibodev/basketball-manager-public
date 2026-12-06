using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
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
    // 올스타전 화면 (확정 시안 P60, 2026-11-16): 휴식기 가운데 날이 지나면 내 선수 홈에 발표 창,
    // "올스타전 보기"는 경기 화면(내 선수가 없으면 관전 칸) → 끝나면 그 경기 요약, "결과만 보기"는 바로 요약. 어느 쪽이든 발표는 다시 안 뜬다
    public sealed class AllStarScreenTests
    {
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-allstar-" + System.Guid.NewGuid().ToString("N"));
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
            {
                Object.DestroyImmediate(go);
            }
        }

        private static PlayerCareerSession PastAllStarDay()
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 11, 20);
            while (p.Season.AllStars == null && !p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            // 등번호 알림창이 올스타 발표보다 먼저 뜬다: 겹치지 않는 번호로 정해 둔다
            if (p.JerseyTaken) p.SetJersey(Enumerable.Range(0, 100).First(n => { try { p.SetJersey(n); return true; } catch (System.InvalidOperationException) { return false; } }));
            return p;
        }

        private static string[] Names(Component root) => root.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();

        private static void Click(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name).onClick.Invoke();

        [Test]
        public void Home_ShowsTheAnnouncement_AndWatchingPlaysTheGame_ThenItsSummary()
        {
            PlayerCareerSession p = PastAllStarDay();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            Assert.That(Names(shell.Canvas), Does.Contain("AllStarDialog"),
                $"jersey {p.JerseyTaken} · pending {p.PendingAllStars != null} · dialogs {string.Join(",", Names(shell.Canvas).Where(n => n.Contains("Dialog") || n.Contains("Shade") || n.Contains("Jersey") || n.Contains("Guide")))}");

            Click(shell.Canvas, "AllStarWatch");
            MyGameScreen game = Object.FindAnyObjectByType<MyGameScreen>();
            Assert.That(game, Is.Not.Null);
            Assert.That(game.AllStar, Is.True);
            Assert.That(game.Spectating, Is.EqualTo(!p.MadeAllStar));
            // 발표를 보며 이미 치러 보관한 경기라도, 위치 기록이 있는 결과로 재생한다 (보관본만 열면 순간이동하는 옛 재생)
            Assert.That(game.Result.Trace, Is.Not.Null, "watched with the spatial trace");
            game.Advance(0.2f);
            if (game.Spectating) Assert.That(Names(game.Hud), Does.Contain("Spectator"), "the my-line card becomes the watching card");

            game.SkipToEnd();
            Assert.That(shell.ViewingPastResult, Is.True, "not saved as my last game");
            Assert.That(AllStarStyle.IsAllStar(shell.LastResult), Is.True);
            Assert.That(p.PendingAllStars, Is.Null, "the announcement does not come back");
        }

        [Test]
        public void ResultOnly_GoesStraightToTheSummary()
        {
            PlayerCareerSession p = PastAllStarDay();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            Click(shell.Canvas, "AllStarResult");
            Assert.That(shell.ViewingPastResult, Is.True);
            Assert.That(AllStarStyle.IsAllStar(shell.LastResult), Is.True);
            Assert.That(p.Data.AllStarGames.Count, Is.EqualTo(1));

            // 세이브에서 다시 연 커리어(같은 날): 보관한 경기를 다시 시뮬해 같은 경기면 위치 기록으로 본다
            PlayerCareerSession reopened = PlayerCareerSession.FromSave(p.ToSave(), p.Data, UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId));
            GameResult again = reopened.AllStarResult();
            Assert.That(KeptGames.IdOf(again), Is.EqualTo(p.Data.AllStarGames[0].Id));
            Assert.That(again.Trace, Is.Not.Null);
        }

        // 2026-11-17 사용자: 경기 중엔 내 쪽(서부)이 왼쪽인데 요약에선 오른쪽이라 헷갈렸다 → 요약도 내 선수 쪽이 왼쪽, 관전이면 동부
        [Test]
        public void Summary_PutsMyPlayersSideOnTheLeft_LikeTheGameScreen()
        {
            PlayerCareerSession p = PastAllStarDay();
            GameResult r = p.AllStarResult();
            int westPlayer = r.Away.Lines.First().Player.Id, eastPlayer = r.Home.Lines.First().Player.Id;
            Assert.That(Results.ResultPage.OurSide(null, r, GameSummary.Build(r, westPlayer)), Is.EqualTo(GameResult.AwaySide));
            Assert.That(Results.ResultPage.OurSide(null, r, GameSummary.Build(r, eastPlayer)), Is.EqualTo(GameResult.HomeSide));
            Assert.That(Results.ResultPage.OurSide(null, r, GameSummary.Build(r, -1)), Is.EqualTo(GameResult.HomeSide), "watching: East on the left");
        }
    }
}
