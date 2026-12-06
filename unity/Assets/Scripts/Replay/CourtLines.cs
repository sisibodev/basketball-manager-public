using System.Collections.Generic;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 코트 라인을 한 번 텍스처로 구워 스프라이트로 깐다 (거리 함수로 가장자리를 계산해 어느 기기에서도 매끈하다).
    // 코트는 상하좌우 대칭이라 오른쪽 위 1/4만 굽고 네 장으로 뒤집어 깐다. 흰색으로 구워 색은 스프라이트 색으로 입힌다
    public static class CourtLines
    {
        public const int PixelsPerFoot = 28;
        public const float Wear = 0f;              // 낡은 느낌(알파 흔들기)은 끈다: 선은 나무결이 비치지 않고 또렷하게 (2026-11-17 사용자)
        private const float WearCell = 3.5f;       // 얼룩 크기 (피트)
        private const float WearDetailCell = 0.9f;
        private const int Tile = 16;               // 이 크기 칸마다 선에서 먼 칸은 건너뛴다
        private const int PaintTex = 128;
        private const float PaintWear = 0.06f;
        public static readonly Color LineTint = new Color(0.97f, 0.95f, 0.89f, 1f);   // 따뜻한 흰색, 불투명 (나무결이 비치지 않게)

        public static int QuarterWidth => Mathf.CeilToInt(CourtLayout.HalfLength * PixelsPerFoot);
        public static int QuarterHeight => Mathf.CeilToInt(CourtLayout.HalfWidth * PixelsPerFoot);

        // 보조색 선(노 차지 존 + 자유투 서클 레인 쪽 점선)만 담는 1/4 코트 안 작은 칸 (피트, 1/4 코트 좌표).
        // 자유투 선 1ft 앞부터 베이스라인까지, 가운데 선부터 자유투 서클 바깥 1ft까지
        public static Rect AccentRect => new Rect(CourtLayout.HalfLength - CourtLayout.PaintLength - 1f, 0f,
            CourtLayout.PaintLength + 1f, CourtLayout.CircleRadius + 1f);
        public static int AccentWidth => Mathf.CeilToInt(AccentRect.width * PixelsPerFoot);
        public static int AccentHeight => Mathf.CeilToInt(AccentRect.height * PixelsPerFoot);

        private static Texture2D _texture;
        private static Sprite _sprite;
        private static Texture2D _accentTexture;
        private static Sprite _accentSprite;
        private static Sprite _paint;

        // 구운 1/4 코트 라인 (한 번만 굽고 모든 코트가 같이 쓴다). 보조색 선은 빠져 있다
        public static Texture2D Texture
        {
            get
            {
                if (_texture != null) return _texture;
                _sprite = null;
                _texture = MakeTexture("CourtLines", QuarterWidth, QuarterHeight, BakeAlpha(QuarterWidth, QuarterHeight));
                return _texture;
            }
        }

        // 피벗이 코트 가운데(텍스처 왼쪽 아래)인 1/4 스프라이트
        public static Sprite Sprite
        {
            get
            {
                Texture2D tex = Texture;
                if (_sprite != null) return _sprite;
                _sprite = MakeSprite(tex);
                return _sprite;
            }
        }

        // 보조색 선만 구운 칸 스프라이트 (피벗은 칸 왼쪽 아래, AccentRect.min에 놓는다). 홈 보조색은 스프라이트 색으로 입힌다
        public static Sprite AccentSprite
        {
            get
            {
                if (_accentTexture == null)
                {
                    _accentSprite = null;
                    _accentTexture = MakeTexture("CourtAccentLines", AccentWidth, AccentHeight, BakeAccentAlpha());
                }
                if (_accentSprite == null) _accentSprite = MakeSprite(_accentTexture);
                return _accentSprite;
            }
        }

        // 페인트 구역 칠 (흰색 + 아주 옅은 얼룩, 1×1 유닛). 구단 색은 스프라이트 색으로 입힌다
        public static Sprite PaintSprite => _paint != null ? _paint : (_paint = MakePaint());

        // 라인 네 장과 보조색 선 네 장을 court 아래에 깐다 (음수 비율로 뒤집기). accent = 페인트 안 두 선의 색 (작업 83 B안: 홈 보조색)
        public static void Attach(Transform court, int order, Color accent)
        {
            var root = new GameObject("Lines").transform;
            root.SetParent(court, false);
            Vector2 accentAt = AccentRect.min;
            foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
            {
                Shapes.Sprite(root, "Quarter", Sprite, LineTint, Vector2.zero, new Vector2(sx, sy), order);
                Shapes.Sprite(root, "Accent", AccentSprite, accent, new Vector2(accentAt.x * sx, accentAt.y * sy), new Vector2(sx, sy), order);
            }
        }

        private static Texture2D MakeTexture(string name, int w, int h, byte[] alpha)
        {
            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, alpha[i]);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);   // 밉맵(멀리서 깜빡임 방지) 만들고 CPU 사본은 버린다
            return tex;
        }

        private static Sprite MakeSprite(Texture2D tex)
        {
            Sprite s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, PixelsPerFoot, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }

        // ── 굽기 ──

        private struct Mark
        {
            public bool Arc;
            public bool Accent;               // 홈 보조색으로 그리는 선 (따로 굽는다)
            public Vector2 A, B;              // 선분 양 끝 (호면 A = 중심)
            public float HalfWidth;
            public float Radius, Mid, Half;   // 호: 반지름, 가운데 각, 반각 (라디안)
        }

        private static Mark AsAccent(Mark mark)
        {
            mark.Accent = true;
            return mark;
        }

        private static Mark Seg(Vector2 a, Vector2 b, float halfWidth) => new Mark { A = a, B = b, HalfWidth = halfWidth };

        private static Mark Arc(Vector2 c, float r, float fromDeg, float toDeg, float halfWidth) => new Mark
        {
            Arc = true, A = c, Radius = r, HalfWidth = halfWidth,
            Mid = (fromDeg + toDeg) * 0.5f * Mathf.Deg2Rad, Half = Mathf.Abs(toDeg - fromDeg) * 0.5f * Mathf.Deg2Rad,
        };

        // 오른쪽 반 코트의 모든 표시 (월드 피트 좌표). 끝은 실제 페인트처럼 네모
        private static List<Mark> RightHalfMarks()
        {
            float hw = CourtLayout.LineWidth / 2f, bw = CourtLayout.BoundaryLineWidth / 2f;
            float hl = CourtLayout.HalfLength, hy = CourtLayout.HalfWidth;
            float lane = CourtLayout.PaintWidth / 2f, ft = hl - CourtLayout.PaintLength;
            var basket = new Vector2(CourtLayout.BasketX, 0f);
            float board = hl - CourtLayout.BackboardFromBaseline;
            float ra = CourtLayout.RestrictedRadius + hw;
            var m = new List<Mark>
            {
                // 경계 (코트 안쪽에 조금 굵게), 하프 라인, 센터 서클 두 개 (원 치수는 선 바깥 가장자리까지)
                Seg(new Vector2(hl - bw, -hy), new Vector2(hl - bw, hy), bw),
                Seg(new Vector2(0f, hy - bw), new Vector2(hl, hy - bw), bw),
                Seg(new Vector2(0f, -hy + bw), new Vector2(hl, -hy + bw), bw),
                Seg(new Vector2(0f, -hy), new Vector2(0f, hy), hw),
                Arc(Vector2.zero, CourtLayout.CircleRadius - hw, 0f, 360f, hw),
                // 레인 선과 자유투 선 (레인 폭 16ft·자유투 선 19ft는 바깥 가장자리까지)
                Seg(new Vector2(hl, lane - hw), new Vector2(ft, lane - hw), hw),
                Seg(new Vector2(hl, -lane + hw), new Vector2(ft, -lane + hw), hw),
                Seg(new Vector2(ft + hw, -lane), new Vector2(ft + hw, lane), hw),
                // 자유투 서클: 코트 가운데 쪽 반원은 실선
                Arc(new Vector2(ft, 0f), CourtLayout.CircleRadius - hw, 90f, 270f, hw),
                // 노 차지 존: 골대 중심 4ft 반원 + 백보드 면까지 직선 (홈 보조색)
                AsAccent(Arc(basket, ra, 90f, 270f, hw)),
                AsAccent(Seg(new Vector2(basket.x, ra), new Vector2(board, ra), hw)),
                AsAccent(Seg(new Vector2(basket.x, -ra), new Vector2(board, -ra), hw)),
            };

            // 자유투 서클 레인 쪽 반원: 점선 (레인 선 쪽 끝은 반 칸 비운다, 홈 보조색)
            float step = 180f / CourtLayout.FtDashCount, dash = step * CourtLayout.FtDashFill;
            for (int k = 0; k < CourtLayout.FtDashCount; k++)
            {
                float mid = -90f + step * (k + 0.5f);
                m.Add(AsAccent(Arc(new Vector2(ft, 0f), CourtLayout.CircleRadius - hw, mid - dash / 2f, mid + dash / 2f, hw)));
            }

            // 3점 라인: 코너 직선 + 호 (이음매가 비지 않게 서로 선 폭 반만큼 겹친다)
            float r3 = CourtLayout.ThreeRadius - hw, y3 = CourtLayout.CornerThreeY - hw;
            float cornerX = basket.x - Mathf.Sqrt(r3 * r3 - y3 * y3);
            float corner = (Mathf.Asin(y3 / r3) + hw / r3) * Mathf.Rad2Deg;
            m.Add(Seg(new Vector2(hl, y3), new Vector2(cornerX - hw, y3), hw));
            m.Add(Seg(new Vector2(hl, -y3), new Vector2(cornerX - hw, -y3), hw));
            m.Add(Arc(basket, r3, 180f - corner, 180f + corner, hw));

            foreach (float sy in new[] { 1f, -1f })
            {
                // 중립 구역 블록 (7~8ft, 레인 밖 8인치 칠)
                float nz = CourtLayout.NeutralZoneDepth / 2f, nzX = hl - CourtLayout.NeutralZoneFromBaseline;
                m.Add(Seg(new Vector2(nzX, sy * (lane + nz)), new Vector2(nzX - CourtLayout.NeutralZoneLength, sy * (lane + nz)), nz));
                // 레인 자리 표시: 각 자리의 자유투 선 쪽 2인치 (레인 밖 6인치)
                foreach (float space in new[] { CourtLayout.LaneSpace1FromBaseline, CourtLayout.LaneSpace2FromBaseline, CourtLayout.LaneSpace3FromBaseline })
                {
                    float x = hl - (space + CourtLayout.LaneSpaceLength / 2f + hw);
                    m.Add(Seg(new Vector2(x, sy * lane), new Vector2(x, sy * (lane + CourtLayout.LaneMarkDepth)), hw));
                }
                // 베이스라인 표시 (레인 밖 3ft, 코트 안으로 6인치)
                float endY = sy * (lane + CourtLayout.EndHashFromLane + hw);
                m.Add(Seg(new Vector2(hl - 2f * bw, endY), new Vector2(hl - 2f * bw - CourtLayout.EndHashLength, endY), hw));
                // 13ft 표시 (레인 선에서 3ft 떨어져 6인치, 베이스라인과 나란히)
                float boxX = hl - CourtLayout.BoxOutHashFromBaseline - hw, boxY = lane + CourtLayout.EndHashFromLane;
                m.Add(Seg(new Vector2(boxX, sy * boxY), new Vector2(boxX, sy * (boxY + CourtLayout.BoxOutHashLength)), hw));
                // 사이드라인 28ft 표시 (코트 안으로 3ft)
                float sideX = hl - CourtLayout.SidelineHashFromBaseline - hw, sideY = hy - 2f * bw;
                m.Add(Seg(new Vector2(sideX, sy * sideY), new Vector2(sideX, sy * (sideY - CourtLayout.SidelineHashLength)), hw));
            }
            return m;
        }

        // 1/4 코트(x 0~47, y 0~25 피트)의 흰 선 알파 (보조색 선은 빼고). 칸 가운데가 선에서 멀면 칸 전체를 건너뛴다
        public static byte[] BakeAlpha(int w, int h) => Bake(w, h, Vector2.zero, accent: false);

        // 보조색 선(노 차지 존 + 자유투 서클 레인 쪽 점선)만의 알파, AccentRect 칸 (AccentWidth × AccentHeight)
        public static byte[] BakeAccentAlpha() => Bake(AccentWidth, AccentHeight, AccentRect.min, accent: true);

        // origin = 텍스처 왼쪽 아래의 1/4 코트 좌표(피트)
        private static byte[] Bake(int w, int h, Vector2 origin, bool accent)
        {
            var cover = new float[w * h];
            float px = 1f / PixelsPerFoot;
            float skip = (Tile * 0.7072f + 2f) * px;   // 칸 반대각선 + 여유
            foreach (Mark mark in RightHalfMarks())
            {
                if (mark.Accent != accent) continue;
                Bounds(mark, out Vector2 lo, out Vector2 hi);
                lo -= origin;
                hi -= origin;
                int tx0 = Mathf.Max(0, Mathf.FloorToInt(lo.x * PixelsPerFoot) / Tile), tx1 = Mathf.Min((w - 1) / Tile, Mathf.FloorToInt(hi.x * PixelsPerFoot) / Tile);
                int ty0 = Mathf.Max(0, Mathf.FloorToInt(lo.y * PixelsPerFoot) / Tile), ty1 = Mathf.Min((h - 1) / Tile, Mathf.FloorToInt(hi.y * PixelsPerFoot) / Tile);
                for (int ty = ty0; ty <= ty1; ty++)
                {
                    for (int tx = tx0; tx <= tx1; tx++)
                    {
                        var center = origin + new Vector2((tx + 0.5f) * Tile * px, (ty + 0.5f) * Tile * px);
                        if (Distance(mark, center) > skip) continue;
                        FillTile(mark, cover, w, h, tx, ty, px, origin);
                    }
                }
            }
            var alpha = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float c = cover[y * w + x];
                    if (c <= 0f) continue;
                    c *= 1f - Wear * WearNoise(origin.x + (x + 0.5f) * px, origin.y + (y + 0.5f) * px);
                    alpha[y * w + x] = (byte)Mathf.RoundToInt(c * 255f);
                }
            }
            return alpha;
        }

        // 1/4 코트 좌표(피트)의 굽힌 알파 0~1 (시험용)
        public static float AlphaAt(byte[] alpha, int w, Vector2 quarterFeet)
        {
            int x = Mathf.FloorToInt(quarterFeet.x * PixelsPerFoot), y = Mathf.FloorToInt(quarterFeet.y * PixelsPerFoot);
            return alpha[y * w + x] / 255f;
        }

        private static void FillTile(Mark mark, float[] cover, int w, int h, int tx, int ty, float px, Vector2 origin)
        {
            int x1 = Mathf.Min(w, (tx + 1) * Tile), y1 = Mathf.Min(h, (ty + 1) * Tile);
            for (int y = ty * Tile; y < y1; y++)
            {
                for (int x = tx * Tile; x < x1; x++)
                {
                    // 거리(픽셀)로 1픽셀 폭 안티앨리어싱
                    float c = Mathf.Clamp01(0.5f - Distance(mark, origin + new Vector2((x + 0.5f) * px, (y + 0.5f) * px)) * PixelsPerFoot);
                    int i = y * w + x;
                    if (c > cover[i]) cover[i] = c;
                }
            }
        }

        private static void Bounds(Mark mark, out Vector2 lo, out Vector2 hi)
        {
            float pad = mark.HalfWidth + 0.1f;
            if (mark.Arc)
            {
                lo = mark.A - Vector2.one * (mark.Radius + pad);
                hi = mark.A + Vector2.one * (mark.Radius + pad);
                return;
            }
            lo = Vector2.Min(mark.A, mark.B) - Vector2.one * pad;
            hi = Vector2.Max(mark.A, mark.B) + Vector2.one * pad;
        }

        // 표시까지의 거리 (안이면 음수). 선분은 네모 끝, 호는 반지름 방향으로 자른 끝
        private static float Distance(Mark mark, Vector2 p)
        {
            if (!mark.Arc)
            {
                Vector2 d = mark.B - mark.A;
                float len = d.magnitude;
                Vector2 dir = len > 0f ? d / len : Vector2.right;
                Vector2 q = p - (mark.A + mark.B) * 0.5f;
                float u = Mathf.Abs(Vector2.Dot(q, dir)) - len * 0.5f;
                float v = Mathf.Abs(dir.x * q.y - dir.y * q.x) - mark.HalfWidth;
                return Mathf.Max(u, v);
            }
            Vector2 o = p - mark.A;
            float radial = Mathf.Abs(o.magnitude - mark.Radius) - mark.HalfWidth;
            if (mark.Half >= Mathf.PI) return radial;
            float off = Mathf.DeltaAngle(mark.Mid * Mathf.Rad2Deg, Mathf.Atan2(o.y, o.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            if (Mathf.Abs(off) <= mark.Half) return radial;
            float end = mark.Mid + Mathf.Sign(off) * mark.Half;
            var t = new Vector2(Mathf.Cos(end), Mathf.Sin(end));
            Vector2 n = new Vector2(-t.y, t.x) * Mathf.Sign(off);
            return Mathf.Max(Mathf.Abs(Vector2.Dot(o, t) - mark.Radius) - mark.HalfWidth, Vector2.Dot(o, n));
        }

        // 결정적인 값 잡음 0~1 (큰 얼룩 + 잔 얼룩)
        private static float WearNoise(float x, float y) =>
            0.7f * ValueNoise(x / WearCell, y / WearCell, 17) + 0.3f * ValueNoise(x / WearDetailCell, y / WearDetailCell, 91);

        private static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static Sprite MakePaint()
        {
            var tex = new Texture2D(PaintTex, PaintTex, TextureFormat.RGBA32, false, false)
            {
                name = "CourtPaint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[PaintTex * PaintTex];
            float fx = CourtLayout.PaintLength / PaintTex, fy = CourtLayout.PaintWidth / PaintTex;
            for (int y = 0; y < PaintTex; y++)
            {
                for (int x = 0; x < PaintTex; x++)
                {
                    float a = 1f - PaintWear * WearNoise((x + 0.5f) * fx + 50f, (y + 0.5f) * fy);
                    pixels[y * PaintTex + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            Sprite s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, PaintTex, PaintTex), new Vector2(0.5f, 0.5f), PaintTex, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}
