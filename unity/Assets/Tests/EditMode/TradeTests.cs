using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Trade;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class TradeTests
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

        private TradePage TradePage => (TradePage)_shell.PageOf(Page.Trade);

        private Button Find(string name) => _shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == name);

        private void Click(string name) => Find(name).onClick.Invoke();

        private string[] Texts() => _shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private Team Opponent => _shell.Session.League.Teams[TradePage.OpponentId];

        [Test]
        public void Menu_OpensTrade_WithBothRosters()
        {
            Click("Menu 트레이드");

            Assert.That(_shell.Current, Is.EqualTo(Page.Trade));
            var names = _shell.Canvas.GetComponentsInChildren<Button>().Select(b => b.name).ToList();
            Assert.That(names.Count(n => n.StartsWith("Give ")), Is.EqualTo(_shell.Session.Team.Roster.Count));
            Assert.That(names.Count(n => n.StartsWith("Get ")), Is.EqualTo(Opponent.Roster.Count));
        }

        [Test]
        public void AcceptedTrade_ExecutesAndMovesThePlayers()
        {
            _shell.Navigate(Page.Trade);
            (int give, int get) = FindAcceptedOneForOne();
            Click($"Give {give}");
            Click($"Get {get}");
            Assert.That(Texts().Any(t => t.EndsWith(" 수락")), Is.True);

            Click("Execute");

            Assert.That(_shell.Session.Team.Has(get), Is.True);
            Assert.That(Opponent.Has(give), Is.True);
            Assert.That(Texts().Any(t => t.StartsWith("트레이드 완료")), Is.True);
            Assert.That(_shell.Session.Season.CreateSave().Actions.Any(a => a.Kind == SeasonActionKind.Trade), Is.True);
        }

        [Test]
        public void LopsidedTrade_IsRejected_AndCannotBeExecuted()
        {
            _shell.Navigate(Page.Trade);
            Player ourWorst = _shell.Session.Team.Roster.OrderBy(p => p.Ovr).First();
            Player theirBest = Opponent.Roster.OrderByDescending(p => p.Ovr).First();
            Click($"Give {ourWorst.Id}");
            Click($"Get {theirBest.Id}");

            Assert.That(Find("Execute").interactable, Is.False);
            Assert.That(TradePage.Execute(), Is.False);
            Assert.That(_shell.Session.Team.Has(theirBest.Id), Is.False);
        }

        [Test]
        public void RosterOfferButton_PutsThePlayerOnTheBlock()
        {
            _shell.Navigate(Page.Roster);
            Click("OfferTrade");

            Assert.That(_shell.Current, Is.EqualTo(Page.Trade));
            Assert.That(TradePage.Giving.Count, Is.EqualTo(1));
            Assert.That(_shell.Session.Team.Has(TradePage.Giving.First()), Is.True);
        }

        [Test]
        public void TeamPicker_ChangesTheOpponent_AndClearsTheirPlayers()
        {
            _shell.Navigate(Page.Trade);
            Click($"Get {Opponent.Roster[0].Id}");
            Team other = _shell.Session.League.Teams.First(t => t.Id != _shell.Session.TeamId && t.Id != TradePage.OpponentId);

            Click("PickTeam");
            Click($"Team {other.Identity.Abbr}");

            Assert.That(TradePage.OpponentId, Is.EqualTo(other.Id));
            Assert.That(TradePage.Getting.Count, Is.EqualTo(0));
        }

        [Test]
        public void PastTheDeadline_PlayersCannotBeSelected()
        {
            CareerSession session = CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 6);
            while (session.Season.TradesAllowed) session.SimulateDay();
            var pages = new Dictionary<Page, IPage> { [Page.Home] = new HomePage(), [Page.Trade] = new TradePage() };
            Shell shell = Shell.Build(new GameObject("Camera").AddComponent<Camera>(), session, pages);
            shell.Navigate(Page.Trade);

            Button anyRow = shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name.StartsWith("Give "));
            Assert.That(anyRow.interactable, Is.False);
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("트레이드 마감이 지났다")), Is.True);
        }

        // 상대가 받아들이는 1대1 트레이드 하나 (우리 좋은 선수 → 상대의 약한 선수 순으로 찾는다)
        private (int give, int get) FindAcceptedOneForOne()
        {
            Season season = _shell.Session.Season;
            foreach (Player p in _shell.Session.Team.Roster.OrderByDescending(p => p.Ovr))
            {
                foreach (Player q in Opponent.Roster.OrderBy(q => q.Ovr))
                {
                    var proposal = new TradeProposal(_shell.Session.TeamId, new[] { p.Id }, Opponent.Id, new[] { q.Id });
                    if (season.EvaluateTrade(proposal).AiAccepts(Opponent.Id)) return (p.Id, q.Id);
                }
            }
            Assert.Fail("no acceptable one-for-one trade with this opponent");
            return (0, 0);
        }
    }
}
