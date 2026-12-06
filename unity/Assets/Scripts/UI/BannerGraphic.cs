using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 아래가 뾰족한 깃발 (영구결번 장면, 시안 P52Retired의 clip-path: 위 두 모서리 → 양옆 Shoulder 높이 → 아래 가운데 끝)
    public sealed class BannerGraphic : MaskableGraphic
    {
        public float Shoulder = 0.88f;   // 위에서 양옆 모서리까지의 높이 비율 (그 아래는 가운데로 모인다)

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float side = r.yMax - r.height * Mathf.Clamp01(Shoulder);
            Color32 c = color;
            vh.AddVert(new Vector2(r.xMin, r.yMax), c, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMax), c, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, side), c, Vector2.zero);
            vh.AddVert(new Vector2(r.center.x, r.yMin), c, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin, side), c, Vector2.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
            vh.AddTriangle(0, 3, 4);
        }

        public static BannerGraphic Add(Transform parent, string name, float x, float y, float w, float h, Color c, float shoulder)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.gameObject.AddComponent<CanvasRenderer>();   // 코드로 만든 Graphic에는 자동으로 붙지 않는다
            var g = rt.gameObject.AddComponent<BannerGraphic>();
            g.color = c;
            g.Shoulder = shoulder;
            g.raycastTarget = false;
            return g;
        }
    }
}
