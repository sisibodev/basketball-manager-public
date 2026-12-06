using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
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
    // 규칙 변경 선택 창 (확정 시안 페이즈 54 B안, 2026-11-17): 시즌 도중 옛 판 세이브를 열면 홈에서 가장 먼저 뜨고,
    // 세 줄 중 하나를 골라 아래 버튼으로 진행한다. "처음부터 다시"는 확인 창을 거치고 "돌아가기"로 돌아온다
    public sealed class RulesChoiceDialogTests
    {
        private const int OldRules = SeasonRules.AbilityRetirement;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-rules-choice-tests-" + System.Guid.NewGuid().ToString("N"));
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

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 11, 20);

        // 시즌 도중(12일)인 커리어를 옛 판 세이브로 다시 연다. noCopy = 시즌 시작 기록이 없는 2026-11-17 전 세이브
        private static PlayerCareerSession MidSeasonOldRules(bool noCopy = false, int rules = OldRules)
        {
            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 12 && !p.IsFinished; i++)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            if (noCopy) p.Data.SeasonStartPack = new byte[0];
            SaveGame save = p.ToSave();
            save.Season.RulesVersion = rules;
            return PlayerCareerSession.FromSave(save, p.Data, UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId));
        }

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static Button Find(Shell shell, string name) => shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static bool Has(Shell shell, string name) => shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == name);

        private static string[] Texts(Shell shell) => shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static string GoText(Shell shell) => Find(shell, "RulesGo").GetComponentInChildren<Text>().text;

        [Test]
        public void ShowsOnlyWhenAChoiceIsPending()
        {
            Shell shell = Build(MidSeasonOldRules());
            Assert.That(Has(shell, "RulesChoice"), Is.True);
            Assert.That(Has(shell, "RulesShade"), Is.True, "the home behind is covered");
            Assert.That(GoText(shell), Is.EqualTo("다음 시즌부터 적용"), "next season is picked when the window opens");
            Assert.That(Texts(shell), Does.Contain(RulesChoiceDialog.TitleText));
            Assert.That(Texts(shell), Does.Contain("통증"), "rules 35 changes are listed");
            Assert.That(shell.Canvas.GetComponentsInChildren<Button>().Any(b => b.GetComponentInChildren<Text>()?.text == "✕"), Is.False, "no close button");

            Object.DestroyImmediate(shell.gameObject);
            Shell fresh = Build(NewCareer());
            Assert.That(Has(fresh, "RulesChoice"), Is.False);
        }

        [Test]
        public void NextSeason_KeepsTheOldRules_AndClosesTheWindow()
        {
            PlayerCareerSession p = MidSeasonOldRules();
            Shell shell = Build(p);

            Find(shell, "RulesGo").onClick.Invoke();

            Assert.That(p.SeasonRulesVersion, Is.EqualTo(OldRules));
            Assert.That(p.RulesChoicePending, Is.False);
            Assert.That(Has(shell, "RulesChoice"), Is.False);
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
        }

        [Test]
        public void ApplyNow_SwitchesTheRules_AndTheButtonFollowsThePick()
        {
            PlayerCareerSession p = MidSeasonOldRules();
            int day = p.Season.Day;
            Shell shell = Build(p);

            Find(shell, "Rule Now").onClick.Invoke();
            Assert.That(GoText(shell), Is.EqualTo("지금부터 적용"));
            Assert.That(Find(shell, "RulesGo").targetGraphic.color, Is.EqualTo(FixedPalette.Gold));
            Find(shell, "RulesGo").onClick.Invoke();

            Assert.That(p.SeasonRulesVersion, Is.EqualTo(PlayerCareerSession.NewRulesVersion));
            Assert.That(p.Season.Day, Is.EqualTo(day));
            Assert.That(Has(shell, "RulesChoice"), Is.False);
        }

        [Test]
        public void Restart_GoesThroughTheConfirmWindow_AndBackReturns()
        {
            PlayerCareerSession p = MidSeasonOldRules();
            Shell shell = Build(p);

            Find(shell, "Rule Restart").onClick.Invoke();
            Assert.That(GoText(shell), Is.EqualTo("처음부터 다시…"));
            Assert.That(Find(shell, "RulesGo").targetGraphic.color, Is.EqualTo(FixedPalette.Bad), "red for what cannot be undone");
            Find(shell, "RulesGo").onClick.Invoke();
            Assert.That(Has(shell, "RulesConfirm"), Is.True);
            Assert.That(Has(shell, "RulesChoice"), Is.False);
            Assert.That(p.SeasonRulesVersion, Is.EqualTo(OldRules), "nothing happens before the confirm");

            Find(shell, "RulesBack").onClick.Invoke();
            Assert.That(Has(shell, "RulesChoice"), Is.True);
            Assert.That(GoText(shell), Is.EqualTo("처음부터 다시…"), "the pick is kept");

            Find(shell, "RulesGo").onClick.Invoke();
            Find(shell, "RulesRestart").onClick.Invoke();
            Assert.That(p.SeasonRulesVersion, Is.EqualTo(PlayerCareerSession.NewRulesVersion));
            Assert.That(p.Season.Phase, Is.EqualTo(SeasonPhase.Preseason));
            Assert.That(Has(shell, "RulesConfirm"), Is.False);
            Assert.That(Has(shell, "RulesChoice"), Is.False);
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
        }

        [Test]
        public void MoneyHouseGearLine_DependsOnTheSeasonStartCopy()
        {
            Shell withCopy = Build(MidSeasonOldRules());
            Assert.That(Texts(withCopy), Does.Not.Contain(RulesChoiceDialog.KeepLine));
            Assert.That(Texts(withCopy).Any(t => t.Contains("번 돈 · 산 것")), Is.True);
            Find(withCopy, "Rule Restart").onClick.Invoke();
            Find(withCopy, "RulesGo").onClick.Invoke();
            Assert.That(Texts(withCopy), Does.Contain(RulesChoiceDialog.RollbackNote));
            Assert.That(Texts(withCopy).Count(t => t == "지금 그대로"), Is.EqualTo(0));
            Assert.That(Texts(withCopy).Any(t => t.Contains("(시즌 시작 때)") && t.Contains("$")), Is.True, "money goes back to the season start");
            Object.DestroyImmediate(withCopy.gameObject);

            Shell noCopy = Build(MidSeasonOldRules(noCopy: true));
            Assert.That(Texts(noCopy), Does.Contain(RulesChoiceDialog.KeepLine));
            Find(noCopy, "Rule Restart").onClick.Invoke();
            Find(noCopy, "RulesGo").onClick.Invoke();
            Assert.That(Texts(noCopy).Count(t => t == "지금 그대로"), Is.EqualTo(2), "money and house · gear rows stay");
            Assert.That(Texts(noCopy).Any(t => t.Contains(RulesChoiceDialog.KeepNote)), Is.True);
        }

        [Test]
        public void ComesBeforeTheOtherHomeDialogs()
        {
            PlayerCareerSession p = MidSeasonOldRules();
            p.Data.Jersey = p.TakenNumbers().Min();   // 이적한 팀에 같은 번호가 있는 상황
            Assert.That(p.JerseyTaken, Is.True);
            Shell shell = Build(p);

            Assert.That(Has(shell, "RulesChoice"), Is.True);
            Assert.That(Has(shell, "JerseyDialog"), Is.False);

            Find(shell, "RulesGo").onClick.Invoke();
            Assert.That(Has(shell, "JerseyDialog"), Is.True, "the next dialog shows after the choice");
        }

        [Test]
        public void SkippedVersions_AreListedNewestFirst()
        {
            Assert.That(RulesChangeNotes.Versions(SeasonRules.ThreeBalance, SeasonRules.HomeAwayForm),
                Is.EqualTo(new[] { SeasonRules.HomeAwayForm, SeasonRules.AbilityRetirement, SeasonRules.HeaveStats, SeasonRules.PositionRoles }));
            Assert.That(RulesChangeNotes.Of(SeasonRules.PositionRoles).Single().Text, Is.EqualTo(RulesChangeNotes.GenericText));

            Shell shell = Build(MidSeasonOldRules(rules: SeasonRules.ThreeBalance));
            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain($"판 {SeasonRules.HomeAwayForm}"));
            Assert.That(texts, Does.Contain($"판 {SeasonRules.PositionRoles}"));
            Assert.That(Has(shell, "MoreHint"), Is.True, "the list scrolls with the down marker");
        }

        [Test]
        public void SeasonNumber_TakesTheRightParticle()
        {
            Assert.That(RulesChoiceDialog.SeasonWithParticle(6), Is.EqualTo("6을"));
            Assert.That(RulesChoiceDialog.SeasonWithParticle(2), Is.EqualTo("2를"));
            Assert.That(RulesChoiceDialog.SeasonWithParticle(10), Is.EqualTo("10을"));
        }
    }
}
