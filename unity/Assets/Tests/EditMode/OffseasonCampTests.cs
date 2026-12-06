using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    // 오프시즌 유료 훈련: 시즌 마무리 버튼 → 훈련 화면(기본 캠프 + 집중 영역 3곳) → 고르거나 건너뛰면 오프시즌 진행
    public sealed class OffseasonCampTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-camp-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        // 시즌을 끝까지 치른 신인 커리어 (아직 마무리 전): 새 커리어(가상 리그, 시드 1)를 끝까지 SimulateDay, 시상식 두 번 확인.
        // 같은 진행을 여러 테스트가 쓰므로 한 번만 굴리고 복사본을 쓴다 (TestCareers)
        private static PlayerCareerSession FinishedCareer() => TestCareers.Finished(1, Games);

        internal static Dictionary<Page, IPage> Pages()
        {
            Dictionary<Page, IPage> pages = PlayerModeTests.Pages();
            pages[Page.OffseasonCamp] = new OffseasonCampPage();
            pages[Page.AgingCare] = new AgingCarePage();
            return pages;
        }

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, Pages());

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static int RatingSum(Player p) => p.Ratings.ToArray().Sum();

        [Test]
        public void FinishSeason_OpensTheCampFirst_AndSkipRunsTheOffseason()
        {
            PlayerCareerSession p = FinishedCareer();
            Shell shell = Build(p);
            long money = p.Data.Money, income = p.PendingSeasonIncome;

            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.OffseasonCamp), "the paid camp comes before the offseason");
            Assert.That(p.Year, Is.EqualTo(1));
            Assert.That(Texts(shell.Canvas), Does.Contain("오프시즌 유료 훈련"));
            Assert.That(Find(shell.Canvas, "CampConfirm").interactable, Is.False, "nothing picked yet");

            Find(shell.Canvas, "CampSkip").onClick.Invoke();
            Assert.That(p.Year, Is.EqualTo(2), "skipping still runs the offseason");
            Assert.That(shell.Current, Is.Not.EqualTo(Page.OffseasonCamp));
            Assert.That(p.Data.Money, Is.EqualTo(money + income), "nothing was charged");
            Assert.That(p.LastCampGains, Is.Empty);
        }

        [Test]
        public void Picking_UpToThreeAreas_OneTierPerArea()
        {
            PlayerCareerSession p = FinishedCareer();
            p.Data.Money = 50_000_000;
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            var page = (OffseasonCampPage)shell.PageOf(Page.OffseasonCamp);

            Find(shell.Canvas, "Focus ThreePoint Premium").onClick.Invoke();
            Assert.That(page.BaseIncluded, Is.True, "picking an area adds the base camp");
            Find(shell.Canvas, "Focus Physical Basic").onClick.Invoke();
            Find(shell.Canvas, "Focus Mental Advanced").onClick.Invoke();
            Assert.That(page.Focuses.Count, Is.EqualTo(3));
            Assert.That(Find(shell.Canvas, "Focus Rebounding Basic").interactable, Is.False, "a fourth area is not allowed");

            Find(shell.Canvas, "Focus ThreePoint Basic").onClick.Invoke();
            Assert.That(page.Focuses.Count, Is.EqualTo(3), "the same line changes tier instead of being added twice");
            Assert.That(page.Focuses.First(f => f.Line == TrainingLine.ThreePoint).Tier, Is.EqualTo(CampTier.Basic));
            long salary = p.MySalary;
            long expected = OffseasonCamp.BasePriceFor(salary) + 2 * OffseasonCamp.Price(CampTier.Basic, salary) + OffseasonCamp.Price(CampTier.Advanced, salary);
            Assert.That(p.CampPrice(page.Plan), Is.EqualTo(expected), "priced on the season that just ended");
            Assert.That(page.Plan.Price(salary), Is.EqualTo(expected));

            Find(shell.Canvas, "Focus ThreePoint Basic").onClick.Invoke();
            Assert.That(page.Focuses.Count, Is.EqualTo(2), "pressing the picked tier again removes the area");
            Assert.That(Find(shell.Canvas, "Focus Rebounding Basic").interactable, Is.True);

            Find(shell.Canvas, "CampBase").onClick.Invoke();
            Assert.That(page.BaseIncluded, Is.False);
            Assert.That(page.Focuses, Is.Empty, "areas need the base camp");
            Assert.That(page.Plan, Is.Null);
        }

        [Test]
        public void Confirm_ChargesTheMoney_AndRaisesRatingsAfterTheOffseason()
        {
            PlayerCareerSession plain = FinishedCareer();
            plain.SkipOffseasonCamp();
            Assume.That(plain.FinishSeason(), Is.False);

            PlayerCareerSession p = FinishedCareer();
            p.Data.Money = 20_000_000;
            long budget = p.OffseasonBudget;
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Find(shell.Canvas, "Focus ThreePoint Premium").onClick.Invoke();
            Find(shell.Canvas, "Focus TwoPoint Advanced").onClick.Invoke();
            Find(shell.Canvas, "Focus Physical Basic").onClick.Invoke();
            long salary = p.MySalary;
            long price = OffseasonCamp.BasePriceFor(salary) + OffseasonCamp.Price(CampTier.Premium, salary)
                + OffseasonCamp.Price(CampTier.Advanced, salary) + OffseasonCamp.Price(CampTier.Basic, salary);
            Assert.That(Find(shell.Canvas, "CampConfirm").interactable, Is.True);
            Assert.That(Find(shell.Canvas, "CampConfirm").GetComponentInChildren<Text>().text, Does.Contain(Labels.Money(price)));

            Find(shell.Canvas, "CampConfirm").onClick.Invoke();
            Assert.That(p.Year, Is.EqualTo(2));
            Assert.That(p.Data.Money, Is.EqualTo(budget - price));
            Assert.That(p.LastCampGains.Any(g => g.Points > 0), Is.True);
            Assert.That(p.Me.Ratings[RatingId.Three], Is.GreaterThan(plain.Me.Ratings[RatingId.Three]), "the same career without the camp");
            Assert.That(RatingSum(p.Me), Is.GreaterThan(RatingSum(plain.Me)));
        }

        [Test]
        public void TooExpensiveTiers_CannotBePicked()
        {
            PlayerCareerSession p = FinishedCareer();
            p.Data.Money = p.CampBasePrice + 100_000 - p.PendingSeasonIncome;   // 쓸 수 있는 돈 = 기본 캠프 + $0.1M: 기본 캠프만
            Shell shell = Build(p);
            shell.PlayerFinishSeason();

            Assert.That(Find(shell.Canvas, "CampBase").interactable, Is.True);
            Assert.That(Find(shell.Canvas, "Focus ThreePoint Basic").interactable, Is.False);
            Find(shell.Canvas, "CampBase").onClick.Invoke();
            Assert.That(Find(shell.Canvas, "CampConfirm").interactable, Is.True);
            Assert.That(p.SetOffseasonCamp(new OffseasonCampPlan(new[] { new CampFocus(TrainingLine.Mental, CampTier.Basic) })), Is.False);
        }

        [Test]
        public void TheCampOpensAgain_TheNextSeason()
        {
            PlayerCareerSession p = FinishedCareer();
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Find(shell.Canvas, "CampSkip").onClick.Invoke();
            Assert.That(p.OffseasonCampDecided, Is.False, "a new season has not decided yet");

            while (!p.IsFinished) p.SimulateDay();
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.OffseasonCamp));
        }
    }
}
