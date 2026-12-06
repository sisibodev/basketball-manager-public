using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.Results;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 올스타 결과 화면과 선정 표시 (인계 문서 allstar-ui-handover 3 · 4장, 시안 P60Summary · P60Marks, 2026-11-16):
    // 올스타 횟수는 "시즌 N 올스타" 글만 센다(올스타 MVP 글은 따로), 결과 화면은 순위 · 다음 경기 없이 "내 선수 홈으로",
    // 커리어 기록 · 명예의 전당 · 선수 정보에 금색 ★
    public sealed class AllStarMarksTests
    {
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-allstar-marks-" + System.Guid.NewGuid().ToString("N"));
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

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 11, 20);

        private static PlayerCareerSession PastAllStarDay()
        {
            PlayerCareerSession p = NewCareer();
            while (p.Season.AllStars == null && !p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            return p;
        }

        private static string[] Names(Component root) => root.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();
        private static void Click(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name).onClick.Invoke();

        // ── 횟수 세기 ──

        [Test]
        public void Count_TakesOnlySelectionLabels_NotTheMvpLabel()
        {
            string[] awards = { "시즌 1 신인상", "시즌 2 올스타", "시즌 3 올스타", "시즌 3 올스타 MVP", "시즌 4 MVP" };

            Assert.That(AllStarMarks.Count(awards), Is.EqualTo(2));
            Assert.That(AllStarMarks.MvpCount(awards), Is.EqualTo(1));
            Assert.That(AllStarMarks.Selected(awards, 3), Is.True);
            Assert.That(AllStarMarks.Selected(awards, 4), Is.False);
            Assert.That(AllStarMarks.Mvp(awards, 3), Is.True);
            Assert.That(AllStarMarks.Mvp(awards, 2), Is.False);
            Assert.That(AllStarMarks.Lines(awards), Is.EqualTo(new[] { "올스타 2회 (시즌 2, 3)", "올스타 MVP 1회" }));
            Assert.That(AllStarMarks.Count(null), Is.EqualTo(0));
        }

        [Test]
        public void CareerCount_AddsThisSeasonOnlyWhenPicked()
        {
            PlayerCareerSession p = PastAllStarDay();
            int picked = p.Season.AllStars.East.Picks[0].Player.Id;
            int notPicked = p.League.Teams.SelectMany(t => t.Roster).First(pl => !p.Season.AllStars.Contains(pl.Id)).Id;
            p.League.Careers[picked] = new CareerPeak { PlayerId = picked, AllStars = 2 };
            p.League.Careers[notPicked] = new CareerPeak { PlayerId = notPicked, AllStars = 2 };

            Assert.That(AllStarMarks.CareerCount(p.League, picked, p.Season.AllStars), Is.EqualTo(3));
            Assert.That(AllStarMarks.CareerCount(p.League, notPicked, p.Season.AllStars), Is.EqualTo(2));
            Assert.That(AllStarMarks.CareerCount(p.League, notPicked, null), Is.EqualTo(2));
        }

        // ── 결과 화면 ──

        [Test]
        public void AllStarSummary_HasNoStandingsOrNextGame_AndHomeLeavesThePastResult()
        {
            PlayerCareerSession p = PastAllStarDay();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            GameResult last = p.LastResult;
            GameResult r = p.AllStarResult();

            shell.ShowPastResult(r, Page.PlayerHome);

            string[] names = Names(shell.Canvas), texts = Texts(shell.Canvas);
            Assert.That(names, Does.Contain("AllStarBackground"));
            Assert.That(names, Does.Not.Contain("Standings"));
            Assert.That(names, Does.Not.Contain("PlayNext"));
            Assert.That(texts, Does.Contain("올스타 MVP"));
            Assert.That(texts, Does.Contain("올스타전 종료"));
            Assert.That(texts, Does.Contain(ResultPage.AllStarFootLine));
            Assert.That(texts, Does.Contain(r.HomeScore > r.AwayScore ? "동부 승" : "서부 승"));
            Assert.That(ReferenceEquals(p.LastResult, last), Is.True, "my last game stays the same");

            shell.Navigate(Page.Details);   // 올스타 팀은 순위표에 없어도 세부 정보가 열린다
            shell.Navigate(Page.Result);
            Click(shell.Canvas, "Home");
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(shell.ViewingPastResult, Is.False);
        }

        [Test]
        public void KeepingAnAllStarGame_KeepsItsAllStarStage()
        {
            PlayerCareerSession p = PastAllStarDay();
            GameResult r = p.AllStarResult();

            KeptGames.Keep(p, r);

            KeptGame kept = p.Data.KeptGames.Single(g => g.Id == KeptGames.IdOf(r));
            Assert.That(kept.Stage, Is.EqualTo("올스타전"));
            Assert.That(kept.When, Does.EndWith("올스타전"));
        }

        // ── 선정 표시 ──

        [Test]
        public void CareerRecord_ShowsTheAllStarTile_StarsAndAwardLines()
        {
            PlayerCareerSession p = NewCareer();
            p.Data.Awards.Add($"시즌 1 {PlayerCareerSession.AllStarLabel}");
            p.Data.Awards.Add($"시즌 1 {PlayerCareerSession.AllStarMvpLabel}");
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

            shell.Navigate(Page.CareerRecord);
            string[] names = Names(shell.Canvas);
            Assert.That(names, Does.Contain($"Total {CareerRecordPage.AllStarTile}"));
            Assert.That(names, Does.Not.Contain("Total 3점"), "the 3-point tile gave its place (8 tiles)");

            ((CareerRecordPage)shell.PageOf(Page.CareerRecord)).PickTab(1);
            names = Names(shell.Canvas);
            Assert.That(names, Does.Contain("SeasonStar 0"));
            Assert.That(names, Does.Contain("AllStarMvp 0"));
            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain($"올스타 {AllStarStyle.StarMark}"));
            Assert.That(texts, Does.Not.Contain($"시즌 1 {PlayerCareerSession.AllStarLabel}"), "the per-season label is folded into the count line");
        }

        [Test]
        public void HallOfFame_ShowsTheAllStarCount()
        {
            PlayerCareerSession p = NewCareer();
            p.League.HallOfFame.Add(new HallEntry { PlayerId = 900000, FirstName = "Old", LastName = "Star", PeakOvr = 95, RetiredSeason = 1, Seasons = 12, AllStars = 5 });
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

            shell.Navigate(Page.HallOfFame);

            Assert.That(Texts(shell.Canvas), Does.Contain("5회"));
            Assert.That(Names(shell.Canvas), Does.Contain("AllStarStar"));
        }

        [Test]
        public void PlayerInfo_ShowsTheGoldTag_OnlyForAllStars()
        {
            PlayerCareerSession p = NewCareer();
            Player star = p.League.Teams[0].Roster[0], other = p.League.Teams[0].Roster[1];
            p.League.Careers[star.Id] = new CareerPeak { PlayerId = star.Id, AllStars = 3 };
            p.League.Careers.Remove(other.Id);
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

            shell.ShowPlayer(star.Id);
            Assert.That(Texts(shell.Canvas), Does.Contain($"{AllStarStyle.StarMark} 올스타 3회"));

            shell.ShowPlayer(other.Id);
            Assert.That(Names(shell.Canvas), Does.Not.Contain("AllStarTag"));
        }
    }
}
