using System.Collections.Generic;
using System.Linq;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 시작 버튼 왼쪽 동그라미: 옅은 고리 위에 남은 시간만큼 금색 고리 (12시에서 시계 방향)
    internal sealed class IntroRing : MaskableGraphic
    {
        private const int Segments = 64;
        public Color Track = new Color(1f, 1f, 1f, 0.25f);
        public Color Bar = Color.white;
        public float Thickness = 5f;
        private float _fill = 1f;

        public float Fill
        {
            get => _fill;
            set
            {
                float v = Mathf.Clamp01(value);
                if (Mathf.Abs(v - _fill) < 0.001f) return;
                _fill = v;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float outer = Mathf.Min(r.width, r.height) / 2f - 1.5f;
            Arc(vh, r.center, outer - Thickness, outer, 1f, Track * color);
            if (_fill > 0f) Arc(vh, r.center, outer - Thickness, outer, _fill, Bar * color);
        }

        private static void Arc(VertexHelper vh, Vector2 c, float inner, float outer, float fraction, Color color)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Segments * fraction));
            int first = vh.currentVertCount;
            for (int k = 0; k <= steps; k++)
            {
                float a = (90f - 360f * fraction * k / steps) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(c + dir * inner, color, Vector2.zero);
                vh.AddVert(c + dir * outer, color, Vector2.zero);
            }
            for (int k = 0; k < steps; k++)
            {
                int i = first + k * 2;
                vh.AddTriangle(i, i + 1, i + 3);
                vh.AddTriangle(i, i + 3, i + 2);
            }
        }
    }
}
