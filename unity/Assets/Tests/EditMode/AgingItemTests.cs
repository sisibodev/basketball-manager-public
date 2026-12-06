using System.Collections.Generic;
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
    // 노화 관리: 개막 전 28세 이상이면 내 선수 홈 띠 → 노화 관리 화면에서 산다. 그 시즌 뒤 오프시즌 한 번만 하락이 줄고, 옆 파일에 남는다
    public sealed class AgingItemTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-aging-tests-" + System.Guid.NewGuid().ToString("N"));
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

        // 개막 전 커리어. age를 주면 세이브를 고쳐 내 선수를 그 나이(능력치 75)로 다시 불러온다
        private static PlayerCareerSession Career(int age = 0)
        {
            Basketball.Sim.Data.DataPack pack = UnityPackLoader.Load("fictional");
            Basketball.Sim.Finance.LeagueRules rules = UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId);
            PlayerCareerSession p = PlayerCareerSession.NewCareer(pack, rules, new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, Games);
            if (age <= 0) return p;
            Basketball.Sim.Saves.SaveGame save = p.ToSave();
            Age(save.Season.StartLeague, p.MyId, age);
            if (save.Season.State != null) Age(save.Season.State.League, p.MyId, age);
            return PlayerCareerSession.FromSave(save, p.Data, pack, rules);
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

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static bool Has(Component root, string name) => root.GetComponentsInChildren<Button>().Any(b => b.name == name);

        private static int Drop(int[] before, Player after) => Enumerable.Range(0, before.Length).Sum(i => Mathf.Max(0, before[i] - after.Ratings[(RatingId)i]));

        [Test]
        public void HomeStrip_ShowsOnlyBeforeTheOpener_ForTwentyEightAndOlder()
        {
            Shell young = Build(Career());
            Assert.That(Has(young.Canvas, "AgingCare"), Is.False, "a rookie does not see aging care");
            Object.DestroyImmediate(young.gameObject);

            PlayerCareerSession p = Career(28);
            p.Data.Money = 0;   // 1년 차 집 안내(StarterHint)가 띠를 차지하지 않게
            Shell shell = Build(p);
            Assert.That(p.AgingCareOpen, Is.True);
            Assert.That(Has(shell.Canvas, "AgingCare"), Is.True);
            Find(shell.Canvas, "AgingCare").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.AgingCare));

            // 2026-11-19 사용자: 시즌이 끝날 때까지 산다 (효과는 그 시즌 뒤 오프시즌)
            p.SimulateDay();
            Assert.That(p.AgingCareOpen, Is.True, "still open after the opener");
            shell.Navigate(Page.PlayerHome);
            Assert.That(Has(shell.Canvas, "AgingCare"), Is.True);
            p.Data.Money = 50_000_000;
            Assert.That(p.BuyAgingCare(AgingCareTier.Recovery), Is.True, "can buy mid-season");
        }

        // 2026-11-19 사용자: 41세 시즌 뒤 계약 · 면담까지 하고 은퇴했다 → 은퇴할 시즌이면 시즌 마무리에서 바로 은퇴
        [Test]
        public void RetiringSeason_SkipsTheCampOffersAndMeeting()
        {
            PlayerCareerSession p = Career(41);
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            Assert.That(p.RetiresAfterThisSeason, Is.True, "turns 42 in the offseason");
            Shell shell = Build(p);
            shell.PlayerFinishSeason();
            Assert.That(p.Retired, Is.True);
            Assert.That(shell.Current, Is.EqualTo(Page.Retirement));
        }

        // 부상 재활 화면 (2026-11-19 사용자): 다치지 않았을 때도 열리고, 살 수 없다
        [Test]
        public void RehabPage_Renders_AndCannotBuyWhenHealthy()
        {
            PlayerCareerSession p = Career(30);
            Dictionary<Page, IPage> pages = OffseasonCampTests.Pages();
            pages[Page.Rehab] = new RehabPage();
            Shell shell = Shell.BuildPlayer(_camera, p, pages);
            shell.Navigate(Page.Rehab);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "Rehab 30"), Is.True);
            Assert.That(p.CanBuyRehab(PlayerCareerSession.RehabTiers[0]), Is.False);
            Assert.That(p.RehabOpen, Is.False);
        }

        // 2026-11-17 사용자: 추천에 안 뜨면 볼 곳이 없었다 → 내 집에 상시 메뉴 (시즌 중에도 들어가 상태를 보고, 돌아가면 내 집)
        [Test]
        public void MyHouse_AlwaysLinksToAgingCare_AndComesBack()
        {
            PlayerCareerSession p = Career(30);
            Shell shell = Build(p);
            p.SimulateDay();
            shell.Navigate(Page.MyHouse);
            Assert.That(Has(shell.Canvas, "AgingCareLink"), Is.True);
            Text status = shell.Canvas.GetComponentsInChildren<Text>().First(t => t.name == "AgingCareStatus");
            Assert.That(status.text, Does.Contain("지금 살 수 있습니다"));
            Find(shell.Canvas, "AgingCareLink").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.AgingCare));
            Find(shell.Canvas, "Back").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.MyHouse));
        }

        [Test]
        public void Buying_ChargesTheMoney_OncePerSeason()
        {
            PlayerCareerSession p = Career(30);
            p.Data.Money = 20_000_000;
            Shell shell = Build(p);
            shell.Navigate(Page.AgingCare);

            long price = p.AgingCarePrice(AgingCareTier.Recovery);
            Assert.That(price, Is.EqualTo(AgingCare.Price(AgingCareTier.Recovery, p.MySalary, gentleAging: true)), "priced on this season's salary");
            Assert.That(Find(shell.Canvas, "AgingBuy Recovery").GetComponentInChildren<Text>().text, Does.Contain(Labels.Money(price)));
            Find(shell.Canvas, "AgingBuy Recovery").onClick.Invoke();
            Assert.That(p.ActiveAgingCare, Is.EqualTo(AgingCareTier.Recovery));
            Assert.That(p.Data.Money, Is.EqualTo(20_000_000 - price));
            Assert.That(p.MyDeclinePct, Is.EqualTo(85));
            Assert.That(Find(shell.Canvas, "AgingBuy MedicalStaff").interactable, Is.False, "one item per season");
            Assert.That(p.BuyAgingCare(AgingCareTier.MedicalStaff), Is.False);
            Assert.That(p.Data.Money, Is.EqualTo(20_000_000 - price));
        }

        [Test]
        public void Prices_FollowMySalary_WithFloors()
        {
            PlayerCareerSession p = Career(30);
            Assert.That(p.MySalary, Is.GreaterThan(0));
            Assert.That(p.AgingCarePrice(AgingCareTier.Recovery), Is.EqualTo(AgingCare.Price(AgingCareTier.Recovery, p.MySalary, gentleAging: true)));
            Assert.That(p.AgingCarePrice(AgingCareTier.Recovery), Is.GreaterThanOrEqualTo(1_500_000L), "floor (rule 34)");
            Assert.That(p.AgingCarePrice(AgingCareTier.MedicalStaff), Is.GreaterThanOrEqualTo(4_000_000L), "floor (rule 34)");
            Assert.That(AgingCare.Price(AgingCareTier.MedicalStaff, 50_000_000), Is.EqualTo(10_000_000L));
        }

        [Test]
        public void CannotBuy_WithoutMoney_OrWhenTooYoung()
        {
            PlayerCareerSession poor = Career(30);
            poor.Data.Money = 1_000_000;
            Assert.That(poor.CanBuyAgingCare(AgingCareTier.Recovery), Is.False);

            PlayerCareerSession young = Career(27);
            young.Data.Money = 20_000_000;
            Assert.That(young.AgingCareOpen, Is.False);
            Assert.That(young.BuyAgingCare(AgingCareTier.MedicalStaff), Is.False);
            Assert.That(young.ActiveAgingCare, Is.EqualTo(AgingCareTier.None));
        }

        [Test]
        public void TheItem_SoftensTheNextOffseasonOnly()
        {
            PlayerCareerSession plain = Career(32);
            PlayerCareerSession cared = Career(32);
            cared.Data.Money = 20_000_000;
            Assert.That(cared.BuyAgingCare(AgingCareTier.MedicalStaff), Is.True);
            Assert.That(cared.NextSeason(cared.Me).Ratings.ToArray(), Is.EqualTo(cared.PreviewAging(AgingCareTier.MedicalStaff).Ratings.ToArray()));

            while (!plain.IsFinished) plain.SimulateDay();
            while (!cared.IsFinished) cared.SimulateDay();
            int[] plainBefore = plain.Me.Ratings.ToArray(), caredBefore = cared.Me.Ratings.ToArray();
            Assume.That(plain.FinishSeason(), Is.False);
            Assume.That(cared.FinishSeason(), Is.False);

            Assert.That(Drop(caredBefore, cared.Me), Is.LessThan(Drop(plainBefore, plain.Me)));
            Assert.That(cared.ActiveAgingCare, Is.EqualTo(AgingCareTier.None), "one season only: buy again next year");
            Assert.That(cared.Data.AgingItem, Is.EqualTo(AgingCareTier.None));
            Assert.That(cared.MyDeclinePct, Is.EqualTo(100));
        }

        [Test]
        public void SaveData_RoundTrips_AndOldFilesHaveNoItem()
        {
            var data = new PlayerSaveData { MyPlayerId = 3, Money = 5_000_000, AgingItem = AgingCareTier.MedicalStaff, AgingItemYear = 9 };
            Directory.CreateDirectory(_root);
            foreach (string ext in new[] { ".sav", ".json" })
            {
                string path = Path.Combine(_root, "slot1.player" + ext);
                UnitySaveFile.WriteData(path, data);
                PlayerSaveData back = UnitySaveFile.ReadData<PlayerSaveData>(path);
                Assert.That(back.AgingItem, Is.EqualTo(AgingCareTier.MedicalStaff), ext);
                Assert.That(back.AgingItemYear, Is.EqualTo(9), ext);
            }

            string old = Path.Combine(_root, "old.player.json");
            File.WriteAllText(old, "{\"myPlayerId\":3,\"money\":5000000}");
            PlayerSaveData legacy = UnitySaveFile.ReadData<PlayerSaveData>(old);
            Assert.That(legacy.AgingItem, Is.EqualTo(AgingCareTier.None));
            Assert.That(legacy.AgingItemYear, Is.EqualTo(0));
        }
    }
}
