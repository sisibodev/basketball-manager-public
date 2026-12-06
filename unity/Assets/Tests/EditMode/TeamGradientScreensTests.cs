using System.IO;
using System.Linq;
using Basketball.Sim.Game;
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
    // 팀 주 색 → 보조 색 (인계 2026-11-15 6 · 7장): 홈 다음 경기 칸의 사선 띠, 스타팅 화면 배경과 보조 색 테두리
    public sealed class TeamGradientScreensTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-team-gradient-" + System.Guid.NewGuid().ToString("N"));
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

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, Games);

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static string[] Names(Component root) => root.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();

        // 다음 경기 칸: 칸 전체 팀 색 번짐(TeamGlow)과 "@" · "vs"가 없고, 팀명 줄이 "/" 사선으로 맞닿는 두 반이다
        [Test]
        public void NextCard_HasTwoSlantedHalves_AndNoGlowOrAt()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.PlayerHome);

            Transform card = shell.Canvas.GetComponentsInChildren<Transform>().First(t => t.name == "Next" && t.GetComponentInChildren<SeamGraphic>() != null);
            Assert.That(Names(card), Has.None.EqualTo("GlowMine").And.None.EqualTo("GlowOpp").And.None.EqualTo("Vs"));
            Assert.That(card.GetComponentsInChildren<Text>().Select(t => t.text), Has.None.EqualTo("@").And.None.EqualTo("vs"));

            SeamGraphic mine = card.GetComponentsInChildren<SeamGraphic>().Single(g => g.name == "MatchMine");
            SeamGraphic theirs = card.GetComponentsInChildren<SeamGraphic>().Single(g => g.name == "MatchTheirs");
            Assert.That(mine.Right, Is.False);
            Assert.That(theirs.Right, Is.True);
            Assert.That(mine.TopX, Is.GreaterThan(mine.BottomX), "\"/\": the top leans right");
            Assert.That(mine.TopX, Is.EqualTo(theirs.TopX));
            Assert.That(mine.BottomX, Is.EqualTo(theirs.BottomX), "the halves meet on the same line");
            Assert.That(mine.To, Is.EqualTo(TeamAccents.Secondary(p.Team.Identity).Value), "the seam side is the secondary colour");
            Assert.That(Names(card), Does.Contain("Mine Mark").And.Contain("Their Mark").And.Contain("Mine Name").And.Contain("Their Record"));
        }

        // 배치 7종 모두: 배경 한 장, 등번호 원은 주 색 채움 + 보조 색 테두리, 팀 마크 둘레 보조 색, VS 옆 줄은 팀마다 두 줄. VS 판은 금색 그대로
        [TestCase(IntroPattern.Mirror)]
        [TestCase(IntroPattern.Stack)]
        [TestCase(IntroPattern.Diagonal)]
        [TestCase(IntroPattern.Slant)]
        [TestCase(IntroPattern.Formation)]
        [TestCase(IntroPattern.Wedge)]
        [TestCase(IntroPattern.Matchup)]
        public void Intro_UsesSecondaryColourBorders_InEveryPattern(IntroPattern pattern)
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            game.ShowIntro(pattern, IntroMotion.FromCenter);
            game.SettleIntro();

            Image back = game.Hud.GetComponentsInChildren<Image>().Single(i => i.name == "IntroTeamColor");
            Assert.That(back.sprite, Is.Not.Null);
            Assert.That(Names(game.Hud), Has.None.EqualTo("IntroAwayColor"), "one sheet for both teams");

            var rows = game.Hud.GetComponentsInChildren<RectTransform>().Where(r => r.name.StartsWith("IntroRow ")).ToList();
            Assert.That(rows.Count, Is.EqualTo(10));
            foreach (RectTransform row in rows)
            {
                int id = int.Parse(row.name.Substring("IntroRow ".Length));
                TeamBox box = game.Result.Home.Lines.Any(l => l.Player.Id == id) ? game.Result.Home : game.Result.Away;
                Color ring = TeamAccents.Secondary(box.Team.Identity).Value;
                Image number = row.GetComponentsInChildren<Image>().First(i => i.name == "Number");
                Assert.That(number.color, Is.EqualTo(ring), "secondary-colour border");
                Assert.That(number.transform.Find("Fill"), Is.Not.Null, "main-colour fill inside");
            }
            Assert.That(Names(game.Hud).Count(n => n == "BadgeRing"), Is.EqualTo(2));
            Assert.That(Names(game.Hud), Does.Contain("LeftStripeOuter").And.Contain("RightStripeOuter"));
            Graphic plate = game.Hud.GetComponentsInChildren<StripeGraphic>().Single(g => g.name == "Plate");
            Assert.That(plate.color, Is.EqualTo(ThemeSettings.Current.Gold), "the VS plate stays gold");
        }

        // 줄형 · 카드형 칸에는 팀 색 띠 옆 보조 색 선
        [TestCase(IntroPattern.Mirror)]
        [TestCase(IntroPattern.Stack)]
        [TestCase(IntroPattern.Diagonal)]
        [TestCase(IntroPattern.Slant)]
        public void Intro_RowsHaveASecondaryLineBesideTheBand(IntroPattern pattern)
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            MyGameScreen game = shell.PlayerPlayNextGame();
            game.ShowIntro(pattern, IntroMotion.FromCenter);
            game.SettleIntro();

            Assert.That(Names(game.Hud).Count(n => n == "BandRing"), Is.EqualTo(10));
        }

        // 배경: 그 팀 끝은 주 색 쪽, 가운데는 어두운 색 (좌우 · 위아래 · 대각선)
        [TestCase(IntroPattern.Mirror)]
        [TestCase(IntroPattern.Stack)]
        [TestCase(IntroPattern.Diagonal)]
        public void IntroBackground_StartsAtTheMainColourAndDarkensToTheMiddle(IntroPattern pattern)
        {
            Sprite sprite = MyGameScreen.GradientOf(pattern, (Color.red, Color.blue), (Color.green, Color.yellow));
            Texture2D tex = sprite.texture;
            int n = tex.width - 1, half = n / 2;
            (int x, int y) mineEdge = pattern == IntroPattern.Mirror ? (0, half) : pattern == IntroPattern.Stack ? (half, n) : (0, n);   // y = n이 위
            (int x, int y) theirEdge = pattern == IntroPattern.Mirror ? (n, half) : pattern == IntroPattern.Stack ? (half, 0) : (n, 0);

            Color mine = tex.GetPixel(mineEdge.x, mineEdge.y), theirs = tex.GetPixel(theirEdge.x, theirEdge.y), middle = tex.GetPixel(half, half);
            Assert.That(mine.r, Is.GreaterThan(0.8f));
            Assert.That(mine.g, Is.LessThan(0.2f));
            Assert.That(theirs.g, Is.GreaterThan(0.8f));
            Assert.That(theirs.r, Is.LessThan(0.2f));
            Assert.That(middle.r + middle.g + middle.b, Is.LessThan(0.5f), "dark in the middle");
            // 페이즈 55 A안: 뒤의 홈 구장 코트가 비친다 — 가운데도 다 덮지 않고(약 .82), 팀 끝은 더 많이 비친다(약 .60)
            Assert.That(middle.a, Is.InRange(0.75f, 0.9f), "the court shows a little even in the middle");
            Assert.That(mine.a, Is.InRange(0.5f, 0.7f), "the court shows through at the team edge");
        }
    }
}
