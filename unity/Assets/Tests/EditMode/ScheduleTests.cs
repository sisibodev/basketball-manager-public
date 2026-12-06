using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;
using Basketball.Unity.Calendar;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Rankings;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class ScheduleTests
    {
        private Shell _shell;

        [SetUp]
        public void SetUp()
        {
            // 팀당 20경기: 달력 구간이 2개 이상 나온다
            CareerSession session = CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 20);
            var pages = new Dictionary<Page, IPage>
            {
                [Page.Home] = new HomePage(), [Page.Schedule] = new SchedulePage(), [Page.Standings] = new StandingsPage(),
            };
            _shell = Shell.Build(new GameObject("Camera").AddComponent<Camera>(), session, pages);
        }

        [TearDown]
        public void TearDown()
        {
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private SchedulePage SchedulePage_ => (SchedulePage)_shell.PageOf(Page.Schedule);
        private CareerSession Session => _shell.Session;

        private Button Find(string name) => _shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == name);

        private Transform Card(string name) => _shell.Canvas.GetComponentsInChildren<Image>().First(i => i.name == name).transform;

        private static IEnumerable<string> Texts(Transform t) => t.GetComponentsInChildren<Text>().Select(x => x.text);

        private int OurGamesIn(int firstDay, int lastDay) =>
            Session.Season.Schedule.Count(g => (g.HomeId == Session.TeamId || g.AwayId == Session.TeamId) && g.Day >= firstDay && g.Day <= lastDay);

        private int OppLabels() => Card("Calendar").GetComponentsInChildren<Text>().Count(t => t.name == "Opp");

        [Test]
        public void Menu_OpensTheCalendar_WithOurGamesForTheFirstFourWeeks()
        {
            Find("Menu 일정").onClick.Invoke();

            Assert.That(_shell.Current, Is.EqualTo(Page.Schedule));
            int shown = OppLabels();
            Assert.That(shown, Is.EqualTo(OurGamesIn(0, SchedulePage.DaysPerBlock - 1)));
            Assert.That(shown, Is.GreaterThan(0));
            string[] results = Card("Calendar").GetComponentsInChildren<Text>().Where(t => t.name == "Result").Select(t => t.text).ToArray();
            Assert.That(results.Count(t => t.EndsWith("예정")), Is.EqualTo(shown), "nothing played yet");
            Assert.That(Find("PrevBlock").interactable, Is.False);
        }

        [Test]
        public void PlayedGames_ShowWinsAndLosses_MatchingTheRecord()
        {
            for (int i = 0; i < 3; i++) Session.PlayNextGame();
            _shell.Navigate(Page.Schedule);

            string[] results = Card("Calendar").GetComponentsInChildren<Text>().Where(t => t.name == "Result").Select(t => t.text).ToArray();
            Assert.That(results.Count(r => r.StartsWith("승 ")), Is.EqualTo(Session.Record.Wins));
            Assert.That(results.Count(r => r.StartsWith("패 ")), Is.EqualTo(Session.Record.Losses));
        }

        [Test]
        public void SelectingADay_ListsThatDaysLeagueGames_WithScores()
        {
            Session.PlayNextGame();
            int day = Session.Season.Schedule.First(g => g.HomeId == Session.TeamId || g.AwayId == Session.TeamId).Day;
            _shell.Navigate(Page.Schedule);

            Find($"Day {day}").onClick.Invoke();

            Assert.That(SchedulePage_.SelectedDay, Is.EqualTo(day));
            Transform card = Card("Day");
            List<int> games = Enumerable.Range(0, Session.Season.Schedule.Count).Where(i => Session.Season.Schedule[i].Day == day).ToList();
            Assert.That(Texts(card), Does.Contain($"리그 경기 {games.Count}개 · 원정 @ 홈"));
            ScheduledGame first = Session.Season.Schedule[games[0]];
            GameScore score = Session.Season.RegularSeasonScores[games[0]];
            string away = Session.League.Teams[first.AwayId].Identity.Abbr, home = Session.League.Teams[first.HomeId].Identity.Abbr;
            Assert.That(Texts(card), Does.Contain($"{away} {score.Away}  @  {home} {score.Home}"));
            Assert.That(card.GetComponentsInChildren<Image>().Any(i => i.name == "Ours"), Is.True, "our game is highlighted");
        }

        [Test]
        public void NextBlock_ShowsTheFollowingFourWeeks()
        {
            _shell.Navigate(Page.Schedule);

            Find("NextBlock").onClick.Invoke();

            Assert.That(SchedulePage_.Block, Is.EqualTo(1));
            Assert.That(Find("PrevBlock").interactable, Is.True);
            Assert.That(Card("Calendar").GetComponentsInChildren<Button>().Any(b => b.name == $"Day {SchedulePage.DaysPerBlock}"), Is.True);
            Assert.That(OppLabels(), Is.EqualTo(OurGamesIn(SchedulePage.DaysPerBlock, 2 * SchedulePage.DaysPerBlock - 1)));
        }

        [Test]
        public void AfterTheRegularSeason_SummaryIsDone_AndBracketLinkOpensPlayoffs()
        {
            while (Session.Season.Phase != SeasonPhase.Playoffs) Session.SimulateDay();
            _shell.Navigate(Page.Schedule);

            Assert.That(Texts(Card("Summary")), Does.Contain("정규 시즌 경기를 모두 치렀다."));
            Find("BracketLink").onClick.Invoke();

            Assert.That(_shell.Current, Is.EqualTo(Page.Standings));
            Assert.That(((StandingsPage)_shell.PageOf(Page.Standings)).Tab, Is.EqualTo(StandingsPage.BracketTab(Session.Season)), "the play-in table while it runs, then the bracket");
        }
    }
}
