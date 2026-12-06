using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Unity.Calendar;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Rankings;
using Basketball.Unity.Replay;
using Basketball.Unity.Results;
using Basketball.Unity.Saves;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 육성 모드: 선수 만들기 → 드래프트 공개 → 내 선수 홈 → 경기(벤치 ↔ 코트) → 경기 요약 → 세부 정보, 은퇴·저장
    public sealed partial class PlayerModeTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-player-tests-" + System.Guid.NewGuid().ToString("N"));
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

        private static PlayerCareerSession NewCareer(PlayerBuild build = PlayerBuild.Shooter, ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, build, 195), 7, seed, Games);

        // 신인은 팀에 따라 거의 못 뛰기도 한다: 내 선수가 뛰는 경기가 나오는 리그 시드를 찾고 그 경기를 돌려준다
        private static (PlayerCareerSession p, GameResult r) CareerWhereIPlay()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                PlayerCareerSession p = NewCareer(seed: seed);
                for (int i = 0; i < Games; i++)
                {
                    GameResult r = p.PlayNextGame();
                    if (r == null) break;
                    if (r.Home.Lines.Concat(r.Away.Lines).Any(l => l.Player.Id == p.MyId && l.Played)) return (p, r);
                }
            }
            Assert.Fail("my player never played in any league");
            return (null, null);
        }

        internal static Dictionary<Page, IPage> Pages() => new Dictionary<Page, IPage>
        {
            [Page.PlayerHome] = new PlayerHomePage(),
            [Page.Schedule] = new SchedulePage(),
            [Page.Standings] = new StandingsPage(),
            [Page.TeamRoster] = new TeamRosterPage(),
            [Page.CareerRecord] = new CareerRecordPage(false),
            [Page.Retirement] = new CareerRecordPage(true),
            [Page.Saves] = new SavePage(),
            [Page.Result] = new ResultPage(),
            [Page.Details] = new DetailsPage(),
            [Page.TrainingPick] = new TrainingPickPage(),
            [Page.WinterCamp] = new WinterCampPage(),
            [Page.ContractOffers] = new ContractOffersPage(),
            [Page.LeagueNews] = new LeagueNewsPage(),
            [Page.FreeAgencyDays] = new FreeAgencyDaysPage(),
            [Page.DraftResults] = new DraftResultsPage(),
            [Page.Retirees] = new RetireesPage(),
            [Page.MyHouse] = new MyHousePage(),
            [Page.MySkills] = new MySkillsPage(),
            [Page.HallOfFame] = new HallOfFamePage(),
            [Page.PlayerSearch] = new PlayerSearchPage(),
            [Page.LeagueRecords] = new LeagueRecordsPage(),
            [Page.ReplayBox] = new ReplayBoxPage(),
            [Page.TacticBook] = new TacticBookPage(),
            [Page.Help] = new HelpPage(),
            [Page.PlayStyle] = new PlayStylePage(),
            [Page.PlayerInfo] = new PlayerInfoPage(),
        };

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, Pages());

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        // 커리어 기록 (디자인 P27CareerMvp): 내 선수가 경기 요약의 경기 MVP면 이번 시즌 횟수가 오른다
        [Test]
        public void GameMvps_CountTheGamesWhereMyPlayerIsTheGameMvp()
        {
            PlayerCareerSession p = NewCareer();
            int expected = 0;
            for (int i = 0; i < 10; i++)
            {
                Basketball.Sim.Game.GameResult r = p.PlayNextGame();
                if (r == null) break;
                bool played = r.Home.Lines.Concat(r.Away.Lines).Any(l => l.Player.Id == p.MyId && l.Played);
                if (played && Basketball.Sim.Game.GameSummary.Build(r, p.MyId).Mvp.Player.Id == p.MyId) expected++;
            }
            Assert.That(p.Data.SeasonGameMvps, Is.EqualTo(expected));
            Assert.That(CareerRecordPage.Rows(p).Last().line.GameMvps, Is.EqualTo(expected), "the running season row shows it");
        }

        [Test]
        public void SameLeague_DifferentDraftSeeds_GiveDifferentPicksAndTeams()
        {
            var picks = new System.Collections.Generic.HashSet<string>();
            for (ulong draft = 1; draft <= 6; draft++)
            {
                PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                    new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, Games, draftSeed: draft * 7919);
                picks.Add($"{p.Data.PickNumber}/{p.Data.DraftTeamId}");
            }

            Assert.That(picks.Count, Is.GreaterThan(3), "the draft must not land on the same pick and team every career");
        }

        [Test]
        public void Title_PlayerModeTab_OpensTheCreateScreen()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.ShowTitle();
            Assert.That(bootstrap.Title.IsPlayerMode, Is.True, "the title offers player mode only (work item 76)");
            Assert.That(Texts(bootstrap.Title.Canvas), Does.Contain("선수 만들기"));

            Find(bootstrap.Title.Canvas, "StartPlayer").onClick.Invoke();

            Assert.That(bootstrap.Create, Is.Not.Null);
            Assert.That(bootstrap.Title, Is.Null);
            Assert.That(Texts(bootstrap.Create.Canvas), Does.Contain("나만의 선수 만들기"));
        }

        [Test]
        public void CreateScreen_EmptyName_AsksForAName_AndBlocksTheDraft()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, _ => { }, null);
            Assert.That(create.PlayerName, Is.Empty, "a new player starts without a name");
            Assert.That(Texts(create.Canvas), Does.Contain("이름 없음"));
            create.SetJersey("11");
            Find(create.Canvas, "Spread").onClick.Invoke();
            Assert.That(create.CanJoin, Is.False, "points are spent but the name is still empty");

            create.SetName("강도윤");
            Assert.That(create.CanJoin, Is.True);

            create.SetName("   ");

            Assert.That(create.PlayerName, Is.Empty);
            Assert.That(create.CanJoin, Is.False);
            Assert.That(Texts(create.Canvas), Does.Contain("이름을 입력해 주세요"));

            create.SetName("테스트");

            Assert.That(create.CanJoin, Is.True);
        }

        // 선수 만들기 도움말: 단계마다 버튼으로 열고 닫는다. 연 동안 입력한 값은 그대로다
        [Test]
        public void CreateScreen_HelpButton_OpensAndClosesTheGuide_KeepingTheForm()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            create.SetName("강도윤");
            Assert.That(Texts(create.Canvas), Does.Not.Contain("선수 만들기 도움말"));

            Find(create.Canvas, "HelpButton").onClick.Invoke();
            Assert.That(create.HelpOpen, Is.True);
            string[] texts = Texts(create.Canvas);
            Assert.That(texts, Does.Contain("선수 만들기 도움말"));
            foreach (string head in new[] { "진행 순서", "기본 정보", "능력치 분배", "종합과 성장", "시작 스킬", "드래프트" }) Assert.That(texts, Does.Contain(head));

            Find(create.Canvas, "HelpClose").onClick.Invoke();
            Assert.That(create.HelpOpen, Is.False);
            Assert.That(Texts(create.Canvas), Does.Not.Contain("선수 만들기 도움말"));
            Assert.That(create.PlayerName, Is.EqualTo("강도윤"));

            create.OpenSkillStep();
            Find(create.Canvas, "HelpButton").onClick.Invoke();
            Assert.That(Texts(create.Canvas), Does.Contain("선수 만들기 도움말"), "the skill step has the guide too");
        }

        [Test]
        public void CreateScreen_ManyStrengths_PushTheNoteBelowTheLastChipRow()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            RatingId[] ids = { RatingId.InsideD, RatingId.Block, RatingId.DefReb, RatingId.Strength, RatingId.IQ, RatingId.Inside, RatingId.Pass, RatingId.Jump, RatingId.Stamina };
            for (int i = 0; i < ids.Length; i++) create.SetPoints(ids[i], i < 5 ? 20 : 10);   // 보내 준 화면과 같은 9개

            RectTransform chips = create.Canvas.GetComponentsInChildren<RectTransform>().First(r => r.name == "Chips");
            float chipsTop = -chips.anchoredPosition.y;
            float lastRowBottom = chips.Cast<RectTransform>().Max(c => -c.anchoredPosition.y + c.sizeDelta.y);
            RectTransform note = create.Canvas.GetComponentsInChildren<Text>().First(t => t.name == "Note").rectTransform;

            Assert.That(chips.childCount, Is.GreaterThanOrEqualTo(9));
            Assert.That(lastRowBottom, Is.GreaterThan(90f), "the strengths take three rows");
            Assert.That(-note.anchoredPosition.y, Is.GreaterThanOrEqualTo(chipsTop + lastRowBottom), "the note starts below the chips");
        }

        [Test]
        public void CreateScreen_PreviewMatchesTheDraftedPlayer_AndRevealsPickAndTeam()
        {
            PlayerCareerSession started = null;
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, s => started = s, null);
            create.SetName("테스트");
            create.PickPosition(Position.PG);
            create.SetJersey("11");
            Find(create.Canvas, "Spread").onClick.Invoke();
            Player preview = create.Preview();

            Find(create.Canvas, "JoinDraft").onClick.Invoke();
            Assert.That(create.Revealed, Is.False, "the skills come first");
            create.ToggleSkill(SkillId.InsideFinisher);
            create.ToggleSkill(SkillId.MidRangeMaster);
            create.ToggleSkill(SkillId.PostMove);
            Find(create.Canvas, "EnterDraft").onClick.Invoke();

            Assert.That(create.Revealed, Is.True);
            PlayerCareerSession s = create.Session;
            Assert.That(s.Me.Ovr, Is.EqualTo(preview.Ovr), "the preview shows the same player the draft creates");
            Assert.That(s.Me.Primary, Is.EqualTo(Position.PG));
            Assert.That(s.Data.PickNumber, Is.GreaterThanOrEqualTo(1));
            Assert.That(Texts(create.Canvas), Does.Contain($"{s.Data.PickNumber}순위 · {s.Team.Identity.KoreanName}"));
            if (create.NeedsNewJersey)
            {
                create.PickNewJersey(s.SuggestedNumbers()[0]);
                create.ConfirmNewJersey();
            }
            else Assert.That(s.Jersey, Is.EqualTo(11));
            Assert.That(s.JerseyTaken, Is.False);

            Find(create.Canvas, "ToHome").onClick.Invoke();
            Assert.That(started, Is.SameAs(s));
        }

        [Test]
        public void CreateScreen_PointSliders_StayInsideTheCapAndThePool_AndTheDraftWaitsForThem()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            create.SetName("테스트");
            Button join = Find(create.Canvas, "JoinDraft");
            Assert.That(join.interactable, Is.False, "points are left");
            Assert.That(Texts(create.Canvas), Does.Contain($"포인트 {PlayerCareer.StartPoints} 남음"));

            Assert.That(create.SetPoints(RatingId.Three, 40), Is.EqualTo(PlayerCareer.MaxPointsPerRating), "one rating takes at most the limit");
            foreach (RatingId id in new[] { RatingId.MidRange, RatingId.PerimeterD, RatingId.Dribble, RatingId.Pass, RatingId.Speed, RatingId.Inside }) create.SetPoints(id, PlayerCareer.MaxPointsPerRating);
            Assert.That(create.SetPoints(RatingId.Steal, 10), Is.EqualTo(10));
            Assert.That(create.SetPoints(RatingId.IQ, 5), Is.Zero, "the pool is empty");
            Assert.That(create.PointsLeft, Is.Zero);
            Assert.That(join.interactable, Is.True);

            create.Canvas.GetComponentsInChildren<Slider>().First(sl => sl.name == "Points Three").value = 5;   // 슬라이더를 끌면 포인트가 바뀐다
            Assert.That(create.Points[(int)RatingId.Three], Is.EqualTo(5));
            Assert.That(join.interactable, Is.False);

            create.SetPoints(RatingId.Three, PlayerCareer.MaxPointsPerRating);
            create.SetJersey("");
            Assert.That(join.interactable, Is.False, "a jersey number is needed");
            create.SetJersey("23");
            Assert.That(join.interactable, Is.True);
            Assert.That(create.Preview().DisplayOvr, Is.InRange(61, 77), "spending every point on the main ratings starts in the 60s or low 70s");
            Assert.That(create.JoinDraft(), Is.Not.Null);
        }

        [Test]
        public void TakenJersey_AsksForAFreeNumber_AndTheTeammateKeepsHis()
        {
            PlayerCareerSession first = NewCareer();
            int taken = first.TakenNumbers().OrderBy(n => n).First();
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), taken, 1, Games);
            Assert.That(p.JerseyTaken, Is.True);
            Shell shell = Build(p);
            Assert.That(Named(shell.Canvas, "JerseyDialog"), Is.Not.Null, "home asks for a new number");
            Assert.That(Find(shell.Canvas, $"Number {taken}").interactable, Is.False, "the teammate number cannot be picked");

            int free = p.SuggestedNumbers()[0];
            Find(shell.Canvas, $"Suggest {free}").onClick.Invoke();
            Find(shell.Canvas, "ConfirmJersey").onClick.Invoke();

            Assert.That(p.Jersey, Is.EqualTo(free));
            Assert.That(p.JerseyTaken, Is.False);
            Assert.That(Named(shell.Canvas, "JerseyDialog"), Is.Null);
            Dictionary<int, int> numbers = JerseyNumbers.Assign(p.Team.Roster);
            Assert.That(numbers[p.MyId], Is.EqualTo(free));
            Assert.That(numbers.Values.Count(n => n == taken), Is.EqualTo(1), "the teammate still wears the number");
        }

        [Test]
        public void WinterCamp_StopsTheSeasonAtTheBreak_AndTrainsAWeekAtOnce()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            for (int i = 0; i < 40 && !p.AtWinterCamp; i++)
            {
                MyGameScreen game = shell.PlayerPlayNextGame();
                if (game == null) continue;
                game.SkipToEnd();
                Find(shell.Canvas, "Home").onClick.Invoke();
            }
            Assert.That(p.AtWinterCamp, Is.True);
            Assert.That(shell.Current, Is.EqualTo(Page.WinterCamp), "next game stops at the break and opens the camp");
            Assert.That(Texts(shell.Canvas), Does.Contain("겨울 훈련 캠프"));

            int before = p.Me.Ratings.ToArray().Sum();
            Find(shell.Canvas, "StartCamp").onClick.Invoke();

            Assert.That(p.AtWinterCamp, Is.False);
            Assert.That(p.Season.Day, Is.EqualTo(p.Season.WinterBreakEnd));
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(p.Me.Ratings.ToArray().Sum(), Is.GreaterThan(before), "a week of camp raises ratings");
        }

        [Test]
        public void TrainingPage_OpensFromHome_FillsSlotsFromLines_AndKeepsTheOldDrillsUntilConfirmed()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            IReadOnlyList<TrainingDrill> start = p.Drills.ToList();
            Assert.That(start, Is.EqualTo(TrainingDrills.Dedupe(TrainingDrills.DefaultFor(PlayerBuild.Shooter, p.Me.Primary))), "a shooter starts with shooting drills");
            Assert.That(Texts(shell.Canvas), Does.Contain("내 훈련 3칸"));

            Find(shell.Canvas, "ChangeDrill").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.TrainingPick));
            var page = (TrainingPickPage)shell.PageOf(Page.TrainingPick);
            Assert.That(page.Slots, Is.EqualTo(start), "opens with the current three slots");
            Assert.That(page.ActiveSlot, Is.EqualTo(0));
            Assert.That(Texts(shell.Canvas), Does.Contain("능력치 경험치"));
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Line ")), Is.EqualTo(8));

            Find(shell.Canvas, "Line InteriorDefense").onClick.Invoke();
            Assert.That(page.Line, Is.EqualTo(TrainingLine.InteriorDefense));
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Drill ")), Is.EqualTo(TrainingDrills.Of(TrainingLine.InteriorDefense).Count));
            Find(shell.Canvas, "Drill RimProtection").onClick.Invoke();
            Assert.That(page.Slots[0], Is.EqualTo(TrainingDrill.RimProtection));
            Assert.That(page.ActiveSlot, Is.EqualTo(0), "stays on the picked slot");
            Assert.That(Texts(shell.Canvas), Does.Contain("림 보호"));
            Assert.That(p.Drills, Is.EqualTo(start), "placing a drill alone does not change training");

            Find(shell.Canvas, "CancelDrill").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(p.Drills, Is.EqualTo(start));
        }

        [Test]
        public void Height_IsPickedFreely_WhateverThePosition()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            create.SetName("테스트");
            create.PickPosition(Position.PG);
            create.SetHeight(220);
            create.PickPosition(Position.C);
            create.PickPosition(Position.PG);
            Assert.That(create.HeightCm, Is.EqualTo(220), "changing position keeps the height");
            Assert.That(create.Spec().HeightCm, Is.EqualTo(220));
            int[] ratings = Enumerable.Range(0, RatingIds.Count).Select(i => PlayerCareer.Preview(create.Spec(), 1).Ratings[(RatingId)i]).ToArray();
            create.SetHeight(180);
            Assert.That(create.HeightCm, Is.EqualTo(180));
            Assert.That(Enumerable.Range(0, RatingIds.Count).Select(i => PlayerCareer.Preview(create.Spec(), 1).Ratings[(RatingId)i]).ToArray(), Is.EqualTo(ratings), "height does not change ratings");
            create.SetHeight(150);
            Assert.That(create.HeightCm, Is.EqualTo(PlayerCareer.MinHeightCm));
            Assert.That(PlayerLabels.HeightEffect(180, Position.C), Does.Not.Match(@"\d"), "effects are words, not numbers");
            Assert.That(PlayerLabels.HeightEffect(220, Position.PG), Does.Contain("강함"));
            Assert.That(PlayerLabels.HeightEffect(180, Position.PG), Does.Contain("공 다루기"));
            UnityEngine.Object.DestroyImmediate(create.Canvas.gameObject);
        }

        [Test]
        public void KeptGames_SurviveTheSidecar_AndReplayTheSameGame()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            KeptGames.Keep(p, r);
            Assert.That(KeptGames.IsKept(p, r), Is.True);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kept_game_test.json");
            Basketball.Unity.Data.UnitySaveFile.WriteJson(path, p.Data);
            TestContext.WriteLine($"sidecar with one kept game: {new System.IO.FileInfo(path).Length / 1024} KB");
            PlayerSaveData back = Basketball.Unity.Data.UnitySaveFile.ReadJson<PlayerSaveData>(path);
            System.IO.File.Delete(path);

            KeptGame g = back.KeptGames.Single();
            Assert.That(g.Id, Is.EqualTo(KeptGames.IdOf(r)));
            Assert.That(KeptGames.Open(g).Hash, Is.EqualTo(r.Hash));
            KeptGames.Forget(p, g.Id);
            Assert.That(KeptGames.IsKept(p, r), Is.False);
        }

        [Test]
        public void ReplayBox_HoldsFive_AndAFullBoxAsksWhichToDrop()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            Shell shell = Build(p);
            shell.ShowResult(r, 0);
            Find(shell.Canvas, "KeepGame").onClick.Invoke();
            Assert.That(KeptGames.IsKept(p, r), Is.True, "the first press keeps it");
            Find(shell.Canvas, "KeepGame").onClick.Invoke();
            Assert.That(KeptGames.IsKept(p, r), Is.False, "the second press takes it out");

            for (int i = 0; i < KeptGames.Max; i++) p.Data.KeptGames.Add(new KeptGame { Id = $"x{i}", Match = "A vs B" });
            shell.Rebuild();
            Find(shell.Canvas, "KeepGame").onClick.Invoke();
            Assert.That(KeptGames.IsKept(p, r), Is.False);
            Find(shell.Canvas, "Replace 2").onClick.Invoke();
            Assert.That(p.Data.KeptGames.Any(g => g.Id == "x2"), Is.False);
            Assert.That(KeptGames.IsKept(p, r), Is.True, "dropping one makes room");

            shell.Navigate(Page.ReplayBox);
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Forget ")), Is.EqualTo(KeptGames.Max));
        }

        [Test]
        public void Rewatch_FromTheBox_ReturnsToTheBox_AndChangesNothing()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            KeptGames.Keep(p, r);
            int day = p.Season.Day;
            Shell shell = Build(p);
            shell.Navigate(Page.ReplayBox);
            MyGameScreen screen = shell.PlayerRewatch(KeptGames.Open(p.Data.KeptGames[0]), Page.ReplayBox);
            Assert.That(screen.StarterReason, Is.Null);
            Assert.That(screen.IntroShown, Is.False, "no starting line-ups when rewatching");
            screen.SkipToEnd();
            Assert.That(shell.Current, Is.EqualTo(Page.ReplayBox));
            Assert.That(p.Season.Day, Is.EqualTo(day));
        }

        [Test]
        public void Menu_HasSevenRows_AndAGroupOpensWhereYouAre()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.PlayerHome);
            Button[] Buttons() => shell.Canvas.GetComponentsInChildren<Button>();
            Assert.That(Buttons().Any(b => b.name == "Menu 내 집"), Is.True, "my player's group is open");
            Assert.That(Buttons().Any(b => b.name == "Menu 명경기 보관함"), Is.False, "the career group is closed");
            Assert.That(Buttons().Any(b => b.name.StartsWith("Theme ")), Is.False, "themes moved to settings");

            Find(shell.Canvas, "Group 커리어").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.CareerRecord));
            Assert.That(Buttons().Any(b => b.name == "Menu 명경기 보관함"), Is.True);
            Assert.That(Buttons().Any(b => b.name == "Menu 내 집"), Is.False);

            shell.OpenOptions();   // 작업 89: 테마는 옵션 창 화면 탭
            Assert.That(Buttons().Count(b => b.name.StartsWith("Theme ")), Is.EqualTo(ThemeCatalog.All.Count));
        }

        [Test]
        public void DrillName_GetsAPlus_OnlyWhenItsGearIsPlaced()
        {
            PlayerCareerSession p = NewCareer();
            DrillInfo d = TrainingDrills.Get(p.Drills[0]);
            Assert.That(p.DrillLabel(d), Is.EqualTo(d.Name));
            p.Season.SetMyGear(new[] { d.Id });
            Assert.That(p.DrillLabel(d), Is.EqualTo(d.Name + "+"));
        }

        [Test]
        public void Leaders_ShowTheRealTopTen_ThenMyOwnRow()
        {
            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 8; i++) p.SimulateDay();
            Assume.That(p.Season.RegularSeasonStats.Find(p.MyId)?.Games ?? 0, Is.GreaterThan(0));
            Shell shell = Build(p);
            shell.Navigate(Page.Standings);
            ((Basketball.Unity.Rankings.StandingsPage)shell.PageOf(Page.Standings)).SelectTab(Basketball.Unity.Rankings.StandingsTab.Leaders);

            Text[] texts = shell.Canvas.GetComponentsInChildren<Text>();
            Assert.That(texts.Where(t => t.name == "Rank0").Select(t => t.text).Distinct().Single(), Is.EqualTo("1"));
            Assert.That(texts.Where(t => t.name == "Rank9").Select(t => t.text).Distinct().Single(), Is.EqualTo("10"), "my row does not push anyone out");
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("Mine")), Is.EqualTo(6), "my row is on every card");
        }

        [Test]
        public void InjuredPlayer_CanSkipUntilHealed()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Any(b => b.name == "SkipInjury"), Is.False);
            // 부상은 드물어 짧은 시즌에 나오지 않을 수 있다: 부상 장부에 직접 넣는다
            const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object tracker = typeof(Season).GetField("_injuries", Hidden).GetValue(p.Season);
            var gamesOut = (System.Collections.Generic.Dictionary<int, int>)tracker.GetType().GetField("_gamesOut", Hidden).GetValue(tracker);
            gamesOut[p.MyId] = 2;
            shell.Rebuild();
            Find(shell.Canvas, "SkipInjury").onClick.Invoke();
            Assert.That(p.Season.InjuryGamesRemaining(p.MyId) == 0 || p.IsFinished || p.AtWinterCamp || p.Season.Phase == SeasonPhase.Playoffs, Is.True);
        }

        [Test]
        public void Highs_AreCountedAfterAFewGames_AndResetEachSeason()
        {
            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 40 && p.Data.HighGames < 8 && !p.IsFinished; i++)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.PlayNextGame();
            }
            Assume.That(p.Data.HighGames, Is.GreaterThan(0));
            Assert.That(p.Data.CareerHighs.Length, Is.EqualTo(6));
            Assert.That(p.Data.CareerHighs, Is.EqualTo(p.Data.SeasonHighs), "the first season sets both");
            Assert.That(p.Data.SeasonGames, Is.EqualTo(p.Data.HighGames));
            Assert.That(p.Data.CareerBestGame, Is.EqualTo(p.Data.SeasonBestGame), "the first season sets the best game too");
        }

        [Test]
        public void MySkills_FirstThreeAreFree_ThenEachCostsMore_AndSurviveASave()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            Find(shell.Canvas, "Menu 내 스킬").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.MySkills));
            Assert.That(p.FreeSkillPicks, Is.EqualTo(3));

            ((MySkillsPage)shell.PageOf(Page.MySkills)).PickLine(TrainingLine.ThreePoint);
            Find(shell.Canvas, "SkillBuy FireThree").onClick.Invoke();
            Assert.That(p.MySkills, Is.EqualTo(new[] { SkillId.FireThree }));
            Assert.That(p.Data.Money, Is.EqualTo(MyHouse.RookieSigningBonus), "the first three slots are free");
            Assert.That(p.BuySkill(SkillId.FireThree), Is.False, "already owned");
            p.BuySkill(SkillId.HotHand);
            p.BuySkill(SkillId.CornerSniper);
            Assert.That(p.NextSkillPrice, Is.EqualTo(5_000_000));
            Assert.That(p.BuySkill(SkillId.DeepThree), Is.False, "no money");

            p.Data.Money = 15_000_000;
            Assert.That(p.BuySkill(SkillId.DeepThree), Is.True);
            Assert.That(p.NextSkillPrice, Is.EqualTo(10_000_000));
            Assert.That(p.BuySkill(SkillId.CatchAndShoot), Is.True);
            Assert.That(p.Data.Money, Is.EqualTo(0));

            SaveSlots.Save(1, p);
            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);
            Assert.That(loaded.MySkills, Is.EqualTo(p.MySkills));
        }

        // 8칸이 다 차면: 왼쪽에서 뺄 스킬, 오른쪽에서 넣을 스킬을 고르고 가장 비싼 칸 값($60M)으로 바꾼다. 같은 자리에 들어가고 세이브에 남는다
        [Test]
        public void MySkills_WhenFull_SwapOneForAnother_AtTheTopSlotPrice()
        {
            PlayerCareerSession p = NewCareer();
            p.Data.Money = 1_000_000_000;
            foreach (SkillId id in new[] { SkillId.FireThree, SkillId.HotHand, SkillId.CornerSniper, SkillId.DeepThree, SkillId.CatchAndShoot, SkillId.IronBody, SkillId.AlleyOopFinisher, SkillId.Floater })
                Assert.That(p.BuySkill(id), Is.True, $"{id}");
            Assert.That(p.SkillsFull, Is.True);
            Assert.That(PlayerCareerSession.SkillSwapPrice, Is.EqualTo(60_000_000));

            Shell shell = Build(p);
            shell.Navigate(Page.MySkills);
            var page = (MySkillsPage)shell.PageOf(Page.MySkills);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "SwapBar"), "the swap bar shows once all eight slots are full");
            Assert.That(Find(shell.Canvas, "SwapConfirm").interactable, Is.False, "nothing picked yet");

            int slot = p.MySkills.ToList().IndexOf(SkillId.HotHand);
            page.PickLine(TrainingLine.ThreePoint);
            Find(shell.Canvas, $"SwapPickOut {SkillId.HotHand}").onClick.Invoke();
            Find(shell.Canvas, $"SwapPickIn {SkillId.FreeThrowMaster}").onClick.Invoke();
            long before = p.Data.Money;
            Find(shell.Canvas, "SwapConfirm").onClick.Invoke();

            Assert.That(p.MySkills[slot], Is.EqualTo(SkillId.FreeThrowMaster), "the new skill takes the removed skill's slot");
            Assert.That(p.MySkills, Has.No.Member(SkillId.HotHand));
            Assert.That(p.MySkills.Count, Is.EqualTo(8));
            Assert.That(p.Data.Money, Is.EqualTo(before - 60_000_000));
            Assert.That(p.SwapSkill(SkillId.FireThree, SkillId.CornerSniper), Is.False, "can't add a skill I already have");

            p.Data.Money = 59_999_999;
            Assert.That(p.SwapSkill(SkillId.FireThree, SkillId.HotHand), Is.False, "not enough money");

            SaveSlots.Save(1, p);
            Assert.That(SaveSlots.LoadPlayer(1).MySkills, Is.EqualTo(p.MySkills));
        }

        [Test]
        public void CreateScreen_NeedsThreeSkillsBeforeTheDraft()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            create.SetName("테스트");
            create.SpreadPoints();
            create.OpenSkillStep();
            Assert.That(Find(create.Canvas, "EnterDraft").interactable, Is.False);
            create.PickSkillLine(TrainingLine.ThreePoint);
            Find(create.Canvas, "Skill FireThree").onClick.Invoke();
            create.ToggleSkill(SkillId.HotHand);
            create.ToggleSkill(SkillId.CatchAndShoot);
            create.ToggleSkill(SkillId.DeepThree);
            Assert.That(create.StartSkills.Count, Is.EqualTo(3), "a fourth one is ignored");
            Find(create.Canvas, "EnterDraft").onClick.Invoke();
            Assert.That(create.Session, Is.Not.Null);
            Assert.That(create.Session.MySkills, Is.EqualTo(new[] { SkillId.FireThree, SkillId.HotHand, SkillId.CatchAndShoot }));
            Assert.That(create.Session.League.Teams.SelectMany(t => t.Roster).Where(x => x.Id != create.Session.MyId).All(x => x.Skills.Count >= 1), Is.True, "every league player has a skill");
        }

        [Test]
        public void HallOfFame_ShowsRetiredStars_AndTheRebornAlertAppearsOnce()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            Find(shell.Canvas, "Group 커리어").onClick.Invoke();
            Find(shell.Canvas, "Menu 명예의 전당").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.HallOfFame));
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Empty"), Is.True);

            Player rookie = p.League.Teams[0].Roster[0];
            p.League.HallOfFame.Add(new Basketball.Sim.Offseasons.HallEntry { PlayerId = 9999, FirstName = rookie.FirstName, LastName = rookie.LastName, PeakOvr = 95, Mvps = 2, Seasons = 15, RetiredSeason = 1, LastTeam = "시카고", Reborn = true });
            shell.Rebuild();
            Assert.That(Texts(shell.Canvas), Does.Contain(HallOfFamePage.RebornTag));

            p.Data.RebornPlayerId = rookie.Id;
            shell.Navigate(Page.PlayerHome);
            Assert.That(Texts(shell.Canvas), Does.Contain("전설이 신인으로 돌아왔습니다"));
            Find(shell.Canvas, "RebirthConfirm").onClick.Invoke();
            Assert.That(p.PendingRebirth, Is.Null);
            Assert.That(Texts(shell.Canvas), Does.Not.Contain("전설이 신인으로 돌아왔습니다"));
        }

        [Test]
        public void SeasonCard_SplitsEachRowEvenly_AndKeepsPercentsOnOneLine()
        {
            Shell shell = Build(NewCareer());
            RectTransform Cell(string name) => shell.Canvas.GetComponentsInChildren<RectTransform>().First(r => r.name == name);

            Assert.That(Cell("Avg 야투").rect.width, Is.EqualTo(Cell("Avg 득점").rect.width), "season averages are five even columns (확정 시안 D01-03)");
            Assert.That(Cell("Avg 블록").rect.width, Is.EqualTo(Cell("Avg 야투").rect.width));
            Text value = Cell("Avg 자유투").GetComponentsInChildren<Text>().First(t => t.name == "Value");
            Assert.That(value.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Overflow));
        }

        [Test]
        public void MyHouse_NeedsAHouseForGear_AndPlacedGearCarriesIntoTheNextSeason()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            Find(shell.Canvas, "Menu 내 집").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.MyHouse));
            Assert.That(p.CanBuyNextHouse, Is.True, "the signing bonus buys the first room");

            p.Data.Money = MyHouse.Tiers[0].Price + 2 * MyHouse.GearPrice;
            shell.Rebuild();
            Assert.That(p.BuyGear(TrainingDrill.ThreeShot), Is.False, "no room without a house");
            Assert.That(p.Data.Money, Is.EqualTo(MyHouse.Tiers[0].Price + 2 * MyHouse.GearPrice), "no money is spent");

            Find(shell.Canvas, "UpgradeHouse").onClick.Invoke();
            Assert.That(p.HouseSlots, Is.EqualTo(3));
            Assert.That(p.BuyGear(TrainingDrill.ThreeShot), Is.True);
            Assert.That(p.IsGearPlaced(TrainingDrill.ThreeShot), Is.True);
            Assert.That(p.BuyGear(TrainingDrill.ThreeShot), Is.False, "already owned");
            Assert.That(p.Data.Money, Is.EqualTo(MyHouse.GearPrice));

            // 지금 훈련 3칸의 도구는 위 카드에서 바로 사고 놓는다. 한 번 놓은 도구는 치울 수 없다
            shell.Rebuild();
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("TrainGear ")), Is.EqualTo(3));
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("GearRemove ")), Is.False, "placed gear stays");

            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.PlayNextGame();
            }
            Assume.That(p.FinishSeason(), Is.False, "a 19-year-old does not retire");
            Assert.That(p.Season.MyGear, Is.EqualTo(new[] { TrainingDrill.ThreeShot }));
            Assert.That(p.HouseLevel, Is.EqualTo(1));
        }

        [Test]
        public void FullHouse_CannotBuyGear_ButGearBoughtBeforeCanStillBePlacedLater()
        {
            PlayerCareerSession p = NewCareer();
            p.Data.Money = MyHouse.Tiers[0].Price + 4 * MyHouse.GearPrice;
            p.BuyNextHouse();
            TrainingDrill[] drills = System.Enum.GetValues(typeof(TrainingDrill)).Cast<TrainingDrill>().ToArray();
            for (int i = 0; i < p.HouseSlots; i++) Assert.That(p.BuyGear(drills[i]), Is.True);
            TrainingDrill extra = drills[p.HouseSlots];
            long money = p.Data.Money;

            Assert.That(p.BuyGear(extra), Is.False);
            Assert.That(p.Data.Money, Is.EqualTo(money), "no money is spent");
            Assert.That(p.OwnsGear(extra), Is.False);

            Shell shell = Build(p);
            Find(shell.Canvas, "Menu 내 집").onClick.Invoke();
            ((MyHousePage)shell.PageOf(Page.MyHouse)).PickLine(TrainingDrills.Get(extra).Line);
            Button buy = Find(shell.Canvas, $"GearAct {extra}");
            Assert.That(buy.interactable, Is.False);
            Assert.That(buy.GetComponentInChildren<Text>().text, Is.EqualTo("칸이 없음"));

            // 옛 세이브: 예전에 사 두고 못 놓은 도구는 큰 집으로 이사하면 놓을 수 있다
            p.Data.OwnedGear.Add(extra);
            p.Data.Money = MyHouse.Tiers[1].Price;
            Assert.That(p.BuyNextHouse(), Is.True);
            Assert.That(p.PlaceGear(extra), Is.True);
        }

        [Test]
        public void TrainingPage_MarksGearedDrills_AndKeepsADrillToOneSlot()
        {
            PlayerCareerSession p = NewCareer();
            p.Data.Money = MyHouse.Tiers[0].Price + MyHouse.GearPrice;
            p.BuyNextHouse();
            p.BuyGear(TrainingDrill.RimProtection);
            Shell shell = Build(p);
            Find(shell.Canvas, "ChangeDrill").onClick.Invoke();
            var page = (TrainingPickPage)shell.PageOf(Page.TrainingPick);

            Find(shell.Canvas, "Line InteriorDefense").onClick.Invoke();
            Find(shell.Canvas, "Drill RimProtection").onClick.Invoke();
            Assert.That(Texts(shell.Canvas), Does.Contain("+25%"));
            Assert.That(Texts(shell.Canvas), Does.Contain("이미 넣음"));

            Find(shell.Canvas, "Slot 1").onClick.Invoke();
            Find(shell.Canvas, "Line InteriorDefense").onClick.Invoke();
            TrainingDrill before = page.Slots[1];
            Find(shell.Canvas, "Drill RimProtection").onClick.Invoke();
            Assert.That(page.Slots[1], Is.EqualTo(before), "the same drill cannot go in two slots");
        }

        [Test]
        public void TrainingPage_Confirm_ChangesTheDrills_AndPersistsAcrossGamesAndSaves()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            Find(shell.Canvas, "ChangeDrill").onClick.Invoke();
            Find(shell.Canvas, "Line PerimeterDefense").onClick.Invoke();
            Find(shell.Canvas, "Drill StealDrill").onClick.Invoke();
            Find(shell.Canvas, "Slot 1").onClick.Invoke();
            Find(shell.Canvas, "Line PerimeterDefense").onClick.Invoke();
            Find(shell.Canvas, "Drill PerimeterDrill").onClick.Invoke();
            Find(shell.Canvas, "Slot 2").onClick.Invoke();
            Find(shell.Canvas, "Line PerimeterDefense").onClick.Invoke();
            Find(shell.Canvas, "Drill OnBallDefense").onClick.Invoke();
            Find(shell.Canvas, "ConfirmDrill").onClick.Invoke();

            var expected = new[] { TrainingDrill.StealDrill, TrainingDrill.PerimeterDrill, TrainingDrill.OnBallDefense };
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(p.Drills, Is.EqualTo(expected));
            Assert.That(p.Season.MyDrills, Is.EqualTo(expected));
            Assert.That(Texts(shell.Canvas), Does.Contain("1  스틸 특훈").And.Contain("2  외곽 수비 특훈").And.Contain("3  온볼 수비"), "home lists the three slots");
            for (int i = 0; i < 3; i++) p.PlayNextGame();
            Assert.That(p.Drills, Is.EqualTo(expected));

            SaveSlots.Save(1, p);
            Assert.That(SaveSlots.IsPlayerSave(1), Is.True);
            Assert.That(SaveSlots.Peek(1).IsPlayerMode, Is.True);
            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);
            Assert.That(loaded.Drills, Is.EqualTo(expected));
            Assert.That(loaded.MyId, Is.EqualTo(p.MyId));
            Assert.That(loaded.Jersey, Is.EqualTo(7));
            Assert.That(loaded.Me.Ovr, Is.EqualTo(p.Me.Ovr));
            Assert.That(loaded.Season.MyGrowthCarry, Is.EqualTo(p.Season.MyGrowthCarry));
            Assert.That(loaded.Season.Day, Is.EqualTo(p.Season.Day));
        }

        [Test]
        public void TrainingDrill_CarriesIntoTheNextSeason()
        {
            PlayerCareerSession p = NewCareer();
            var mental = new[] { TrainingDrill.MentalToughness, TrainingDrill.ClutchDrill, TrainingDrill.GameManagement };
            p.SetDrills(mental);
            while (!p.IsFinished) p.SimulateDay();
            Assume.That(p.FinishSeason(), Is.False, "a 19-year-old does not retire");
            Assert.That(p.Drills, Is.EqualTo(mental));
        }

        [Test]
        public void BenchCourtDecision_FollowsMyPlayerOnTheCourt()
        {
            var (p, r) = CareerWhereIPlay();
            ReplayTimeline tl = ReplayTimeline.Build(r);
            int enter = MyGameFlow.FirstEntryDs(tl, p.MyId);
            Assert.That(enter, Is.GreaterThanOrEqualTo(0));

            Assert.That(MyGameFlow.Decide(tl, enter, p.MyId, false), Is.EqualTo(MyGameView.Court));
            int benchAt = tl.Frames.Select(f => f.TimeDs).FirstOrDefault(t => !MyGameFlow.IsOnCourt(tl, t, p.MyId));
            if (!MyGameFlow.IsOnCourt(tl, benchAt, p.MyId))
            {
                Assert.That(MyGameFlow.Decide(tl, benchAt, p.MyId, false), Is.EqualTo(MyGameView.Bench));
                Assert.That(MyGameFlow.Decide(tl, benchAt, p.MyId, true), Is.EqualTo(MyGameView.Court), "watching from the bench shows the court");
            }
            Assert.That(MyGameFlow.Decide(tl, enter, -1, false), Is.EqualTo(MyGameView.Bench), "a player not in the game never opens the court");
        }

        [Test]
        public void HouseMoney_RoundsDown_AndShowsWhatIsMissing()
        {
            Assert.That(Labels.MoneyDown(4_960_000), Is.EqualTo("$4.9M"), "not shown as $5.0M when a $5.0M house cannot be bought");
            Assert.That(Labels.MoneyDown(5_000_000), Is.EqualTo("$5.0M"));
            Assert.That(Labels.MoneyShort(40_000), Is.EqualTo("$0.04M"));
            Assert.That(Labels.MoneyShort(1), Is.EqualTo("$0.01M"));
        }

        [Test]
        public void GameStarts_WithBothStartingFives_AndWaitsUntilDismissed()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            Assert.That(game.IntroShown, Is.True);
            Assert.That(game.TimeDs, Is.EqualTo(0f));

            Button[] buttons = game.Hud.GetComponentsInChildren<Button>();
            Button start = buttons.First(b => b.name == "IntroStart");
            Text[] labels = game.Hud.GetComponentsInChildren<Text>();
            foreach (int id in game.Result.Home.Lines.Concat(game.Result.Away.Lines).Where(l => l.Started).Select(l => l.Player.Id))
            {
                Assert.That(labels.Any(l => l.transform.parent.name == $"IntroRow {id}" && l.name == "Ovr"), Is.True, $"starter {id} is listed with an overall");
            }

            // 소개의 전적에는 오늘 경기가 들어가지 않는다 (승패가 미리 드러나지 않게). 그날을 아직 반영하기 전이면 순위가 곧 오늘 전 전적
            int played = p.Season.Standings.Of(p.TeamId).Games;
            int side = game.Result.Home.Team.Id == p.TeamId ? 0 : 1;
            string[] parts = game.IntroRecord(side).Split('승', '패');
            Assert.That(int.Parse(parts[0].Trim()) + int.Parse(parts[1].Trim()), Is.EqualTo(game.DayPending ? played : played - 1));

            start.onClick.Invoke();
            Assert.That(game.IntroShown, Is.False);
            game.SkipToEnd();
        }

        // 느린 PC에서 재생이 느려지던 문제: 코트 화면은 글자판 전체를 경기 시간 1초마다 다시 만들었다.
        // 이제 기록이 바뀔 때와 10초마다만 다시 만들고, 시계는 매 프레임 글자만 바꾼다
        [Test]
        public void GameScreen_RedrawsTheBoardRarely_ButKeepsTheClockLive()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            game.DismissIntro();
            game.SetSpeed(1f);
            game.WatchFromBench();
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Court));

            var boards = new HashSet<int>();
            for (int i = 0; i < 60 * 30; i++)
            {
                game.Advance(1f / 60f);
                Transform content = game.Hud.transform.Find("Content");
                if (content != null) boards.Add(content.gameObject.GetInstanceID());
            }
            Assert.That(boards.Count, Is.LessThanOrEqualTo(2), $"30 seconds of play rebuilt the board {boards.Count} times (was about 37)");

            Text[] texts = game.Hud.GetComponentsInChildren<Text>();
            Text clock = texts.First(t => t.name == "Clock");
            Assert.That(clock.text, Does.EndWith(ReplayHud.Clock(ReplayHud.ClockDs(game.View))), "the clock follows the play between redraws");
            ReplayFrame f = game.View.Frame;
            (int home, int away) pending = game.View.PendingPoints();
            bool home = game.Result.Home.Team.Id == p.TeamId;
            int mine = home ? f.HomeScore - pending.home : f.AwayScore - pending.away;
            Assert.That(texts.First(t => t.name == "MyScore").text, Is.EqualTo(mine.ToString()), "the score changes in place");
            Assert.That(texts.First(t => t.name == "Minutes").text, Is.Not.Empty, "my line is filled in");
            Assert.That(texts.Count(t => t.name == "Row" && t.transform.parent.name == "Rows"), Is.GreaterThan(0), "the feed has rows");
            game.SkipToEnd();
        }

        [Test]
        public void GameScreen_SwitchesViews_ThenShowsTheSummaryWithMvp()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            Assert.That(game, Is.Not.Null);
            Assert.That(shell.Canvas.gameObject.activeSelf, Is.False);
            ReplayTimeline tl = ReplayTimeline.Build(game.Result);

            for (int i = 0; i < 400 && !game.Done && !game.Finished; i++)
            {
                game.Advance(0.25f);
                if (game.Done || game.Finished) break;
                bool onCourt = MyGameFlow.IsOnCourt(tl, (int)game.TimeDs, game.MyId);
                Assert.That(game.Mode, Is.EqualTo(onCourt ? MyGameView.Court : MyGameView.Bench));
                if (game.Mode == MyGameView.Court) game.Advance(30f);   // 코트에서는 시간을 빨리 넘긴다
            }
            if (!game.Done) game.SkipToEnd();

            Assert.That(shell.Current, Is.EqualTo(Page.Result));
            Assert.That(shell.Canvas.gameObject.activeSelf, Is.True);
            GameSummary sum = ((ResultPage)shell.PageOf(Page.Result)).Summary;
            Assert.That(Texts(shell.Canvas), Does.Contain("경기 MVP"));
            Assert.That(Texts(shell.Canvas), Does.Contain(sum.Mvp.Player.KoreanName));
            Assert.That(Texts(shell.Canvas).Any(t => t.StartsWith("내 활약")), Is.True);
            Assert.That(Texts(shell.Canvas).Any(t => t == "승리" || t == "패배"), Is.True);

            // 양 팀 주요 선수 줄을 누르면 선수 정보, 닫으면 경기 요약으로 돌아온다
            int theirs = game.Result.Home.Team.Id == p.TeamId ? GameResult.AwaySide : GameResult.HomeSide;
            PlayerLine rival = sum.TopPerformers(theirs)[0];
            Find(shell.Canvas, $"PlayerLink {rival.Player.Id}").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerInfo));
            Assert.That(shell.ShownPlayerId, Is.EqualTo(rival.Player.Id));
            shell.ClosePlayerInfo();
            Assert.That(shell.Current, Is.EqualTo(Page.Result));

            Find(shell.Canvas, "Home").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
        }

        // 내 선수가 뛴 경기가 나올 때까지 진행 막대 화면을 건너뛴다
        private static MyGameScreen GameIPlayIn(Shell shell, PlayerCareerSession p)
        {
            MyGameScreen game = shell.PlayerPlayNextGame();
            // 잠깐 뛰고 기록을 하나도 못 남긴 경기는 내 장면이 없어 건너뛴다
            for (int i = 0; i < 30 && MyScenes.Find(ReplayTimeline.Build(game.Result), p.MyId).Count == 0; i++)
            {
                game.SkipToEnd();
                Find(shell.Canvas, "Home").onClick.Invoke();
                game = shell.PlayerPlayNextGame();
            }
            return game;
        }

        private static Transform Named(Component root, string name) => root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);

        // 경기 화면 (디자인 P35LiveBox): 오른쪽 칸을 양 팀 선수 기록으로 바꿔도 경기는 흐르고 기록이 같이 바뀐다. 건너뛰기는 쿼터별
        [Test]
        public void LiveGame_BoxTabFollowsThePlay_AndSkipsByQuarter()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = GameIPlayIn(shell, p);
            game.WatchFromBench();
            game.Advance(0.1f);
            Assert.That(Named(game.Hud, "SideTab Box"), Is.Not.Null, "the right column has its two tabs");
            Assert.That(Named(game.Hud, "MyLine"), Is.Not.Null);

            Find(game.Hud, "SideTab Box").onClick.Invoke();
            Assert.That(game.BoxShown, Is.True);
            Assert.That(Named(game.Hud, "MyLine"), Is.Not.Null, "my line stays under the court; the box replaces only the feed (확정 시안 D01-09)");
            Assert.That(game.Hud.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("BoxRow ")), Is.GreaterThan(5));
            Assert.That(Named(game.Hud, $"BoxRow {p.MyId}"), Is.Not.Null, "my own team first");

            float before = game.TimeDs;
            game.Advance(2f);
            Assert.That(game.TimeDs, Is.GreaterThan(before), "the game keeps playing behind the box");

            int other = 1 - (game.Result.Home.Lines.Any(l => l.Player.Id == p.MyId) ? GameResult.HomeSide : GameResult.AwaySide);
            Assert.That(Named(game.Hud, $"BoxTeam {other}"), Is.Null, "both teams are listed together, so there is no team switch");
            Assert.That(Named(game.Hud, $"BoxRow {game.Result.Box(other).Lines[0].Player.Id}"), Is.Not.Null, "the other team is shown under mine");

            // 제목을 누르면 그 칸 큰 순, 다시 누르면 작은 순, '선수'는 원래 순서
            Find(game.Hud, "BoxSort 1").onClick.Invoke();
            Assert.That(game.BoxSort, Is.EqualTo(1));
            Assert.That(game.BoxSortAsc, Is.False);
            var live = LiveBox.At(ReplayTimeline.Build(game.Result), (int)game.TimeDs);
            List<int> ovr = game.SortedBoxLines(other, live).Select(l => l.Player.DisplayOvr).ToList();
            Assert.That(ovr, Is.Ordered.Descending);
            Find(game.Hud, "BoxSort 1").onClick.Invoke();
            Assert.That(game.BoxSortAsc, Is.True);
            Assert.That(game.SortedBoxLines(other, live).Select(l => l.Player.DisplayOvr).ToList(), Is.Ordered.Ascending);
            Find(game.Hud, "BoxSort 0").onClick.Invoke();
            Assert.That(game.SortedBoxLines(other, live).Select(l => l.Player.Id), Is.EqualTo(game.Result.Box(other).Lines.Select(l => l.Player.Id)));

            // 쿼터 보기: 앞으로도 뒤로도 간다
            Assert.That(game.CurrentPeriod, Is.EqualTo(1));
            Find(game.Hud, "SkipTo 3").onClick.Invoke();
            Assert.That(game.CurrentPeriod, Is.EqualTo(3));
            Assert.That(Find(game.Hud, "SkipTo 2").interactable, Is.True, "an earlier quarter can be watched again");
            Find(game.Hud, "SkipTo 2").onClick.Invoke();
            Assert.That(game.CurrentPeriod, Is.EqualTo(2));

            // 내 플레이에서도 같은 버튼 (쿼터를 건너뛴 순간 내가 벤치면 화면이 벤치로 바뀌므로 다시 코트 화면으로 본다)
            if (game.Mode == MyGameView.Bench) game.WatchFromBench();
            Find(game.Hud, "View Mine").onClick.Invoke();
            Assert.That(game.HighlightsOnly, Is.True);
            Find(game.Hud, "SkipTo 4").onClick.Invoke();
            Assert.That(game.CurrentPeriod, Is.EqualTo(4));
            game.SetHighlightsOnly(false);
            game.SkipToEnd();
            Assert.That(shell.Current, Is.EqualTo(Page.Result));
        }

        [Test]
        public void MyScenes_CoverEveryPlayOfMine_InOrderWithoutOverlap()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = GameIPlayIn(shell, p);
            ReplayTimeline tl = ReplayTimeline.Build(game.Result);
            IReadOnlyList<MyScene> scenes = MyScenes.Find(tl, p.MyId);
            TestContext.WriteLine($"{scenes.Count} scenes: {string.Join(", ", scenes.Select(s => s.Label))}");

            Assert.That(scenes.Count, Is.GreaterThan(0));
            for (int i = 0; i < scenes.Count; i++)
            {
                Assert.That(scenes[i].StartDs, Is.LessThanOrEqualTo(scenes[i].EventDs));
                Assert.That(scenes[i].EndDs, Is.GreaterThan(scenes[i].EventDs));
                if (i > 0) Assert.That(scenes[i].StartDs, Is.GreaterThan(scenes[i - 1].EndDs), "merged when they touch");
            }
            var mine = new[] { GameEventType.Shot, GameEventType.FreeThrow, GameEventType.Rebound, GameEventType.Steal, GameEventType.Block, GameEventType.Turnover, GameEventType.Foul };
            foreach (ReplayFrame f in tl.Frames.Where(f => f.Event.PlayerId == p.MyId && mine.Contains(f.Event.Type)))
            {
                Assert.That(MyScenes.At(scenes, f.TimeDs), Is.GreaterThanOrEqualTo(0), $"{f.Text} is in a scene");
            }
        }

        [Test]
        public void HighlightsOnly_PlaysMyScenes_SkipsTheRest_AndStaysOn()
        {
            int before = PlayerPrefs.GetInt(MyGameScreen.HighlightsKey, -1);
            try
            {
                PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
                PlayerCareerSession p = NewCareer();
                Shell shell = Build(p);
                MyGameScreen game = GameIPlayIn(shell, p);
                Assert.That(game.HighlightsOnly, Is.False, "off by default");
                if (game.Mode == MyGameView.Bench) game.WatchFromBench();
                Find(game.Hud, "View Mine").onClick.Invoke();
                Assert.That(game.HighlightsOnly, Is.True);
                IReadOnlyList<MyScene> scenes = game.Scenes;

                float real = 0f;
                int courtSteps = 0, skipSteps = 0;
                bool sawBanner = false, sawCard = false, sawStrip = false;
                while (!game.Done && real < 600f)
                {
                    bool inScene = MyScenes.At(scenes, (int)game.TimeDs) >= 0;
                    if (!game.Finished) Assert.That(game.Mode, Is.EqualTo(inScene ? MyGameView.Court : MyGameView.Skip));
                    Assert.That(game.Mode, Is.Not.EqualTo(MyGameView.Bench), "no bench screen in highlights");
                    if (game.Mode == MyGameView.Court) courtSteps++;
                    else skipSteps++;
                    sawBanner |= game.Mode == MyGameView.Court && Named(game.Hud, "SceneBanner") != null;
                    if (game.Mode == MyGameView.Court && !game.Finished)
                    {
                        Assert.That(Named(game.Hud, "MyLine"), Is.Not.Null, "my line stays on the right while my scene plays");
                        Assert.That(Named(game.Hud, "Feed"), Is.Not.Null, "the play-by-play stays too");
                    }
                    sawCard |= game.Mode == MyGameView.Skip && Named(game.Hud, "SkipCard") != null;
                    sawStrip |= Named(game.Hud, "FlowStrip") != null;
                    if (game.Finished) game.Finish();
                    else game.Advance(0.25f);
                    real += 0.25f;
                }
                TestContext.WriteLine($"{scenes.Count} scenes, real {real:0}s, court steps {courtSteps}, skip steps {skipSteps}");

                Assert.That(game.Done, Is.True);
                Assert.That(shell.Current, Is.EqualTo(Page.Result));
                Assert.That(sawBanner && sawCard && sawStrip, Is.True, "scene banner, skip card and flow strip all show");
                // 장면을 실제로 재생하는 시간: 프레임마다 재생 시간을 더한다 (슛·덩크 프레임은 길고, 공이 죽은 순간은 걸음 속도로 늘린다)
                var pb = game.View.Trace.Playback;
                float sceneReal = 0f;
                for (int f = 0; f < pb.LastFrame; f++)
                {
                    if (MyScenes.At(scenes, pb.TimeDsAt(f)) >= 0) sceneReal += pb.PlaySeconds(f, f + 1);
                }
                Assert.That(real, Is.LessThan(sceneReal / game.Speed + (scenes.Count + 1) * 2.5f + 5f), "only my scenes play; the gaps fly by");

                Find(shell.Canvas, "Home").onClick.Invoke();
                MyGameScreen next = shell.PlayerPlayNextGame();
                Assert.That(next.HighlightsOnly, Is.True, "stays on for the next game");
            }
            finally
            {
                if (before < 0) PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
                else PlayerPrefs.SetInt(MyGameScreen.HighlightsKey, before);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void GameSpeed_StaysAsPicked_ForTheNextGame()
        {
            string[] keys = { SpeedSettings.MyGameKey, SpeedSettings.ReplayKey };
            float[] before = keys.Select(k => PlayerPrefs.GetFloat(k, -1f)).ToArray();
            try
            {
                PlayerCareerSession p = NewCareer();
                Shell shell = Build(p);
                MyGameScreen game = shell.PlayerPlayNextGame();
                game.SetSpeed(2f);
                game.SkipToEnd();
                Find(shell.Canvas, "Home").onClick.Invoke();

                MyGameScreen next = shell.PlayerPlayNextGame();
                Assert.That(next.Speed, Is.EqualTo(2f), "the next game keeps the picked speed");

                var view = new GameObject("Players").AddComponent<ReplayView>();
                view.Speed = 4f;
                var nextView = new GameObject("Players").AddComponent<ReplayView>();
                Assert.That(nextView.Speed, Is.EqualTo(4f), "manager-mode replays keep it too");
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (before[i] < 0f) PlayerPrefs.DeleteKey(keys[i]);
                    else PlayerPrefs.SetFloat(keys[i], before[i]);
                }
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void Playoffs_OneClick_PlaysMyNextPlayoffGame_AndHomeShowsPlayoffAverages()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                // NewCareer(seed)를 플레이인이 끝나 1라운드 대진이 나올 때까지 SimulateDay. 한 번만 굴리고 복사본을 쓴다 (TestCareers)
                PlayerCareerSession p = TestCareers.AtPlayoffBracket(seed, Games);
                if (!p.StillInPlayoffs) continue;

                int played = 0;
                while (p.StillInPlayoffs)
                {
                    GameResult r = p.PlayNextGame();
                    Assert.That(r, Is.Not.Null, "one click plays my next playoff game, skipping off days");
                    Assert.That(p.InvolvesMe(r), Is.True);
                    played++;
                }
                Assert.That(played, Is.GreaterThanOrEqualTo(4), "a series is at least four games");

                Shell shell = Build(p);
                string[] texts = Texts(shell.Canvas);
                if ((p.Season.PlayoffStats.Find(p.MyId)?.Games ?? 0) > 0)
                {
                    Assert.That(texts.Any(t => t.StartsWith("플레이오프 평균")), Is.True, "home shows my playoff averages");
                }
                if (!p.IsFinished)
                {
                    Assert.That(texts.Any(t => t.StartsWith("시즌 끝까지 진행")), Is.True, "after elimination the button finishes the season");
                    Assert.That(p.PlayNextGame(), Is.Null);
                    Assert.That(p.IsFinished, Is.True);
                }
                return;
            }
            Assert.Inconclusive("my team never made the playoffs");
        }

        [Test]
        public void GameButtons_SurviveRedraws_SoClicksLand()
        {
            int before = PlayerPrefs.GetInt(MyGameScreen.HighlightsKey, -1);
            try
            {
                PlayerCareerSession p = NewCareer();
                Shell shell = Build(p);
                MyGameScreen game = GameIPlayIn(shell, p);
                game.SetHighlightsOnly(true);
                foreach (MyGameView mode in new[] { MyGameView.Skip, MyGameView.Court })
                {
                    for (int i = 0; i < 4000 && game.Mode != mode && !game.Finished; i++) game.Advance(0.05f);
                    if (game.Finished) break;
                    Button skip = Find(game.Hud, "Skip");
                    int steps = 0;
                    for (; steps < 10 && game.Mode == mode && !game.Finished; steps++) game.Advance(0.05f);
                    if (game.Mode == mode && !game.Finished) Assert.That(skip != null, Is.True, $"{mode}: the skip button is the same one after {steps} redraws");
                }
            }
            finally
            {
                if (before < 0) PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
                else PlayerPrefs.SetInt(MyGameScreen.HighlightsKey, before);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void MyScenes_KeepOneFlow_FromMyReboundToMyShot()
        {
            int checkedFlows = 0;
            for (ulong seed = 1; seed <= 6 && checkedFlows == 0; seed++)
            {
                PlayerCareerSession p = NewCareer(seed: seed);
                for (int g = 0; g < Games && checkedFlows == 0; g++)
                {
                    GameResult r = p.PlayNextGame();
                    if (r == null) break;
                    ReplayTimeline tl = ReplayTimeline.Build(r);
                    IReadOnlyList<MyScene> scenes = MyScenes.Find(tl, p.MyId);
                    IReadOnlyList<ReplayFrame> frames = tl.Frames;
                    for (int i = 0; i < frames.Count; i++)
                    {
                        GameEvent e = frames[i].Event;
                        bool start = e.Type == GameEventType.Rebound && e.PlayerId == p.MyId;
                        if (!start) continue;
                        int k = i + 1;
                        while (k < frames.Count && frames[k].Event.PlayerId != p.MyId && Quiet(frames[k].Event, e.Team)) k++;
                        if (k >= frames.Count || frames[k].Event.Type != GameEventType.Shot || frames[k].Event.PlayerId != p.MyId) continue;
                        if (frames[k].TimeDs - frames[i].TimeDs > MyScenes.ChainDs) continue;
                        int a = MyScenes.At(scenes, frames[i].TimeDs), b = MyScenes.At(scenes, frames[k].TimeDs);
                        Assert.That(a, Is.GreaterThanOrEqualTo(0), "the rebound is a scene");
                        Assert.That(b, Is.EqualTo(a), $"{frames[i].Text} → {frames[k].Text} plays as one scene");
                        checkedFlows++;
                    }
                }
            }
            Assert.That(checkedFlows, Is.GreaterThan(0), "found a rebound followed by my shot");
        }

        // 공격권이 그대로인 사건 (득점·턴오버·스틸·상대 리바운드·쿼터 경계가 아니다)
        private static bool Quiet(GameEvent e, int team) =>
            !(e.Type == GameEventType.Shot && e.Made) && e.Type != GameEventType.Turnover && e.Type != GameEventType.Steal
            && e.Type != GameEventType.PeriodEnd && e.Type != GameEventType.PeriodStart && !(e.Type == GameEventType.Rebound && e.Team != team);

        [Test]
        public void Home_ShowsMyRatings_PlusMinus_AndRecentScores()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            Shell shell = Build(p);
            string[] texts = Texts(shell.Canvas);

            Assert.That(texts, Does.Contain("내 능력치"));
            Assert.That(Named(shell.Canvas, "RatingValue Three"), Is.Not.Null, "every rating has a row");
            Assert.That(texts.Count(t => t.StartsWith("★ ")), Is.EqualTo(3), "three strengths are starred");
            Assert.That(texts, Does.Contain("+/−"));
            bool home = r.Home.Team.Id == p.TeamId;
            string score = home ? $"{r.HomeScore}-{r.AwayScore}" : $"{r.AwayScore}-{r.HomeScore}";
            Assert.That(texts, Does.Contain(score), "recent games show the final score");
        }

        [Test]
        public void InjuryNotice_ShowsWhenAndHowLong()
        {
            Assert.That(InjuryNotice.When(0), Is.EqualTo("1쿼터 12:00"));
            Assert.That(InjuryNotice.When(7200 * 3 + 7200 - 1920), Is.EqualTo("4쿼터 3:12"));
            Assert.That(InjuryNotice.Severity(2), Is.EqualTo("가벼운 부상"));
            Assert.That(InjuryNotice.Severity(6), Is.EqualTo("부상"));
            Assert.That(InjuryNotice.Severity(18), Is.EqualTo("중상"));
            Assert.That(InjuryNotice.Severity(40), Is.EqualTo("장기 부상"));
            Assert.That(InjuryNotice.Severity(2, seasonOut: true), Is.EqualTo("시즌 아웃"));
            Assert.That(Labels.SeasonOut(6, 5), Is.True, "more games out than games left");
            Assert.That(Labels.SeasonOut(5, 5), Is.False);

            Canvas canvas = Ui.Root("Injury", _camera);
            bool closed = false;
            InjuryNotice.Draw(canvas.transform, ThemeSettings.Current, "강도윤", new InjuryReport(1, 0, 6, 7200 * 3 + 5000), () => closed = true, () => { });
            Assert.That(Texts(canvas), Does.Contain("강도윤 부상"));
            Assert.That(Texts(canvas).Any(t => t.StartsWith("6<size")), Is.True, "games out are shown");
            Find(canvas, "InjurySummary").onClick.Invoke();
            Assert.That(closed, Is.True);
        }

        // 내 팀이 플레이오프에 오르는 리그를 찾아 정규 시즌을 끝낸다
        private static PlayerCareerSession CareerInThePlayoffs()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                // NewCareer(seed)를 플레이인이 끝나 1라운드 대진이 나올 때까지 SimulateDay. 한 번만 굴리고 복사본을 쓴다 (TestCareers)
                PlayerCareerSession p = TestCareers.AtPlayoffBracket(seed, Games);
                if (p.StillInPlayoffs && p.Season.PlayIn?.SeedOf(p.TeamId) == 0) return p;   // 플레이인 없이 바로 올라간 팀
            }
            Assert.Inconclusive("my team never made the playoffs");
            return null;
        }

        [Test]
        public void Playoffs_AnnounceTheStart_AndEachNextStep_Once()
        {
            PlayerCareerSession p = CareerInThePlayoffs();
            // 등번호는 명성으로 정한다 (2026-11-15): 연차가 있는 동료가 내 번호를 가지면 등번호 창이 먼저 뜨니 빈 번호로 둔다
            if (p.JerseyTaken) p.Data.Jersey = p.SuggestedNumbers()[0];
            Shell shell = Build(p);
            var home = (PlayerHomePage)shell.PageOf(Page.PlayerHome);
            Assert.That(home.Ceremony, Is.Not.Null, "the season awards come before the playoff alert");
            home.Ceremony.Close();
            Assert.That(Named(shell.Canvas, "PlayoffDialog"), Is.Not.Null);
            Assert.That(Texts(shell.Canvas), Does.Contain("플레이오프 시작"));
            Find(shell.Canvas, "PlayoffConfirm").onClick.Invoke();
            Assert.That(Named(shell.Canvas, "PlayoffDialog"), Is.Null, "seen alerts do not come back");

            while (p.StillInPlayoffs && p.CurrentPlayoffAlert == null) p.PlayNextGame();
            PlayoffAlert? next = p.CurrentPlayoffAlert;
            Assert.That(next.HasValue, Is.True, "winning, losing or the title raises the next alert");
            Assert.That(next.Value.Kind, Is.Not.EqualTo(PlayoffAlertKind.Start));
            shell.Navigate(Page.PlayerHome);
            string title = next.Value.Kind == PlayoffAlertKind.Eliminated ? "탈락" : next.Value.Kind == PlayoffAlertKind.Champion ? "리그 우승" : "진출";
            Assert.That(Texts(shell.Canvas).Any(t => t.Contains(title)), Is.True, title);
            Find(shell.Canvas, "PlayoffBracket").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Standings));
            Assert.That(p.CurrentPlayoffAlert, Is.Null);
        }

        [Test]
        public void Bracket_MirrorsWestAndEast_AroundTheFinals()
        {
            PlayerCareerSession p = CareerInThePlayoffs();
            p.SeePlayoffAlert();
            Shell shell = Build(p);
            shell.Navigate(Page.Standings);
            ((StandingsPage)shell.PageOf(Page.Standings)).SelectTab(StandingsTab.Playoffs);
            string[] texts = Texts(shell.Canvas);

            Assert.That(texts, Does.Contain("서부 1라운드"));
            Assert.That(texts, Does.Contain("동부 1라운드"));
            Assert.That(texts, Does.Contain("파이널"));
            Assert.That(texts.Count(t => t == "미정"), Is.GreaterThan(0), "rounds not yet set are shown as TBD");
            Assert.That(texts, Does.Contain(p.Team.Identity.Abbr));
        }

        [Test]
        public void Schedule_ShowsPlayoffGames_ThePossibleOnes_AndTheNextRound()
        {
            PlayerCareerSession p = CareerInThePlayoffs();
            p.SeePlayoffAlert();
            p.PlayNextGame();
            Shell shell = Build(p);
            p.SeePlayoffAlert();
            shell.Navigate(Page.Schedule);
            for (int i = 0; i < 20 && !Texts(shell.Canvas).Any(t => t.Contains("차전")); i++) Find(shell.Canvas, "NextBlock").onClick.Invoke();
            string[] texts = Texts(shell.Canvas);

            Assert.That(texts.Any(t => t.StartsWith("PO ")), Is.True, "playoff days are tagged");
            Assert.That(texts.Any(t => t.StartsWith("승 ") || t.StartsWith("패 ")), Is.True, "the playoff game just played shows its score");
            Assert.That(texts.Any(t => t.Contains("차전 예정") || t.Contains("필요하면")), Is.True, "games still to come are on the calendar");
        }

        [Test]
        public void Details_ShowsBothTeams_WithMyRowHighlighted()
        {
            var (p, r) = CareerWhereIPlay();
            Shell shell = Build(p);
            shell.ShowResult(r, 0);
            Find(shell.Canvas, "Details").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Details));

            var page = (DetailsPage)shell.PageOf(Page.Details);
            int mine = r.Home.Lines.Any(l => l.Player.Id == p.MyId) ? GameResult.HomeSide : GameResult.AwaySide;
            Assert.That(page.Side, Is.EqualTo(mine));
            Assert.That(Texts(shell.Canvas), Does.Contain("팀 합계"));
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().Any(i => i.name == "MeRow"), Is.True);
            Assert.That(Texts(shell.Canvas).Any(t => t.Contains(p.Me.KoreanName) && t.Contains("(나)")), Is.True);

            Find(shell.Canvas, "Tab 1").onClick.Invoke();
            Assert.That(page.Side, Is.EqualTo(1 - mine));
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().Any(i => i.name == "MeRow"), Is.False);
            string starter = r.Box(1 - mine).Lines.First(l => l.Started).Player.KoreanName;
            Assert.That(Texts(shell.Canvas).Any(t => t.Contains(starter)), Is.True);
        }

        [Test]
        public void ManagerResult_StillShowsTheTeamSummary()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            bootstrap.View.PlayNextGame();
            Assert.That(bootstrap.View.Current, Is.EqualTo(Page.Result));
            Assert.That(Texts(bootstrap.View.Canvas), Does.Contain("경기 MVP"));
            Assert.That(Texts(bootstrap.View.Canvas).Any(t => t.StartsWith("우리 팀 주요 선수")), Is.True);
            Assert.That(bootstrap.View.IsPlayerMode, Is.False);
        }

        [Test]
        public void FinishSeason_RecordsTheSeason_AndStartsTheNextOne()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            while (!p.IsFinished) p.SimulateDay();
            shell.Rebuild();
            Find(shell.Canvas, "FinishSeason").onClick.Invoke();

            Assert.That(p.Data.Seasons.Count, Is.EqualTo(1));
            Assert.That(p.Retired, Is.False, "a 19-year-old does not retire");
            Assert.That(p.Year, Is.EqualTo(2));
            Assert.That(p.Me.Age, Is.EqualTo(PlayerCareer.StartAge + 1));
            Assert.That(p.Season.Phase, Is.Not.EqualTo(SeasonPhase.Completed));
            Assert.That(shell.Current, Is.EqualTo(Page.DraftResults), "the new season opens with the offseason news (draft first)");

            shell.Navigate(Page.CareerRecord);
            Assert.That(Texts(shell.Canvas), Does.Contain("커리어 기록"));
            Assert.That(Texts(shell.Canvas).Any(t => t.StartsWith("시즌 1")), Is.True);
        }

        [Test]
        public void RetirementPage_ShowsCareerTotals_AndRestartButtons()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            p.Data.Seasons.Add(new CareerSeasonLine { SeasonNumber = 1, Age = 19, Ovr = 55, TeamAbbr = "AAA", Games = 20, Points = 200, Reb = 60, Ast = 40 });
            p.Data.Seasons.Add(new CareerSeasonLine { SeasonNumber = 2, Age = 20, Ovr = 61, TeamAbbr = "AAA", Games = 20, Points = 300, Champion = true });
            p.Data.TeamRecords.Add("12승 8패");
            p.Data.TeamRecords.Add("15승 5패");
            p.Data.Retired = true;
            bool newPlayer = false, title = false;
            shell.NewPlayerRequested += () => newPlayer = true;
            shell.TitleRequested += () => title = true;

            shell.Navigate(Page.Retirement);

            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain($"{p.Me.KoreanName} 은퇴"));
            Assert.That(texts, Does.Contain("500"), "career points");
            Assert.That(texts.Any(t => t.StartsWith("우승 1회")), Is.True);
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().Any(i => i.name == "Sidebar"), Is.False, "retirement is a full-screen page");
            Assert.That(p.CanSave, Is.False);
            Find(shell.Canvas, "NewPlayer").onClick.Invoke();
            Find(shell.Canvas, "ToTitle").onClick.Invoke();
            Assert.That(newPlayer && title, Is.True);
        }

        [Test]
        public void ManagerSave_IsNotLoadedAsAPlayerSave()
        {
            CareerSession manager = CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 6);
            SaveSlots.Save(2, manager);
            Assert.That(SaveSlots.IsPlayerSave(2), Is.False);
            Assert.That(SaveSlots.Peek(2).IsPlayerMode, Is.False);
        }
    }
}
