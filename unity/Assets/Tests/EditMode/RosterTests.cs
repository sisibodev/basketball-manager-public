using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Home;
using Basketball.Unity.Roster;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class RosterTests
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

        private RosterPage RosterPage => (RosterPage)_shell.PageOf(Page.Roster);

        private Button[] Buttons() => _shell.Canvas.GetComponentsInChildren<Button>();

        private void Click(string name) => Buttons().First(b => b.name == name).onClick.Invoke();

        private string[] Texts() => _shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        [Test]
        public void MenuOpensRoster_WithARowPerPlayer()
        {
            Click("Menu 로스터·훈련");

            Assert.That(_shell.Current, Is.EqualTo(Page.Roster));
            Assert.That(Buttons().Count(b => b.name.StartsWith("Row ")), Is.EqualTo(_shell.Session.Team.Roster.Count));
        }

        [Test]
        public void HomeRosterLink_OpensRoster()
        {
            Click("RosterLink");
            Assert.That(_shell.Current, Is.EqualTo(Page.Roster));
        }

        [Test]
        public void ClickingARow_ShowsThatPlayer()
        {
            _shell.Navigate(Page.Roster);
            Player last = _shell.Session.Team.Roster.OrderBy(p => p.Ovr).First();

            Click($"Row {last.Id}");

            Assert.That(RosterPage.SelectedPlayerId, Is.EqualTo(last.Id));
            Text name = _shell.Canvas.GetComponentsInChildren<Text>().First(t => t.name == "Name");
            Assert.That(name.text, Is.EqualTo(last.KoreanName));
        }

        [Test]
        public void PlayerTrainingButtons_SetThatPlayersOwnFocus()
        {
            _shell.Navigate(Page.Roster);
            Player big = _shell.Session.Team.Roster.First(p => p.Primary == Position.C);
            Click($"Row {big.Id}");

            Click($"PlayerFocus {Basketball.Sim.Seasons.TrainingFocus.Shooting}");

            Assert.That(_shell.Session.Season.PlayerTrainingOf(big.Id), Is.EqualTo(Basketball.Sim.Seasons.TrainingFocus.Shooting));
            Text inside = _shell.Canvas.GetComponentsInChildren<Text>().First(t => t.name == $"Rating {RatingId.Inside}");
            Assert.That(inside.fontStyle, Is.EqualTo(FontStyle.Bold), "a center's shooting training raises finishing");
            Click($"PlayerFocus {Basketball.Sim.Seasons.TrainingFocus.Balanced}");
            Assert.That(_shell.Session.Season.PlayerTrainingOf(big.Id), Is.EqualTo(Basketball.Sim.Seasons.TrainingFocus.Balanced));
        }

        [Test]
        public void TrainingButtons_ChangeTheSeasonTrainingPlan()
        {
            _shell.Navigate(Page.Roster);

            Click("Focus 슈팅");
            Click("Intensity 강하게");

            TrainingPlan plan = _shell.Session.Season.TrainingOf(_shell.Session.TeamId);
            Assert.That(plan.Focus, Is.EqualTo(TrainingFocus.Shooting));
            Assert.That(plan.Intensity, Is.EqualTo(TrainingIntensity.Hard));
            Assert.That(Texts().Any(t => t.StartsWith("가드 3점")), Is.True, "focus detail lists the trained ratings");
        }

        [Test]
        public void InjuredPlayers_AreShownAsInjured()
        {
            for (int i = 0; i < 40 && _shell.Session.Season.InjuredPlayers(_shell.Session.TeamId).Count == 0; i++) _shell.Session.PlayNextGame();
            int injured = _shell.Session.Season.InjuredPlayers(_shell.Session.TeamId).Count;
            Assume.That(injured, Is.GreaterThan(0), "no injury in 40 games with this seed");

            _shell.Navigate(Page.Roster);

            Assert.That(Texts().Count(t => t.StartsWith("부상 ") && t.EndsWith("경기")), Is.EqualTo(injured));
        }

        [Test]
        public void AfterSomeGames_ShowsSeasonAverages()
        {
            for (int i = 0; i < 5; i++) _shell.Session.PlayNextGame();
            _shell.Navigate(Page.Roster);

            Assert.That(Texts().Any(t => t.StartsWith("올 시즌 ") && t.Contains("경기 · 평균")), Is.True);
        }

        private Team Ours => _shell.Session.Team;

        [Test]
        public void Waive_NeedsASecondClick_AndMovesThePlayerToFreeAgency()
        {
            _shell.Navigate(Page.Roster);
            Player cut = Ours.Roster.OrderBy(p => p.Ovr).ThenBy(p => p.Id).First();
            int size = Ours.Roster.Count;
            Click($"Row {cut.Id}");

            Click("Waive");
            Assert.That(Ours.Roster.Count, Is.EqualTo(size));
            Assert.That(RosterPage.Message, Does.Contain("한 번 더 누르면 방출한다"));

            Click("Waive");
            Assert.That(Ours.Roster.Count, Is.EqualTo(size - 1));
            Assert.That(_shell.Session.League.FreeAgents.Any(p => p.Id == cut.Id), Is.True);
            Assert.That(RosterPage.Message, Does.Contain("방출했다"));
        }

        [Test]
        public void FreeAgentTab_SignsAPlayer_ToAMinimumDeal()
        {
            _shell.Navigate(Page.Roster);
            if (Ours.Roster.Count >= _shell.Session.League.Rules.MaxRoster) _shell.Session.Season.WaivePlayer(Ours.Roster[0].Id);
            Click("Tab FreeAgents");
            Player best = _shell.Session.League.FreeAgents.OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).First();
            Assert.That(Texts(), Does.Contain(best.KoreanName));

            Click($"Sign {best.Id}");

            Assert.That(Ours.Roster.Any(p => p.Id == best.Id), Is.True);
            Assert.That(_shell.Session.League.Contracts.Of(best.Id).Kind, Is.EqualTo(Basketball.Sim.Finance.ContractKind.Minimum));
            Assert.That(RosterPage.Message, Does.Contain("최저 연봉 1년 계약으로 영입했다"));
        }

        [Test]
        public void FullRoster_CannotSign_AndShowsTheReason()
        {
            var rules = _shell.Session.League.Rules;
            while (Ours.Roster.Count < rules.MaxRoster) _shell.Session.Season.SignFreeAgent(_shell.Session.League.FreeAgents[0].Id);
            _shell.Navigate(Page.Roster);
            RosterPage.SelectTab(RosterTab.FreeAgents);

            Assert.That(Buttons().Where(b => b.name.StartsWith("Sign ")).All(b => !b.interactable), Is.True);
            Assert.That(Texts().Any(t => t.StartsWith($"로스터가 {rules.MaxRoster}명으로 꽉 찼다")), Is.True);
        }

        [Test]
        public void MinimumRoster_CannotWaive()
        {
            var rules = _shell.Session.League.Rules;
            while (Ours.Roster.Count > rules.MinRoster) _shell.Session.Season.WaivePlayer(Ours.Roster[0].Id);
            _shell.Navigate(Page.Roster);

            Assert.That(Buttons().First(b => b.name == "Waive").interactable, Is.False);
            Assert.That(Texts().Any(t => t.StartsWith($"최소 {rules.MinRoster}명이라")), Is.True);
        }
    }
}
