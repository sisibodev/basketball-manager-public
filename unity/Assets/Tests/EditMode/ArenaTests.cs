using System.Linq;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 구단 경기장: 라인·페인트는 코드(구단 색), 나무 바닥과 가운데 무늬는 Resources/Courts/{약칭} 이미지
    public sealed class ArenaTests
    {
        private GameObject _root;
        private string _artBefore;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Arena");
            _artBefore = LeagueArt.Current;
            LeagueArt.Current = LeaguePacks.Parody;
        }

        [TearDown]
        public void TearDown()
        {
            LeagueArt.Current = _artBefore;
            Object.DestroyImmediate(_root);
        }

        private static League Parody => LeagueGenerator.Generate(UnityPackLoader.Load(LeaguePacks.Parody), new LeagueOptions(0), 1);

        private static SpriteRenderer Part(Transform court, string name) => court.GetComponentsInChildren<SpriteRenderer>().First(s => s.name == name);

        [Test]
        public void EveryParodyTeam_HasAFloorImage_ThatCoversTheCourt()
        {
            foreach (Team team in Parody.Teams)
            {
                Sprite floor = CourtRenderer.FloorSprite(team.Identity.Abbr);
                Assert.That(floor, Is.Not.Null, team.Identity.Abbr);
                float aspect = floor.rect.width / floor.rect.height;
                Assert.That(aspect, Is.EqualTo(CourtLayout.Length / CourtLayout.Width).Within(0.02f), $"{team.Identity.Abbr} floor ratio matches the court");
            }
        }

        [Test]
        public void HomeTeamCourt_UsesItsColorsAndFloor_LinesStayFromCode()
        {
            Team team = Parody.Teams[0];
            Transform court = CourtRenderer.Build(_root.transform, team.Identity);
            ColorUtility.TryParseHtmlString(team.Identity.PrimaryColor, out Color primary);

            Color paint = Part(court, "Paint").color;
            Assert.That(paint.r, Is.LessThanOrEqualTo(primary.r + 0.001f));
            Assert.That(Part(court, "Floor").sprite, Is.EqualTo(CourtRenderer.FloorSprite(team.Identity.Abbr)));
            Assert.That(court.GetComponentsInChildren<SpriteRenderer>().Count(s => s.sprite == CourtLines.Sprite), Is.EqualTo(4), "lines are always baked by code");
            Assert.That(paint.a, Is.EqualTo(CourtRenderer.PaintAlpha), "the wood shows through the paint");
            Bounds floor = Part(court, "Floor").bounds;
            Assert.That(floor.size.x, Is.EqualTo(CourtLayout.Length).Within(0.01f));
            Assert.That(floor.size.y, Is.EqualTo(CourtLayout.Width).Within(CourtLayout.Width * 0.02f));
        }

        [Test]
        public void EveryParodyTeam_AlwaysUsesTheNewFloor()
        {
            foreach (Team team in Parody.Teams)
            {
                Sprite floor = CourtRenderer.FloorSprite(team.Identity.Abbr);
                Assert.That(floor, Is.Not.Null, team.Identity.Abbr);
                // 새 구장 이미지(CourtsV2)로 확정. 예전 지역 풍경 구장(Courts)은 새 이미지가 없을 때만 쓴다
                Assert.That(floor.texture, Is.EqualTo(Resources.Load<Texture2D>($"CourtsV2/{team.Identity.Abbr}")), team.Identity.Abbr);
                Assert.That(floor.rect.width / floor.rect.height, Is.EqualTo(CourtLayout.Length / CourtLayout.Width).Within(0.02f));
            }
        }

        [Test]
        public void NameStyle_IsAlwaysTheTranslucentPlate()
        {
            PlayerToken.StyleOverride = null;
            Assert.That(PlayerToken.Style, Is.EqualTo(PlayerToken.NameStyle.Plate), "the game screen always uses the translucent name plate");
        }

        [TestCase(PlayerToken.NameStyle.Outline, "NameEdge", 8)]
        [TestCase(PlayerToken.NameStyle.Plate, "NamePlate", 1)]
        public void Token_DrawsTheChosenNameBacking_InWhite_AndMyPlayerKeepsTheGoldPlateOnly(PlayerToken.NameStyle style, string part, int count)
        {
            PlayerToken.StyleOverride = style;
            try
            {
                Player p = Parody.Teams[0].Roster[0];
                var token = new PlayerToken(_root.transform, p, 7, new TeamUniform(Color.white, Color.blue, Color.blue));
                Transform name = token.Root.transform.Find("Name");
                Assert.That(name.GetComponent<TextMesh>().color, Is.EqualTo(Color.white), "white letters on any floor");
                Assert.That(name.Cast<Transform>().Count(t => t.name == part), Is.EqualTo(count));

                token.MarkAsMe(Color.yellow, Color.black);
                Assert.That(name.childCount, Is.Zero, "my player has the gold plate instead");
                Assert.That(token.Root.transform.Find("NameBack"), Is.Not.Null);
            }
            finally
            {
                PlayerToken.StyleOverride = null;
            }
        }

        [Test]
        public void NoHomeTeam_FallsBackToTheDefaultCourt()
        {
            Transform plain = CourtRenderer.Build(_root.transform);
            Assert.That(Part(plain, "Floor").sprite, Is.EqualTo(Shapes.Square));
            Assert.That(CourtRenderer.FloorSprite("NOPE"), Is.Null);
        }
    }
}
