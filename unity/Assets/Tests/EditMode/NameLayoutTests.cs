using System.Collections.Generic;
using System.Linq;
using Basketball.Unity.Replay;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    public sealed class NameLayoutTests
    {
        private static readonly float W = NameLayout.WidthOf("A. Brooks");
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private static int Overlaps(IReadOnlyList<Vector2> centers, IReadOnlyList<float> widths, IReadOnlyList<int> slots)
        {
            int count = 0;
            for (int i = 0; i < centers.Count; i++)
            {
                for (int j = i + 1; j < centers.Count; j++)
                {
                    if (NameLayout.Box(centers[i], widths[i], slots[i]).Overlaps(NameLayout.Box(centers[j], widths[j], slots[j]))) count++;
                }
            }
            return count;
        }

        [Test]
        public void LonePlayers_KeepTheirNameBelow()
        {
            var centers = new[] { new Vector2(-20f, 0f), new Vector2(20f, 0f) };
            int[] slots = NameLayout.Place(centers, new[] { W, W }, new[] { 0, 0 });

            Assert.That(slots, Is.EqualTo(new[] { 0, 0 }));
        }

        [Test]
        public void SideBySidePlayers_MoveOneName_SoNothingOverlaps()
        {
            var centers = new[] { new Vector2(0f, 0f), new Vector2(3.2f, 0f) };
            float[] widths = { W, W };

            Assert.That(Overlaps(centers, widths, new[] { 0, 0 }), Is.EqualTo(1), "both below would collide");
            int[] slots = NameLayout.Place(centers, widths, new[] { 0, 0 });

            Assert.That(slots[0], Is.EqualTo(0));
            Assert.That(slots[1], Is.Not.EqualTo(0));
            Assert.That(Overlaps(centers, widths, slots), Is.EqualTo(0));
        }

        [Test]
        public void KoreanNames_AreMeasuredWideEnough_ForTheRenderedText()
        {
            _root = new GameObject("Names");
            string name = "J.브룩스웰";
            TextMesh tm = Shapes.Text(_root.transform, "Name", name, Vector2.zero, NameLayout.NameHeight, Color.black, 12);
            float rendered = tm.GetComponent<MeshRenderer>().bounds.size.x;
            TestContext.WriteLine($"rendered {rendered:0.00}, estimated {NameLayout.WidthOf(name):0.00}");

            Assert.That(NameLayout.WidthOf(name), Is.GreaterThanOrEqualTo(rendered));
        }

        [Test]
        public void MyName_GoesFirst_AndOtherNamesAvoidMyTagAndPlate()
        {
            Vector2 me = Vector2.zero, other = new Vector2(0.5f, 4.2f);   // 바로 위에 붙은 선수: 그 아래 칸이 내 "나" 태그 자리
            float w = NameLayout.WidthOf("A.브룩스");
            int[] slots = NameLayout.Place(new[] { other, me }, new[] { w, w + PlayerToken.MePlatePad }, new[] { 0, 1 }, me: 1);

            Assert.That(slots[1], Is.Not.EqualTo(1), "my label never sits on my tag");
            Vector2 tagAt = me + PlayerToken.MeTagAt;
            var tag = new Rect(tagAt - PlayerToken.MeTagSize / 2f, PlayerToken.MeTagSize);
            Assert.That(NameLayout.Box(other, w, slots[0]).Overlaps(tag), Is.False, "the other name moves off my tag");
            Assert.That(NameLayout.Box(other, w, slots[0]).Overlaps(NameLayout.Box(me, w + PlayerToken.MePlatePad, slots[1])), Is.False);
        }

        [Test]
        public void PreviousSlot_IsKept_WhileItIsStillFree()
        {
            int[] slots = NameLayout.Place(new[] { Vector2.zero }, new[] { W }, new[] { 1 });

            Assert.That(slots, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Replay_HasFarFewerNameCollisions_ThanNamesAlwaysBelow()
        {
            _root = new GameObject("Replay");
            var bootstrap = _root.AddComponent<ReplayBootstrap>();
            bootstrap.Build();

            int laidOut = 0, naive = 0;
            for (float s = 0f; s < 2880f; s += 24f)
            {
                bootstrap.View.Seek(s * 10f);
                List<PlayerToken> visible = bootstrap.View.Tokens.Where(t => t.Visible).OrderBy(t => t.PlayerId).ToList();
                List<Vector2> centers = visible.Select(t => t.Position).ToList();
                List<float> widths = visible.Select(t => t.NameWidth).ToList();
                laidOut += Overlaps(centers, widths, visible.Select(t => t.NameSlot).ToList());
                naive += Overlaps(centers, widths, visible.Select(_ => 0).ToList());
                foreach (PlayerToken t in visible)
                {
                    Assert.That(t.NameOffset, Is.EqualTo(NameLayout.Offset(t.NameSlot, t.NameWidth)), "label sits at its slot");
                }
            }
            TestContext.WriteLine($"name collisions: always below {naive}, laid out {laidOut}");
            Assert.That(naive, Is.GreaterThan(0), "the sample has crowded moments");
            Assert.That(laidOut, Is.LessThanOrEqualTo(naive / 4));
        }
    }
}
