using System.Linq;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 짙은 칸 위 보조 버튼은 투명 바탕 + 흰 테두리 (시안 P54 · P56BandAB "하루 진행"). Outline 효과는 투명 바탕에서 테두리가
    // 사라지므로 테두리만 그리는 RingGraphic을 얹는다 (2026-11-16 플레이 테스트: 테두리가 안 보였다)
    public sealed class OnDarkBorderTests
    {
        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OnDarkButton_OnATeamTheme_HasAVisibleWhiteRing()
        {
            var team = new TeamIdentity("ATL", "Atlanta", "Hawks", Conference.East, "애틀랜타", "호크스", "#E03A3E", "#C1D32F");
            Theme t = ThemeSettings.Resolve(TeamColorTheme.Name, true, team);
            Assert.That(t.TeamMinimal, Is.True);
            var root = new GameObject("Root", typeof(RectTransform), typeof(Canvas)).transform;

            Button b = Kit.OnDark(root, "SimDay", "하루 진행", 0f, 0f, 300f, 50f, t, () => { });

            RingGraphic ring = b.GetComponentInChildren<RingGraphic>();
            Assert.That(ring, Is.Not.Null, "a ring child instead of an invisible Outline");
            Assert.That(ring.GetComponent<CanvasRenderer>(), Is.Not.Null, "without a CanvasRenderer the ring is never drawn");
            Assert.That(ring.color.a, Is.GreaterThan(0.5f));
            Assert.That(ring.Thickness, Is.EqualTo(2f));
            Assert.That(ring.Radius, Is.GreaterThan(0f), "follows the rounded corners");
            Assert.That(b.GetComponent<Outline>(), Is.Null);

            // 버튼 크기 그대로 덮고, 실제로 삼각형을 만든다
            Assert.That(ring.rectTransform.rect.size, Is.EqualTo(new Vector2(300f, 50f)));
            var vh = new VertexHelper();
            typeof(RingGraphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new[] { typeof(VertexHelper) }, null)
                .Invoke(ring, new object[] { vh });
            Assert.That(vh.currentIndexCount, Is.GreaterThan(0), $"verts {vh.currentVertCount}");
        }
    }
}
