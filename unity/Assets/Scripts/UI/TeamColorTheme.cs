using Basketball.Sim.Model;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // "팀 색" 테마: 팀의 주 색·보조 색에서 화면 색을 계산한다 (UI 다시 만들기 확정 시안 D01·D05, docs/ui-redo-implementation-list.md 6장).
    // 밝기·채도는 HLS 기준. 바탕은 주 색 밝기를 따라 0.17~0.36 (G안 4-1), 칸은 흰색, 짙은 판은 바탕 밝기의 0.68배.
    // G안 (2026-11-15 확정, 시안 P49Home* · 계산식은 mockup-scripts/gen_p47.py의 base_bg · tokens_a · reach · light)의 바탕 · 메뉴 판 계산은 그대로 쓴다.
    // 팀 색 최소 규칙 (2026-11-16 확정, 시안 P54 · P55 · P56, ui-handover-2026-11-16.md 1장): 팀 색은 메뉴 바탕(Side) · 내용 바탕(Bg) · 흰 칸 위 보조 색 줄(Edge) ·
    // 팀 주 색(TeamMain: 점수판 · 팀 띠 · 등번호 원 테두리)에만 남기고, 버튼 · 고른 것 · 내 선수 표시 · 강조 숫자 · 짙은 칸 · 글자는 FixedPalette의 고정 색
    public static class TeamColorTheme
    {
        public const string Name = "팀 색";

        private const float GrayPrimary = 0.15f;      // 주 색 채도가 이보다 낮으면 회색 팀
        private const float UsableSecondary = 0.25f;  // 보조 색 채도가 이 이상이면 그 색상을 빌린다
        private const float FaintSecondary = 0.04f;   // 이 이상이면 보조 색상을 옅게(40%) 쓴다
        private const float WhiteTextContrast = 4.5f;
        private const float BrightTeamContrast = 3f;  // 주 색 위 흰 글자 대비가 이보다 낮으면 밝은 팀
        public const float BgMinLightness = 0.17f;     // 바탕 밝기 범위 (주 색 밝기 × 0.9를 이 안으로)
        public const float BgMaxLightness = 0.36f;
        private const float BgFollow = 0.9f;
        private const float SideShare = 0.68f;         // 짙은 판(메뉴) 밝기 = 바탕 밝기 × 0.68
        private const float ShadowShare = 0.48f;       // 칸 그림자 밝기 = 바탕 밝기 × 0.48
        public const float ReachContrast = 2.2f;       // 보조 색이 바탕 · 메뉴 판 위에서 보이도록 채우는 대비
        public const float HiFloor = 0.70f;            // 짙은 판 위 강조 글자의 최소 밝기
        private const float ReachStep = 0.03f;
        private const int ReachSteps = 30;
        private static readonly Color MenuText = Hex("#E4E4E4");   // 메뉴 판 · 바탕 위 옅은 글자 (시안 gen_p54.py FIX의 stext)
        private static readonly Color CardShadow = new Color(0f, 0f, 0f, 0.35f);   // 칸 아래 그림자 (시안 FIX의 shadow rgba(0,0,0,.35))
        private static readonly Color SideCardEdge = new Color(1f, 1f, 1f, 0.2f);  // 메뉴 위 보유 자금 칸 테두리 (시안 inset 1px rgba(255,255,255,.2))
        private static readonly Color DarkInk = Hex("#121212");  // 큰 버튼 · 고른 메뉴 위 글자 (흰 글자 대비가 4.5 미만일 때)

        private enum Kind { Color, Muted, Mono }

        public static Theme For(TeamIdentity team, Theme baseline)
        {
            if (team == null || !team.HasColors) return baseline;
            Color primary = Hex(team.PrimaryColor), secondary = Hex(team.SecondaryColor);
            RgbToHls(primary, out float ph, out float pl, out float ps);
            RgbToHls(secondary, out float sh, out float sl, out float ss);

            (float h, float s, float k, Kind kind) = Classify(ph, ps, sh, ss);
            Theme t = baseline.Copy();
            t.Name = Name;

            // 바탕과 칸 (확정 F안, 시안 D09S17~19): 짙은 팀 색 바탕 + 흰 칸
            // G안 4-1: 주 색 채도가 0.15 이상인 팀은 바탕 밝기가 주 색 밝기를 따라간다 (남색 팀은 어둡게, 파랑 팀은 밝게).
            // 회색 · 검정 팀(주 색 채도 0.15 미만)은 예전 그대로 바탕 0.31 · 메뉴 0.22 · 그림자 0.15
            bool follow = kind == Kind.Color && ps >= GrayPrimary;
            float bl = follow ? Mathf.Clamp(pl * BgFollow, BgMinLightness, BgMaxLightness) : 0.31f;
            float bgSat = Mathf.Min(s + 0.1f, 0.6f) * k;
            t.Bg = Hls(h, bl, bgSat);
            t.ShadowColor = follow ? Hls(h, bl * ShadowShare, bgSat) : Hls(h, 0.15f, Mathf.Min(s + 0.1f, 0.7f) * k);
            t.Panel = Color.white;
            t.Panel2 = Hls(h, 0.955f, 0.25f * k);
            t.RowHi = t.Panel2;
            t.Line = Hls(h, 0.93f, 0.18f * k);    // 옅은 줄 (표 줄 구분)
            t.Line2 = Hls(h, 0.86f, 0.18f * k);   // 줄 · 막대 트랙
            t.Track = t.Line2;
            t.Side = Hls(h, follow ? bl * SideShare : 0.22f, Mathf.Min(s + 0.1f, 0.7f) * k);
            t.SideHover = t.SideActive = Hls(h, bl, Mathf.Min(s + 0.1f, 0.65f) * k);   // 메뉴 위 칸은 바탕과 같은 밝기 (예전 0.31 = 바탕)
            t.SideText = Hls(h, 0.86f, 0.35f * k);
            t.SideMuted = t.SideText;
            t.SideTitle = Color.white;
            t.Text = Hls(h, 0.12f, 0.2f * k);
            t.Sub = t.Muted = t.Dim = Hls(h, 0.32f, 0.12f * k);
            t.BgText = Color.white;      // 바탕 위에 바로 놓이는 머리글
            t.BgSub = t.SideText;

            // 강조색: 주 색을 흰 글자 대비 4.5 이상이 될 때까지 어둡게
            AccentFrom(h, pl, kind == Kind.Color ? Mathf.Max(s, 0.55f) : 0f, t);
            if (kind == Kind.Muted)
            {
                t.Accent = Hls(h, 0.30f, 0.4f);
                t.AccentDeep = Hls(h, 0.20f, 0.4f);
                t.AccentText = Hls(h, 0.28f, 0.4f);
            }
            if (kind == Kind.Mono) Monochrome(t);

            t.OnAccent = Color.white;
            if (kind == Kind.Color && Contrast(primary, Color.white) < BrightTeamContrast)
            {
                // 밝은 팀: 버튼 · 고른 메뉴는 팀 색 그대로 두고 글자를 어둡게, 옅은 바탕 위 글자 · 테두리는 어둡게 누른 색
                t.AccentText = t.Accent;
                t.Accent = primary;
                t.AccentDeep = Hls(ph, pl * 0.72f, ps);
                t.OnAccent = Hls(ph, 0.12f, Mathf.Min(ps, 0.6f));
            }
            Fixed(secondary, t);
            return t;
        }

        // 팀 색 최소 규칙: 바탕 · 메뉴 판 · 강조색(팀 주 색)이 다 정해진 뒤에 부른다.
        // 팀 주 색은 TeamMain · TeamDeep에 옮겨 두고(점수판 · 팀 띠가 쓴다), 강조 토큰은 모든 팀이 같은 고정 색으로 바꾼다
        private static void Fixed(Color secondary, Theme t)
        {
            t.TeamMain = t.Accent;
            t.TeamDeep = t.AccentDeep;
            t.Edge = Reach(secondary, t.Bg, ReachContrast);   // 흰 칸 위쪽 줄만 보조 색 (바탕 위에서 보이게 밝기만 옮긴다, 시안의 edge = G안 cta)

            // 금색: 주 버튼 · 고른 메뉴 · 탭 · 칩 · 내 선수 표시 · 강조 숫자 · 메뉴 배지
            t.Accent = t.Me = t.SideSel = t.MeHi = t.SideAccent = t.Gold = FixedPalette.Gold;
            t.OnAccent = t.MeOn = t.SideSelOn = t.OnGold = FixedPalette.OnGold;
            t.AccentDeep = FixedPalette.GoldShadow;
            t.MeHiOn = FixedPalette.Text;
            t.MeRow = FixedPalette.PickedRow;   // 고른 줄 · 내 줄 (+ 금색 테두리 2px)

            // 먹색: 보조 버튼 글자 · 테두리, 짙은 칸
            t.AccentText = t.SecondaryLine = t.Marker = FixedPalette.Ink;
            t.Dark = t.SideCard = FixedPalette.Ink;
            t.DarkCell = FixedPalette.InkCell2;
            t.SideCardLine = SideCardEdge;

            // 흰 칸 · 글자 · 좋음/나쁨
            t.Panel = Color.white;
            t.Panel2 = t.RowHi = FixedPalette.Soft;
            t.Line = FixedPalette.SoftLine;
            t.Line2 = t.Track = FixedPalette.ChipLine;
            t.Text = FixedPalette.Text;
            t.Sub = t.Muted = t.Dim = FixedPalette.SubText;
            t.SideText = t.SideMuted = t.BgSub = MenuText;
            t.Good = t.GoodText = FixedPalette.Good;
            t.Bad = t.BadText = FixedPalette.Bad;
            t.ShadowColor = CardShadow;

            // 못 누르는 버튼: 같은 모양에 회색
            t.Disabled = FixedPalette.Disabled;
            t.OnDisabled = FixedPalette.OnDisabled;
            t.DisabledShadow = FixedPalette.DisabledShadow;
            t.TeamMinimal = true;
        }

        // 그 팀의 보조 색 (팀 데이터의 secondary 그대로). 팀 색이 없으면 fallback
        public static Color SecondaryOf(TeamIdentity team, Color fallback) =>
            team != null && team.HasColors && ColorUtility.TryParseHtmlString(team.SecondaryColor, out Color c) ? c : fallback;

        // 바탕 위에서 보이도록 밝기만 옮긴다: 대비가 need 미만이면 밝기를 0.03씩 위아래로 번갈아 (가까운 쪽 먼저, 밝은 쪽 우선) 옮겨 need를 채운다 (시안 reach)
        public static Color Reach(Color c, Color bg, float need)
        {
            if (Contrast(c, bg) >= need) return c;
            RgbToHls(c, out float h, out float l, out float s);
            for (int step = 1; step < ReachSteps; step++)
            {
                Color? up = Tried(h, l + ReachStep * step, s, bg, need);
                if (up.HasValue) return up.Value;
                Color? down = Tried(h, l - ReachStep * step, s, bg, need);
                if (down.HasValue) return down.Value;
            }
            return Hls(h, 0.9f, s);
        }

        private static Color? Tried(float h, float l, float s, Color bg, float need)
        {
            const float eps = 1e-4f;   // 0.03씩 더한 float가 경계(0.04 · 0.92)에서 조금 어긋나는 것을 봐준다
            if (l < 0.04f - eps || l > 0.92f + eps) return null;
            Color c = Hls(h, l, s);
            return Contrast(c, bg) >= need ? c : (Color?)null;
        }

        // 짙은 판 위 강조 글자: 밝기를 floor 이상으로 올린다 (시안 light)
        public static Color Light(Color c, float floor)
        {
            RgbToHls(c, out float h, out float l, out float s);
            return Hls(h, Mathf.Max(l, floor), s);
        }

        // 그 색 위 글자: 흰 글자 대비가 4.5 이상이면 흰색, 아니면 #121212 (시안 on_color)
        public static Color OnColor(Color fill) => Contrast(fill, Color.white) >= WhiteTextContrast ? Color.white : DarkInk;

        // 밝은 팀인지 (주 색 위 흰 글자 대비가 3 미만)
        public static bool IsBright(TeamIdentity team) =>
            team != null && team.HasColors && Contrast(Hex(team.PrimaryColor), Color.white) < BrightTeamContrast;

        private static (float h, float s, float k, Kind kind) Classify(float ph, float ps, float sh, float ss)
        {
            if (ps >= GrayPrimary) return (ph, ps, 1f, Kind.Color);
            if (ss >= UsableSecondary) return (sh, ss, 1f, Kind.Color);
            if (ss >= FaintSecondary) return (sh, 0.5f, 0.4f, Kind.Muted);
            return (0f, 0f, 0f, Kind.Mono);
        }

        private static void AccentFrom(float h, float l, float s, Theme t)
        {
            float al = Mathf.Clamp(l, 0.30f, 0.44f);
            Color accent = Hls(h, al, s);
            while (Contrast(accent, Color.white) < WhiteTextContrast && al > 0.12f)
            {
                al -= 0.02f;
                accent = Hls(h, al, s);
            }
            t.Accent = accent;
            t.AccentDeep = Hls(h, al * 0.68f, s);
            t.AccentText = Hls(h, Mathf.Min(al, 0.34f), s);
        }

        private static void Monochrome(Theme t)
        {
            t.Bg = Hex("#3A3A3A");
            t.ShadowColor = Hex("#1A1A1A");
            t.Panel = Color.white;
            t.Panel2 = t.RowHi = Hex("#F2F2F2");
            t.Line = Hex("#EBEBEB");
            t.Line2 = t.Track = Hex("#D9D9D9");
            t.Side = Hex("#141414");
            t.SideHover = t.SideActive = Hex("#2B2B2B");
            t.SideText = t.SideMuted = t.BgSub = Hex("#DCDCDC");
            t.Accent = Hex("#141414");
            t.AccentDeep = Hex("#000000");
            t.AccentText = Hex("#141414");
            t.Text = Hex("#1C1C1C");
            t.Sub = t.Muted = t.Dim = Hex("#4D4D4D");
        }

        public static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        private static float Luminance(Color c) => 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        private static float Linear(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);

        // Python colorsys와 같은 HLS 변환 (시안 생성 스크립트와 값을 맞춘다)
        public static Color Hls(float h, float l, float s)
        {
            l = Mathf.Clamp01(l);
            s = Mathf.Clamp01(s);
            if (s <= 0f) return new Color(l, l, l);
            float m2 = l <= 0.5f ? l * (1f + s) : l + s - l * s;
            float m1 = 2f * l - m2;
            return new Color(HueToRgb(m1, m2, h + 1f / 3f), HueToRgb(m1, m2, h), HueToRgb(m1, m2, h - 1f / 3f));
        }

        public static void RgbToHls(Color c, out float h, out float l, out float s)
        {
            float max = Mathf.Max(c.r, c.g, c.b), min = Mathf.Min(c.r, c.g, c.b);
            l = (max + min) / 2f;
            if (Mathf.Approximately(max, min))
            {
                h = s = 0f;
                return;
            }
            float d = max - min;
            s = l <= 0.5f ? d / (max + min) : d / (2f - max - min);
            float rc = (max - c.r) / d, gc = (max - c.g) / d, bc = (max - c.b) / d;
            if (Mathf.Approximately(c.r, max)) h = bc - gc;
            else if (Mathf.Approximately(c.g, max)) h = 2f + rc - bc;
            else h = 4f + gc - rc;
            h = Mathf.Repeat(h / 6f, 1f);
        }

        private static float HueToRgb(float m1, float m2, float hue)
        {
            hue = Mathf.Repeat(hue, 1f);
            if (hue < 1f / 6f) return m1 + (m2 - m1) * hue * 6f;
            if (hue < 0.5f) return m2;
            if (hue < 2f / 3f) return m1 + (m2 - m1) * (2f / 3f - hue) * 6f;
            return m1;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.gray;
    }
}
