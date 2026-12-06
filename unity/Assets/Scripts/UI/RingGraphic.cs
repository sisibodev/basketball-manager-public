using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 둥근 사각형 테두리만 그리는 도형 (가운데는 비어 있다). 투명 · 반투명 바탕 버튼의 흰 테두리 (짙은 칸 위 "하루 진행" 등).
    // Unity Outline 효과는 그래픽의 투명도를 따라가서 투명한 바탕에는 테두리가 보이지 않는다 (2026-11-16 플레이 테스트)
    public sealed class RingGraphic : MaskableGraphic
    {
        private const int ArcSteps = 8;

        public float Radius;          // 바깥 모서리 반지름
        public float Thickness = 2f;  // 테두리 두께 (안쪽으로)

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float t = Mathf.Clamp(Thickness, 0f, Mathf.Min(r.width, r.height) / 2f);
            if (t <= 0f) return;
            float outer = Mathf.Clamp(Radius, 0f, Mathf.Min(r.width, r.height) / 2f);
            float inner = Mathf.Max(0f, outer - t);
            Rect inRect = new Rect(r.xMin + t, r.yMin + t, r.width - 2f * t, r.height - 2f * t);
            List<Vector2> o = Path(r, outer), i = Path(inRect, inner);
            for (int k = 0; k < o.Count; k++)
            {
                vh.AddVert(o[k], color, Vector2.zero);
                vh.AddVert(i[k], color, Vector2.zero);
            }
            int n = o.Count;
            for (int k = 0; k < n; k++)
            {
                int a = 2 * k, b = 2 * ((k + 1) % n);
                vh.AddTriangle(a, b, a + 1);
                vh.AddTriangle(b, b + 1, a + 1);
            }
        }

        // 네 모서리를 같은 점 수로 돌아 바깥 · 안쪽 경로의 점이 하나씩 짝이 되게 한다 (반지름 0이면 같은 점이 겹친다)
        private static List<Vector2> Path(Rect r, float rad)
        {
            var pts = new List<Vector2>(4 * (ArcSteps + 1));
            Arc(pts, new Vector2(r.xMax - rad, r.yMax - rad), rad, 0f);
            Arc(pts, new Vector2(r.xMin + rad, r.yMax - rad), rad, 90f);
            Arc(pts, new Vector2(r.xMin + rad, r.yMin + rad), rad, 180f);
            Arc(pts, new Vector2(r.xMax - rad, r.yMin + rad), rad, 270f);
            return pts;
        }

        private static void Arc(List<Vector2> pts, Vector2 center, float rad, float fromDeg)
        {
            for (int s = 0; s <= ArcSteps; s++)
            {
                float a = (fromDeg + 90f * s / ArcSteps) * Mathf.Deg2Rad;
                pts.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
            }
        }
    }
}
