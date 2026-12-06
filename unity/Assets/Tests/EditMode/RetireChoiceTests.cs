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
    // 작업 79 스스로 은퇴 (2026-11-21 사용자): 35세 이상이면 시즌 마무리에서 훈련 · 계약 · 면담 전에 [계속 뛴다] [은퇴한다].
    // 은퇴는 남은 계약 · FA와 상관없이 바로 은퇴 화면으로, 계속은 지금과 같다. 고르기 전에 저장했다 불러와도 다시 뜬다
    public sealed class RetireChoiceTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-retire-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
            RetireChoiceDialog.ConfirmGuardSeconds = 0f;   // 확인 창 잠금은 아래 테스트에서 따로 본다
        }

        // 확인 창의 [은퇴한다]는 [은퇴한다…]와 17px 겹친다: 뜬 직후에는 눌러도 듣지 않는다
        [Test]
        public void ConfirmRetire_IgnoresPressesRightAfterTheConfirmStepOpens()
        {
            RetireChoiceDialog.ConfirmGuardSeconds = 60f;
            RetireChoiceDialog.NoteStep(false);
            Assert.That(RetireChoiceDialog.ConfirmLocked, Is.False, "the choice step has no lock");
            RetireChoiceDialog.NoteStep(true);
            Assert.That(RetireChoiceDialog.ConfirmLocked, Is.True, "a fast second press lands inside the lock");
            RetireChoiceDialog.NoteStep(true);
            Assert.That(RetireChoiceDialog.ConfirmLocked, Is.True, "redrawing the confirm step does not restart or end the lock");
            RetireChoiceDialog.ConfirmGuardSeconds = 0f;
            Assert.That(RetireChoiceDialog.ConfirmLocked, Is.False);
            RetireChoiceDialog.NoteStep(false);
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

        // 그 나이(능력치 75)로 시즌을 끝까지 치른 커리어 (아직 마무리 전, 시상식 확인)
        private static PlayerCareerSession Finished(int age)
        {
            Basketball.Sim.Data.DataPack pack = UnityPackLoader.Load("fictional");
            Basketball.Sim.Finance.LeagueRules rules = UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId);
            PlayerCareerSession fresh = PlayerCareerSession.NewCareer(pack, rules, new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, Games);
            Basketball.Sim.Saves.SaveGame save = fresh.ToSave();
            Age(save.Season.StartLeague, fresh.MyId, age);
            if (save.Season.State != null) Age(save.Season.State.League, fresh.MyId, age);
            PlayerCareerSession p = PlayerCareerSession.FromSave(save, fresh.Data, pack, rules);
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            return p;
        }

        private static void Age(Basketball.Sim.Saves.LeagueSave league, int id, int age)
        {
            foreach (Basketball.Sim.Saves.PlayerSave pl in league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).Where(x => x.Id == id))
            {
                pl.Age = age;
                pl.Ratings = Enumerable.Repeat(75, pl.Ratings.Length).ToArray();
                pl.Potential = 75;
            }
        }

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, OffseasonCampTests.Pages());

        private static bool Has(Component root, string name) => root.GetComponentsInChildren<Button>().Any(b => b.name == name);

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static bool DialogShown(Shell shell) => shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == RetireChoiceDialog.Name);

        [Test]
        public void At35_FinishSeasonAsksFirst_AndRetireSkipsTheCampContractAndMeeting_EvenWithYearsLeft()
        {
            PlayerCareerSession p = Finished(35);
            Assume.That(p.RetiresAfterThisSeason, Is.False);
            Assert.That(p.ContractYearsAfterThisSeason, Is.GreaterThan(0), "still under contract");
            Shell shell = Build(p);

            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome), "the question comes before the paid camp");
            Assert.That(DialogShown(shell), Is.True);
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text), Does.Contain("은퇴를 생각합니다"));
            Assert.That(p.Year, Is.EqualTo(1));

            Find(shell.Canvas, RetireChoiceDialog.AskName).onClick.Invoke();
            Assert.That(Has(shell.Canvas, RetireChoiceDialog.ConfirmName), Is.True, "retiring asks to confirm (it cannot be undone)");
            Assert.That(p.Retired, Is.False);
            Find(shell.Canvas, RetireChoiceDialog.BackName).onClick.Invoke();
            Assert.That(Has(shell.Canvas, RetireChoiceDialog.ContinueName), Is.True, "back to the choice");

            Find(shell.Canvas, RetireChoiceDialog.AskName).onClick.Invoke();
            Find(shell.Canvas, RetireChoiceDialog.ConfirmName).onClick.Invoke();
            Assert.That(p.Retired, Is.True);
            Assert.That(shell.Current, Is.EqualTo(Page.Retirement));
            Assert.That(p.Data.Seasons.Count, Is.EqualTo(1), "this season is in the career record");
        }

        private static RectTransform Window(Shell shell) =>
            (RectTransform)shell.Canvas.GetComponentsInChildren<Transform>().First(t => t.name == RetireChoiceDialog.Name);

        private static string[] Texts(Shell shell) => shell.Canvas.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static Rect ScreenRect(Component c)
        {
            var corners = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // 2026-11-21 확정 시안: ① 960 × 540, 긴 설명 없이 두 선택 칸 (계속 뛴다 / 은퇴한다), 계약 줄은 칸 안으로
        [Test]
        public void ChoiceDialog_TwoBlocks_ContractInsideTheBlocks_NoLongSentence()
        {
            PlayerCareerSession p = Finished(36);
            int left = p.ContractYearsAfterThisSeason;
            Assume.That(left, Is.GreaterThan(0));
            Shell shell = Build(p);
            shell.PlayerFinishSeason();

            Assert.That(Window(shell).rect.size, Is.EqualTo(new Vector2(960f, 540f)));
            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain("오프시즌으로 넘어갑니다"));
            Assert.That(texts, Does.Contain($"계약 {left}년 남음"));
            Assert.That(texts, Does.Contain("이번 시즌을 끝으로 코트를 떠납니다"));
            Assert.That(texts, Does.Contain($"남은 계약 {left}년은 없어집니다"));
            Assert.That(texts.Any(t => t.StartsWith("계속 뛰면")), Is.False, "the long explanation is gone");
            Assert.That(texts.Count(t => t == "계속 뛴다"), Is.EqualTo(2), "block title + gold button");
            Assert.That(ScreenRect(Find(shell.Canvas, RetireChoiceDialog.AskName)).center.x,
                Is.GreaterThan(ScreenRect(Find(shell.Canvas, RetireChoiceDialog.ContinueName)).center.x), "continue left, retire right");
        }

        // ② 960 × 590: "되돌릴 수 없음" · "정말 은퇴한다" · 네 줄 · [돌아가기] [은퇴한다]. [은퇴한다]는 ①의 [은퇴한다…] 자리에 오지 않는다
        [Test]
        public void ConfirmDialog_FourLines_AndTheRetireButtonIsNotWhereAskWas()
        {
            PlayerCareerSession p = Finished(36);
            int left = p.ContractYearsAfterThisSeason;
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Rect ask = ScreenRect(Find(shell.Canvas, RetireChoiceDialog.AskName));
            Find(shell.Canvas, RetireChoiceDialog.AskName).onClick.Invoke();

            Assert.That(Window(shell).rect.size, Is.EqualTo(new Vector2(960f, 590f)));
            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain("되돌릴 수 없음"));
            Assert.That(texts, Does.Contain("정말 은퇴하시겠습니까?"));
            Assert.That(texts, Is.SupersetOf(new[] { "되돌릴 수 없습니다", "이 커리어는 이번 시즌으로 끝납니다", $"남은 계약 {left}년은 없어집니다", "은퇴식과 커리어 기록으로 넘어갑니다" }));
            Assert.That(ask.Contains(ScreenRect(Find(shell.Canvas, RetireChoiceDialog.ConfirmName)).center), Is.False);
            Assert.That(p.Retired, Is.False);
        }

        // 계약이 이번 시즌으로 끝나면 (FA) · 소속 팀이 없으면: "0년" 대신 계약 줄을 바꾸거나 뺀다
        [Test]
        public void ContractWording_FaAndTeamless_NeverSayZeroYears()
        {
            Assert.That(RetireChoiceDialog.ContinueNote(true, 2), Is.EqualTo("계약 2년 남음"));
            Assert.That(RetireChoiceDialog.LostContractNote(true, 2), Is.EqualTo("남은 계약 2년은 없어집니다"));
            Assert.That(RetireChoiceDialog.ContinueNote(true, 0), Is.EqualTo("이번 시즌으로 계약이 끝납니다 (FA)"));
            Assert.That(RetireChoiceDialog.LostContractNote(true, 0), Is.Null);
            Assert.That(RetireChoiceDialog.ContinueNote(false, 0), Is.EqualTo("소속 팀 없음"));
            Assert.That(RetireChoiceDialog.LostContractNote(false, 3), Is.Null);
            Assert.That(RetireChoiceDialog.ConfirmLines(true, 2).Length, Is.EqualTo(4));
            Assert.That(RetireChoiceDialog.ConfirmLines(true, 0),
                Is.EqualTo(new[] { "되돌릴 수 없습니다", "이 커리어는 이번 시즌으로 끝납니다", "은퇴식과 커리어 기록으로 넘어갑니다" }));
        }

        [Test]
        public void At34_NoQuestion_TheCampOpensAsBefore()
        {
            PlayerCareerSession p = Finished(34);
            Assert.That(p.RetireChoiceOpen, Is.False);
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.OffseasonCamp));
            Assert.That(DialogShown(shell), Is.False);
        }

        [Test]
        public void Continue_GoesOnToTheCamp_AndIsNotAskedAgainThisSeason()
        {
            PlayerCareerSession p = Finished(36);
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Assert.That(DialogShown(shell), Is.True);

            Find(shell.Canvas, RetireChoiceDialog.ContinueName).onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.OffseasonCamp), "continue proceeds as today");
            Assert.That(p.RetireChoiceDone, Is.True);
            Assert.That(p.RetiringThisSeason, Is.False);

            shell.Navigate(Page.PlayerHome);
            Assert.That(DialogShown(shell), Is.False, "once per season end");
            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.OffseasonCamp));
            Find(shell.Canvas, "CampSkip").onClick.Invoke();
            Assert.That(p.Retired, Is.False);
            Assert.That(p.Year, Is.EqualTo(2));
        }

        [Test]
        public void SavedBeforeChoosing_TheQuestionComesBackOnLoad()
        {
            PlayerCareerSession p = Finished(35);
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Assert.That(p.RetireAskOpen, Is.True);
            SaveSlots.Save(1, p);
            Object.DestroyImmediate(shell.gameObject);

            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);
            Assert.That(loaded.RetireAskOpen, Is.True);
            Shell again = Build(loaded);
            Assert.That(again.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(DialogShown(again), Is.True, "the dialog shows again until a choice is made");
        }

        [Test]
        public void ForcedRetiringSeason_IsNotAsked()
        {
            PlayerCareerSession p = Finished(41);
            Assume.That(p.RetiresAfterThisSeason, Is.True);
            Assert.That(p.RetireChoiceOpen, Is.False);
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Assert.That(p.Retired, Is.True);
            Assert.That(shell.Current, Is.EqualTo(Page.Retirement));
        }
    }
}
