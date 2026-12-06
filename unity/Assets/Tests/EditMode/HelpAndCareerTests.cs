using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 1년 차 계약금, 커리어 최고 경기·커리어 하이, 도움말
    public sealed class HelpAndCareerTests
    {
        private const int Games = 20;
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("TestCamera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) Object.DestroyImmediate(c.gameObject);
            Object.DestroyImmediate(_camera.gameObject);
        }

        private static PlayerCareerSession NewCareer(ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);

        // 신인은 팀에 따라 거의 못 뛰기도 한다: 내 선수가 뛰는 경기가 나오는 시드를 찾는다
        private static PlayerCareerSession CareerWhereIPlayed()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                PlayerCareerSession p = NewCareer(seed);
                for (int i = 0; i < Games; i++)
                {
                    if (p.PlayNextGame() == null) break;
                    if (p.Data.BestGame != null) return p;
                }
            }
            Assert.Fail("my player never played");
            return null;
        }

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static string[] Texts(Canvas canvas) => canvas.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();

        private static Button Find(Canvas canvas, string name) => canvas.GetComponentsInChildren<Button>(true).First(b => b.name == name);

        [Test]
        public void SigningBonus_BuysOneRoom_AndOneGear_AndNothingElse()
        {
            PlayerCareerSession p = NewCareer();

            Assert.That(p.Data.Money, Is.EqualTo(MyHouse.Tiers[0].Price + MyHouse.GearPrice));
            Assert.That(p.StarterHint, Does.Contain("원룸"));

            Assert.That(p.BuyNextHouse(), Is.True);
            Assert.That(p.StarterHint, Does.Contain("훈련 도구"));

            Assert.That(p.BuyGear(p.Drills[0]), Is.True);
            Assert.That(p.Data.Money, Is.EqualTo(0));
            Assert.That(p.IsGearPlaced(p.Drills[0]), Is.True, "the first room has a free slot");
            Assert.That(p.StarterHint, Is.Null, "the guide ends once both are bought");
        }

        [Test]
        public void Home_ShowsTheStarterHint_ThatOpensMyHouse()
        {
            Shell shell = Build(NewCareer());

            Find(shell.Canvas, "StarterHint").onClick.Invoke();

            Assert.That(shell.Current, Is.EqualTo(Page.MyHouse));
        }

        [Test]
        public void BestGame_AndHighGames_AreKept()
        {
            PlayerCareerSession p = CareerWhereIPlayed();

            Assert.That(p.Data.CareerBestGame, Is.GreaterThan(0));
            Assert.That(p.Data.CareerHighGames.Length, Is.EqualTo(p.Data.CareerHighs.Length));
            for (int i = 0; i < p.Data.CareerHighs.Length; i++)
            {
                if (p.Data.CareerHighs[i] > 0) Assert.That(p.Data.CareerHighGames[i], Does.StartWith("시즌 1 · vs "));
            }
            Assert.That(GameSummary.Build(KeptGames.Open(p.Data.BestGame), p.MyId).MyLine, Is.Not.Null, "the kept game opens with my line");
        }

        [Test]
        public void CareerPage_ShowsBestGameAndHighs_AndTheSummaryComesBack()
        {
            PlayerCareerSession p = CareerWhereIPlayed();
            Shell shell = Build(p);

            shell.Navigate(Page.CareerRecord);

            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain("커리어 최고 경기"));
            Assert.That(texts, Does.Contain("커리어 하이"));
            Assert.That(texts, Does.Contain("3점 성공"));

            Find(shell.Canvas, "BestSummary").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Result));

            shell.LeaveResult();
            Assert.That(shell.Current, Is.EqualTo(Page.CareerRecord), "continue returns to the career page");

            shell.ShowResult(p.LastResult, 0);
            shell.LeaveResult();
            Assert.That(shell.Current, Is.EqualTo(shell.HomePage), "a normal summary still goes home");
        }

        [Test]
        public void CareerPage_FromAnOldSave_ShowsEmptyBestGame_WithoutFailing()
        {
            PlayerCareerSession p = NewCareer();
            p.Data.CareerBestGame = 300;
            p.Data.CareerHighs = new[] { 30, 10, 8, 3, 2, 5 };
            Shell shell = Build(p);

            shell.Navigate(Page.CareerRecord);

            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain("최고 경기 기록을 새로 세우면 그 경기가 여기에 남습니다"));
            Assert.That(texts, Does.Contain("지난 기록"));
            Assert.That(texts, Does.Contain("30"));
        }

        [Test]
        public void TacticCards_OurTeamOnTheLeftHalf_TheirsOnTheRightHalf()
        {
            Assert.That(MyGameScreen.PopupCenterX(GameResult.HomeSide, GameResult.HomeSide), Is.LessThan(MyGameScreen.PopupCenterX(GameResult.AwaySide, GameResult.HomeSide)));
            Assert.That(MyGameScreen.PopupCenterX(GameResult.AwaySide, GameResult.AwaySide), Is.LessThan(MyGameScreen.PopupCenterX(GameResult.HomeSide, GameResult.AwaySide)), "ours stays left when we are away");
        }

        [Test]
        public void GameDetails_ShowEachPlayersOverall()
        {
            PlayerCareerSession p = CareerWhereIPlayed();
            Shell shell = Build(p);
            GameResult best = KeptGames.Open(p.Data.BestGame);
            shell.ShowPastResult(best, Page.CareerRecord);

            shell.Navigate(Page.Details);

            Assert.That(Texts(shell.Canvas), Does.Contain("종합"));
            Assert.That(Texts(shell.Canvas), Does.Contain(Ovr.Scale(GameSummary.Build(best, p.MyId).MyLine.Player.Ovr).ToString()));
        }

        [Test]
        public void HelpRatings_ExplainEveryRating_WithoutNumbers()
        {
            (string name, string role)[] items = HelpPage.Ratings.SelectMany(g => g.items).ToArray();

            Assert.That(items.Length, Is.EqualTo(RatingIds.Count));
            foreach ((string name, string role) in items)
            {
                Assert.That(role, Does.StartWith("높으면 "), name);
                string withoutThree = role.Replace("3점", "");   // 3점슛은 능력치 이름이다
                Assert.That(withoutThree.Any(char.IsDigit), Is.False, $"{name}: {role}");
            }
        }

        [Test]
        public void HelpPage_OpensFromTheMenu_AndEveryTabDraws()
        {
            Shell shell = Build(NewCareer());

            Find(shell.Canvas, "Menu 도움말").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.Help));
            Assert.That(Texts(shell.Canvas), Does.Contain("멘탈"));

            Find(shell.Canvas, "HelpTab Cards").onClick.Invoke();
            Assert.That(Texts(shell.Canvas), Does.Contain(TacticCatalog.Get(TacticCardId.ZoneDefense).Name));

            Find(shell.Canvas, "HelpTab Skills").onClick.Invoke();
            Assert.That(Texts(shell.Canvas).Any(t => t.Contains("딥 쓰리")), Is.True);

            Find(shell.Canvas, "HelpTab Growth").onClick.Invoke();
            Assert.That(Texts(shell.Canvas), Does.Contain("집과 훈련 도구"));

            Find(shell.Canvas, "HelpTab Tips").onClick.Invoke();
            Assert.That(Texts(shell.Canvas), Does.Contain("돈과 집"));
        }
    }
}
