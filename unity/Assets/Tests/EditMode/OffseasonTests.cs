using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.OffseasonView;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class OffseasonTests
    {
        private string _previousTheme;
        private Shell _shell;

        [SetUp]
        public void SetUp()
        {
            _previousTheme = ThemeSettings.Current.Name;
            // 짧은 시즌 (팀당 6경기)으로 오프시즌까지 빨리 간다
            CareerSession session = CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 6);
            var pages = new Dictionary<Page, IPage> { [Page.Home] = new HomePage(), [Page.Offseason] = new OffseasonPage() };
            _shell = Shell.Build(new GameObject("Camera").AddComponent<Camera>(), session, pages);
        }

        [TearDown]
        public void TearDown()
        {
            ThemeSettings.Set(_previousTheme);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private OffseasonPage OffPage => (OffseasonPage)_shell.PageOf(Page.Offseason);
        private CareerSession Session => _shell.Session;

        private Button Find(string name) => _shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == name);

        private void StartFromHome()
        {
            while (!Session.IsFinished) Session.SimulateDay();
            _shell.Rebuild();
            Text label = Find("NextGame").GetComponentInChildren<Text>();
            Assert.That(label.text, Is.EqualTo("오프시즌 시작"));
            Find("NextGame").onClick.Invoke();
        }

        [Test]
        public void BeforeTheSeasonEnds_OffseasonIsNotOpen()
        {
            _shell.Navigate(Page.Offseason);

            Assert.That(Session.Offseason, Is.Null);
            Assert.That(_shell.Canvas.GetComponentsInChildren<Button>().Any(b => b.name == "Begin"), Is.False);
        }

        [Test]
        public void HomeButton_StartsTheOffseason_AtTeamOptions()
        {
            StartFromHome();

            Assert.That(_shell.Current, Is.EqualTo(Page.Offseason));
            Assert.That(Session.Offseason.Phase, Is.EqualTo(OffseasonPhase.TeamOptions));
        }

        [Test]
        public void FullOffseason_LeadsToSeasonTwo_KeepingThePlan()
        {
            Session.SetStyle(TacticCardId.ZoneDefense);
            StartFromHome();

            OffPage.Advance(true); // 옵션 → 드래프트
            Assert.That(Session.Offseason.Phase, Is.EqualTo(OffseasonPhase.Draft));
            if (Session.Offseason.IsHumanOnTheClock)
            {
                int pick = Session.Offseason.Draft.Available.First().Id;
                Find($"Pick {pick}").onClick.Invoke();
                Assert.That(Session.Team.Has(pick), Is.True, "our pick joins the roster");
            }
            while (Session.Offseason.Phase == OffseasonPhase.Draft) OffPage.Advance(true);

            Assert.That(Session.Offseason.Phase, Is.EqualTo(OffseasonPhase.FreeAgency));
            while (Session.Offseason.Phase == OffseasonPhase.FreeAgency) Find("Primary").onClick.Invoke();
            OffPage.Advance(true); // 로스터 정리 → 성장·노화
            Assert.That(Session.Offseason.Phase, Is.EqualTo(OffseasonPhase.Complete));

            Find("Primary").onClick.Invoke(); // 다음 시즌 시작

            Assert.That(Session.Year, Is.EqualTo(2));
            Assert.That(Session.Offseason, Is.Null);
            Assert.That(Session.Season.Phase, Is.EqualTo(SeasonPhase.Preseason));
            Assert.That(Session.Style, Is.EqualTo(TacticCardId.ZoneDefense));
            Assert.That(Session.RecentGames.Count, Is.EqualTo(0));
            Assert.That(_shell.Current, Is.EqualTo(Page.Home));
            Assert.That(Session.PlayNextGame(), Is.Not.Null, "season two plays");
        }

        [Test]
        public void FreeAgency_OfferToTheCheapestAgent_IsSentOrExplainedInKorean()
        {
            StartFromHome();
            while (Session.Offseason.Phase != OffseasonPhase.FreeAgency) OffPage.Advance(true);

            FreeAgentInfo cheapest = Session.Offseason.Market.Agents.OrderBy(a => Session.Offseason.Market.Reservation(a)).ThenBy(a => a.Player.Id).First();
            OffPage.SelectAgent(cheapest.Player.Id);
            bool sent = OffPage.SendOffer();

            if (sent)
            {
                Assert.That(OffPage.Message, Does.StartWith("제안 보냄"));
                Assert.That(Session.Offseason.Market.OffersBy(Session.TeamId).Any(o => o.PlayerId == cheapest.Player.Id), Is.True);
            }
            else
            {
                Assert.That(OffPage.Message, Does.Not.Contain("payroll").And.Not.Contain("roster is full"));
            }
        }

        [Test]
        public void RosterCuts_WaiveRemovesThePlayer()
        {
            StartFromHome();
            while (Session.Offseason.Phase != OffseasonPhase.RosterCuts) OffPage.Advance(true);
            int before = Session.Team.Roster.Count;
            int victim = Session.Team.Roster.OrderBy(p => p.Ovr).ThenBy(p => p.Id).First().Id;

            Find($"Waive {victim}").onClick.Invoke();

            Assert.That(Session.Team.Roster.Count, Is.EqualTo(before - 1));
            Assert.That(Session.Team.Has(victim), Is.False);
        }

        [TestCase("contract length must be 1-2 years", "계약 기간은 1~2년이어야 한다")]
        [TestCase("below the minimum salary ($1.3M)", "최저 연봉($1.3M)보다 적다")]
        [TestCase("roster is full (15)", "로스터가 꽉 찼다 (15명, 대기 중인 제안 포함)")]
        [TestCase("free agency is over", "FA 기간이 끝났다")]
        public void SigningErrors_AreKorean(string english, string korean)
        {
            Assert.That(OffseasonPage.SigningError(english), Is.EqualTo(korean));
        }

        [Test]
        public void SigningError_PayrollMessage_IsKorean()
        {
            string ko = OffseasonPage.SigningError("payroll $170.0M: no cap space or exception covers $20.0M x 3y. You can use: minimum");
            Assert.That(ko, Does.StartWith("연봉 총액 $170.0M"));
        }
    }
}
