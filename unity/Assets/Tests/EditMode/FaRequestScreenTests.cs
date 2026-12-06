using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 2026-11-17 작업 목록 38~40: 감독 면담 · FA 영입 요청 (규칙 판 37, 시안 페이즈 57 A안), 팀 화면 "지난 시즌" 탭, 명예의 전당 선수 정보
    public sealed class FaRequestScreenTests
    {
        private const int Games = 20;
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            JerseyNumbers.ClearPins();
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
            {
                Object.DestroyImmediate(go);
            }
        }

        private static Dictionary<Page, IPage> Pages()
        {
            Dictionary<Page, IPage> pages = PlayerModeTests.Pages();
            pages[Page.FaRequest] = new FaRequestPage();
            return pages;
        }

        // 한 시즌을 끝까지 치른 커리어 (계약이 남은 1라운드 신인)
        private static PlayerCareerSession SeasonDone() => TestCareers.Get("fa request season done", () =>
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 5, Games);
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            return p;
        });

        private static void AssertNoOverflow(Shell shell, string where)
        {
            List<string> problems = TextOverflowTests.Overflows(shell.Canvas, where).ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void Meeting_PickAPlayer_ThenFinish_RunsTheOffseasonWithTheRequest()
        {
            PlayerCareerSession p = SeasonDone();
            Assume.That(p.ContractEnding, Is.False, "a rookie deal runs past the first season");
            Shell shell = Shell.BuildPlayer(_camera, p, Pages());
            shell.Navigate(Page.FaRequest);
            var page = (FaRequestPage)shell.PageOf(Page.FaRequest);
            Assert.That(page.StepName, Is.EqualTo("Talk"));
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "ChoicePick"), Is.True);
            AssertNoOverflow(shell, "FaRequest Talk");

            page.ShowPick();
            Player target = p.ExpectedFreeAgents().First();
            page.PickPosition(target.Primary);
            page.PickPlayer(target.Id);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == $"Row {target.Id}"), Is.True);
            AssertNoOverflow(shell, "FaRequest Pick");

            page.ShowCond();   // 마음에 드는 선수가 없으면 조건 요청으로
            page.PickType(0);
            AssertNoOverflow(shell, "FaRequest Cond");
            page.ShowPick();   // 다시 선수 지명으로
            page.PickPlayer(target.Id);
            page.ConfirmPick();
            Assert.That(page.IsDone, Is.True);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "TeamPositions"), Is.True, "our team's positions (2026-11-19)");
            if (p.FaBoostOn)
            {
                page.PickCut(20);   // 판 39: 내 연봉 20% 양보
                Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "Cut 20" || t.name == "NoCut"), Is.True, "salary cut pills, or why there is none (minimum salary)");
            }
            AssertNoOverflow(shell, "FaRequest Done");

            long expectedCut = p.FaBoostOn ? p.SalaryCutAmount(20) : 0;
            int year = p.Year;
            page.FinishMeeting();
            Assert.That(p.Year, Is.EqualTo(year + 1), "the offseason ran");
            Assert.That(p.Data.LastFaRequest?.TargetId, Is.EqualTo(target.Id));
            Assert.That(p.Data.LastFaOutcome, Is.Not.Null);
            // 오프시즌에 깎았으면 미리 보기도 깎을 수 있다고 보였어야 한다 (최저 연봉 바로 위 신인은 연차가 늘며 최저 연봉이 올라 0이 될 수 있다)
            TestContext.WriteLine($"cut preview {expectedCut} vs offseason {p.Data.LastFaOutcome.SalaryCut}");
            if (p.Data.LastFaOutcome.SalaryCut > 0) Assert.That(expectedCut, Is.GreaterThan(0L));
            TestContext.WriteLine($"request {target.KoreanName}: {p.Data.LastFaOutcome.State}");

            // FA 시장 "우리 팀" 칸 맨 위에 내 영입 요청 (마지막 날에는 결과가 다 보인다)
            shell.Navigate(Page.FreeAgencyDays);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "Request"), Is.True);
            ((FreeAgencyDaysPage)shell.PageOf(Page.FreeAgencyDays)).ShowAll();
            Text tag = shell.Canvas.GetComponentsInChildren<Transform>().First(t => t.name == "StateTag").GetComponentInChildren<Text>();
            Assert.That(tag.text, Is.Not.EqualTo("요청 중"), "every signing is shown on the last day");
            AssertNoOverflow(shell, "FreeAgencyDays request");
        }

        [Test]
        public void NoRequest_FinishesTheMeetingWithoutAnOutcome()
        {
            PlayerCareerSession p = SeasonDone();
            Shell shell = Shell.BuildPlayer(_camera, p, Pages());
            shell.Navigate(Page.FaRequest);
            ((FaRequestPage)shell.PageOf(Page.FaRequest)).FinishWithoutRequest();
            Assert.That(p.Data.LastFaOutcome, Is.Null);
            Assert.That(p.Data.LastFaRequest, Is.Null);
        }

        // 작업 목록 39: 팀 화면 "지난 시즌" 탭
        [Test]
        public void TeamPage_PastTab_ListsFinishedSeasons()
        {
            PlayerCareerSession p = SeasonDone();
            p.FinishSeason();
            Shell shell = Shell.BuildPlayer(_camera, p, Pages());
            int other = p.League.Teams.First(t => t.Id != p.TeamId).Id;
            shell.ShowTeamRoster(other);
            var page = (TeamRosterPage)shell.PageOf(Page.TeamRoster);
            page.PickTab(1);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == $"Past {p.Year - 1}"), Is.True);
            AssertNoOverflow(shell, "TeamRoster Past");
            shell.ShowTeamRoster(p.League.Teams.First(t => t.Id != p.TeamId && t.Id != other).Id);
            Assert.That(page.Tab, Is.EqualTo(0), "another team opens on the roster");
        }

        // 작업 목록 40: 구단 전설 이름 → 시즌 기록이 없어도 전성기 종합 · 주특기 · 스킬
        [Test]
        public void HallLegend_OpensItsInfo()
        {
            PlayerCareerSession p = SeasonDone();
            Team club = p.League.Teams[3];
            p.League.HallOfFame.Add(new HallEntry
            {
                PlayerId = -77, FirstName = "Test", LastName = "Legend", Primary = Position.SF, HeightCm = 203, PeakOvr = 120, Mvps = 2, Seasons = 15,
                LastTeam = club.Identity.KoreanName, Strengths = new[] { RatingId.Three, RatingId.MidRange, RatingId.IQ }, Legend = true,
            });
            Shell shell = Shell.BuildPlayer(_camera, p, Pages());
            shell.Navigate(Page.HallOfFame);
            shell.ShowPlayer(-77);
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerInfo));
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == $"Strength {RatingId.Three}"), Is.True);
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("구단 전설")), Is.True);
            AssertNoOverflow(shell, "Hall legend info");
        }
    }
}
