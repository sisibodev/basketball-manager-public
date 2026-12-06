using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 팀 색 최소 규칙(2026-11-16)의 고정 색 버튼: 금색 주 버튼 · 테두리 보조 버튼 · 못 누르는 회색 버튼 (모두 같은 모양).
    // 테마 토큰이 아니라 FixedPalette를 바로 쓴다 (오프시즌 유료 훈련 화면)
    public static class FixedButtons
    {
        private const float GoldDrop = 5f;

        // 금색 주 버튼. 못 누르면 같은 모양의 회색 (흐리게 하지 않는다)
        public static Button Gold(Transform parent, string name, string label, float x, float y, float w, float h, UnityAction onClick,
            int fontSize = 18, bool interactable = true, float drop = GoldDrop)
        {
            if (!interactable) return Off(parent, name, label, x, y, w, h, onClick, fontSize, drop);
            Button b = Ui.Button(parent, name, label, x, y, w, h, FixedPalette.Gold, FixedPalette.OnGold, Kit.ButtonRadius, onClick, fontSize: fontSize);
            Kit.Drop(b.targetGraphic, FixedPalette.GoldShadow, drop);
            return b;
        }

        // 테두리 버튼: fill 바탕 + line 테두리(width) + text 글자. 못 누르면 회색.
        // 테두리는 Outline 효과가 아니라 고리 그림으로 긋는다 (바탕이 투명해도 테두리만 보인다)
        public static Button Outline(Transform parent, string name, string label, float x, float y, float w, float h, UnityAction onClick,
            Color fill, Color line, Color text, float width = 2f, int fontSize = 18, bool interactable = true)
        {
            if (!interactable) return Off(parent, name, label, x, y, w, h, onClick, fontSize, 0f);
            Button b = Ui.Button(parent, name, label, x, y, w, h, fill, text, Kit.ButtonRadius, onClick, fontSize: fontSize);
            Image ring = Ring(b.transform, "Ring", 0f, 0f, w, h, line, Kit.ButtonRadius, width);
            ring.transform.SetAsFirstSibling();   // 글자 아래
            return b;
        }

        // 둥근 사각형 테두리만 (안은 비었다). stroke는 1.5처럼 소수도 된다 (안티앨리어싱)
        public static Image Ring(Transform parent, string name, float x, float y, float w, float h, Color color, int radius, float stroke)
        {
            Image img = Ui.Rect(parent, name, x, y, w, h, color);
            img.sprite = RingSprite(radius, stroke);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        private const int RingSize = 64;
        private static readonly System.Collections.Generic.Dictionary<(int, float), Sprite> Rings = new System.Collections.Generic.Dictionary<(int, float), Sprite>();

        // 반경 radius 둥근 사각형에서 안쪽(stroke만큼 들인 둥근 사각형)을 뺀 흰 고리. 9-slice (1 텍셀 = 기준 해상도 1px, Ui의 둥근 그림과 같다)
        private static Sprite RingSprite(int radius, float stroke)
        {
            radius = Mathf.Clamp(radius, 2, RingSize / 2 - 1);
            stroke = Mathf.Clamp(stroke, 0.5f, radius - 0.5f);
            if (Rings.TryGetValue((radius, stroke), out Sprite cached) && cached != null) return cached;
            var tex = new Texture2D(RingSize, RingSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = $"Ring{radius}" };
            var pixels = new Color32[RingSize * RingSize];
            float inner = radius - stroke;
            for (int y = 0; y < RingSize; y++)
            {
                for (int x = 0; x < RingSize; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float outerA = Coverage(p, radius, 0f);
                    float innerA = Coverage(p, Mathf.Max(0.01f, inner), stroke);
                    pixels[y * RingSize + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(outerA - innerA) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, RingSize, RingSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            Rings[(radius, stroke)] = sprite;
            return sprite;
        }

        // 가장자리에서 inset만큼 들인 반경 r 둥근 사각형이 점 p를 덮는 정도 (0~1, 가장자리 1px 안티앨리어싱)
        private static float Coverage(Vector2 p, float r, float inset)
        {
            float lo = inset + r, hi = RingSize - inset - r;
            float d = Vector2.Distance(p, new Vector2(Mathf.Clamp(p.x, lo, hi), Mathf.Clamp(p.y, lo, hi)));
            return Mathf.Clamp01(r - d + 0.5f);
        }

        // 못 누르는 버튼: 바탕 #CFCBC3 · 글자 #7C776E · 그림자 #9F9A90 (Ui.Button의 반투명 흐림을 되돌린다)
        public static Button Off(Transform parent, string name, string label, float x, float y, float w, float h, UnityAction onClick,
            int fontSize = 18, float drop = GoldDrop)
        {
            Button b = Ui.Button(parent, name, label, x, y, w, h, FixedPalette.Disabled, FixedPalette.OnDisabled, Kit.ButtonRadius, onClick,
                fontSize: fontSize, interactable: false);
            ColorBlock colors = b.colors;
            colors.disabledColor = Color.white;
            b.colors = colors;
            b.GetComponentInChildren<Text>().color = FixedPalette.OnDisabled;
            if (drop > 0f) Kit.Drop(b.targetGraphic, FixedPalette.DisabledShadow, drop);
            return b;
        }
    }
}
