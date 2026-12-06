using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Rankings;
using Basketball.Unity.Replay;
using Basketball.Unity.Saves;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 작전 안내, 작전 변경 알림, 포지션 표시, 드리블 소리 체크, 지난 시즌 탭, 저장 경고
    public sealed class NewScreensTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-new-screens-" + System.Guid.NewGuid().ToString("N"));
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

        private static PlayerCareerSession NewCareer(string name = "강도윤", ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", name, Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static string[] Names(Component root) => root.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();

        private static void Click(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name).onClick.Invoke();

        [Test]
        public void TacticBook_ListsEveryCard_AndTheMenuOpensIt()
        {
            Shell shell = Build(NewCareer());

            shell.Navigate(Page.TacticBook);

            Assert.That(TacticBookPage.Entries.Select(e => e.Id), Is.EquivalentTo(TacticCatalog.All.Select(c => c.Id)));
            foreach (TacticCard card in TacticCatalog.All)
            {
                Assert.That(Names(shell.Canvas), Does.Contain($"Card {card.Id}"));
            }
            Assert.That(Texts(shell.Canvas), Does.Contain("투맨 게임"));
        }

        // 내 플레이 보기 (디자인 P27MyScenes): 넘긴 구간에서 바뀐 작전은 카드를 띄우지 않고 위 작전 칩에 "새 작전"만 붙인다. 칩을 누르면 펼치고 다시 누르면 접는다
        [Test]
        public void MyPlaysView_MarksTacticChangesFromTheSkippedPart_OnTheChips_WithoutACard()
        {
            Shell shell = Build(NewCareer());
            try
            {
                for (MyGameScreen game = shell.PlayerPlayNextGame(); game != null; game = shell.PlayerPlayNextGame())
                {
                    ReplayTimeline t = ReplayTimeline.Build(game.Result);
                    game.SetHighlightsOnly(true);
                    // 첫 장면 전 넘기기에 있다가, 그 뒤 작전이 바뀐 어떤 장면으로 바로 간다
                    List<MyScene> changed = game.Scenes.Where(s => MyGameScreen.TacticChangeText(t, 0, 1, s.StartDs) != null).ToList();
                    if (changed.Count == 0 || game.Scenes[0].StartDs <= 1)
                    {
                        game.SkipToEnd();
                        continue;
                    }
                    MyScene scene = changed[0];

                    game.View.Seek(1f);
                    game.Advance(0f);
                    Assert.That(game.Mode, Is.EqualTo(MyGameView.Skip));
                    Assert.That(game.TacticAlertShown, Is.False, "no card over the skip screen");

                    game.View.Seek(scene.StartDs);
                    game.Advance(0f);

                    Assert.That(game.Mode, Is.EqualTo(MyGameView.Court));
                    Assert.That(game.TacticAlertShown, Is.False, "no card over the court for what changed while skipping");
                    Assert.That(game.AlertPause, Is.False);
                    int side = new[] { 0, 1 }.First(s => MyGameScreen.CardsAt(t, s, 1).SequenceEqual(MyGameScreen.CardsAt(t, s, scene.StartDs)) == false);
                    Assert.That(game.ChipFresh(side), Is.True, "the chip of the team that changed says so");
                    Assert.That(Names(game.Hud), Does.Contain($"TacticChip {side}"));
                    Assert.That(Texts(game.Hud), Does.Contain("새 작전"));

                    // 칩을 누르면 그 팀 작전 카드가 펼쳐지고, 다시 누르면 접힌다 (경기는 멈추지 않는다)
                    Click(game.Hud, $"TacticChip {side}");
                    Assert.That(game.ChipOpen(side), Is.True);
                    Assert.That(game.ChipFresh(side), Is.False, "opened, so no longer new");
                    Assert.That(Names(game.Hud), Does.Contain($"ChipHead {side}"));
                    float before = game.View.TimeDs;
                    game.Advance(0.5f);
                    Assert.That(game.View.TimeDs, Is.GreaterThan(before), "an open chip does not stop the game");
                    Click(game.Hud, $"TacticChip {side}");
                    Assert.That(game.ChipOpen(side), Is.False);
                    Assert.That(Names(game.Hud), Does.Not.Contain($"ChipHead {side}"));
                    return;
                }
                Assert.Fail("no game had a tactic change before a scene");
            }
            finally
            {
                PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
            }
        }

        [Test]
        public void TacticChange_IsNullWhenNothingChanged_AndATimeoutCardIsOnAfterTheTimeout()
        {
            PlayerCareerSession p = NewCareer();
            GameResult r = p.PlayNextGame();
            ReplayTimeline t = ReplayTimeline.Build(r);

            Assert.That(MyGameScreen.TacticChangeText(t, 0, 100, 100), Is.Null);
            foreach (ReplayFrame f in t.Frames.Where(f => f.Event.Type == GameEventType.Timeout && f.Event.Card.HasValue && f.Event.Period == f.Period))
            {
                Assert.That(MyGameScreen.CardsAt(t, f.Event.Team, f.TimeDs), Does.Contain(f.Event.Card.Value));
            }
        }

        [Test]
        public void MyLineCard_IsFourByThree_WithAWhiteFoulNumberOnDarkCards()
        {
            Assert.That(MyGameScreen.MyLineHeads, Is.EqualTo(new[] { "포지션", "득점", "+/-", "파울", "야투", "3점", "자유투", "턴오버", "리바", "어시", "스틸", "블록" }));
            Assert.That(MyGameScreen.FoulValueColor(ThemeCatalog.Get(ThemeCatalog.Default)), Is.EqualTo(Color.white));
            Theme bright = ThemeCatalog.Get(ThemeCatalog.Default).Copy();   // 밝은 사이드바 (예전 아레나 화이트 테마 자리)
            bright.Side = Color.white;
            bright.SideTitle = Color.black;
            Assert.That(MyGameScreen.FoulValueColor(bright), Is.EqualTo(bright.SideTitle));
        }

        [Test]
        public void TacticBook_LeftTheMenu_AndOpensFromTheTeamPage()
        {
            Shell shell = Build(NewCareer());

            Assert.That(Texts(shell.Canvas), Does.Not.Contain("작전 안내"), "not in the left menu");
            shell.Navigate(Page.TeamRoster);
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "TacticBookLink").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.TacticBook));
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "BackToTeam").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.TeamRoster));
        }

        // 작전 타임으로 작전이 바뀌는 순간을 경기 화면으로 지나가면 알림이 뜬다
        [Test]
        public void TacticAlert_ShowsWhenATimeoutChangesTheCard_WhileWatching()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            for (int g = 0; g < Games; g++)
            {
                MyGameScreen game = shell.PlayerPlayNextGame();
                ReplayTimeline t = ReplayTimeline.Build(game.Result);
                ReplayFrame change = t.Frames.FirstOrDefault(f => f.Event.Type == GameEventType.Timeout && f.Event.Card.HasValue && f.TimeDs > 100
                    && MyGameScreen.TacticChangeText(t, 0, f.TimeDs - 1, f.TimeDs) != null);
                if (change == null)
                {
                    game.SkipToEnd();
                    shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Home").onClick.Invoke();
                    continue;
                }
                game.View.Seek(change.TimeDs - 5f);
                game.WatchFromBench();
                game.Advance(0f);
                Assert.That(game.TacticAlertShown, Is.False, "nothing to tell just before");   // 앞서 바뀐 것은 여기서 소화
                for (int i = 0; i < 80 && !game.TacticAlertShown; i++)   // 좌표 재생은 선수들이 벤치까지 걸어간 뒤에 띄운다 (2초)
                {
                    game.WatchFromBench();
                    game.Advance(0.1f);
                }
                Assert.That(game.TacticAlertShown, Is.True);
                Assert.That(game.TacticAlertText, Does.Contain("→"));
                Assert.That(Names(game.Hud), Does.Contain("TacticAlert"));
                Assert.That(game.TacticPopups, Is.Not.Empty);
                Assert.That(Names(game.Hud), Does.Contain($"Card {game.TacticPopups[0].Card}"), "shows the tactic book card");
                Assert.That(Texts(game.Hud), Does.Contain("작전 타임"));
                Assert.That(game.AlertPause, Is.True);
                float stoppedAt = game.View.TimeDs;
                game.Advance(0.5f);
                Assert.That(game.View.TimeDs, Is.EqualTo(stoppedAt), "the game waits while a timeout card is up");
                game.Hud.GetComponentsInChildren<Button>().First(b => b.name == "TacticAlert").onClick.Invoke();
                Assert.That(game.TacticAlertShown, Is.False, "a click closes it");
                Assert.That(game.AlertPause, Is.False, "closing it lets the game go on");
                Assert.That(Names(game.Hud), Does.Not.Contain("TacticAlert"));
                return;
            }
            Assert.Fail("no timeout changed a card in any game");
        }

        [Test]
        public void Tokens_ShowTheSlotPosition()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();

            game.WatchFromBench();
            game.Advance(0.2f);

            ReplayFrame f = game.View.Frame;
            for (int side = 0; side < 2; side++)
            {
                var five = f.OnCourt(side);
                for (int slot = 0; slot < five.Count; slot++)
                {
                    PlayerToken token = game.View.Tokens.First(k => k.PlayerId == five[slot]);
                    Assert.That(token.PositionLabel, Is.EqualTo(((Position)slot).ToString()));
                }
            }
        }

        // 2026-11-15 사용자: 코트 위 내 선수 고리는 팀 색 테마에서도 팀 색이 아니라 금색 (내 기록 한 줄과 같은 금색).
        // 2026-11-16부터 테마 토큰이 아니라 FixedPalette 금색
        [Test]
        public void MyRing_IsGold_NotTheTeamColor()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();

            PlayerToken me = game.View.Tokens.First(k => k.IsMe);
            SpriteRenderer ring = me.Root.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "MeRing");
            Assert.That(ring.color, Is.EqualTo(FixedPalette.Gold), "my ring uses the fixed gold");
        }

        [Test]
        public void SoundPanel_HasNoDribbleCompareCheck_NoRimChoices_AndKeepsTheRowsInside()
        {
            RectTransform stage = Ui.Stage(Ui.Root("SoundTest", _camera).transform, "Stage");
            RectTransform panel = SoundPanel.Build(stage, 100f, 100f, ThemeSettings.Current, null, null);

            Assert.That(stage.GetComponentsInChildren<Button>().Any(b => b.name == "NewDribble"), Is.False);
            Assert.That(stage.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Rim ")), Is.False, "the rim sound is fixed (작업 89)");
            Assert.That(panel.rect.height, Is.EqualTo(SoundPanel.H));
            RectTransform lastRow = stage.GetComponentsInChildren<Button>().First(b => b.name == $"Toggle {SoundKind.Ui}").GetComponent<RectTransform>();
            Assert.That(-lastRow.anchoredPosition.y + lastRow.rect.height, Is.LessThan(SoundPanel.H - 30f));
        }

        [Test]
        public void HistoryTab_IsEmptyAtFirst_ThenShowsTheChampionAndOurTeam()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.Standings);
            var page = (StandingsPage)shell.PageOf(Page.Standings);

            page.SelectTab(StandingsTab.History);
            Assert.That(Names(shell.Canvas), Does.Contain("HistoryEmpty"));

            int ours = p.TeamId, other = (ours + 1) % p.League.Teams.Count;
            p.League.SeasonHistory.Add(new SeasonSummary
            {
                Year = 1, ChampionId = other, FinalsLoserId = ours, FinalsScore = "4-2", MyTeamId = ours, MyPlayerLine = "18.4점 · 7.1리바 · 3.2어시",
                Teams = new[]
                {
                    new SeasonTeamLine { TeamId = other, Abbr = "AAA", Name = "우승 팀", East = true, Wins = 56, Losses = 26, Rank = 1, Finish = "우승" },
                    new SeasonTeamLine { TeamId = ours, Abbr = "BBB", Name = "우리 팀", East = false, Wins = 48, Losses = 34, Rank = 3, Finish = "파이널 준우승" },
                },
                Leaders = new[] { new SeasonLeader { Title = "MVP", Name = "카이리 어빈", Abbr = "AAA", Value = "AAA · 31.2점" } },
            });
            page.SelectTab(StandingsTab.History);

            string all = string.Join("\n", Texts(shell.Canvas));
            Assert.That(all, Does.Contain("시즌 1 우승"));
            Assert.That(all, Does.Contain("파이널 4-2 우리 팀"));
            Assert.That(all, Does.Contain("서부 3위 · 파이널 준우승"));
            Assert.That(all, Does.Contain("18.4점 · 7.1리바 · 3.2어시"));
            Assert.That(all, Does.Contain("카이리 어빈"));
        }

        // 컨퍼런스마다 12팀 (동부 id 0~11, 서부 id 12~23, 순위 = 그 안의 순서 + 1)의 끝난 시즌. 항상 순위가 높은 팀이 이긴다
        private static SeasonSummary FinishedSeason()
        {
            const int west = 12;
            SeasonSeriesLine Series(int round, int pool, int high, int low) => new SeasonSeriesLine
            {
                Round = round, Pool = pool, HighId = high, HighSeed = high % west + 1, LowId = low, LowSeed = low % west + 1, HighWins = 4, LowWins = 2,
            };
            SeasonPlayInLine Game(int pool, PlayInKind kind, int home, int away) => new SeasonPlayInLine
            {
                Pool = pool, Kind = kind, HomeId = home, HomeSeed = home % west + 1, AwayId = away, AwaySeed = away % west + 1, WinnerId = home, HomeScore = 110, AwayScore = 101,
            };
            SeasonSeriesLine[] PoolSeries(int pool, int b) => new[]
            {
                Series(1, pool, b, b + 7), Series(1, pool, b + 3, b + 4), Series(1, pool, b + 2, b + 5), Series(1, pool, b + 1, b + 6),
                Series(2, pool, b, b + 3), Series(2, pool, b + 1, b + 2),
                Series(3, pool, b, b + 1),
            };
            SeasonPlayInLine[] PoolGames(int pool, int b) => new[]
            {
                Game(pool, PlayInKind.SevenEight, b + 6, b + 7), Game(pool, PlayInKind.NineTen, b + 8, b + 9), Game(pool, PlayInKind.Final, b + 7, b + 8),
            };
            return new SeasonSummary
            {
                Year = 1, ChampionId = 0, FinalsLoserId = west, FinalsScore = "4-2",
                Teams = Enumerable.Range(0, west * 2).Select(i => new SeasonTeamLine
                {
                    TeamId = i, Abbr = $"T{i}", Name = $"팀{i}", East = i < west, Wins = 60 - i % west, Losses = 22 + i % west, Rank = i % west + 1, Finish = i % west == 8 ? "플레이인 탈락" : "플레이오프 1라운드",
                }).ToArray(),
                Series = PoolSeries(0, 0).Concat(PoolSeries(1, west)).Append(Series(4, -1, 0, west)).ToArray(),
                PlayIn = PoolGames(0, 0).Concat(PoolGames(1, west)).ToArray(),
            };
        }

        private static StandingsPage OpenHistory(PlayerCareerSession p, Shell shell, SeasonSummary season)
        {
            p.League.SeasonHistory.Add(season);
            shell.Navigate(Page.Standings);
            var page = (StandingsPage)shell.PageOf(Page.Standings);
            page.SelectTab(StandingsTab.History);
            return page;
        }

        [Test]
        public void HistoryRanks_ShowTenTeamsPerConference_WithThePlayInDivider()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);

            OpenHistory(p, shell, FinishedSeason());

            string[] names = Names(shell.Canvas);
            Assert.That(names.Count(n => n.StartsWith("Team True ")), Is.EqualTo(10));
            Assert.That(names.Count(n => n.StartsWith("Team False ")), Is.EqualTo(10));
            Assert.That(names, Does.Contain("PlayInHead True"));
            Assert.That(Texts(shell.Canvas), Does.Contain("플레이인 탈락"));
        }

        [Test]
        public void HistoryPlayIn_ShowsEveryGame_WithScoresAndSeeds()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            StandingsPage page = OpenHistory(p, shell, FinishedSeason());

            page.SelectHistoryView(HistoryView.PlayIn);

            string[] names = Names(shell.Canvas);
            Assert.That(names.Count(n => n.StartsWith("PlayIn ")), Is.EqualTo(6));
            Assert.That(names, Does.Contain("SeedHead 0 7"));
            Assert.That(names, Does.Contain("SeedHead 1 8"));
            Assert.That(Texts(shell.Canvas), Does.Contain("110"));
        }

        [Test]
        public void HistoryPlayoff_DrawsEverySeries_InsideTheCard()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            StandingsPage page = OpenHistory(p, shell, FinishedSeason());

            page.SelectHistoryView(HistoryView.Playoff);

            RectTransform[] rects = shell.Canvas.GetComponentsInChildren<RectTransform>();
            RectTransform card = rects.First(r => r.name == "HistoryDetail");
            RectTransform[] boxes = rects.Where(r => r.name.StartsWith("HistorySeries ")).ToArray();
            Assert.That(boxes.Length, Is.EqualTo(15));
            foreach (RectTransform box in boxes)
            {
                Assert.That(box.anchoredPosition.x, Is.GreaterThanOrEqualTo(0f), box.name);
                Assert.That(box.anchoredPosition.x + box.rect.width, Is.LessThanOrEqualTo(card.rect.width), box.name);
                Assert.That(-box.anchoredPosition.y + box.rect.height, Is.LessThanOrEqualTo(card.rect.height), box.name);
            }
            Assert.That(rects.Count(r => r.name.StartsWith("LineFrom ")), Is.EqualTo(14), "every series but the finals sends its winner on");
            Assert.That(rects.Any(r => r.name == "BracketChampion"), Is.True);
        }

        [Test]
        public void HistoryResults_OfAnOldSeason_SayThereIsNoRecord()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            SeasonSummary old = FinishedSeason();
            old.Series = new SeasonSeriesLine[0];
            old.PlayIn = new SeasonPlayInLine[0];
            StandingsPage page = OpenHistory(p, shell, old);

            Assert.That(Names(shell.Canvas).Count(n => n.StartsWith("Team True ")), Is.EqualTo(10), "the ranks are kept for old seasons");

            page.SelectHistoryView(HistoryView.PlayIn);
            Assert.That(Names(shell.Canvas), Does.Contain("HistoryNoResults"));

            page.SelectHistoryView(HistoryView.Playoff);
            Assert.That(Names(shell.Canvas), Does.Contain("HistoryNoResults"));
        }

        [Test]
        public void PlayStylePage_PicksOffenseAndDefense_AndSavesThem()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.PlayStyle);
            var page = (PlayStylePage)shell.PageOf(Page.PlayStyle);

            Assert.That(PlayStylePage.Offense.Keys, Is.EquivalentTo(System.Enum.GetValues(typeof(OffenseStyle))));
            Assert.That(PlayStylePage.Defense.Keys, Is.EquivalentTo(System.Enum.GetValues(typeof(DefenseStyle))));
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Style Driver").onClick.Invoke();
            page.ShowDefense(true);
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Style StealHunter").onClick.Invoke();

            Assert.That(p.Season.MyOffense, Is.EqualTo(OffenseStyle.Driver));
            Assert.That(p.Season.MyDefense, Is.EqualTo(DefenseStyle.StealHunter));
            SaveSlots.Save(1, p);
            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);
            Assert.That(loaded.Season.MyOffense, Is.EqualTo(OffenseStyle.Driver));
            Assert.That(loaded.Season.MyDefense, Is.EqualTo(DefenseStyle.StealHunter));
        }

        [Test]
        public void PlayerInfo_OpensFromTheRoster_ShowsSeasons_AndClosesBack()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            for (int i = 0; i < 3; i++) p.SimulateDay();
            Player star = p.Team.Roster.OrderByDescending(x => x.Ovr).First();
            p.League.SeasonHistory.Add(new SeasonSummary
            {
                Year = 1,
                Teams = new[] { new SeasonTeamLine { TeamId = p.TeamId, Name = "지난 팀" } },
                Players = new[] { new SeasonPlayerLine { Id = star.Id, TeamId = p.TeamId, Age = 25, Ovr = 70, S = new[] { 80, 96000, 1600, 400, 300, 80, 40, 600, 1300, 200, 500, 200, 250 } } },
            });

            shell.Navigate(Page.TeamRoster);
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == $"PlayerLink {star.Id}").onClick.Invoke();

            Assert.That(shell.Current, Is.EqualTo(Page.PlayerInfo));
            string all = string.Join("\n", Texts(shell.Canvas));
            Assert.That(all, Does.Contain(star.KoreanName));
            Assert.That(all, Does.Contain("시즌 1"));
            Assert.That(all, Does.Contain("지난 팀"));
            Assert.That(all, Does.Contain("20.0"), "1600 points in 80 games");
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "ClosePlayer").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.TeamRoster));
        }

        [Test]
        public void Standings_TeamName_OpensThatTeamsRoster()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.Standings);
            int other = p.League.Teams.First(t => t.Id != p.TeamId).Id;

            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == $"TeamLink {other}").onClick.Invoke();

            Assert.That(shell.Current, Is.EqualTo(Page.TeamRoster));
            Assert.That(Texts(shell.Canvas), Does.Contain(p.League.Teams[other].Identity.KoreanName));
            Assert.That(Texts(shell.Canvas), Does.Contain("← 순위로"));
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "BackToPrevious").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Standings), "back to the standings it was opened from");

            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == $"TeamLink {other}").onClick.Invoke();
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "BackToMyTeam").onClick.Invoke();
            Assert.That(shell.RosterTeamId, Is.EqualTo(-1));
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Any(b => b.name == "BackToPrevious"), Is.False, "my own team has no back button");
        }

        [TestCase(IntroPattern.Mirror, IntroMotion.FromCenter)]
        [TestCase(IntroPattern.Stack, IntroMotion.FromAbove)]
        [TestCase(IntroPattern.Diagonal, IntroMotion.FromSides)]
        [TestCase(IntroPattern.Slant, IntroMotion.FromCenter)]
        public void Intro_ShowsTenPlayers_AndTheyReachTheirPlaces(IntroPattern pattern, IntroMotion motion)
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();

            game.ShowIntro(pattern, motion);
            Assert.That(game.IntroSettled, Is.False, "they start away from their places");
            Assert.That(Names(game.Hud).Count(n => n.StartsWith("IntroRow ")), Is.EqualTo(10));
            game.SettleIntro();
            Assert.That(game.IntroSettled, Is.True);
            Assert.That(game.IntroShown, Is.True);
            game.DismissIntro();
            Assert.That(game.IntroShown, Is.False);
        }

        // 소개 창은 코트의 공·점프한 선수·연출 글자보다 위에 그린다 (점프볼을 기다리는 공이 창을 뚫고 보이던 문제)
        [Test]
        public void Intro_DrawsOverTheBallAndJumpingPlayers()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();

            game.ShowIntro(IntroPattern.Mirror, IntroMotion.FromCenter);
            Canvas intro = game.Hud.GetComponentsInChildren<Canvas>(true).Single(c => c.name == "Intro");
            int topOfCourt = game.GetComponentsInChildren<Renderer>(true).Max(r => r.sortingOrder);
            Assert.That(intro.overrideSorting, Is.True);
            Assert.That(intro.sortingOrder, Is.GreaterThan(topOfCourt));
            Assert.That(intro.sortingOrder, Is.GreaterThan(ReplayView.BallOrder));
            Assert.That(intro.sortingOrder, Is.GreaterThan(PlayFxLayer.Order + PlayFxLayer.Bands * 3));
            Assert.That(intro.GetComponent<GraphicRaycaster>(), Is.Not.Null, "the start button still takes clicks");
        }

        // 우리 팀은 어느 배치에서나 왼쪽 또는 위. 대각선은 양 팀 4줄이 같은 높이에 온다
        [TestCase(IntroPattern.Mirror)]
        [TestCase(IntroPattern.Stack)]
        [TestCase(IntroPattern.Diagonal)]
        [TestCase(IntroPattern.Slant)]
        public void Intro_PutsMyTeamOnTheLeftOrTop(IntroPattern pattern)
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            game.ShowIntro(pattern, IntroMotion.FromCenter);
            game.SettleIntro();

            var rows = game.Hud.GetComponentsInChildren<RectTransform>().Where(r => r.name.StartsWith("IntroRow ")).ToList();
            var ours = new HashSet<string>(game.Result.Box(MySide(game, p)).Lines.Select(l => $"IntroRow {l.Player.Id}"));
            var mine = rows.Where(r => ours.Contains(r.name)).ToList();
            var theirs = rows.Where(r => !ours.Contains(r.name)).ToList();
            Assert.That(mine.Count, Is.EqualTo(5));
            Assert.That(mine.Average(r => r.anchoredPosition.x), Is.LessThan(theirs.Average(r => r.anchoredPosition.x) + 1f));
            Assert.That(mine.Average(r => r.anchoredPosition.y), Is.GreaterThan(theirs.Average(r => r.anchoredPosition.y) - 1f), "y grows upward");
            if (pattern != IntroPattern.Diagonal) return;
            var levels = new HashSet<float>(mine.Select(r => r.anchoredPosition.y));
            Assert.That(theirs.Count(r => levels.Contains(r.anchoredPosition.y)), Is.EqualTo(4));
        }

        // 스타팅 소개에 선수마다 경기 전 컨디션 (아이콘 + %), 팀 머리에 평균 컨디션. 카드형은 "컨디션" 상자와 "종합" 머리글
        [TestCase(IntroPattern.Mirror)]
        [TestCase(IntroPattern.Diagonal)]
        [TestCase(IntroPattern.Stack)]
        [TestCase(IntroPattern.Slant)]
        public void Intro_ShowsEachStartersPreGameCondition(IntroPattern pattern)
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            game.ShowIntro(pattern, IntroMotion.FromCenter);
            game.SettleIntro();

            var rows = game.Hud.GetComponentsInChildren<RectTransform>().Where(r => r.name.StartsWith("IntroRow ")).ToList();
            Assert.That(rows.Count, Is.EqualTo(10));
            foreach (RectTransform row in rows)
            {
                int id = int.Parse(row.name.Substring("IntroRow ".Length));
                PlayerLine line = game.Result.Home.Lines.Concat(game.Result.Away.Lines).First(l => l.Player.Id == id);
                Assert.That(line.HasCondition, Is.True);
                Assert.That(Names(row), Does.Contain("CondIcon"));
                string shown = row.GetComponentsInChildren<Text>().First(t => t.name == "Cond").text;
                Assert.That(shown, Does.EndWith($"{Condition.Percent(line.ConditionBeforeBp)}%"), "the value before this game, not after");
            }
            Assert.That(Texts(game.Hud).Count(t => t.Contains("평균 컨디션 ") && t.EndsWith("%")), Is.EqualTo(2));
            bool card = pattern == IntroPattern.Stack || pattern == IntroPattern.Slant;
            Assert.That(Names(game.Hud).Count(n => n == "CondBox"), Is.EqualTo(card ? 10 : 0));
            Assert.That(Texts(game.Hud).Count(t => t == "종합"), Is.EqualTo(card ? 10 : 0));
        }

        // 경기 세부 정보: 출전 다음 칸에 경기 후 컨디션 + 깎인 만큼. 결장은 지금 값만, 팀 합계는 평균
        [Test]
        public void Details_HasACompactConditionColumn()
        {
            PlayerCareerSession p = NewCareer();
            GameResult r = p.PlayNextGame();
            Shell shell = Build(p);
            shell.ShowResult(r, 0);
            Click(shell.Canvas, "Details");

            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain("컨디션"));
            Assert.That(Names(shell.Canvas), Does.Contain("Total 컨디션 Icon"));
            Assert.That(texts.Any(t => t.Contains("%") && t.Contains("−")), Is.True, "players who played show the drop");
            var labels = shell.Canvas.GetComponentsInChildren<Text>().Where(t => t.name.StartsWith("Cell ") && t.name.EndsWith(" 컨디션")).ToList();
            Assert.That(labels.Count, Is.GreaterThan(0));
            Assert.That(labels.All(t => t.text.Contains("%")), Is.True);
        }

        private static int MySide(MyGameScreen game, PlayerCareerSession p) =>
            game.Result.Home.Team.Id == p.TeamId ? GameResult.HomeSide : GameResult.AwaySide;

        // 어두운 구장은 흰 이름, 밝은 구장은 검은 이름 (새 구장 이미지 기준으로 잰 값)
        [TestCase("NOP", true)]
        [TestCase("DET", true)]
        [TestCase("BKN", true)]
        [TestCase("MIA", false)]
        [TestCase("DEN", false)]
        public void NameColor_FollowsTheFloorBrightness(string abbr, bool white)
        {
            string league = LeagueArt.Current;
            try
            {
                LeagueArt.Current = LeaguePacks.Parody;   // 패러디 리그의 새 구장 (실제·가상 리그는 전용 구장이 따로 있다)
                Assert.That(CourtRenderer.NeedsWhiteNames(abbr), Is.EqualTo(white));
            }
            finally
            {
                LeagueArt.Current = league;
            }
        }

        [Test]
        public void SavePage_WarnsBeforeOverwritingAnotherPlayer_ButNotMyOwn()
        {
            SaveSlots.Save(1, NewCareer("다른선수", 2));
            PlayerCareerSession mine = NewCareer();
            SaveSlots.Save(2, mine);
            Shell shell = Build(mine);
            shell.Navigate(Page.Saves);
            var page = (SavePage)shell.PageOf(Page.Saves);

            page.Save(2);
            Assert.That(page.OverwriteWarning, Is.Null, "my own slot gets the plain confirm");

            page.Save(1);
            Assert.That(page.OverwriteWarning, Does.Contain("다른 선수의 세이브"));
            Assert.That(Names(shell.Canvas), Does.Contain("OverwriteAlert"));
            Assert.That(SaveSlots.Peek(1).PlayerName, Does.Contain("다른선수"), "nothing is overwritten on the first press");

            page.Save(1);
            Assert.That(page.OverwriteWarning, Is.Null);
            Assert.That(SaveSlots.Peek(1).PlayerName, Does.Not.Contain("다른선수"));
        }
    }
}
