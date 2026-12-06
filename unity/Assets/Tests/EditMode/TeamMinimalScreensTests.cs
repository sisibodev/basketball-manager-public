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
    // 팀 색 최소 규칙(2026-11-16, 시안 P54 · P55)을 실제 화면에서: 왼쪽 메뉴 금색 알약 · 먹색 보유 자금 칸,
    // 홈 다음 경기 칸 팀 띠(아래 칸 · 버튼과 같은 폭의 둥근 띠), 내 집 이사 버튼(등급 칸과 같은 줄 · 높이, 모자란 금액은 말풍선)
    public sealed class TeamMinimalScreensTests
    {
        private const int Games = 20;
        private string _root;
        private string _previousTheme;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-team-minimal-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _previousTheme = ThemeSettings.Selected;
            ThemeSettings.Set(TeamColorTheme.Name);
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            ThemeSettings.Set(_previousTheme);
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

        private static RectTransform Named(Component root, string name) =>
            root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == name);

        private static RectTransform Named(Component root, string name, Transform under) =>
            root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == name && r.IsChildOf(under));

        [Test]
        public void LeftMenu_PickedItemIsAGoldPill_MoneyCardIsInk_AndNoEdgeLine()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.PlayerHome);
            Assume.That(shell.T.TeamMinimal, Is.True, "the career's team has colors");

            RectTransform side = Named(shell.Canvas, "Sidebar");
            Assert.That(side.GetComponent<Image>().color, Is.EqualTo(shell.T.Side), "the menu background keeps the team color");
            Assert.That(Named(shell.Canvas, "Active", side).GetComponent<Image>().color, Is.EqualTo(FixedPalette.Gold), "picked item: gold pill");
            Assert.That(Named(shell.Canvas, "MenuLabel 내 선수", side).GetComponent<Text>().color, Is.EqualTo(FixedPalette.OnGold));
            Assert.That(side.GetComponentsInChildren<Transform>(true).Any(x => x.name == "SideEdge"), Is.False, "no menu edge line");

            RectTransform money = Named(shell.Canvas, "Money", side);
            Assert.That(money.GetComponent<Image>().color, Is.EqualTo(FixedPalette.Ink), "money card: ink for every team");
            Assert.That(money.GetComponent<Outline>(), Is.Not.Null, "thin light border on the ink card");
            Assert.That(money.Find("Value").GetComponent<Text>().color, Is.EqualTo(FixedPalette.Gold), "gold number");
        }

        [Test]
        public void HomeNextCard_TeamBand_IsARoundedBand_AsWideAsTheCellsAndButtons()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Build(p);
            shell.Navigate(Page.PlayerHome);
            Assume.That(shell.T.TeamMinimal, Is.True, "the career's team has colors");

            RectTransform card = shell.Canvas.GetComponentsInChildren<RectTransform>().First(r => r.name == "Next" && r.GetComponentInChildren<SeamGraphic>() != null);
            Assert.That(card.GetComponent<Image>().color, Is.EqualTo(FixedPalette.Ink), "next-game card is ink");
            Assert.That(card.Find("Edge"), Is.Null, "no top stripe on the ink card");

            RectTransform band = card.Find("MatchBand") as RectTransform;
            Assert.That(band, Is.Not.Null);
            RectTransform role = card.Find("Role") as RectTransform;
            RectTransform simDay = card.Find("SimDay") as RectTransform;
            float bandLeft = band.anchoredPosition.x, bandRight = bandLeft + band.sizeDelta.x;
            Assert.That(bandLeft, Is.EqualTo(role.anchoredPosition.x).Within(0.01f), "left edge lines up with the cells below");
            Assert.That(bandLeft, Is.EqualTo(simDay.anchoredPosition.x).Within(0.01f), "and with the buttons");
            Assert.That(bandRight, Is.EqualTo(simDay.anchoredPosition.x + simDay.sizeDelta.x).Within(0.01f), "right edge too");
            Assert.That(bandLeft, Is.GreaterThan(0f), "not edge to edge any more");

            Mask mask = band.GetComponent<Mask>();
            Assert.That(mask, Is.Not.Null, "the slanted halves are clipped to the rounded band");
            Assert.That(mask.showMaskGraphic, Is.False);
            Assert.That(band.GetComponent<Image>().sprite, Is.Not.Null, "rounded corners");

            SeamGraphic mine = band.GetComponentsInChildren<SeamGraphic>().Single(g => g.name == "MatchMine");
            SeamGraphic theirs = band.GetComponentsInChildren<SeamGraphic>().Single(g => g.name == "MatchTheirs");
            Assert.That(mine.rectTransform.sizeDelta.x, Is.EqualTo(band.sizeDelta.x), "the halves fill the band");
            Assert.That(mine.TopX + mine.BottomX, Is.EqualTo(band.sizeDelta.x).Within(0.01f), "the seam is in the middle of the band");
            Assert.That(mine.From, Is.EqualTo(TeamAccents.Pair(p.Team.Identity, shell.T).main), "colors as before: my main color at the outer end");
            Assert.That(theirs.Right, Is.True);
            Assert.That(card.GetComponentsInChildren<Text>().Select(t => t.text), Has.None.EqualTo("@"));
        }

        [Test]
        public void MyHouse_MoveButton_SharesTheTierRow_AndShowsTheShortfallOnHover()
        {
            PlayerCareerSession p = NewCareer();
            HouseTier next = p.NextHouse;
            Assume.That(next, Is.Not.Null);
            p.Data.Money = next.Price / 2;   // 반만 있다
            Shell shell = Build(p);
            shell.Navigate(Page.MyHouse);
            Assume.That(shell.T.TeamMinimal, Is.True, "the career's team has colors");

            RectTransform move = Named(shell.Canvas, "UpgradeHouse");
            RectTransform tier = Named(shell.Canvas, "Tier 0");
            Assert.That(move.anchoredPosition.y, Is.EqualTo(tier.anchoredPosition.y).Within(0.01f), "same row as the tier cells");
            Assert.That(move.sizeDelta.y, Is.EqualTo(tier.sizeDelta.y).Within(0.01f), "same height");
            Assert.That(move.sizeDelta.x, Is.EqualTo(MyHousePage.MoveW));

            Button button = move.GetComponent<Button>();
            Assert.That(button.interactable, Is.False);
            Assert.That(button.targetGraphic.color, Is.EqualTo(FixedPalette.Disabled), "grey, same shape as the other buttons");
            string label = button.GetComponentInChildren<Text>().text;
            Assert.That(label, Does.Not.Contain("부족"), "no shortfall text on the button");
            Assert.That(label, Does.Contain(next.Name).And.Contain(Labels.Money(next.Price)));

            HoverTip tip = move.GetComponent<HoverTip>();
            Assert.That(tip, Is.Not.Null);
            Assert.That(tip.Shown, Is.False);
            tip.OnPointerEnter(null);
            Assert.That(tip.Target.GetComponentInChildren<Text>().text, Is.EqualTo($"{Labels.MoneyShort(next.Price - next.Price / 2)} 부족"), "\"$0.25M 부족\" style");
            Assert.That(MyHousePage.ShortText(1_000_000), Is.EqualTo("$1.00M 부족"));
        }

        [Test]
        public void MyHouse_MoveButton_IsGoldWithoutATip_WhenTheMoneyIsThere()
        {
            PlayerCareerSession p = NewCareer();
            Assume.That(p.CanBuyNextHouse, Is.True, "the signing bonus buys the first room");
            Shell shell = Build(p);
            shell.Navigate(Page.MyHouse);
            Assume.That(shell.T.TeamMinimal, Is.True, "the career's team has colors");

            RectTransform move = Named(shell.Canvas, "UpgradeHouse");
            Assert.That(move.GetComponent<Button>().targetGraphic.color, Is.EqualTo(FixedPalette.Gold));
            Assert.That(move.GetComponent<HoverTip>(), Is.Null);
        }
    }
}
