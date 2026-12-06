using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.Results;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 2026-11-16 확정 시안 (ui-handover-2026-11-16.md 3 · 4장): 경기 화면의 내 선수 고리 · 내 기록 카드 등번호 · 샷 클락 칸,
    // 경기 요약 점수판 3안 (판정 칩 · 진 팀 점수 · 긴 팀 띠) · 아래 버튼 줄 · 경기 MVP 칸. 전부 팀과 상관없는 고정 색 (FixedPalette)
    public sealed class GameScreenFixedColorsTests
    {
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static PlayerCareerSession NewCareer(ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 20);

        private static SpriteRenderer Part(PlayerToken token, string name) =>
            token.Root.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == name);

        private MyGameScreen CourtGame(PlayerCareerSession p)
        {
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            MyGameScreen game = shell.PlayerPlayNextGame();
            if (game.Mode != MyGameView.Court) game.WatchFromBench();
            game.Advance(0.1f);
            return game;
        }

        [Test]
        public void MyToken_HasADarkLineInsideTheGoldRing_AndOtherPlayersHaveNeither()
        {
            MyGameScreen game = CourtGame(NewCareer());

            PlayerToken me = game.View.Tokens.Single(k => k.IsMe);
            SpriteRenderer gold = Part(me, "MeRing"), dark = Part(me, "MeRingDark"), outline = Part(me, "Outline");
            Assert.That(gold.color, Is.EqualTo(FixedPalette.Gold));
            Assert.That(dark.color, Is.EqualTo(FixedPalette.MeRingDark));
            Assert.That(dark.transform.localScale.x, Is.GreaterThan(outline.transform.localScale.x), "the dark line sits just outside the uniform border");
            Assert.That(gold.transform.localScale.x, Is.GreaterThan(dark.transform.localScale.x), "the gold ring sits outside the dark line");
            Assert.That(gold.sortingOrder, Is.LessThan(dark.sortingOrder));
            Assert.That(dark.sortingOrder, Is.LessThan(outline.sortingOrder));
            // 시안 비율: 유니폼 테두리 바깥 44 → 어두운 선 3 · 금색 4 (지름으로 6 · 8 더한다)
            Assert.That(PlayerToken.MeDarkDiameter / (PlayerToken.Diameter + PlayerToken.RingWidth), Is.EqualTo(50f / 44f).Within(1e-4f));
            Assert.That(PlayerToken.MeGoldDiameter / (PlayerToken.Diameter + PlayerToken.RingWidth), Is.EqualTo(58f / 44f).Within(1e-4f));

            foreach (PlayerToken other in game.View.Tokens.Where(k => !k.IsMe))
            {
                Assert.That(Part(other, "MeRing"), Is.Null, other.Root.name);
                Assert.That(Part(other, "MeRingDark"), Is.Null, other.Root.name);
            }
            game.SkipToEnd();
        }

        [Test]
        public void MyLineBadge_UsesThisGamesUniform_InsideTheDarkLineAndGoldRing_OnAnInkCard()
        {
            PlayerCareerSession p = NewCareer();
            MyGameScreen game = CourtGame(p);
            PlayerToken me = game.View.Tokens.Single(k => k.IsMe);

            Transform card = game.Hud.GetComponentsInChildren<Transform>().First(x => x.name == "MyLine");
            Assert.That(card.GetComponent<Image>().color, Is.EqualTo(FixedPalette.Ink), "my line sits on the fixed ink panel");
            Assert.That(card.Find("Edge"), Is.Null, "dark panels have no top stripe");

            Image gold = card.Find("Number").GetComponent<Image>();
            Image dark = gold.transform.Find("Dark").GetComponent<Image>();
            Image ring = dark.transform.Find("Ring").GetComponent<Image>();
            Image fill = ring.transform.Find("Fill").GetComponent<Image>();
            Assert.That(gold.color, Is.EqualTo(FixedPalette.Gold));
            Assert.That(dark.color, Is.EqualTo(FixedPalette.MeRingDark));
            Assert.That(ring.color, Is.EqualTo(Part(me, "Outline").color), "same uniform border as my court token");
            Assert.That(fill.color, Is.EqualTo(Part(me, "Body").color), "same uniform fill as my court token (home white, away team colour)");

            float size = MyGameScreen.MyLineBadge;
            Assert.That(ring.rectTransform.sizeDelta.x, Is.EqualTo(size));
            Assert.That(dark.rectTransform.sizeDelta.x, Is.EqualTo(size + FixedPalette.MeRingDarkWidth * 2f));
            Assert.That(gold.rectTransform.sizeDelta.x, Is.EqualTo(size + (FixedPalette.MeRingDarkWidth + FixedPalette.MeRingGoldWidth) * 2f));
            Assert.That(fill.GetComponentInChildren<Text>().text, Is.EqualTo(p.Jersey.ToString()));
            game.SkipToEnd();
        }

        [TestCase(24)]
        [TestCase(11)]
        [TestCase(-1)]
        public void ShotClock_ElevenSecondsOrMore_IsNeutral(int seconds)
        {
            (Color fill, Color line, Color text) = MyGameScreen.ShotClockColors(seconds);
            Assert.That(fill, Is.EqualTo(FixedPalette.Soft));
            Assert.That(line, Is.EqualTo(FixedPalette.SoftLine));
            Assert.That(text, Is.EqualTo(FixedPalette.Text));
        }

        [TestCase(10)]
        [TestCase(6)]
        public void ShotClock_TenSecondsOrLess_TurnsOnlyTheNumberOrange(int seconds)
        {
            (Color fill, Color line, Color text) = MyGameScreen.ShotClockColors(seconds);
            Assert.That(fill, Is.EqualTo(FixedPalette.Soft));
            Assert.That(line, Is.EqualTo(FixedPalette.SoftLine));
            Assert.That(text, Is.EqualTo(FixedPalette.ClockWarn));
        }

        [TestCase(5)]
        [TestCase(1)]
        [TestCase(0)]
        public void ShotClock_FiveSecondsOrLess_TurnsFillBorderAndNumberRed(int seconds)
        {
            (Color fill, Color line, Color text) = MyGameScreen.ShotClockColors(seconds);
            Assert.That(fill, Is.EqualTo(FixedPalette.ClockDangerFill));
            Assert.That(line, Is.EqualTo(FixedPalette.ClockDanger));
            Assert.That(text, Is.EqualTo(FixedPalette.ClockDanger));
        }

        [Test]
        public void ShotClockSeconds_RoundsUp_AndMarksNoClock()
        {
            Assert.That(MyGameScreen.ShotClockSeconds(240), Is.EqualTo(24));
            Assert.That(MyGameScreen.ShotClockSeconds(101), Is.EqualTo(11));
            Assert.That(MyGameScreen.ShotClockSeconds(100), Is.EqualTo(10));
            Assert.That(MyGameScreen.ShotClockSeconds(1), Is.EqualTo(1));
            Assert.That(MyGameScreen.ShotClockSeconds(-1), Is.EqualTo(-1));
        }

        [Test]
        public void CourtScoreboard_HasTheShotClockBoxBesideTheClock_InsteadOfTheSmallText()
        {
            MyGameScreen game = CourtGame(NewCareer());

            Transform board = game.Hud.GetComponentsInChildren<Transform>().First(x => x.name == "Scoreboard");
            Image box = board.Find("ShotClock").GetComponent<Image>();
            Assert.That(box.rectTransform.sizeDelta, Is.EqualTo(new Vector2(MyGameScreen.ShotBoxW, MyGameScreen.ShotBoxH)));
            Text value = box.transform.Find("Value").GetComponent<Text>();
            Assert.That(value.fontSize, Is.EqualTo(50));
            Assert.That(value.font, Is.EqualTo(Ui.Num));
            Assert.That(value.text, Is.EqualTo("-").Or.Matches(@"^\d+$"));
            int seconds = value.text == "-" ? -1 : int.Parse(value.text);
            (Color fill, Color line, Color text) = MyGameScreen.ShotClockColors(seconds);
            Assert.That(box.color, Is.EqualTo(line));
            Assert.That(box.transform.Find("Fill").GetComponent<Image>().color, Is.EqualTo(fill));
            Assert.That(value.color, Is.EqualTo(text));

            RectTransform clock = board.Find("Clock").GetComponent<RectTransform>();
            Assert.That(box.rectTransform.anchoredPosition.x, Is.GreaterThanOrEqualTo(clock.anchoredPosition.x + clock.sizeDelta.x), "the box sits right of the clock");
            Assert.That(board.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("공격 제한")), Is.False, "the small shot-clock text is gone");
            game.SkipToEnd();
        }

        // ── 경기 요약 3안 ──

        private (Shell shell, GameResult r, PlayerCareerSession p) Summary()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            GameResult r = p.PlayNextGame();
            shell.ShowResult(r, 0);
            return (shell, r, p);
        }

        [Test]
        public void Summary_VerdictChipIsFilled_AndTheLoserScoreIsFaded_AndTheTeamBandsAreLong()
        {
            var (shell, r, p) = Summary();
            TeamBox us = r.Home.Team.Id == p.TeamId ? r.Home : r.Away;
            TeamBox them = us == r.Home ? r.Away : r.Home;
            bool won = us.Points > them.Points;

            Transform band = shell.Canvas.GetComponentsInChildren<Transform>().First(x => x.name == "Score Band");
            Image chip = band.Find("OutcomeBox").GetComponent<Image>();
            Text verdict = chip.transform.Find("Outcome").GetComponent<Text>();
            Assert.That(chip.color, Is.EqualTo(won ? FixedPalette.Good : FixedPalette.Bad));
            Assert.That(verdict.color, Is.EqualTo(Color.white));
            Assert.That(verdict.text, Is.EqualTo(won ? "승리" : "패배"));

            Text mine = band.Find("LeftScore").GetComponent<Text>(), theirs = band.Find("RightScore").GetComponent<Text>();
            Assert.That(mine.text, Is.EqualTo(us.Points.ToString()));
            Assert.That(mine.color, Is.EqualTo(won ? FixedPalette.Text : FixedPalette.LoserScore));
            Assert.That(theirs.color, Is.EqualTo(won ? FixedPalette.LoserScore : FixedPalette.Text));

            RectTransform left = (RectTransform)band.Find("Left Band");
            Assert.That(left.anchoredPosition.x + left.sizeDelta.x, Is.GreaterThanOrEqualTo(ResultPage.SummaryBandW - 1f), "team bands run about 660 each side");
        }

        [Test]
        public void Summary_OnlyTheNextGameButtonIsGold_AndTheRestAreWhiteWithAnInkBorder_AndMvpIsAPickedCell()
        {
            var (shell, _, _) = Summary();

            Transform actions = shell.Canvas.GetComponentsInChildren<Transform>().First(x => x.name == "Actions");
            Button[] buttons = actions.GetComponentsInChildren<Button>();
            Button[] gold = buttons.Where(b => ((Image)b.targetGraphic).color == FixedPalette.Gold).ToArray();
            Assert.That(gold.Length, Is.EqualTo(1), "one gold button in the row");
            Assert.That(gold[0].name, Is.EqualTo("PlayNext").Or.EqualTo("Home"), "the gold one is the next step");
            foreach (string name in new[] { "Rewatch", "KeepGame", "Details", "Standings" })
            {
                Button b = buttons.First(x => x.name == name);
                Assert.That(((Image)b.targetGraphic).color, Is.EqualTo(Color.white), name);
                Outline line = b.GetComponent<Outline>();
                Assert.That(line, Is.Not.Null, name);
                Assert.That(line.effectColor, Is.EqualTo(FixedPalette.Ink), name);
                Assert.That(b.GetComponentInChildren<Text>().color.r, Is.EqualTo(FixedPalette.Ink.r).Within(1e-3f), name);
            }
            Button home = buttons.FirstOrDefault(x => x.name == "Home" && x != gold[0]);
            if (home != null) Assert.That(((Image)home.targetGraphic).color, Is.EqualTo(Color.white), "내 선수 홈 is a white button");

            Image mvp = shell.Canvas.GetComponentsInChildren<Image>().First(x => x.name == "MvpBox");
            Assert.That(mvp.color, Is.EqualTo(FixedPalette.PickedRow));
            Assert.That(mvp.GetComponent<Outline>().effectColor, Is.EqualTo(FixedPalette.Gold));
        }
    }
}
