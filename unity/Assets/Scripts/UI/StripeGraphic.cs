using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 폭이 일정한 사선 띠 (평행사변형). Mirror가 false면 아래쪽이 오른쪽으로 Slant만큼 밀린다
    public sealed class StripeGraphic : MaskableGraphic
    {
        public float Width = 12f;
        public float Slant = 48f;
        public bool Mirror;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float bottomX = Mirror ? r.xMin : r.xMin + Slant;
            float topX = Mirror ? r.xMin + Slant : r.xMin;
            Color32 c = color;
            vh.AddVert(new Vector2(bottomX, r.yMin), c, Vector2.zero);
            vh.AddVert(new Vector2(bottomX + Width, r.yMin), c, Vector2.zero);
            vh.AddVert(new Vector2(topX + Width, r.yMax), c, Vector2.zero);
            vh.AddVert(new Vector2(topX, r.yMax), c, Vector2.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        public static StripeGraphic Add(Transform parent, string name, float x, float y, float width, float h, float slant, Color c, bool mirror)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, width + slant, h);
            rt.gameObject.AddComponent<CanvasRenderer>();   // 코드로 만든 Graphic에는 자동으로 붙지 않는다
            var g = rt.gameObject.AddComponent<StripeGraphic>();
            g.color = c;
            g.Width = width;
            g.Slant = slant;
            g.Mirror = mirror;
            g.raycastTarget = false;
            return g;
        }
    }
}
