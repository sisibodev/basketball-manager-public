using Basketball.Sim.Game;
using Basketball.Unity.Replay;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 컨디션 단계 아이콘: 단계 색 원 + 방향 화살표 (최상 ↑, 좋음 ↗, 보통 →, 지침 ↘, 탈진 ↓). 에셋 없이 그린다
    public static class ConditionIcon
    {
        private const int ArrowTexture = 64;
        private const int Supersample = 4;
        private const float ArrowShare = 0.66f;   // 원 지름에서 화살표가 차지하는 비율

        private static readonly Color Best = new Color32(0x3F, 0xA9, 0xF5, 0xFF);
        private static readonly Color Good = new Color32(0x5D, 0xBB, 0x63, 0xFF);
        private static readonly Color Normal = new Color32(0xE8, 0xC5, 0x47, 0xFF);
        private static readonly Color Tired = new Color32(0xE8, 0x87, 0x3A, 0xFF);
        private static readonly Color Exhausted = new Color32(0xC9, 0x37, 0x2C, 0xFF);
        private static readonly Color DarkArrow = new Color32(0x2A, 0x1C, 0x10, 0xFF);

        private static Sprite _arrow;

        public static Color ColorOf(ConditionTier tier) => tier switch
        {
            ConditionTier.Best => Best,
            ConditionTier.Good => Good,
            ConditionTier.Normal => Normal,
            ConditionTier.Tired => Tired,
            _ => Exhausted,
        };

        public static string NameOf(ConditionTier tier) => tier switch
        {
            ConditionTier.Best => "최상",
            ConditionTier.Good => "좋음",
            ConditionTier.Normal => "보통",
            ConditionTier.Tired => "지침",
            _ => "탈진",
        };

        // 화살표 방향 (도, 반시계): 오른쪽이 0
        private static float AngleOf(ConditionTier tier) => tier switch
        {
            ConditionTier.Best => 90f,
            ConditionTier.Good => 45f,
            ConditionTier.Normal => 0f,
            ConditionTier.Tired => -45f,
            _ => -90f,
        };

        // (x, y)는 왼쪽 위 기준 (Ui.Box와 같다). 오브젝트 이름은 name, 화살표는 그 아래 "Arrow"
        public static Image Draw(Transform parent, string name, float x, float y, float size, int conditionBp)
        {
            ConditionTier tier = Condition.TierOf(conditionBp);
            RectTransform rt = Ui.Box(parent, name, x, y, size, size);
            var circle = rt.gameObject.AddComponent<Image>();
            circle.sprite = Shapes.Circle;
            circle.color = ColorOf(tier);
            circle.raycastTarget = false;

            var go = new GameObject("Arrow", typeof(RectTransform));
            var arrowRt = (RectTransform)go.transform;
            arrowRt.SetParent(rt, false);
            arrowRt.anchorMin = arrowRt.anchorMax = arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.anchoredPosition = Vector2.zero;
            arrowRt.sizeDelta = Vector2.one * size * ArrowShare;
            arrowRt.localEulerAngles = new Vector3(0f, 0f, AngleOf(tier));
            var arrow = go.AddComponent<Image>();
            arrow.sprite = ArrowSprite;
            arrow.color = tier == ConditionTier.Normal ? DarkArrow : Color.white;
            arrow.raycastTarget = false;
            return circle;
        }

        // 오른쪽을 가리키는 흰 화살표 (몸통 + 삼각 머리). 4×4 샘플로 가장자리를 부드럽게
        private static Sprite ArrowSprite => _arrow != null ? _arrow : (_arrow = MakeArrow());

        private static Sprite MakeArrow()
        {
            var tex = new Texture2D(ArrowTexture, ArrowTexture, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "ConditionArrow",
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[ArrowTexture * ArrowTexture];
            for (int y = 0; y < ArrowTexture; y++)
            {
                for (int x = 0; x < ArrowTexture; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float u = (x + (sx + 0.5f) / Supersample) / ArrowTexture;
                            float v = (y + (sy + 0.5f) / Supersample) / ArrowTexture;
                            if (InArrow(u, v)) inside++;
                        }
                    }
                    pixels[y * ArrowTexture + x] = new Color32(255, 255, 255, (byte)(255 * inside / (Supersample * Supersample)));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, ArrowTexture, ArrowTexture), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // 0~1 칸 안의 화살표: 몸통 x 0.08~0.56 · 두께 0.2, 머리 x 0.5~0.94 · 높이 0.72
        private static bool InArrow(float u, float v)
        {
            float dy = Mathf.Abs(v - 0.5f);
            if (u >= 0.08f && u <= 0.56f && dy <= 0.1f) return true;
            if (u < 0.5f || u > 0.94f) return false;
            float half = 0.36f * (0.94f - u) / 0.44f;
            return dy <= half;
        }
    }
}
