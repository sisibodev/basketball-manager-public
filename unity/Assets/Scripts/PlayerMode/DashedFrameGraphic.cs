using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 점선 테두리 네모 하나를 메시 하나로 (커리어 기록 · 아직 오지 않은 시즌 줄, 확정 시안 D12S02).
    // 조각마다 Image를 만들면 줄마다 수백 개가 되어 한 Graphic으로 그린다
    public sealed class DashedFrameGraphic : MaskableGraphic
    {
        public float Thickness = 2f;
        public float Dash = 8f;
        public float Gap = 6f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            Color32 c = color;
            float t = Thickness;
            for (float x = r.xMin; x < r.xMax; x += Dash + Gap)
            {
                float x2 = Mathf.Min(x + Dash, r.xMax);
                Quad(vh, x, r.yMax - t, x2, r.yMax, c);   // 위
                Quad(vh, x, r.yMin, x2, r.yMin + t, c);   // 아래
            }
            for (float y = r.yMin + t; y < r.yMax - t; y += Dash + Gap)
            {
                float y2 = Mathf.Min(y + Dash, r.yMax - t);
                Quad(vh, r.xMin, y, r.xMin + t, y2, c);   // 왼쪽
                Quad(vh, r.xMax - t, y, r.xMax, y2, c);   // 오른쪽
            }
        }

        private static void Quad(VertexHelper vh, float x1, float y1, float x2, float y2, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector2(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector2(x2, y1), c, Vector2.zero);
            vh.AddVert(new Vector2(x2, y2), c, Vector2.zero);
            vh.AddVert(new Vector2(x1, y2), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }

        public static DashedFrameGraphic Add(Transform parent, string name, float x, float y, float w, float h, Color c, float thickness = 2f)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.gameObject.AddComponent<CanvasRenderer>();   // 코드로 만든 Graphic에는 자동으로 붙지 않는다
            var g = rt.gameObject.AddComponent<DashedFrameGraphic>();
            g.Thickness = thickness;
            g.color = c;
            g.raycastTarget = false;
            g.SetVerticesDirty();
            return g;
        }
    }
}
