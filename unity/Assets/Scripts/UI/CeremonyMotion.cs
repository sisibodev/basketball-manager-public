using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 시상식 · 은퇴식 연출의 시간 값 (2026-11-16 연출 인계, 시안 gen_p58.py의 @keyframes를 옮긴 것)
    public static class CeremonyMotion
    {
        // (시각, 값) 쌍 사이를 곧게 잇는다. 첫 시각 전은 첫 값, 마지막 시각 뒤는 마지막 값
        public static float At(float t, params float[] timeValue)
        {
            if (timeValue.Length < 2) return 0f;
            if (t <= timeValue[0]) return timeValue[1];
            for (int i = 2; i + 1 < timeValue.Length; i += 2)
            {
                float t0 = timeValue[i - 2], t1 = timeValue[i];
                if (t > t1) continue;
                float u = t1 <= t0 ? 1f : (t - t0) / (t1 - t0);
                return Mathf.Lerp(timeValue[i - 1], timeValue[i + 1], u);
            }
            return timeValue[timeValue.Length - 1];
        }

        // from에서 to까지 0 → 1 (부드럽게 들어가고 나온다)
        public static float Smooth(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, to <= from ? (t >= to ? 1f : 0f) : (t - from) / (to - from));

        public static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        public static void Alpha(CanvasGroup g, float a)
        {
            if (g == null) return;
            g.alpha = Mathf.Clamp01(a);
            bool on = g.alpha > 0.001f;
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
        }

        // 연출 층 하나: 주어진 크기 상자 + 투명도. 누르는 것은 막지 않는다
        public static CanvasGroup Layer(Transform parent, string name, float x = 0f, float y = 0f, float w = 1920f, float h = 1080f)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.interactable = false;
            return g;
        }

        // 왼쪽 위 기준 자리 (Ui 좌표: y는 아래로)
        public static void Place(RectTransform rt, float x, float y) => rt.anchoredPosition = new Vector2(x, -y);
    }

    // 위에서 내려오는 빛 (위는 좁고 아래로 퍼지는 사다리꼴, 위는 진하고 아래로 옅어진다). 시상식 스포트라이트
    public sealed class BeamGraphic : MaskableGraphic
    {
        public float TopFraction = 0.16f;   // 위 폭 / 아래 폭
        public float BottomAlpha = 0.12f;   // 아래 끝 진하기 (위 대비)

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float half = r.width * TopFraction / 2f, cx = r.center.x;
            Color top = color, bottom = new Color(color.r, color.g, color.b, color.a * BottomAlpha);
            vh.AddVert(new Vector2(cx - half, r.yMax), top, Vector2.zero);
            vh.AddVert(new Vector2(cx + half, r.yMax), top, Vector2.zero);
            vh.AddVert(new Vector2(r.xMax, r.yMin), bottom, Vector2.zero);
            vh.AddVert(new Vector2(r.xMin, r.yMin), bottom, Vector2.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }

        public static BeamGraphic Add(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.gameObject.AddComponent<CanvasRenderer>();
            var g = rt.gameObject.AddComponent<BeamGraphic>();
            g.color = c;
            g.raycastTarget = false;
            return g;
        }
    }
}
