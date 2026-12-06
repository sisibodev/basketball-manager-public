using System.Collections.Generic;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 에셋 없이 쓰는 단색 도형 스프라이트·선·글자 (아트는 나중에 교체)
    public static class Shapes
    {
        private const int CircleTexture = 128;
        private const int TextFontSize = 64;
        private const float TextMeshUnitsPerPoint = 0.1f;   // TextMesh 글자 높이 ≈ characterSize × fontSize × 0.1 유닛
        private static Sprite _square;
        private static Sprite _circle;
        private static Material _lineMaterial;
        private static Font _font;

        // 1×1 유닛 흰 사각형
        public static Sprite Square => _square != null ? _square : (_square = MakeSquare());

        // 지름 1 유닛 흰 원 (가장자리 안티앨리어싱)
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeCircle());

        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        private static Material LineMaterial => _lineMaterial != null ? _lineMaterial : (_lineMaterial = new Material(Shader.Find("Sprites/Default")));

        public static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, Vector2 position, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(position.x, position.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        public static LineRenderer Line(Transform parent, string name, IList<Vector2> points, bool loop, float width, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = loop;
            lr.widthMultiplier = width;
            lr.material = LineMaterial;
            lr.startColor = color;
            lr.endColor = color;
            lr.sortingOrder = order;
            lr.numCapVertices = 2;
            lr.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) lr.SetPosition(i, new Vector3(points[i].x, points[i].y, 0f));
            return lr;
        }

        // 중심·반지름·시작/끝 각도(도)로 호의 점들
        public static List<Vector2> Arc(Vector2 center, float radius, float fromDeg, float toDeg, int segments = 48)
        {
            var points = new List<Vector2>(segments + 1);
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
                points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return points;
        }

        public static TextMesh Text(Transform parent, string name, string text, Vector2 position, float height, Color color, int order,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(position.x, position.y, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = TextFontSize;             // 큰 글리프를 작게 줄여 선명하게
            tm.characterSize = height / (TextFontSize * TextMeshUnitsPerPoint);
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Font.material;
            mr.sortingOrder = order;
            return tm;
        }

        private static Sprite MakeSquare()
        {
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point, name = "Square" };
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }

        private static Sprite MakeCircle()
        {
            var tex = new Texture2D(CircleTexture, CircleTexture) { filterMode = FilterMode.Bilinear, name = "Circle" };
            var pixels = new Color32[CircleTexture * CircleTexture];
            float r = CircleTexture / 2f;
            for (int y = 0; y < CircleTexture; y++)
            {
                for (int x = 0; x < CircleTexture; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                    pixels[y * CircleTexture + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return UnityEngine.Sprite.Create(tex, new Rect(0, 0, CircleTexture, CircleTexture), new Vector2(0.5f, 0.5f), CircleTexture);
        }
    }
}
