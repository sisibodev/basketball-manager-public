using System.Collections.Generic;
using Basketball.Unity.Replay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 코드로 UGUI 화면을 조립하는 도우미. 좌표는 1920×1080 기준, 부모의 왼쪽 위에서 (x, y)만큼 떨어진 곳.
    // 색은 호출자가 Theme 토큰으로 넘긴다
    public static class Ui
    {
        public static readonly Vector2 Reference = new Vector2(1920f, 1080f);
        private const int SpriteSize = 64;
        private static readonly Dictionary<int, Sprite> Rounded = new Dictionary<int, Sprite>();
        private static Font _body;
        private static Font _serif;
        private static Font _num;

        // 한글 글리프가 있는 OS 글꼴 (없으면 Unity 기본 글꼴)
        public static Font Body => _body != null ? _body : (_body = OsFont("Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR"));

        public static Font Serif => _serif != null ? _serif : (_serif = OsFont("Batang", "AppleMyungjo", "Noto Serif CJK KR", "Noto Serif KR"));

        public static Font Display(Theme t) => t.SerifDisplay ? Serif : Body;

        // 큰 숫자 글꼴 Barlow Condensed (Resources/Fonts). 없으면 본문 글꼴
        public static Font Num => _num != null ? _num : (_num = Resources.Load<Font>("Fonts/BarlowCondensed-Bold") ?? Body);

        public static Canvas Root(string name, Camera camera)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 캔버스가 가로·세로 모두 기준 이상 → 화면 비율이 달라도 잘리지 않는다
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        // 캔버스 가운데 놓인 1920×1080 화면. 남는 가장자리는 카메라 배경색으로 채운다
        public static RectTransform Stage(Transform canvas, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Reference;
            return rt;
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        // 부모를 꽉 채운다
        public static RectTransform Fill(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Rect(Transform parent, string name, float x, float y, float w, float h, Color color, int radius = 0)
        {
            RectTransform rt = Box(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (radius > 0)
            {
                img.sprite = RoundedSprite(radius);
                img.type = Image.Type.Sliced;
            }
            return img;
        }

        // 테마의 모서리·테두리·그림자를 쓴 카드. edge면 팀 색 테마의 보조 색 줄을 위쪽 가장자리에 (점수판 머리띠 · 버튼처럼 생긴 칸은 false).
        // 줄은 밝은 칸에만 긋는다: 짙은 칸(먹색 · 메뉴 색)에는 edge여도 긋지 않는다 (팀 색 최소 규칙 2026-11-16)
        public static Image Card(Transform parent, string name, float x, float y, float w, float h, Theme t, Color? fill = null, bool edge = true)
        {
            Color color = fill ?? t.Panel;
            Image img = Rect(parent, name, x, y, w, h, color, t.Radius);
            if (t.CardBorder) Border(img, t.Line);
            if (t.ShadowColor.a > 0f)
            {
                var shadow = img.gameObject.AddComponent<Shadow>();
                shadow.effectColor = t.ShadowColor;
                shadow.effectDistance = t.ShadowOffset;
            }
            if (edge && IsLight(color)) TopEdge(img.transform, w, h, t.Edge, color, t.Radius);
            return img;
        }

        // 밝은 칸인지 (흰 칸 · 옅은 칸. 보조 색 줄을 긋는 칸)
        public static bool IsLight(Color c) => c.grayscale > 0.5f;

        public const float EdgeWidth = 5f;   // 보조 색 줄 두께 (팀 색 테마 G안 4-3)

        // 칸 위쪽 가장자리의 보조 색 줄 (팀 색 테마 G안 4-3, 시안의 border-top 5px). edge 알파가 0이면(팀 색이 없는 테마) 그리지 않는다.
        // 둥근 모서리를 따라가게: 줄 색 둥근 사각형(높이 2r) 위에 칸 색 둥근 사각형을 5 아래로 겹쳐 덮는다. 칸 색이 반투명이면 덮을 수 없어 긋지 않는다.
        // 칸을 그린 바로 뒤에 불러야 나중에 그린 글자 · 그림이 줄 위에 온다
        public static void TopEdge(Transform card, float w, float h, Color edge, Color fill, int radius)
        {
            if (edge.a <= 0f || fill.a < 0.99f || h <= EdgeWidth) return;
            if (radius <= 0)
            {
                Rect(card, "Edge", 0f, 0f, w, EdgeWidth, edge).raycastTarget = false;
                return;
            }
            float round = radius * 2f;
            Rect(card, "Edge", 0f, 0f, w, Mathf.Min(round, h), edge, radius).raycastTarget = false;
            Rect(card, "EdgeCover", 0f, EdgeWidth, w, Mathf.Min(round, h - EdgeWidth), fill, radius).raycastTarget = false;
        }

        public static void Border(Graphic g, Color color, float width = 1f)
        {
            // 투명 · 반투명 바탕: Outline은 그래픽 투명도를 따라가 테두리가 사라지니 테두리만 그리는 도형을 위에 얹는다
            if (g.color.a < TranslucentFill)
            {
                RectTransform ring = Box(g.transform, "Ring", 0f, 0f, 0f, 0f);
                ring.anchorMin = Vector2.zero;
                ring.anchorMax = Vector2.one;
                ring.offsetMin = Vector2.zero;
                ring.offsetMax = Vector2.zero;
                ring.gameObject.AddComponent<CanvasRenderer>();   // 코드로 만든 Graphic에는 자동으로 붙지 않는다
                var line = ring.gameObject.AddComponent<RingGraphic>();
                line.color = color;
                line.Thickness = width;
                line.Radius = RadiusOf(g);
                line.raycastTarget = false;
                return;
            }
            var outline = g.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
        }

        public static Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color,
            TextAnchor align = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal, Font font = null)
        {
            RectTransform rt = Box(parent, name, x, y, w, h);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = font ?? Body;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = align;
            label.supportRichText = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        // 가운데 정렬 글자를 가진 버튼. onClick이 null이거나 interactable이 false면 흐리게
        public static Button Button(Transform parent, string name, string label, float x, float y, float w, float h,
            Color fill, Color text, int radius, UnityAction onClick, Color? border = null, int fontSize = 17, bool interactable = true)
        {
            Image img = Rect(parent, name, x, y, w, h, fill, radius);
            if (border.HasValue) Border(img, border.Value);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.interactable = interactable && onClick != null;
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
                button.onClick.AddListener(UiSound.AfterClick);
            }
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f);
            colors.pressedColor = new Color(0.80f, 0.80f, 0.80f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            button.colors = colors;
            Text t = Label(img.transform, "Label", label, 0f, 0f, w, h, fontSize, text, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (!button.interactable) t.color = new Color(text.r, text.g, text.b, text.a * 0.55f);
            return button;
        }

        // 가로 막대: 트랙 위에 0~1 비율만큼 채운다
        // 만든 막대(트랙)를 돌려준다: 다시 그릴 때 이름으로 찾지 말고 이걸 지운다 (Destroy는 프레임 끝에 일어나 Find가 옛 막대를 찾는다)
        public static Image Bar(Transform parent, string name, float x, float y, float w, float h, float ratio, Color track, Color fill)
        {
            Image bg = Rect(parent, name, x, y, w, h, track, Mathf.RoundToInt(h / 2f));
            float filled = Mathf.Clamp01(ratio) * w;
            if (filled >= 1f) Rect(bg.transform, "Fill", 0f, 0f, Mathf.Max(filled, h), h, fill, Mathf.RoundToInt(h / 2f));
            return bg;
        }

        // 자주 바뀌는 글자(시계 · 점수 등)를 제 캔버스에 둔다: 글자가 바뀌어도 큰 화면 캔버스 전체를 다시 묶지 않고 이 작은 캔버스만 다시 묶는다.
        // 정렬은 부모를 따르고(overrideSorting 없음) 누르는 것이 없어 GraphicRaycaster는 붙이지 않는다. 그림은 그대로다
        public static void OwnCanvas(Component target)
        {
            if (target == null || target.GetComponent<Canvas>() != null) return;
            target.gameObject.AddComponent<Canvas>();
        }

        // Bar로 그린 막대의 채움만 바꾼다 (Bar와 같은 모양: 1px 미만이면 채움 없음, 폭은 높이 이상). 막대를 새로 만들지 않는다
        public static void SetBar(Image bar, float w, float h, float ratio, Color fill)
        {
            float filled = Mathf.Clamp01(ratio) * w;
            Transform f = bar.transform.Find("Fill");
            if (filled < 1f)
            {
                if (f != null) f.gameObject.SetActive(false);
                return;
            }
            if (f == null)
            {
                Rect(bar.transform, "Fill", 0f, 0f, Mathf.Max(filled, h), h, fill, Mathf.RoundToInt(h / 2f));
                return;
            }
            f.gameObject.SetActive(true);
            ((RectTransform)f).sizeDelta = new Vector2(Mathf.Max(filled, h), h);
        }

        // 정수 슬라이더 (0~max): 가는 트랙, 채움, 둥근 손잡이. 값이 바뀌면 onChange (손으로 끄는 중에도)
        public static UnityEngine.UI.Slider Slider(Transform parent, string name, float x, float y, float w, float h, int max, int value,
            Color track, Color fill, Color knob, UnityAction<float> onChange)
        {
            const float trackH = 8f;
            RectTransform root = Box(parent, name, x, y, w, h);
            Rect(root, "Track", 0f, (h - trackH) / 2f, w, trackH, track, 4);
            RectTransform fillArea = Fill(root, "Fill Area");
            fillArea.offsetMin = new Vector2(0f, (h - trackH) / 2f);
            fillArea.offsetMax = new Vector2(0f, -(h - trackH) / 2f);
            Image fillImage = Rect(fillArea, "Fill", 0f, 0f, 0f, trackH, fill, 4);
            RectTransform fillRt = fillImage.rectTransform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;

            RectTransform handleArea = Fill(root, "Handle Slide Area");
            handleArea.offsetMin = new Vector2(h / 2f, 0f);
            handleArea.offsetMax = new Vector2(-h / 2f, 0f);
            RectTransform handleRt = Box(handleArea, "Handle", 0f, 0f, h, 0f);
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = new Vector2(0f, 1f);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(h, 0f);
            var handle = handleRt.gameObject.AddComponent<Image>();
            handle.sprite = Shapes.Circle;
            handle.color = knob;
            Border(handle, fill, 3f);

            var slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(value);
            if (onChange != null) slider.onValueChanged.AddListener(onChange);
            return slider;
        }

        public static Image Circle(Transform parent, string name, float x, float y, float size, Color color, string text, int fontSize, Color? textColor = null)
        {
            RectTransform rt = Box(parent, name, x, y, size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Shapes.Circle;
            img.color = color;
            Text label = Label(rt, "Text", text, 0f, 0f, size, size, fontSize, textColor ?? Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            CenterOnGlyphs(label);
            return img;
        }

        // 유니폼 원: 테두리 색 원 안에 바탕 원과 글자 (TeamUniforms). 테두리 두께는 지름의 1/14 (최소 3)
        public static Image Uniform(Transform parent, string name, float x, float y, float size, TeamUniform u, string text, int fontSize)
        {
            float ring = Mathf.Max(3f, Mathf.Round(size / 14f));
            Image outer = Circle(parent, name, x, y, size, u.Ring, "", fontSize);
            Circle(outer.transform, "Fill", ring, ring, size - ring * 2f, u.Fill, text, fontSize, u.Text);
            return outer;
        }

        // 팀 원: 유니폼 테두리 + 흰 바탕 + 구단 마크. 마크 그림이 없는 팀은 유니폼 원에 약자 글자
        public static Image TeamBadge(Transform parent, string name, float x, float y, float size, TeamUniform u, string abbr, int fontSize)
        {
            Sprite mark = TeamMarks.Of(abbr);
            if (mark == null) return Uniform(parent, name, x, y, size, u, abbr, fontSize);
            float ring = Mathf.Max(3f, Mathf.Round(size / 14f));
            Image outer = Circle(parent, name, x, y, size, u.Ring, "", fontSize);
            float inner = size - ring * 2f;
            Image fill = Circle(outer.transform, "Fill", ring, ring, inner, Color.white, "", fontSize);
            float markSize = inner * MarkShare;
            RectTransform box = Box(fill.transform, "Mark", (inner - markSize) / 2f, (inner - markSize) / 2f, markSize, markSize);
            var image = box.gameObject.AddComponent<Image>();
            image.sprite = mark;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return outer;
        }

        // 표 안의 구단 마크: 원 없이 그림만. 마크 그림이 없는 팀은 같은 자리 가운데에 팀 색 점
        public static Image TeamMark(Transform parent, string name, float x, float y, float size, string abbr, Color fallback)
        {
            Sprite mark = TeamMarks.Of(abbr);
            if (mark == null)
            {
                float dot = Mathf.Round(size * DotShare);
                return Circle(parent, name, x + (size - dot) / 2f, y + (size - dot) / 2f, dot, fallback, "", 1);
            }
            RectTransform box = Box(parent, name, x, y, size, size);
            var image = box.gameObject.AddComponent<Image>();
            image.sprite = mark;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private const float DotShare = 0.45f;    // 마크 칸에서 대신 그리는 점의 크기
        private const float MarkShare = 0.76f;   // 안쪽 원 지름에서 마크가 차지하는 비율

        // 글자 모양의 가운데를 상자 가운데에 맞춘다. 레거시 Text는 줄 높이(위아래 여백 포함)로 가운데를 잡아 한글 OS 글꼴에서 글자가 아래로 처진다
        public static void CenterOnGlyphs(Text label)
        {
            if (!GlyphBounds(label, out Rect glyphs)) return;
            RectTransform rt = label.rectTransform;
            rt.anchoredPosition += rt.rect.center - glyphs.center;
        }

        private static readonly TextGenerator GlyphGenerator = new TextGenerator();   // 메인 스레드에서만 쓴다

        // 그려질 글자들이 차지하는 사각형 (label의 RectTransform 기준 좌표). 글자가 없으면 false
        public static bool GlyphBounds(Text label, out Rect bounds)
        {
            bounds = default;
            if (string.IsNullOrEmpty(label.text)) return false;
            TextGenerator gen = GlyphGenerator;   // 다시 쓴다 (새로 만들면 정점 목록을 미리 잡아 한 번에 20KB쯤 할당한다)
            gen.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size));
            IList<UIVertex> verts = gen.verts;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i + 3 < verts.Count; i += 4)
            {
                Vector3 a = verts[i].position, c = verts[i + 2].position;
                if (Mathf.Approximately(a.x, c.x) || Mathf.Approximately(a.y, c.y)) continue;   // 띄어쓰기 등 빈 칸
                minX = Mathf.Min(minX, a.x, c.x);
                maxX = Mathf.Max(maxX, a.x, c.x);
                minY = Mathf.Min(minY, a.y, c.y);
                maxY = Mathf.Max(maxY, a.y, c.y);
            }
            if (minX > maxX) return false;
            float unit = 1f / label.pixelsPerUnit;
            bounds = UnityEngine.Rect.MinMaxRect(minX * unit, minY * unit, maxX * unit, maxY * unit);
            return true;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#else
            // 새 Input System만 켜면 StandaloneInputModule이 매 프레임 예외를 낸다. 그때는 InputSystemUIInputModule을 붙여야 한다
            Debug.LogError("UI needs the legacy Input Manager (Project Settings > Player > Active Input Handling: Both or Input Manager)");
#endif
        }

        // 반경 r(px)인 흰 둥근 사각형. 9-slice로 늘려 쓴다 (1 텍셀 = 기준 해상도 1px)
        private const float TranslucentFill = 0.5f;

        // 둥근 모서리 그림(Rounded{n})을 쓰는 Image면 그 반지름, 아니면 0
        private static float RadiusOf(Graphic g) =>
            g is Image img && img.sprite != null && img.sprite.texture != null && img.sprite.texture.name.StartsWith("Rounded")
            && int.TryParse(img.sprite.texture.name.Substring("Rounded".Length), out int r) ? r : 0f;

        private static Sprite RoundedSprite(int radius)
        {
            radius = Mathf.Clamp(radius, 1, SpriteSize / 2 - 1);
            if (Rounded.TryGetValue(radius, out Sprite cached) && cached != null) return cached;

            var tex = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = $"Rounded{radius}",
            };
            var pixels = new Color32[SpriteSize * SpriteSize];
            for (int y = 0; y < SpriteSize; y++)
            {
                for (int x = 0; x < SpriteSize; x++)
                {
                    // 가장 가까운 모서리 원의 중심까지 거리로 안티앨리어싱
                    float cx = Mathf.Clamp(x + 0.5f, radius, SpriteSize - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, SpriteSize - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    pixels[y * SpriteSize + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var border = new Vector4(radius, radius, radius, radius);
            Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, SpriteSize, SpriteSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            Rounded[radius] = sprite;
            return sprite;
        }

        private static Font OsFont(params string[] names)
        {
            Font f = Font.CreateDynamicFontFromOSFont(names, 32);
            return f != null ? f : Shapes.Font;
        }
    }
}
