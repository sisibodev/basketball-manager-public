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
    // 환생 켜기/끄기: 선수 만들기(2단계)에서 고르고, 커리어 중에는 설정 화면에서 바꾼다 (다음 오프시즌부터). 세이브·다음 시즌으로 이어 간다
    public sealed class RebirthToggleTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-rebirth-tests-" + System.Guid.NewGuid().ToString("N"));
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

        private static PlayerCareerSession NewCareer(bool rebirth = true) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, Games, rebirth: rebirth);

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static void ReadyForDraft(PlayerCreateScreen create)
        {
            create.SetName("테스트");
            create.SpreadPoints();
            create.OpenSkillStep();
            create.ToggleSkill(SkillId.HotHand);
            create.ToggleSkill(SkillId.CatchAndShoot);
            create.ToggleSkill(SkillId.DeepThree);
        }

        [Test]
        public void CreateScreen_RebirthIsOnByDefault_AndTheToggleTurnsItOffForTheNewCareer()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            ReadyForDraft(create);
            Assert.That(create.Rebirth, Is.True);
            Assert.That(Texts(create.Canvas), Does.Contain("환생 켜짐"));

            Find(create.Canvas, "RebirthToggle").onClick.Invoke();
            Assert.That(create.Rebirth, Is.False);
            Assert.That(Texts(create.Canvas), Does.Contain("환생 꺼짐"));

            Find(create.Canvas, "EnterDraft").onClick.Invoke();
            Assert.That(create.Session, Is.Not.Null);
            Assert.That(create.Session.Rebirth, Is.False);
            Assert.That(create.Session.Season.Options.Rebirth, Is.False);
        }

        [Test]
        public void CreateScreen_LeftOn_StartsACareerWithRebirth()
        {
            PlayerCreateScreen create = PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);
            ReadyForDraft(create);
            Find(create.Canvas, "EnterDraft").onClick.Invoke();
            Assert.That(create.Session.Rebirth, Is.True);
        }

        [Test]
        public void OptionsCareerTab_SwitchesRebirth_AndTheSaveKeepsIt()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.Saves);
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Any(b => b.name == "ArenaStyle" || b.name == "NameStyle"), Is.False,
                "court image and name style are fixed now");
            shell.OpenOptions();
            shell.Options.Pick(Basketball.Unity.Options.OptionsTab.Career);   // 작업 89: 환생은 옵션 창 "이 커리어" 탭
            Assert.That(Texts(shell.Canvas), Does.Contain("켬"));

            Find(shell.Canvas, "Rebirth").onClick.Invoke();
            Assert.That(p.Rebirth, Is.False);
            Assert.That(Texts(shell.Canvas), Does.Contain("끔"));

            SaveSlots.Save(1, p);
            Assert.That(SaveSlots.LoadPlayer(1).Rebirth, Is.False);

            Find(shell.Canvas, "Rebirth").onClick.Invoke();
            Assert.That(p.Rebirth, Is.True);
        }

        [Test]
        public void HallOfFameText_SaysRebirthIsOff_WhenItIsOff()
        {
            Assert.That(HallOfFamePage.HelpText(HallOfFamePage.Tab.Retired, true), Does.Contain("확률"));
            Assert.That(HallOfFamePage.HelpText(HallOfFamePage.Tab.Retired, false), Does.Contain("환생이 꺼져"));
            Assert.That(HallOfFamePage.HelpText(HallOfFamePage.Tab.Legends, false), Does.Contain("환생이 꺼져"));
        }

        [Test]
        public void RebirthOff_CarriesIntoTheNextSeason_AndNobodyIsReborn()
        {
            PlayerCareerSession p = NewCareer(rebirth: false);
            int since = p.League.SeasonsSinceRebirth;
            while (!p.IsFinished) p.SimulateDay();
            Assume.That(p.FinishSeason(), Is.False, "a 19-year-old does not retire");
            Assert.That(p.Rebirth, Is.False);
            Assert.That(p.Season.Options.Rebirth, Is.False);
            Assert.That(p.Data.RebornPlayerIds, Is.Empty);
            Assert.That(p.League.SeasonsSinceRebirth, Is.EqualTo(since), "the pity counter does not grow while rebirth is off");
        }
    }
}
