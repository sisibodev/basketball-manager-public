using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 다음 경기 진행 (2026-11-10): 내 팀 경기만 먼저 치러 경기 화면을 열고, 그날 다른 경기는 뒤에서 돌다가 화면이 끝날 때 반영한다.
    // 같은 커리어를 하루씩 다 치른 것과 경기·순위·화면 글(전적, 주전 결장)이 같아야 한다
    public sealed class SplitDayTests
    {
        private const int Games = 20;
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
            {
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 3, Games);

        [Test]
        public void NextGame_MyGameFirst_MatchesPlayingTheWholeDay_AndTheScreenTextsToo()
        {
            PlayerCareerSession whole = NewCareer(), split = NewCareer();
            Shell wholeShell = Shell.BuildPlayer(_camera, whole, PlayerModeTests.Pages());
            Shell splitShell = Shell.BuildPlayer(_camera, split, PlayerModeTests.Pages());
            int games = 0, pendingScreens = 0, reasons = 0;
            for (int i = 0; i < 40 && !whole.IsFinished; i++)
            {
                GameResult r = whole.PlayNextGame();
                MyGameScreen screen = splitShell.PlayerPlayNextGame();
                if (r == null)
                {
                    Assert.That(screen, Is.Null, $"game {i}: both had no game");
                    Assert.That(split.Season.Day, Is.EqualTo(whole.Season.Day));
                    continue;
                }
                Assert.That(screen, Is.Not.Null, $"game {i}");
                Assert.That(screen.Result.Hash, Is.EqualTo(r.Hash), $"game {i}: the same game");
                if (screen.DayPending)
                {
                    pendingScreens++;
                    Assert.That(split.Season.DayPending, Is.True, "the rest of the day is still going");
                }

                // 하루를 다 치른 쪽의 화면 글과 같다
                MyGameScreen wholeScreen = MyGameScreen.Begin(wholeShell, _camera, whole, r);
                for (int side = 0; side < 2; side++)
                {
                    Assert.That(screen.IntroRecord(side), Is.EqualTo(wholeScreen.IntroRecord(side)), $"game {i}: record before today's game");
                }
                Assert.That(screen.StarterReason, Is.EqualTo(wholeScreen.StarterReason), $"game {i}: starter banner");
                if (screen.StarterReason != null) reasons++;
                wholeScreen.SkipToEnd();

                screen.SkipToEnd();   // 그날을 마친다
                Assert.That(split.Season.DayPending, Is.False);
                Assert.That(split.Season.Day, Is.EqualTo(whole.Season.Day));
                Assert.That(split.LastResult.Hash, Is.EqualTo(whole.LastResult.Hash));
                Assert.That(split.Season.Standings.Of(split.TeamId).Wins, Is.EqualTo(whole.Season.Standings.Of(whole.TeamId).Wins));
                games++;
            }
            TestContext.WriteLine($"{games} games, {pendingScreens} with the rest in the background, {reasons} starter banners");
            Assert.That(games, Is.GreaterThanOrEqualTo(8));
            Assert.That(pendingScreens, Is.GreaterThanOrEqualTo(5));
            Assert.That(split.Season.CreateSave() != null, Is.True, "can save again after the day is done");
        }

        // 주전이 부상으로 빠져 내가 선발이 된 날의 안내 ("주전 J.리 부상 결장 (남은 5경기)")도 그날을 반영하기 전에 같은 글이 나온다
        [Test]
        [Timeout(600000)]   // 주전 결장이 나오는 리그를 찾을 때까지 여러 리그를 굴린다 (규칙 판 36으로 앞 리그에 결장이 없어 기본 3분을 넘었다)
        public void StarterBanner_BeforeTheDayIsApplied_SaysTheSameAsAfter()
        {
            int reasons = 0, compared = 0;
            for (ulong seed = 1; seed <= 16; seed++)   // 규칙 판 36 · 38로 경기 결과가 바뀌어 앞 리그들에 주전 결장이 없었다 → 열여섯 리그까지 (찾으면 멈춘다)
            {
                if (seed > 4 && reasons > 0) break;   // 결장 배너를 이미 비교했으면 더 돌리지 않는다
                PlayerCareerSession whole = Career(seed), split = Career(seed);
                GameResult previous = null;
                for (int i = 0; i < 40; i++)
                {
                    GameResult r = whole.PlayNextGame();
                    PendingGame pending = split.BeginNextGame();
                    if (r == null)
                    {
                        Assert.That(pending, Is.Null);
                        break;
                    }
                    Assert.That(pending.Result.Hash, Is.EqualTo(r.Hash));
                    string after = TeamInjuryNotice.StarterReason(r, previous, whole.MyId, whole.Season);
                    string before = TeamInjuryNotice.StarterReason(pending.Result, previous, split.MyId, split.Season, !pending.IsFinished);
                    Assert.That(before, Is.EqualTo(after), $"seed {seed} game {i}");
                    if (after != null) reasons++;
                    compared++;
                    pending.Finish();
                    previous = r;
                }
            }
            TestContext.WriteLine($"{compared} games compared, {reasons} starter banners");
            Assert.That(reasons, Is.GreaterThan(0), "some starter was out in these leagues");
        }

        private static PlayerCareerSession Career(ulong seed) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 40);
    }
}
