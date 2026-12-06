using System;
using System.IO;
using System.Linq;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Career;
using Basketball.Unity.Options;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.Saves;
using Basketball.Unity.Share;
using Basketball.Unity.Title;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Basketball.Unity.Tests
{
    // 작업 89 옵션 메뉴 (시안 P89All): 설정·저장 → 저장·불러오기 + 옵션 창(화면 · 소리 · 서버 선수 · 이 커리어),
    // 운영 화면 ESC 메뉴, 경기 화면 ESC 일시정지, 타이틀 [옵션], 서버 선수 끄기, 림 소리 고정
    public sealed class OptionsMenuTests
    {
        private sealed class FakeClient : IRetireeShareClient
        {
            public string ListBody = "{\"count\":0,\"retirees\":[]}";
            public void FetchAll(Action<bool, string> done) => done(true, ListBody);
            public void Upload(string json, Action<bool> done) => done(true);
        }

        private Camera _camera;
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _root = Path.Combine(Path.GetTempPath(), "bb-options-tests-" + Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            RetireeShareStore.KeyPrefix = "test.options.share.";
            RetireeShareStore.CacheFolder = Path.Combine(_root, "share");
            RetireeShareStore.ClearForTests();
            RetireeShare.UseClient(null);
        }

        [TearDown]
        public void TearDown()
        {
            RetireeShareStore.ClearForTests();
            RetireeShareStore.KeyPrefix = "share.";
            RetireeShareStore.CacheFolder = null;
            RetireeShare.UseClient(null);
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
                Object.DestroyImmediate(go);
        }

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static PlayerCareerSession NewCareer() => TestCareers.New("fictional", 1, 20);

        private static Button[] Buttons(Component root) => root.GetComponentsInChildren<Button>();

        private static Button Find(Component root, string name) => Buttons(root).First(b => b.name == name);

        private static bool Has(Component root, string name) => root.GetComponentsInChildren<Transform>().Any(t => t.name == name);

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        // ── 왼쪽 메뉴 · 저장·불러오기 ──

        [Test]
        public void PlayerMenu_HasOptionsRightAboveSaves_AndItOpensTheWindowOverTheSamePage()
        {
            Shell shell = Build(NewCareer());
            shell.Navigate(Page.PlayerHome);
            Assert.That(Texts(shell.Canvas), Does.Contain("저장·불러오기"));
            Assert.That(Texts(shell.Canvas), Does.Not.Contain("설정·저장"));
            var options = (RectTransform)Find(shell.Canvas, "Menu 옵션").transform;
            var saves = (RectTransform)Find(shell.Canvas, "Menu 저장·불러오기").transform;
            var help = (RectTransform)Find(shell.Canvas, "Menu 도움말").transform;
            Assert.That(-options.anchoredPosition.y, Is.GreaterThan(-help.anchoredPosition.y));
            Assert.That(-options.anchoredPosition.y, Is.LessThan(-saves.anchoredPosition.y));

            Find(shell.Canvas, "Menu 옵션").onClick.Invoke();
            Assert.That(shell.Options.IsOpen, Is.True);
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome), "the page does not change");
            Assert.That(Has(shell.Canvas, OptionsWindow.WindowName), Is.True);
        }

        [Test]
        public void CareerMenu_HidesLeagueRecords_OnlyInThePublicEdition()
        {
            try
            {
                Data.BuildEdition.PublicOverride = false;
                Shell shell = Build(NewCareer());
                shell.Navigate(Page.CareerRecord);
                Assert.That(Has(shell.Canvas, "MenuLabel NBA 기록판"), Is.True);

                Data.BuildEdition.PublicOverride = true;
                shell.Navigate(Page.HallOfFame);
                Assert.That(Has(shell.Canvas, "MenuLabel 명예의 전당"), Is.True);
                Assert.That(Has(shell.Canvas, "MenuLabel NBA 기록판"), Is.False, "public builds show no real NBA record holders");
            }
            finally
            {
                Data.BuildEdition.PublicOverride = null;
            }
        }

        [Test]
        public void SavePage_KeepsSlotsAndButtons_AndMovesThemeSoundRebirthIntoOneOptionsLine()
        {
            Shell shell = Build(NewCareer());
            shell.Navigate(Page.Saves);
            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain("저장·불러오기"));
            Assert.That(texts, Does.Contain("테마 · 소리 · 환생"), "no server tab without a share config");
            Assert.That(texts, Does.Contain("화면 설정은 옵션으로 옮겼습니다. 어느 화면에서나 ESC를 누르면 메뉴가 열립니다."));
            Assert.That(Buttons(shell.Canvas).Any(b => b.name.StartsWith("Theme ") || b.name == "Sound" || b.name == "Rebirth"), Is.False);
            Assert.That(Has(shell.Canvas, "Save 1") && Has(shell.Canvas, "ToTitle"), Is.True);

            Find(shell.Canvas, SavePage.OptionsLineName).onClick.Invoke();
            Assert.That(shell.Options.IsOpen, Is.True);
            Assert.That(shell.Current, Is.EqualTo(Page.Saves));
        }

        // ── 옵션 창 ──

        [Test]
        public void OptionsWindow_Tabs_DependOnTheBuildAndWhereItWasOpened()
        {
            Shell shell = Build(NewCareer());
            Assert.That(shell.Options.Tabs, Is.EqualTo(new[] { OptionsTab.View, OptionsTab.Sound, OptionsTab.Career }));
            RetireeShare.UseClient(new FakeClient());
            Assert.That(shell.Options.Tabs, Is.EqualTo(new[] { OptionsTab.View, OptionsTab.Sound, OptionsTab.Server, OptionsTab.Career }));

            var title = new OptionsWindow(() => { }, () => null);
            Assert.That(title.Tabs, Is.EqualTo(new[] { OptionsTab.View, OptionsTab.Sound, OptionsTab.Server }), "no career tab on the title");
        }

        [Test]
        public void OptionsWindow_ViewTab_PicksThemeAndPlayText_TheyPersist()
        {
            string themeWas = ThemeSettings.Selected;
            PlayFxShow fxWas = PlayFxSettings.Show;
            try
            {
                Shell shell = Build(NewCareer());
                shell.OpenOptions();
                Assert.That(Buttons(shell.Canvas).Count(b => b.name.StartsWith("Theme ")), Is.EqualTo(ThemeCatalog.All.Count));
                string other = ThemeCatalog.All.First(t => t.Name != themeWas).Name;
                Find(shell.Canvas, $"Theme {other}").onClick.Invoke();
                Assert.That(ThemeSettings.Selected, Is.EqualTo(other));
                Assert.That(PlayerPrefs.GetString("theme"), Is.EqualTo(other));

                Find(shell.Canvas, "PlayFx Me").onClick.Invoke();
                Assert.That(PlayFxSettings.Show, Is.EqualTo(PlayFxShow.Me));
                Assert.That(PlayerPrefs.GetInt(PlayFxSettings.Key), Is.EqualTo((int)PlayFxShow.Me));
                Assert.That(shell.Options.IsOpen, Is.True, "still open after a change");
            }
            finally
            {
                ThemeSettings.Set(themeWas);
                PlayFxSettings.Show = fxWas;
            }
        }

        [Test]
        public void OptionsWindow_SoundTab_HasNoRimPicker_AndTogglesPersist()
        {
            bool dribbleWas = SoundSettings.IsOn(SoundKind.Dribble), onWas = SoundSettings.On;
            try
            {
                Shell shell = Build(NewCareer());
                shell.OpenOptions();
                shell.Options.Pick(OptionsTab.Sound);
                Assert.That(Buttons(shell.Canvas).Any(b => b.name.StartsWith("Rim ")), Is.False, "the rim sound is fixed");
                Assert.That(Texts(shell.Canvas).Any(t => t.Contains("림 맞는 소리")), Is.False);
                SoundSettings.Set(SoundKind.Dribble, true);
                shell.Rebuild();
                Find(shell.Canvas, "Toggle Dribble").onClick.Invoke();
                Assert.That(SoundSettings.IsOn(SoundKind.Dribble), Is.False);
                Assert.That(PlayerPrefs.GetInt("sound.kind.dribble"), Is.EqualTo(0));
                Find(shell.Canvas, "SoundAll").onClick.Invoke();
                Assert.That(SoundSettings.On, Is.EqualTo(!onWas));
            }
            finally
            {
                SoundSettings.Set(SoundKind.Dribble, dribbleWas);
                SoundSettings.On = onWas;
            }
        }

        [Test]
        public void RimSound_IsFixedToTheRecordedRim_EvenIfAnotherWasSaved()
        {
            bool had = PlayerPrefs.HasKey(SoundSettings.RimKey);
            int was = PlayerPrefs.GetInt(SoundSettings.RimKey);
            try
            {
                PlayerPrefs.SetInt(SoundSettings.RimKey, 3);
                Assert.That(SoundSettings.Rim, Is.EqualTo(SoundSettings.FixedRim).And.EqualTo(0));
                Assert.That(SoundSettings.RimNames[SoundSettings.Rim], Is.EqualTo("실제 림 (녹음)"));
                Assert.That(ReplaySound.RimClips.Length, Is.EqualTo(ReplaySound.RealRimClips));
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(SoundSettings.RimKey, was);
                else PlayerPrefs.DeleteKey(SoundSettings.RimKey);
            }
        }

        [Test]
        public void OptionsWindow_CareerTab_SwitchesRebirth_AndTheSaveKeepsIt()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.OpenOptions();
            shell.Options.Pick(OptionsTab.Career);
            bool before = p.Rebirth;
            Find(shell.Canvas, OptionsWindow.RebirthName).onClick.Invoke();
            Assert.That(p.Rebirth, Is.EqualTo(!before));
            SaveSlots.Save(1, p);
            Assert.That(SaveSlots.LoadPlayer(1).Rebirth, Is.EqualTo(!before));
        }

        // ── 서버 선수 ──

        [Test]
        public void ServerPlayersOff_EmptiesThePool_AndIsADeviceSetting()
        {
            RetireeShare.UseClient(new FakeClient());
            Assert.That(RetireeShareStore.ServerPlayersOn, Is.True, "on by default");
            RetireeShareStore.ServerPlayersOn = false;
            Assert.That(PlayerPrefs.GetInt(RetireeShareStore.KeyPrefix + "players.on", 1), Is.EqualTo(0));
            Assert.That(RetireeShare.Pool(), Is.SameAs(SharedRetireePool.Empty));
            RetireeShareStore.ServerPlayersOn = true;
            Assert.That(RetireeShare.Pool(), Is.Not.SameAs(SharedRetireePool.Empty));
        }

        [Test]
        public void ServerTab_TogglesOff_AndTheTitlePillSaysOff()
        {
            RetireeShare.UseClient(new FakeClient());
            TitleScreen title = TitleScreen.Build(_camera, _ => { }, Basketball.Unity.Data.UnityRulesLoader.DefaultRulesId);
            Find(title.Canvas, TitleScreen.OptionsButtonName).onClick.Invoke();
            Assert.That(title.Options.IsOpen, Is.True);
            title.Options.Pick(OptionsTab.Server);
            Assert.That(Texts(title.Canvas), Does.Contain("• 끄면 다음 드래프트부터 서버 선수가 나오지 않습니다."));
            Find(title.Canvas, OptionsWindow.ServerToggleName).onClick.Invoke();
            Assert.That(RetireeShareStore.ServerPlayersOn, Is.False);
            Assert.That(Texts(title.Canvas).Any(t => t.StartsWith("서버 선수 끔 · 받아 온 목록")), Is.True);

            title.Options.Close();
            Transform pill = title.Canvas.GetComponentsInChildren<Transform>().First(t => t.name == TitleScreen.SharePillName);
            Assert.That(Texts(pill).Where(s => s.Length > 0), Is.EqualTo(new[] { "서버 선수 끔" }));
        }

        // ── 타이틀 ──

        [Test]
        public void Title_HasAnOptionsButton_LeftOfTheTopButtons_WithoutACareerTab()
        {
            TitleScreen title = TitleScreen.Build(_camera, _ => { }, Basketball.Unity.Data.UnityRulesLoader.DefaultRulesId);
            var options = (RectTransform)Find(title.Canvas, TitleScreen.OptionsButtonName).transform;
            Assert.That(Texts(options), Does.Contain("옵션"));
            foreach (Button b in Buttons(title.Canvas).Where(b => b.name == "Notes" || b.name == TitleScreen.ScenesButtonName))
            {
                Assert.That(options.anchoredPosition.x, Is.LessThan(((RectTransform)b.transform).anchoredPosition.x));
            }
            title.Options.Open();
            Assert.That(Buttons(title.Canvas).Any(b => b.name == "Tab 이 커리어"), Is.False);
            title.PressEscape();
            Assert.That(title.Options.IsOpen, Is.False, "ESC closes the options window");
        }

        // ── ESC 메뉴 ──

        [Test]
        public void Escape_OpensTheMenu_AndAgainClosesIt_AndItsButtonsWork()
        {
            Shell shell = Build(NewCareer());
            shell.Navigate(Page.Standings);
            shell.PressEscape();
            Assert.That(shell.EscMenuOpen, Is.True);
            Assert.That(Texts(shell.Canvas), Does.Contain("메뉴"));
            foreach (string name in new[] { "EscResume", "EscOptions", "EscSaves", "EscNotes", "EscToTitle" }) Assert.That(Has(shell.Canvas, name), name);
            shell.PressEscape();
            Assert.That(shell.EscMenuOpen, Is.False);

            shell.PressEscape();
            Find(shell.Canvas, "EscResume").onClick.Invoke();
            Assert.That(shell.EscMenuOpen, Is.False);

            shell.PressEscape();
            Find(shell.Canvas, "EscOptions").onClick.Invoke();
            Assert.That(shell.Options.IsOpen, Is.True);
            shell.PressEscape();
            Assert.That(shell.Options.IsOpen, Is.False, "ESC closes the options window first");
            Assert.That(shell.EscMenuOpen, Is.False);

            shell.PressEscape();
            Find(shell.Canvas, "EscSaves").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Saves));
            Assert.That(shell.EscMenuOpen, Is.False);

            int asked = 0;
            shell.TitleRequested += () => asked++;
            shell.PressEscape();
            Find(shell.Canvas, "EscToTitle").onClick.Invoke();
            Assert.That(asked, Is.EqualTo(1));
        }

        [Test]
        public void Escape_DoesNothing_InManagerMode()
        {
            CareerSession session = CareerSession.NewCareer(Basketball.Unity.Data.UnityPackLoader.Load(Basketball.Unity.Data.LeaguePacks.Default),
                Basketball.Unity.Data.UnityRulesLoader.Load(Basketball.Unity.Data.UnityRulesLoader.DefaultRulesId), "", 1, 6);
            Shell shell = Shell.Build(_camera, session, new System.Collections.Generic.Dictionary<Page, IPage> { [Page.Home] = new Basketball.Unity.Home.HomePage(), [Page.Saves] = new SavePage() });
            shell.Navigate(Page.Saves);
            shell.PressEscape();
            Assert.That(shell.EscMenuOpen, Is.False);
            Assert.That(Texts(shell.Canvas), Does.Contain("설정·저장"), "the manager-mode page keeps its old look");
        }

        // ── 경기 화면 ESC ──

        [Test]
        public void GameEscape_PausesEverything_ShowsResumeAndOptions_AndResumes()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            Assume.That(game, Is.Not.Null);
            game.Advance(1f);
            float t = game.TimeDs;

            game.PressEscape();
            Assert.That(game.EscPaused, Is.True);
            Transform root = game.transform;
            Assert.That(Has(root, "EscResume") && Has(root, "EscOptions"), Is.True);
            Assert.That(Has(root, "EscSaves") || Has(root, "EscToTitle"), Is.False, "no save or main menu during a game");
            Assert.That(Texts(root), Does.Contain("일시정지"));
            game.Advance(5f);
            Assert.That(game.TimeDs, Is.EqualTo(t), "the game stands still");

            Find(root, "EscOptions").onClick.Invoke();
            Assert.That(game.GameOptions.IsOpen, Is.True);
            Assert.That(game.GameOptions.Tabs, Does.Contain(OptionsTab.Career));
            game.PressEscape();
            Assert.That(game.GameOptions.IsOpen, Is.False);
            Assert.That(game.EscPaused, Is.True, "closing the options goes back to the pause window");

            game.PressEscape();
            Assert.That(game.EscPaused, Is.False);
            game.Advance(1f);
            Assert.That(game.TimeDs, Is.GreaterThan(t));
            game.SkipToEnd();
        }
    }
}
