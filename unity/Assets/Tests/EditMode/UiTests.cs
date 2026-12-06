using Basketball.Sim.Model;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed class UiTests
    {
        private GameObject _camera;
        private Canvas _canvas;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("Camera", typeof(Camera));
            _canvas = Ui.Root("Canvas", _camera.GetComponent<Camera>());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_canvas.gameObject);
            Object.DestroyImmediate(_camera);
        }

        [TestCase("SEA", 56f, 18)]
        [TestCase("7", 52f, 24)]
        [TestCase("23", 104f, 44)]
        [TestCase("BAL", 56f, 20)]
        public void CircleText_SitsOnTheCircleCenter(string text, float size, int fontSize)
        {
            Image circle = Ui.Circle(_canvas.transform, "Badge", 0f, 0f, size, Color.blue, text, fontSize);
            Text label = circle.GetComponentInChildren<Text>();

            Assert.That(Ui.GlyphBounds(label, out Rect glyphs), Is.True);
            Vector2 inCircle = label.rectTransform.anchoredPosition + glyphs.center;   // 원 왼쪽 위 기준
            var center = new Vector2(size / 2f, -size / 2f);
            TestContext.WriteLine($"{text}: glyph center {inCircle}, circle center {center}");

            Assert.That(Vector2.Distance(inCircle, center), Is.LessThan(1f));
        }

        private static TeamIdentity Team(string primary, string secondary) =>
            new TeamIdentity("TST", "Test", "Testers", Conference.East, null, null, primary, secondary);

        [Test]
        public void Home_IsAWhiteJersey_Away_IsTheTeamColor()
        {
            TeamIdentity team = Team("#0B5E78", "#7CC5B7");
            ColorUtility.TryParseHtmlString("#0B5E78", out Color primary);
            ColorUtility.TryParseHtmlString("#7CC5B7", out Color secondary);

            TeamUniform home = TeamUniforms.Game(team, home: true, Color.red);
            TeamUniform away = TeamUniforms.Game(team, home: false, Color.red);

            Assert.That(home.Fill, Is.EqualTo(Color.white));
            Assert.That(home.Ring, Is.EqualTo(primary));
            Assert.That(home.Text, Is.EqualTo(primary));
            Assert.That(away.Fill, Is.EqualTo(primary));
            Assert.That(away.Ring, Is.EqualTo(secondary));
            Assert.That(away.Text, Is.EqualTo(Color.white), "dark team color gets white text");
        }

        [Test]
        public void LightTeamColor_GetsDarkText_AndNoColors_FallsBackToTheTheme()
        {
            TeamUniform light = TeamUniforms.Game(Team("#5AA6C8", "#F1C24B"), home: false, Color.red);
            TeamUniform plain = TeamUniforms.Game(new TeamIdentity("TST", "Test", "Testers", Conference.East), home: true, Color.red);

            Assert.That(light.Text.r, Is.LessThan(0.2f), "white on a light blue would be hard to read");
            Assert.That(plain.Fill, Is.EqualTo(Color.red));
            Assert.That(plain.Text, Is.EqualTo(Color.white));
        }

        [Test]
        public void UniformCircle_DrawsRingFillAndCenteredText()
        {
            var u = new TeamUniform(Color.white, Color.blue, Color.blue);
            Image outer = Ui.Uniform(_canvas.transform, "Badge", 0f, 0f, 56f, u, "SEA", 18);
            Image fill = outer.transform.Find("Fill").GetComponent<Image>();
            Text label = fill.GetComponentInChildren<Text>();

            Assert.That(outer.color, Is.EqualTo(Color.blue));
            Assert.That(fill.color, Is.EqualTo(Color.white));
            Assert.That(label.color, Is.EqualTo(Color.blue));
            Assert.That(label.text, Is.EqualTo("SEA"));
            Assert.That(((RectTransform)fill.transform).sizeDelta.x, Is.EqualTo(56f - 2f * 4f), "ring is 1/14 of the size");
        }

        [Test]
        public void TeamBadge_ShowsTheMark_OnAWhiteDisc_InsideTheRing()
        {
            var u = new TeamUniform(Color.black, Color.blue, Color.white);
            Image outer = Ui.TeamBadge(_canvas.transform, "Badge", 0f, 0f, 56f, u, "SAS", 18);
            Image fill = outer.transform.Find("Fill").GetComponent<Image>();

            Assert.That(outer.color, Is.EqualTo(Color.blue));
            Assert.That(fill.color, Is.EqualTo(Color.white), "dark marks stay readable on any team color");
            Assert.That(fill.transform.Find("Mark").GetComponent<Image>().sprite, Is.SameAs(TeamMarks.Of("SAS")));
        }

        [Test]
        public void TeamBadge_WithoutAMark_FallsBackToTheAbbreviation()
        {
            Image outer = Ui.TeamBadge(_canvas.transform, "Badge", 0f, 0f, 56f, new TeamUniform(Color.white, Color.blue, Color.blue), "ZZZ", 18);

            Assert.That(TeamMarks.Of("ZZZ"), Is.Null);
            Assert.That(outer.transform.Find("Fill").GetComponentInChildren<Text>().text, Is.EqualTo("ZZZ"));
        }

        [Test]
        public void TeamMark_IsThePictureAlone_OrASmallDotWithoutOne()
        {
            Image mark = Ui.TeamMark(_canvas.transform, "Mark", 0f, 0f, 30f, "SAS", Color.blue);
            Image dot = Ui.TeamMark(_canvas.transform, "Dot", 0f, 0f, 30f, "ZZZ", Color.blue);

            Assert.That(mark.sprite, Is.SameAs(TeamMarks.Of("SAS")));
            Assert.That(dot.color, Is.EqualTo(Color.blue));
            Assert.That(((RectTransform)dot.transform).sizeDelta.x, Is.LessThan(30f));
        }

        [Test]
        public void EveryClub_HasAMark()
        {
            Assert.That(Resources.LoadAll<Texture2D>("TeamMarks"), Has.Length.EqualTo(30));
        }
    }
}
