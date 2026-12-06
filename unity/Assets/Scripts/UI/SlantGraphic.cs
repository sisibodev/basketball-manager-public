using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 가로 그라데이션 사각형의 한쪽 끝을 사선으로 자른 도형 (점수판 머리띠 · 오늘의 스타팅 VS 판)
    public sealed class SlantGraphic : MaskableGraphic
    {
        private const int ArcSteps = 6;

        public Color From = Color.white;   // 곧은 가장자리 색
        public Color To = Color.white;     // 사선 쪽 색
        public float Slant = 48f;          // 사선이 위에서 아래로 벌어지는 폭 (0이면 곧은 사각형)
        public bool Mirror;                // false: 오른쪽 끝이 사선(위가 안쪽), true: 왼쪽 끝이 사선(위가 안쪽)
        public float Radius;               // 곧은 가장자리 쪽 두 모서리를 둥글게 (부모 카드의 둥근 모서리에 맞출 때. Mask를 쓰지 않는다)

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float s = Mathf.Min(Slant, r.width);
            float rad = Mathf.Clamp(Radius, 0f, Mathf.Min(r.height / 2f, r.width / 2f));
            var pts = new System.Collections.Generic.List<Vector2>();
            if (!Mirror)
            {
                // 곧은 왼쪽(둥근 모서리) → 아래 → 오른쪽 사선 → 위 (반시계)
                Arc(pts, new Vector2(r.xMin + rad, r.yMax - rad), rad, 90f, 180f);
                Arc(pts, new Vector2(r.xMin + rad, r.yMin + rad), rad, 180f, 270f);
                pts.Add(new Vector2(r.xMax, r.yMin));
                pts.Add(new Vector2(r.xMax - s, r.yMax));
            }
            else
            {
                pts.Add(new Vector2(r.xMin + s, r.yMax));
                pts.Add(new Vector2(r.xMin, r.yMin));
                Arc(pts, new Vector2(r.xMax - rad, r.yMin + rad), rad, 270f, 360f);
                Arc(pts, new Vector2(r.xMax - rad, r.yMax - rad), rad, 0f, 90f);
            }
            foreach (Vector2 p in pts)
            {
                float u = Mathf.InverseLerp(r.xMin, r.xMax, p.x);
                Color c = Mirror ? Color.Lerp(To, From, u) : Color.Lerp(From, To, u);
                vh.AddVert(p, c * color, Vector2.zero);
            }
            for (int i = 1; i + 1 < pts.Count; i++) vh.AddTriangle(0, i, i + 1);   // 볼록 다각형이라 부채꼴로 나눈다
        }

        private static void Arc(System.Collections.Generic.List<Vector2> pts, Vector2 center, float rad, float fromDeg, float toDeg)
        {
            if (rad <= 0f)
            {
                pts.Add(center);   // 반경 0이면 모서리 점 하나
                return;
            }
            for (int i = 0; i <= ArcSteps; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)ArcSteps) * Mathf.Deg2Rad;
                pts.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
            }
        }

        public static SlantGraphic Add(Transform parent, string name, float x, float y, float w, float h, Color from, Color to, float slant, bool mirror,
            float radius = 0f)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.gameObject.AddComponent<CanvasRenderer>();   // 코드로 만든 Graphic에는 자동으로 붙지 않는다
            var g = rt.gameObject.AddComponent<SlantGraphic>();
            g.From = from;
            g.To = to;
            g.Slant = slant;
            g.Mirror = mirror;
            g.Radius = radius;
            g.raycastTarget = false;
            return g;
        }
    }
}
