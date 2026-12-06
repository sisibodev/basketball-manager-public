using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Unity.Data;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 탑다운 풀코트 (바닥, 페인트, 구운 라인, 백보드·림)
    public static class CourtRenderer
    {
        private const float Apron = 4f;
        private const float BackboardHalfWidth = 3f;   // 백보드 6ft
        private const float BackboardThickness = 0.35f;
        private const float RimLineWidth = 0.2f;
        public const float PaintAlpha = 0.8f;          // 페인트 사이로 나무 결이 비친다
        private static readonly Color Floor = new Color(0.82f, 0.64f, 0.42f);
        private static readonly Color ApronColor = new Color(0.20f, 0.24f, 0.32f);
        private static readonly Color PaintColor = new Color(0.70f, 0.40f, 0.28f);
        private static readonly Color BoardColor = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color RimColor = new Color(1f, 0.45f, 0.1f);
        private const float PaintDarken = 0.15f;  // 구단 색 페인트 (선수 원이 묻히지 않게 조금 어둡게)
        private const float ApronDarken = 0.6f;   // 코트 밖은 구단 색을 더 어둡게

        // home이 있으면 홈 구단 경기장: 페인트·코트 밖은 구단 색(코드), 나무 바닥과 가운데 무늬는 Resources/Courts/{약칭} 이미지.
        // 라인은 늘 코드로 구워(CourtLines) 선수 위치와 맞는다. 이미지가 없는 팀은 색만, 구단 색도 없으면 기본 코트
        public static Transform Build(Transform parent, TeamIdentity home = null)
        {
            var court = new GameObject("Court").transform;
            court.SetParent(parent, false);

            Color paint = PaintColor, apron = ApronColor;
            Color primary = default;
            bool teamColors = home != null && home.HasColors && ColorUtility.TryParseHtmlString(home.PrimaryColor, out primary);
            if (teamColors)
            {
                paint = Color.Lerp(primary, Color.black, PaintDarken);
                apron = Color.Lerp(primary, Color.black, ApronDarken);
            }
            Sprite floorImage = home == null ? null : FloorSprite(home.Abbr);

            Shapes.Sprite(court, "Apron", Shapes.Square, apron, Vector2.zero,
                new Vector2(CourtLayout.Length + Apron * 2, CourtLayout.Width + Apron * 2), 0);
            if (floorImage != null) Shapes.Sprite(court, "Floor", floorImage, Color.white, Vector2.zero, new Vector2(CourtLayout.Length, CourtLayout.Width * floorImage.rect.width / floorImage.rect.height), 1);
            else Shapes.Sprite(court, "Floor", Shapes.Square, Floor, Vector2.zero, new Vector2(CourtLayout.Length, CourtLayout.Width), 1);
            if (floorImage == null && teamColors)
            {
                // 무늬 이미지가 없으면 가운데 서클을 구단 색으로 채운다
                Shapes.Sprite(court, "CenterFill", Shapes.Circle, paint, Vector2.zero, Vector2.one * CourtLayout.CircleRadius * 2f, 2);
            }

            paint.a = PaintAlpha;
            End(court, +1, paint);
            End(court, -1, paint);
            CourtLines.Attach(court, 3, AccentLineColor(home));   // 모든 라인·표시는 구운 텍스처 (선수 위치와 같은 좌표)
            return court;
        }

        // 페인트 안 두 선(노 차지 존 + 자유투 서클 레인 쪽 점선)의 색: 홈 보조색 그대로 (작업 83 B안). 구단 색이 없으면 흰 선
        public static Color AccentLineColor(TeamIdentity home)
        {
            if (home == null || !home.HasColors || !ColorUtility.TryParseHtmlString(home.SecondaryColor, out Color secondary)) return CourtLines.LineTint;
            secondary.a = 1f;
            return secondary;
        }

        private static readonly Dictionary<string, Sprite> Floors = new Dictionary<string, Sprite>();

        // 구단 바닥 이미지 (가로 1칸짜리 스프라이트: 세로 크기를 비율로 나눠 놓으면 코트를 정확히 덮는다). 없으면 null
        public static Sprite FloorSprite(string abbr)
        {
            // 실제·가상 리그는 전용 구장. 그 외 리그는 팀 이름 마크 구장(새 구장 이미지로 확정), 그 이미지가 없으면 기존 구장
            string league = LeagueArt.LeagueCourtPath(abbr);
            return (league == null ? null : Load(league)) ?? Load($"CourtsV2/{abbr}") ?? Load($"Courts/{abbr}");
        }

        private static readonly Dictionary<string, bool> DarkFloors = new Dictionary<string, bool>();
        private const int ProbeW = 16, ProbeH = 9;
        private const float ProbeMargin = 0.08f;   // 코트 밖 여백은 빼고 잰다
        private const float NameLuminancePlus05 = 0.0565f;   // 검은 이름 글씨의 상대 밝기 + 0.05

        // 이 구장 바닥에서 검은 글씨보다 흰 글씨가 더 잘 보이는가 (바닥 평균 밝기와의 대비)
        public static bool NeedsWhiteNames(string abbr)
        {
            Sprite floor = abbr == null ? null : FloorSprite(abbr);
            if (floor == null) return false;
            string key = floor.texture.name + floor.texture.GetInstanceID();
            if (DarkFloors.TryGetValue(key, out bool known)) return known;
            float lum = AverageLuminance(floor.texture);
            bool dark = 1.05f / (lum + 0.05f) > (lum + 0.05f) / NameLuminancePlus05;
            DarkFloors[key] = dark;
            return dark;
        }

        private static float AverageLuminance(Texture source)
        {
            RenderTexture rt = RenderTexture.GetTemporary(ProbeW, ProbeH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(source, rt, new Vector2(1f - ProbeMargin * 2f, 1f - ProbeMargin * 2f), new Vector2(ProbeMargin, ProbeMargin));
            RenderTexture.active = rt;
            var read = new Texture2D(ProbeW, ProbeH, TextureFormat.RGBA32, false, false);
            read.ReadPixels(new Rect(0f, 0f, ProbeW, ProbeH), 0, 0);
            Color[] pixels = read.GetPixels();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            if (Application.isPlaying) Object.Destroy(read);
            else Object.DestroyImmediate(read);
            float sum = 0f;
            foreach (Color c in pixels) sum += 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);
            return sum / pixels.Length;
        }

        private static float Linear(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);

        private static Sprite Load(string path)
        {
            if (Floors.TryGetValue(path, out Sprite cached) && cached != null) return cached;
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width, 0, SpriteMeshType.FullRect);
            Floors[path] = sprite;
            return sprite;
        }

        // 한쪽 끝 (side +1 = 오른쪽): 페인트 칠, 백보드, 림
        private static void End(Transform court, int side, Color paintColor)
        {
            float baseline = CourtLayout.HalfLength * side;
            float ftLine = baseline - CourtLayout.PaintLength * side;
            Shapes.Sprite(court, "Paint", CourtLines.PaintSprite, paintColor, new Vector2((baseline + ftLine) / 2f, 0f),
                new Vector2(CourtLayout.PaintLength, CourtLayout.PaintWidth), 2);

            float board = baseline - side * CourtLayout.BackboardFromBaseline;
            Shapes.Line(court, "Backboard", new List<Vector2> { new Vector2(board, -BackboardHalfWidth), new Vector2(board, BackboardHalfWidth) },
                false, BackboardThickness, BoardColor, 4);
            Shapes.Line(court, "Rim", Shapes.Arc(CourtLayout.Basket(side), CourtLayout.RimRadius, 0f, 360f, 24), true, RimLineWidth, RimColor, 5);
        }
    }
}
