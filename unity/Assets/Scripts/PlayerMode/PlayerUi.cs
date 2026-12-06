using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 육성 모드 화면이 같이 쓰는 조각: 사이드바 색 카드, 금색 고리 등번호, "나" 태그, 수치 칸, 칩
    public static class PlayerUi
    {
        // 짙은 칸 색으로 칠한 강조 카드 (디자인의 짙은 갈색 카드, 팀 색 테마는 먹색). 짙은 칸이라 위쪽 보조 색 줄은 없다 (팀 색 최소 규칙)
        public static Transform Hero(Transform parent, string name, float x, float y, float w, float h, Theme t)
        {
            Image img = Ui.Rect(parent, name, x, y, w, h, t.Dark, t.Radius);
            if (t.ShadowColor.a > 0f)
            {
                var shadow = img.gameObject.AddComponent<Shadow>();
                shadow.effectColor = t.ShadowColor;
                shadow.effectDistance = t.ShadowOffset;
            }
            return img.transform;
        }

        // 등번호 동그라미. me면 금색 고리
        public static void Number(Transform parent, string name, float x, float y, float size, TeamUniform uniform, string text, int fontSize, Theme t, bool me)
        {
            if (me)
            {
                float ring = Mathf.Max(3f, size * 0.05f);
                Ui.Circle(parent, name + " Ring", x - ring, y - ring, size + ring * 2f, t.Me, "", 10);
            }
            Ui.Uniform(parent, name, x, y, size, uniform, text, fontSize);
        }

        // 금색 "나" 태그
        public static void MeTag(Transform parent, string name, float x, float y, Theme t, int fontSize = 14)
        {
            float w = fontSize * 2.2f, h = fontSize * 1.6f;
            Image tag = Ui.Rect(parent, name, x, y, w, h, t.Me, 6);
            Ui.Label(tag.transform, "Text", "나", 0f, 0f, w, h, fontSize, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 위에 작은 머리글, 아래 큰 수치 (fill이 없으면 배경 없이)
        public static void Stat(Transform parent, string name, float x, float y, float w, float h, string head, string value, Color headColor, Color valueColor,
            Color? fill = null, int valueSize = 34, string foot = null, Color? footColor = null)
        {
            Transform box = fill.HasValue ? Ui.Rect(parent, name, x, y, w, h, fill.Value, 10).transform : Ui.Box(parent, name, x, y, w, h);
            float pad = fill.HasValue ? 14f : 0f;
            Ui.Label(box, "Head", head, pad, fill.HasValue ? 10f : 0f, w - pad * 2f, 18f, 13, headColor);
            // 수치는 칸이 좁아도 줄을 바꾸지 않는다 ("100.0%"의 %만 아래로 내려가지 않게)
            Ui.Label(box, "Value", value, pad, fill.HasValue ? 30f : 20f, w - pad * 2f, valueSize + 8f, valueSize, valueColor, TextAnchor.UpperLeft, FontStyle.Bold).horizontalOverflow =
                HorizontalWrapMode.Overflow;
            if (foot != null) Ui.Label(box, "Foot", foot, pad, h - 26f, w - pad * 2f, 18f, 12, footColor ?? headColor);
        }

        // 작은 칩: "3점 +0.05". 폭은 글자 수로 어림한다. 다음 칩의 x를 돌려준다
        public static float Chip(Transform parent, string name, float x, float y, string label, string value, Color fill, Color text, Color valueColor, int size = 14)
        {
            float w = (label.Length + value.Length) * size * 0.78f + 30f;
            Image chip = Ui.Rect(parent, name, x, y, w, size + 16f, fill, 8);
            Ui.Label(chip.transform, "Text", $"{label} <b><color=#{ColorUtility.ToHtmlStringRGB(valueColor)}>{value}</color></b>", 0f, 0f, w, size + 16f, size, text,
                TextAnchor.MiddleCenter);
            return x + w + 8f;
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // 두 점을 잇는 선분 (부모 왼쪽 위 기준 px)
        public static void Segment(Transform parent, string name, Vector2 a, Vector2 b, float thickness, Color color)
        {
            RectTransform rt = Ui.Box(parent, name, 0f, 0f, Vector2.Distance(a, b), thickness);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(a.x, -a.y);
            rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            rt.gameObject.AddComponent<Image>().color = color;
        }

        // 꺾은선: values를 min~max 범위로 (x, y, w, h) 안에 그린다. guide가 있으면 그 값에 점선 (잠재력 등)
        public static void LineChart(Transform parent, string name, float x, float y, float w, float h, System.Collections.Generic.IReadOnlyList<float> values,
            float min, float max, Color line, Color axis, float? guide = null, Color? guideColor = null)
        {
            Transform c = Ui.Box(parent, name, x, y, w, h);
            Ui.Rect(c, "Axis", 0f, h - 2f, w, 2f, axis);
            float Y(float v) => h - 6f - (Mathf.Clamp(v, min, max) - min) / Mathf.Max(0.001f, max - min) * (h - 12f);
            if (guide.HasValue)
            {
                float gy = Y(guide.Value);
                for (float dx = 0f; dx < w; dx += 18f) Ui.Rect(c, "Guide", dx, gy - 1f, 9f, 2f, guideColor ?? axis);
            }
            if (values.Count == 0) return;
            float step = values.Count == 1 ? 0f : w / (values.Count - 1);
            var points = new Vector2[values.Count];
            for (int i = 0; i < values.Count; i++) points[i] = new Vector2(values.Count == 1 ? w : i * step, Y(values[i]));
            for (int i = 1; i < points.Length; i++) Segment(c, $"Line {i}", points[i - 1], points[i], 4f, line);
            Vector2 end = points[points.Length - 1];
            Image dot = Ui.Rect(c, "End", end.x - 7f, end.y - 7f, 14f, 14f, line, 7);
            dot.raycastTarget = false;
        }
    }
}
