using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Unity.Home;
using Basketball.Unity.UI;
using Basketball.Unity.Watch;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class WatchTests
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

        private WatchGame StartFromHome()
        {
            _shell.Navigate(Page.GamePlan);
            Button watch = _shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Watch");
            watch.onClick.Invoke();
            return Object.FindAnyObjectByType<WatchGame>();
        }

        [Test]
        public void WatchButton_OpensTheGame_AndHidesTheShell()
        {
            WatchGame watch = StartFromHome();

            Assert.That(watch, Is.Not.Null);
            Assert.That(_shell.Canvas.gameObject.activeSelf, Is.False);
            int ourTeam = _shell.Session.TeamId;
            Assert.That(watch.Watched.Home.Team.Id == ourTeam || watch.Watched.Away.Team.Id == ourTeam, Is.True);
            Assert.That(_shell.Session.Record.Games, Is.EqualTo(0), "the watched game is not recorded until we leave");
        }

        [Test]
        public void Timeout_ThenFinish_RecordsExactlyTheWatchedGame()
        {
            WatchGame watch = StartFromHome();
            watch.View.Playing = false;
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(3) + 1200f);

            Assert.That(watch.CallTimeout(TacticCardId.FullCourtPress), Is.True);
            GameResult watched = watch.Watched;
            Assert.That(watched.Events.Any(e => e.Type == GameEventType.Timeout && e.Card == TacticCardId.FullCourtPress && e.Period == 3), Is.True);

            GameResult played = watch.Finish();

            Assert.That(played.Hash, Is.EqualTo(watched.Hash));
            Assert.That(_shell.Session.RecentGames[0], Is.SameAs(played));
            Assert.That(_shell.Canvas.gameObject.activeSelf, Is.True);
            Assert.That(_shell.Current, Is.EqualTo(Page.Result));
        }

        [Test]
        public void TimeoutButton_PausesAndOffersEveryTactic()
        {
            WatchGame watch = StartFromHome();
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(2) + 600f);
            watch.View.Playing = true;

            Click(watch, "Timeout");

            Assert.That(watch.ChoosingTactic, Is.True);
            Assert.That(watch.View.Playing, Is.False);
            Assert.That(Buttons(watch).Count(b => b.name.StartsWith("Tactic ")), Is.EqualTo(TacticCatalog.All.Count + 1));
            Click(watch, $"Tactic {TacticCardId.PostUpFocus}");
            Assert.That(watch.ChoosingTactic, Is.False);
            Assert.That(watch.Commands.Count, Is.EqualTo(1));
        }

        [Test]
        public void SevenTimeoutsPerGame()
        {
            WatchGame watch = StartFromHome();
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(1) + 600f);
            for (int i = 0; i < Basketball.Sim.Game.GameSession.TimeoutsPerGame; i++)
            {
                Assert.That(watch.CallTimeout(null), Is.True, $"timeout {i + 1}");
                watch.View.Seek(watch.View.TimeDs + 300f);
            }

            Assert.That(watch.CallTimeout(TacticCardId.RunAndGun), Is.False);
            Assert.That(Buttons(watch).First(b => b.name == "Timeout").interactable, Is.False);
        }

        [Test]
        public void ClickingACourtPlayerThenABenchPlayer_Substitutes()
        {
            WatchGame watch = StartFromHome();
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(1) + 1800f);
            int side = watch.Watched.Home.Team.Id == _shell.Session.TeamId ? GameResult.HomeSide : GameResult.AwaySide;
            TeamBox ours = side == GameResult.HomeSide ? watch.Watched.Home : watch.Watched.Away;
            var court = watch.View.Frame.OnCourt(side);
            int outId = court[0];
            int inId = ours.Lines.Select(l => l.Player.Id).First(id => !court.Contains(id) && _shell.Session.IsAvailable(id));

            Click(watch, $"Player {outId}");
            Assert.That(watch.SelectedOut, Is.EqualTo(outId));
            Assert.That(watch.View.Playing, Is.True, "picking a player does not stop the game");
            Click(watch, $"Player {inId}");
            Assert.That(watch.Commands, Is.Empty, "the substitution waits for a dead ball");
            Assert.That(watch.QueuedSubs.Single(), Is.EqualTo((outId, inId)));
            Assert.That(watch.View.Frame.OnCourt(side), Does.Contain(outId));

            for (int i = 0; i < 2000 && watch.QueuedSubs.Count > 0; i++)
            {
                watch.View.Step(0.5f);
                watch.ApplyQueuedSubs();
            }
            CoachCommand sub = watch.Commands.Single();
            Assert.That(sub.Kind, Is.EqualTo(CoachCommandKind.Substitution));
            ReplayFrame stop = watch.View.Timeline.Frames.First(f => f.Period == sub.Period && f.ClockDs == sub.RemainingDs);
            Assert.That(stop.Event.Type == GameEventType.Shot ? stop.Event.Made : stop.Event.Type != GameEventType.Steal, Is.True, "goes in at a dead ball");
            int next = watch.View.Timeline.IndexAt(stop.TimeDs + 1) + 1;
            // 다음 공격 안에 들어온다. 공격 리바운드·블록이 이어지면 한 공격이 여러 장면이라 몇 장면 뒤일 수 있다 (가상 리그 경기에서 5장면 뒤)
            Assert.That(watch.View.Timeline.Frames.Skip(next).Take(8).Any(f => f.OnCourt(side).Contains(inId)), Is.True, "and before the next possession is over");
        }

        [Test]
        public void AutoSubsToggle_IsRecorded()
        {
            WatchGame watch = StartFromHome();
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(1) + 600f);

            Click(watch, "AutoSubs");

            Assert.That(watch.Commands.Single().Kind, Is.EqualTo(CoachCommandKind.AutoSubs));
            Assert.That(watch.Commands.Single().Auto, Is.False);
            GameResult watched = watch.Watched;
            GameResult played = watch.Finish();
            Assert.That(played.Hash, Is.EqualTo(watched.Hash));
            Assert.That(_shell.Session.Season.CreateSave().Actions.Any(a => a.Kind == Basketball.Sim.Saves.SeasonActionKind.Commands), Is.True);
        }

        private static Button[] Buttons(WatchGame watch) => watch.Panel.GetComponentsInChildren<Button>();

        private static void Click(WatchGame watch, string name)
        {
            Button b = Buttons(watch).FirstOrDefault(x => x.name == name);
            Assert.That(b, Is.Not.Null, $"button '{name}'");
            Assert.That(b.interactable, Is.True, $"button '{name}' is disabled");
            b.onClick.Invoke();
        }

        [Test]
        public void FinishWithoutACard_RecordsThePlainGame()
        {
            WatchGame watch = StartFromHome();
            GameResult watched = watch.Watched;

            GameResult played = watch.Finish();

            Assert.That(played.Hash, Is.EqualTo(watched.Hash));
            Assert.That(_shell.Session.Record.Games, Is.EqualTo(1));
        }
    }
}
