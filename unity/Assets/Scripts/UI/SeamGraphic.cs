using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 사선으로 맞닿는 두 반 가운데 한쪽 (홈 다음 경기 칸의 팀명 줄, 확정 시안 P51NextCard).
    // 바깥 끝은 From, 맞닿는 사선 쪽 가장 먼 끝에서 To가 되는 가로 그라데이션. 색이 x에 곧게 비례하므로 꼭짓점 넷의 색만으로 정확히 그려진다
    public sealed class SeamGraphic : MaskableGraphic
    {
        public Color From = Color.white;   // 바깥 끝 색
        public Color To = Color.white;     // 사선 쪽 색
        public float TopX;                 // 사선이 위 가장자리와 만나는 x (칸 왼쪽 끝에서)
        public float BottomX;              // 사선이 아래 가장자리와 만나는 x
        public bool Right;                 // true: 사선 오른쪽 반 (상대 팀), false: 왼쪽 반 (내 팀)

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float top = Mathf.Clamp(TopX, 0f, r.width), bottom = Mathf.Clamp(BottomX, 0f, r.width);
            Vector2[] pts = Right
                ? new[] { new Vector2(r.xMin + top, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), new Vector2(r.xMin + bottom, r.yMin) }
                : new[] { new Vector2(r.xMin, r.yMax), new Vector2(r.xMin + top, r.yMax), new Vector2(r.xMin + bottom, r.yMin), new Vector2(r.xMin, r.yMin) };
            // 그라데이션 길이: 바깥 끝에서 사선의 가장 먼 점까지 (시안: 280 + 36)
            float reach = Right ? r.width - Mathf.Min(top, bottom) : Mathf.Max(top, bottom);
            foreach (Vector2 p in pts)
            {
                float d = Right ? r.xMax - p.x : p.x - r.xMin;
                float u = reach <= 0f ? 0f : Mathf.Clamp01(d / reach);
                vh.AddVert(p, Color.Lerp(From, To, u) * color, Vector2.zero);
            }
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        // (x, y, w, h) 칸 안에서 사선은 위 topX · 아래 bottomX (칸 왼쪽 끝에서 잰 값)
        public static SeamGraphic Add(Transform parent, string name, float x, float y, float w, float h, Color from, Color to, float topX, float bottomX, bool right)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.gameObject.AddComponent<CanvasRenderer>();   // 코드로 만든 Graphic에는 자동으로 붙지 않는다
            var g = rt.gameObject.AddComponent<SeamGraphic>();
            g.From = from;
            g.To = to;
            g.TopX = topX;
            g.BottomX = bottomX;
            g.Right = right;
            g.raycastTarget = false;
            return g;
        }
    }
}
