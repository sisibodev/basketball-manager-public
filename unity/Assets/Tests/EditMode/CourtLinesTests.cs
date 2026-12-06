using System.Diagnostics;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Unity.Replay;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Basketball.Unity.Tests
{
    // 구운 코트 라인: 크기, 표시 위치, 선 밖은 투명, 한 번 굽고 같이 쓴다
    public sealed class CourtLinesTests
    {
        private const float Hw = CourtLayout.LineWidth / 2f;
        private static byte[] _alpha;
        private GameObject _root;

        private static byte[] Alpha => _alpha ?? (_alpha = CourtLines.BakeAlpha(CourtLines.QuarterWidth, CourtLines.QuarterHeight));

        // 1/4 코트 좌표(코트 가운데 원점, 피트)의 알파
        private static float At(float x, float y) => CourtLines.AlphaAt(Alpha, CourtLines.QuarterWidth, new Vector2(x, y));

        private static Vector2 OnArc(Vector2 center, float radius, float deg) =>
            center + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * radius;

        [SetUp]
        public void SetUp() => _root = new GameObject("CourtLinesTest");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void Texture_IsAQuarterCourt_WithMipmaps()
        {
            Texture2D tex = CourtLines.Texture;
            Assert.That(tex.width, Is.EqualTo(Mathf.CeilToInt(CourtLayout.HalfLength * CourtLines.PixelsPerFoot)));
            Assert.That(tex.height, Is.EqualTo(Mathf.CeilToInt(CourtLayout.HalfWidth * CourtLines.PixelsPerFoot)));
            Assert.That(tex.mipmapCount, Is.GreaterThan(1), "mipmaps keep thin lines from shimmering when zoomed out");
            Assert.That(tex.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
        }

        [Test]
        public void MainLines_AreBakedWhereTheCourtLayoutPutsThem()
        {
            float hl = CourtLayout.HalfLength, ft = hl - CourtLayout.PaintLength;
            var basket = new Vector2(CourtLayout.BasketX, 0f);
            Assert.That(At(ft + Hw, 3f), Is.GreaterThan(0.8f), "free throw line");
            Assert.That(At(hl - 10f, CourtLayout.PaintWidth / 2f - Hw), Is.GreaterThan(0.8f), "lane line");
            Vector2 arc = OnArc(basket, CourtLayout.ThreeRadius - Hw, 135f);
            Assert.That(At(arc.x, arc.y), Is.GreaterThan(0.8f), "three-point arc");
            Assert.That(At(hl - 2f, CourtLayout.CornerThreeY - Hw), Is.GreaterThan(0.8f), "corner three");
            Assert.That(At(CourtLayout.CircleRadius - Hw, 0.02f), Is.GreaterThan(0.8f), "center circle");
            Assert.That(At(0.02f, 10f), Is.GreaterThan(0.8f), "half-court line");
            Assert.That(At(hl - 0.1f, 10f), Is.GreaterThan(0.8f), "baseline");
            Assert.That(At(20f, CourtLayout.HalfWidth - 0.1f), Is.GreaterThan(0.8f), "sideline");
        }

        [Test]
        public void NewMarkings_AreBaked()
        {
            float hl = CourtLayout.HalfLength, ft = hl - CourtLayout.PaintLength, lane = CourtLayout.PaintWidth / 2f;
            var basket = new Vector2(CourtLayout.BasketX, 0f);
            Assert.That(At(2f - Hw, 0.02f), Is.Zero, "no center inner circle (2026-11-17 사용자: 지운다)");
            Vector2 ra = OnArc(basket, CourtLayout.RestrictedRadius + Hw, 150f);
            Assert.That(AccentAt(ra.x, ra.y), Is.GreaterThan(0.8f), "restricted-area arc (accent layer)");
            Assert.That(AccentAt(basket.x + 0.6f, CourtLayout.RestrictedRadius + Hw), Is.GreaterThan(0.8f), "restricted-area line to the backboard (accent layer)");
            Assert.That(At(hl - CourtLayout.NeutralZoneFromBaseline - 0.5f, lane + 0.33f), Is.GreaterThan(0.8f), "neutral zone block");
            float mark = hl - (CourtLayout.LaneSpace1FromBaseline + CourtLayout.LaneSpaceLength / 2f + Hw);
            Assert.That(At(mark, lane + 0.25f), Is.GreaterThan(0.8f), "lane space mark");
            Assert.That(At(CourtLayout.LaneSpaceX(1, 1), lane + 0.25f), Is.LessThan(0.05f), "the lane space itself stays empty");
            Assert.That(At(CourtLayout.LaneSpaceX(1, 3), lane + 0.25f), Is.LessThan(0.05f));
            Assert.That(At(hl - CourtLayout.SidelineHashFromBaseline - Hw, CourtLayout.HalfWidth - 1.5f), Is.GreaterThan(0.8f), "28-ft sideline hash");

            // 자유투 서클 레인 쪽은 점선: 점선 가운데는 칠하고 사이는 비운다
            float step = 180f / CourtLayout.FtDashCount;
            Vector2 dash = OnArc(new Vector2(ft, 0f), CourtLayout.CircleRadius - Hw, step * 0.5f);
            Vector2 gap = OnArc(new Vector2(ft, 0f), CourtLayout.CircleRadius - Hw, step);
            Assert.That(AccentAt(dash.x, dash.y), Is.GreaterThan(0.8f), "a dash (accent layer)");
            Assert.That(AccentAt(gap.x, gap.y), Is.LessThan(0.1f), "the gap between dashes");
            Assert.That(At(gap.x, gap.y), Is.LessThan(0.1f), "the gap stays empty in the white layer too");
            Vector2 solid = OnArc(new Vector2(ft, 0f), CourtLayout.CircleRadius - Hw, 180f - step);
            Assert.That(At(solid.x, solid.y), Is.GreaterThan(0.8f), "the outer half stays solid");
        }

        // ── 페인트 안 두 선(노 차지 존 + 자유투 서클 레인 쪽 점선)은 홈 보조색 (작업 83 B안) ──

        private static byte[] _accent;
        private static byte[] Accent => _accent ?? (_accent = CourtLines.BakeAccentAlpha());

        // 1/4 코트 좌표의 보조색 선 알파 (보조색 텍스처 밖이면 0)
        private static float AccentAt(float x, float y)
        {
            Rect r = CourtLines.AccentRect;
            if (!r.Contains(new Vector2(x, y))) return 0f;
            return CourtLines.AlphaAt(Accent, CourtLines.AccentWidth, new Vector2(x - r.xMin, y - r.yMin));
        }

        [Test]
        public void RestrictedArea_AndInnerFreeThrowHalf_AreBakedInTheAccentLayer_NotTheWhiteOne()
        {
            float hl = CourtLayout.HalfLength, ft = hl - CourtLayout.PaintLength;
            var basket = new Vector2(CourtLayout.BasketX, 0f);
            var ftCenter = new Vector2(ft, 0f);
            float step = 180f / CourtLayout.FtDashCount;
            Vector2 arc = OnArc(basket, CourtLayout.RestrictedRadius + Hw, 150f);
            var straight = new Vector2(basket.x + 0.6f, CourtLayout.RestrictedRadius + Hw);
            Vector2 dash = OnArc(ftCenter, CourtLayout.CircleRadius - Hw, step * 0.5f);
            Vector2 lastDash = OnArc(ftCenter, CourtLayout.CircleRadius - Hw, 90f - step * 0.5f);

            foreach (Vector2 p in new[] { arc, straight, dash, lastDash })
            {
                Assert.That(AccentAt(p.x, p.y), Is.GreaterThan(0.8f), $"accent line at {p}");
                Assert.That(At(p.x, p.y), Is.Zero, $"not in the white layer at {p}");
            }
        }

        [Test]
        public void OtherLines_StayInTheWhiteLayer_Only()
        {
            float hl = CourtLayout.HalfLength, ft = hl - CourtLayout.PaintLength;
            var ftCenter = new Vector2(ft, 0f);
            float step = 180f / CourtLayout.FtDashCount;
            Vector2 solid = OnArc(ftCenter, CourtLayout.CircleRadius - Hw, 180f - step);
            var points = new[]
            {
                solid,                                                    // 자유투 서클 바깥 반 (실선)
                new Vector2(ft + Hw, 3f),                                  // 자유투 선
                new Vector2(hl - 10f, CourtLayout.PaintWidth / 2f - Hw),  // 레인 선
                new Vector2(hl - 0.1f, 2f),                               // 베이스라인
            };
            foreach (Vector2 p in points)
            {
                Assert.That(At(p.x, p.y), Is.GreaterThan(0.8f), $"white line at {p}");
                Assert.That(AccentAt(p.x, p.y), Is.Zero, $"no accent at {p}");
            }
        }

        [Test]
        public void HomeCourt_DrawsTheAccentLines_InTheHomeSecondaryColor_AtBothEnds()
        {
            var gators = new TeamIdentity("NOG", "New Orleans", "Gators", Conference.West, primaryColor: "#142B4F", secondaryColor: "#B79A5C");
            Transform court = CourtRenderer.Build(_root.transform, gators);
            SpriteRenderer[] accent = court.GetComponentsInChildren<SpriteRenderer>().Where(s => s.sprite == CourtLines.AccentSprite).ToArray();
            SpriteRenderer[] white = court.GetComponentsInChildren<SpriteRenderer>().Where(s => s.sprite == CourtLines.Sprite).ToArray();

            ColorUtility.TryParseHtmlString("#B79A5C", out Color gold);
            Assert.That(accent.Length, Is.EqualTo(4), "four mirrored quarters: both baskets, both sides");
            Assert.That(accent.All(s => s.color == gold), Is.True, "secondary color as is (opaque, not darkened)");
            Assert.That(accent.Count(s => s.bounds.center.x > 0f), Is.EqualTo(2), "right basket");
            Assert.That(accent.Count(s => s.bounds.center.x < 0f), Is.EqualTo(2), "left basket");
            Assert.That(white.All(s => s.color == CourtLines.LineTint), Is.True, "every other line stays white");
            Assert.That(accent.All(s => s.sortingOrder == white[0].sortingOrder), Is.True, "same layer as the other lines");
        }

        [Test]
        public void CourtWithoutTeamColors_DrawsTheAccentLinesWhite()
        {
            Transform court = CourtRenderer.Build(_root.transform);
            SpriteRenderer[] accent = court.GetComponentsInChildren<SpriteRenderer>().Where(s => s.sprite == CourtLines.AccentSprite).ToArray();
            Assert.That(accent.Length, Is.EqualTo(4));
            Assert.That(accent.All(s => s.color == CourtLines.LineTint), Is.True);
        }

        [Test]
        public void AwayFromLines_IsTransparent_AndLinesAreSolid()
        {
            Assert.That(At(10f, 10f), Is.Zero);
            Assert.That(At(30f, 12f), Is.Zero);
            Assert.That(At(40f, 2f), Is.Zero, "inside the restricted area");
            float lowest = Enumerable.Range(0, 200).Select(i => At(0.02f, 0.1f + i * 0.12f)).Min();
            Assert.That(lowest, Is.GreaterThanOrEqualTo(0.99f), "lines are solid (no wear), the wood does not show through");
        }

        [Test]
        public void Bake_IsQuick()
        {
            var watch = Stopwatch.StartNew();
            CourtLines.BakeAlpha(CourtLines.QuarterWidth, CourtLines.QuarterHeight);
            watch.Stop();
            Debug.Log($"CourtLines bake: {watch.ElapsedMilliseconds} ms ({CourtLines.QuarterWidth}x{CourtLines.QuarterHeight})");
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(1500));
        }

        [Test]
        public void EveryCourt_SharesOneBakedTexture_InFourMirroredQuarters()
        {
            var red = new TeamIdentity("RED", "Red", "Reds", Conference.East, primaryColor: "#C8102E", secondaryColor: "#FFFFFF");
            var blue = new TeamIdentity("BLU", "Blue", "Blues", Conference.West, primaryColor: "#1D428A", secondaryColor: "#FFFFFF");
            Transform a = CourtRenderer.Build(_root.transform, red);
            Transform b = CourtRenderer.Build(_root.transform, blue);
            SpriteRenderer[] qa = a.GetComponentsInChildren<SpriteRenderer>().Where(s => s.sprite == CourtLines.Sprite).ToArray();
            SpriteRenderer[] qb = b.GetComponentsInChildren<SpriteRenderer>().Where(s => s.sprite == CourtLines.Sprite).ToArray();
            Assert.That(qa.Length, Is.EqualTo(4));
            Assert.That(qb.Select(s => s.sprite.texture).Distinct().Single(), Is.SameAs(qa[0].sprite.texture), "baked once, not per team color");

            Bounds all = qa[0].bounds;
            foreach (SpriteRenderer s in qa) all.Encapsulate(s.bounds);
            Assert.That(all.size.x, Is.EqualTo(CourtLayout.Length).Within(0.05f));
            Assert.That(all.size.y, Is.EqualTo(CourtLayout.Width).Within(0.05f));
            Assert.That(all.center.x, Is.EqualTo(0f).Within(0.05f));
            Assert.That(qa.All(s => s.sortingOrder < 4), Is.True, "lines stay under the backboard, rim and players");
        }
    }
}
