using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.GamePlan;
using Basketball.Unity.Home;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class GamePlanTests
    {
        private string _previousTheme;
        private Shell _shell;

        [SetUp]
        public void SetUp()
        {
            _previousTheme = ThemeSettings.Current.Name;
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            _shell = bootstrap.View;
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

        private GamePlanPage PlanPage => (GamePlanPage)_shell.PageOf(Page.GamePlan);

        [Test]
        public void HomeStartButton_OpensGamePlan_WithElevenStylesAndFiveSlots()
        {
            Click("Start");

            Assert.That(_shell.Current, Is.EqualTo(Page.GamePlan));
            Assert.That(Buttons().Count(b => b.name.StartsWith("Style ")), Is.EqualTo(TacticCatalog.All.Count));
            Assert.That(Buttons().Count(b => b.name.StartsWith("Slot ")), Is.EqualTo(5));
        }

        [Test]
        public void ClickingAStyle_SetsIt_AndClickingAgainClearsIt()
        {
            _shell.Navigate(Page.GamePlan);

            Click($"Style {TacticCardId.ThreePointFocus}");
            Assert.That(_shell.Session.Style, Is.EqualTo(TacticCardId.ThreePointFocus));
            Assert.That(_shell.Session.Season.HumanPlan.CardsFor(4), Is.EqualTo(new[] { TacticCardId.ThreePointFocus }), "the style is used every quarter");
            Assert.That(GamePlanPage.GrowthText(TacticCardId.ThreePointFocus), Does.Contain("3점"), "the style's growth is shown");

            Click($"Style {TacticCardId.ThreePointFocus}");
            Assert.That(_shell.Session.Style, Is.Null);
        }

        [Test]
        public void PickingASlotThenAPlayer_SetsTheStarter()
        {
            _shell.Navigate(Page.GamePlan);
            int[] before = _shell.Session.Lineup();
            Player bench = _shell.Session.Team.Roster.Where(p => !before.Contains(p.Id) && _shell.Session.IsAvailable(p.Id)).OrderBy(p => p.Ovr).First();

            Click("Slot C");
            Click($"Player {bench.Id}");

            Assert.That(_shell.Session.HasChosenStarters, Is.True);
            Assert.That(_shell.Session.Lineup()[4], Is.EqualTo(bench.Id));
            Click("AutoStarters");
            Assert.That(_shell.Session.HasChosenStarters, Is.False);
            Assert.That(_shell.Session.Lineup(), Is.EqualTo(before));
        }

        [Test]
        public void ChosenStyleAndStarters_AreUsedInTheNextGame_AndPlayEndsOnTheResult()
        {
            _shell.Navigate(Page.GamePlan);
            Click($"Style {TacticCardId.RunAndGun}");
            int[] before = _shell.Session.Lineup();
            Player bench = _shell.Session.Team.Roster.Where(p => !before.Contains(p.Id) && _shell.Session.IsAvailable(p.Id)).OrderBy(p => p.Ovr).First();
            Click("Slot PG");
            Click($"Player {bench.Id}");

            Click("Play");
            Object.FindAnyObjectByType<Basketball.Unity.Results.GameProgress>().Skip();

            Assert.That(_shell.Current, Is.EqualTo(Page.Result));
            GameResult game = _shell.Session.RecentGames[0];
            int side = game.Home.Team.Id == _shell.Session.TeamId ? 0 : 1;
            var cards = game.Events.Where(e => e.Type == GameEventType.TacticCard && !e.IsLive && e.Team == side).Select(e => e.Card).ToList();
            Assert.That(cards, Does.Contain(TacticCardId.RunAndGun));
            TeamBox ours = side == 0 ? game.Home : game.Away;
            Assert.That(ours.Lines.Single(l => l.Player.Id == bench.Id).Started, Is.True);
        }

        [Test]
        public void CardInfo_CoversEveryCard_AndEveryMatchup()
        {
            foreach (TacticCard card in TacticCatalog.All) Assert.That(TacticCardInfo.Get(card.Id), Is.Not.Null);
            foreach (TacticMatchup m in TacticCatalog.Matchups)
            {
                TacticCardInfo holder = TacticCardInfo.Get(m.Holder);
                bool listed = holder.StrongAgainst.Contains(m.Versus) || holder.WeakAgainst.Contains(m.Versus);
                Assert.That(listed, Is.True, $"{m.Holder} vs {m.Versus} is not shown on the card");
            }
        }

        [Test]
        public void ExpectedOpponentPlan_UsesAtMostOneCardPerHalf()
        {
            Team opp = _shell.Session.NextOpponent();
            Assert.That(opp, Is.Not.Null);
            Assert.That(_shell.Session.ExpectedPlanOf(opp).CardsFor(1).Count, Is.LessThanOrEqualTo(TacticPlan.MaxCardsPerHalf));
        }

        // 작전을 정한 뒤 본 예상 작전이 그 경기에서 상대가 실제로 내는 작전과 같다 (컨디션이 그대로인 첫 경기)
        [Test]
        public void ExpectedOpponentPlan_MatchesWhatTheyPlayOnGameDay()
        {
            _shell.Session.SetStyle(TacticCardId.RunAndGun);
            Team opp = _shell.Session.NextOpponent();
            TacticPlan expected = _shell.Session.ExpectedPlanOf(opp);

            GameSetup setup = _shell.Session.AdvanceToGameDay();
            TacticPlan actual = setup.Home.Id == opp.Id ? setup.HomePlan : setup.AwayPlan;

            Assert.That(actual.CardsFor(1), Is.EqualTo(expected.CardsFor(1)));
            Assert.That(actual.CardsFor(3), Is.EqualTo(expected.CardsFor(3)));
        }

        private Button[] Buttons() => _shell.Canvas.GetComponentsInChildren<Button>();

        private void Click(string name)
        {
            Button b = Buttons().FirstOrDefault(x => x.name == name);
            Assert.That(b, Is.Not.Null, $"button '{name}'");
            Assert.That(b.interactable, Is.True, $"button '{name}' is disabled");
            b.onClick.Invoke();
        }
    }
}
