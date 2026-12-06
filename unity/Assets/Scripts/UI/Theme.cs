using System;
using System.Collections.Generic;
using Basketball.Sim.Model;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // 화면 색·모양 토큰. 값은 디자인 캔버스(Claude Design)의 THEMES와 같다.
    // 화면 코드는 색을 직접 쓰지 않고 이 토큰만 쓴다 → 테마를 바꾸면 모든 화면이 같이 바뀐다
    public sealed class Theme
    {
        public string Name;
        public Color Bg, Side, SideText, SideTitle, SideMuted, SideHover, SideActive;
        public Color Panel, Panel2, Line, Line2, Track, RowHi;
        public Color Text, Sub, Muted, Dim;
        public Color Accent, AccentText, OnAccent;
        public Color AccentDeep;            // 주 버튼 아래 단단한 그림자 (육성 모드 새 화면)
        public Color BgText, BgSub;         // 화면 바탕 위에 바로 놓이는 글자 (팀 색 테마는 짙은 바탕이라 흰 글자). 비어 있으면 Text · Sub
        public Color Good, Warn, WarnFill, Bad, GoodBg, GoodText, BadBg, BadText;
        public Color Home, Away;
        public Color Me, MeOn, MeRow;       // 육성 모드 내 선수 강조 (금색 테두리·"나" 태그, 그 위 글자, 내 줄 배경)
        public Color SideGood, SideAccent;  // 사이드바 색 카드 위의 오름 수치·강조 수치
        public Color SideSel, SideSelOn;    // 왼쪽 메뉴에서 고른 메뉴 칸과 그 위 글자 (팀 색 테마는 금색 알약, 다른 테마는 Accent · OnAccent)
        public Color MeHi, MeHiOn;          // 짙은 판 위 강조 글자 · 메뉴 배지와 배지 글자 (팀 색 테마는 금색, 다른 테마는 Me · MeOn)
        public Color Gold, OnGold;          // 두 팀이 함께 나오는 화면(스타팅 VS 판 · 경기 시작 버튼)처럼 팀 색과 상관없이 금색으로 두는 곳
        public Color Edge;                  // 흰 칸 위쪽의 보조 색 줄 (팀 색 테마). 짙은 칸 · 버튼처럼 생긴 칸 · 메뉴 가장자리에는 긋지 않는다. 알파 0이면 줄 없음
        public int Radius;              // 패널 모서리 반경 (px, 1920×1080 기준)
        public bool SerifDisplay;       // 큰 제목을 명조로 (라이트 매거진)
        public Color ShadowColor;       // 알파 0이면 그림자 없음
        public Vector2 ShadowOffset;
        public bool CardBorder = true;  // 카드 테두리 선 (육성 모드 새 화면은 테두리 없이 아래로 떨어지는 단단한 그림자)
        public Color PlayerShade;       // 육성 모드 새 화면의 카드 그림자 색

        // ── 팀 색 최소 규칙 (2026-11-16 확정, ui-handover-2026-11-16.md 1장) 때 더한 토큰 ──
        // 다른 테마(코트 우드 · 다크 · 레트로 중계)는 Make에서 예전에 그 자리에 쓰던 토큰 값을 그대로 넣어 모양이 바뀌지 않는다
        public Color TeamMain, TeamDeep;    // 그 팀의 주 색 · 짙은 주 색 (점수판 머리띠 · 팀 띠 · 내 상태 등번호 원 테두리처럼 팀 색이 남는 곳). 다른 테마는 Accent · AccentDeep
        public Color Dark;                  // 짙은 칸 바탕 (다음 경기 칸 · 팀 기조 칸 · 탭 통 · 알림창 머리 · 짙은 머리 판). 팀 색 테마는 먹색 #1B1D22, 다른 테마는 Side
        public Color DarkCell;              // 짙은 칸 안의 작은 칸 (숫자 칸 · 꼬리표). 팀 색 테마는 #3A3D45, 다른 테마는 SideActive
        public Color SideCard, SideCardLine;// 왼쪽 메뉴 판 위 칸(보유 자금)과 그 테두리. 팀 색 테마는 먹색 + 흰 20% 테두리, 다른 테마는 SideActive · 테두리 없음
        public Color SecondaryLine;         // 흰 칸 위 보조 버튼 테두리. 팀 색 테마는 먹색, 다른 테마는 Accent
        public Color Marker;                // 흰 칸 안 작은 표시 (추천 칸 점 · 능력치 막대 · "훈련 중" 꼬리표 테두리). 팀 색 테마는 먹색 (시안 P54의 acc), 다른 테마는 Accent
        public Color Disabled, OnDisabled, DisabledShadow;   // 못 누르는 버튼 (다른 버튼과 같은 모양에 회색). 알파 0이면 예전처럼 흐리게만
        public bool TeamMinimal;            // 팀 색 최소 규칙으로 칠한 테마인지 (보조 버튼 테두리 2px · 짙은 칸 위 흰 테두리 버튼 같은 모양 차이에 쓴다)

        public Theme Copy() => (Theme)MemberwiseClone();

        // #RRGGBB 또는 #RRGGBBAA (FixedPalette가 쓴다. ThemeCatalog.Hex와 같다)
        public static Color Hex(string hex) => ThemeCatalog.Hex(hex);

        // 육성 모드 화면 모양: 둥근 모서리 16, 테두리 없음, 아래로 6 떨어지는 단단한 그림자 (UI 다시 만들기 확정 시안)
        public Theme PlayerStyle()
        {
            Theme t = Copy();
            t.Radius = 16;
            t.CardBorder = false;
            t.ShadowColor = PlayerShade;
            t.ShadowOffset = new Vector2(0f, -6f);
            t.SerifDisplay = false;
            if (t.BgText.a <= 0f) t.BgText = t.Text;
            if (t.BgSub.a <= 0f) t.BgSub = t.Sub;
            return t;
        }
    }

    public static class ThemeCatalog
    {
        public const string Default = TeamColorTheme.Name;
        public const string Base = "코트 우드";     // 소속 팀이 없는 화면과 감독 모드가 쓰는 기본 색

        public static readonly IReadOnlyList<Theme> All = new[]
        {
            Make(TeamColorTheme.Name, bg: "#D9B98A", side: "#3A2A1C", sideText: "#E9D9C2", sideTitle: "#FFFFFF", sideMuted: "#BFA88A", sideHover: "#4B3726", sideActive: "#4B3726",
                panel: "#FFFFFF", panel2: "#F7EFE2", line: "#E9DCC6", line2: "#D7C29F", track: "#EFE3CF", rowHi: "#F7EFE2",
                text: "#211C16", sub: "#4A4136", muted: "#4F4436", dim: "#5F5446", accent: "#B23A10", accentText: "#A2350E", onAccent: "#FFFFFF",
                good: "#0F7A5C", warn: "#995400", warnFill: "#E39A2D", bad: "#B42318", goodBg: "#DDF1E8", goodText: "#0B5E47", badBg: "#FBE3E0", badText: "#8E1B12",
                me: "#F2C14E", meOn: "#3A2A1C", meRow: "#FBF0D2", sideGood: "#7CD3B4", sideAccent: "#FFB27A", 
                home: "#1D4ED8", away: "#B91C1C", radius: 14, shadow: "#3A2A1C2E", shadowOffset: new Vector2(0f, -6f), playerShade: "#B79A6E", accentDeep: "#7E270A"),
            Make("코트 우드", bg: "#D9B98A", side: "#3A2A1C", sideText: "#E9D9C2", sideTitle: "#FFFFFF", sideMuted: "#BFA88A", sideHover: "#4B3726", sideActive: "#4B3726",
                panel: "#FFFFFF", panel2: "#F7EFE2", line: "#E9DCC6", line2: "#D7C29F", track: "#EFE3CF", rowHi: "#F7EFE2",
                text: "#211C16", sub: "#4A4136", muted: "#4F4436", dim: "#5F5446", accent: "#B23A10", accentText: "#A2350E", onAccent: "#FFFFFF",
                good: "#0F7A5C", warn: "#995400", warnFill: "#E39A2D", bad: "#B42318", goodBg: "#DDF1E8", goodText: "#0B5E47", badBg: "#FBE3E0", badText: "#8E1B12",
                me: "#F2C14E", meOn: "#3A2A1C", meRow: "#FBF0D2", sideGood: "#7CD3B4", sideAccent: "#FFB27A", 
                home: "#1D4ED8", away: "#B91C1C", radius: 14, shadow: "#3A2A1C2E", shadowOffset: new Vector2(0f, -6f), playerShade: "#B79A6E", accentDeep: "#7E270A"),
            Make("다크", bg: "#0E131C", side: "#121926", sideText: "#B4C0D2", sideTitle: "#EAF0F8", sideMuted: "#8A97AC", sideHover: "#1C2535", sideActive: "#1C2535",
                panel: "#161D2A", panel2: "#1C2535", line: "#263247", line2: "#2B3850", track: "#263247", rowHi: "#1F2A3D",
                text: "#EAF0F8", sub: "#B4C0D2", muted: "#9AA8BD", dim: "#7F8DA3", accent: "#F28C28", accentText: "#F7A04B", onAccent: "#1A1206",
                good: "#2FBF9B", warn: "#F2B33D", warnFill: "#F2B33D", bad: "#E0474C", goodBg: "#173A33", goodText: "#8FE3CC", badBg: "#4A1D24", badText: "#FFB3B6",
                me: "#F2C14E", meOn: "#1A1206", meRow: "#3A3220", sideGood: "#6FD9B8", sideAccent: "#F7A04B", 
                home: "#3B7BE0", away: "#E0474C", radius: 16, playerShade: "#080B11", accentDeep: "#B3621A"),
            Make("레트로 중계", bg: "#F2E6CC", side: "#173B4A", sideText: "#D7E6E8", sideTitle: "#FFFFFF", sideMuted: "#9FC0C4", sideHover: "#21505F", sideActive: "#21505F",
                panel: "#FBF3E0", panel2: "#EEDFBE", line: "#D8C49B", line2: "#C6AE80", track: "#E3D2AC", rowHi: "#EEDFBE",
                text: "#2A1E14", sub: "#4A3B2C", muted: "#665540", dim: "#776550", accent: "#C81E36", accentText: "#B01A30", onAccent: "#FFFFFF",
                good: "#126E69", warn: "#9C5300", warnFill: "#E2A33B", bad: "#B3202F", goodBg: "#D3EBE5", goodText: "#0E5550", badBg: "#F6D5D2", badText: "#8E1A26",
                me: "#F2C14E", meOn: "#2A1E14", meRow: "#F6E7B8", sideGood: "#8FE3CC", sideAccent: "#FFB27A", 
                home: "#14716B", away: "#C81E36", radius: 4, shadow: "#D8C49B", shadowOffset: new Vector2(4f, -4f), playerShade: "#B39A6A", accentDeep: "#8C1526"),
        };

        public static Theme Get(string name)
        {
            foreach (Theme t in All)
            {
                if (t.Name == name) return t;
            }
            throw new ArgumentException($"unknown theme '{name}'", nameof(name));
        }

        public static bool Exists(string name)
        {
            foreach (Theme t in All)
            {
                if (t.Name == name) return true;
            }
            return false;
        }

        private static Theme Make(string name, string bg, string side, string sideText, string sideTitle, string sideMuted, string sideHover, string sideActive,
            string panel, string panel2, string line, string line2, string track, string rowHi,
            string text, string sub, string muted, string dim, string accent, string accentText, string onAccent,
            string good, string warn, string warnFill, string bad, string goodBg, string goodText, string badBg, string badText,
            string me, string meOn, string meRow, string sideGood, string sideAccent,
            string home, string away, int radius, bool serif = false, string shadow = null, Vector2 shadowOffset = default,
            string playerShade = "#00000040", string accentDeep = null) => new Theme
        {
            Name = name,
            Bg = Hex(bg), Side = Hex(side), SideText = Hex(sideText), SideTitle = Hex(sideTitle), SideMuted = Hex(sideMuted), SideHover = Hex(sideHover), SideActive = Hex(sideActive),
            Panel = Hex(panel), Panel2 = Hex(panel2), Line = Hex(line), Line2 = Hex(line2), Track = Hex(track), RowHi = Hex(rowHi),
            Text = Hex(text), Sub = Hex(sub), Muted = Hex(muted), Dim = Hex(dim),
            Accent = Hex(accent), AccentText = Hex(accentText), OnAccent = Hex(onAccent),
            Good = Hex(good), Warn = Hex(warn), WarnFill = Hex(warnFill), Bad = Hex(bad), GoodBg = Hex(goodBg), GoodText = Hex(goodText), BadBg = Hex(badBg), BadText = Hex(badText),
            Home = Hex(home), Away = Hex(away),
            Me = Hex(me), MeOn = Hex(meOn), MeRow = Hex(meRow), SideGood = Hex(sideGood), SideAccent = Hex(sideAccent),
            SideSel = Hex(accent), SideSelOn = Hex(onAccent), MeHi = Hex(me), MeHiOn = Hex(meOn), Gold = Hex(me), OnGold = Hex(meOn),
            Edge = Color.clear,   // 팀 색이 없는 테마는 보조 색 줄을 그리지 않는다
            Radius = radius,
            SerifDisplay = serif,
            ShadowColor = shadow == null ? Color.clear : Hex(shadow),
            ShadowOffset = shadowOffset,
            PlayerShade = Hex(playerShade),
            AccentDeep = Hex(accentDeep ?? accent),
            // 팀 색 최소 규칙 토큰: 예전에 그 자리에 쓰던 값 그대로
            TeamMain = Hex(accent), TeamDeep = Hex(accentDeep ?? accent),
            Dark = Hex(side), DarkCell = Hex(sideActive), SideCard = Hex(sideActive), SideCardLine = Color.clear,
            SecondaryLine = Hex(accent), Marker = Hex(accent),
            Disabled = Color.clear, OnDisabled = Color.clear, DisabledShadow = Color.clear,
        };

        // #RRGGBB 또는 #RRGGBBAA
        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : throw new FormatException($"bad color '{hex}'");
    }

    // 지금 쓰는 테마. 고른 이름은 PlayerPrefs에 남고 Changed로 화면에 알린다.
    // 실제 색은 화면 맥락에 따라 정한다: 감독 모드는 고른 테마 그대로("팀 색"이면 코트 우드),
    // 육성 모드는 새 화면 모양(PlayerStyle)에 "팀 색"이면 소속 팀 색, 소속 팀이 없는 화면(타이틀 · 선수 만들기)은 코트 우드
    public static class ThemeSettings
    {
        private const string PrefKey = "theme";
        private static string _selected;
        private static bool _playerMode = true;
        private static TeamIdentity _team;
        private static Theme _resolved;

        public static event Action<Theme> Changed;

        public static string Selected => _selected ??= Load();

        public static Theme Current => _resolved ??= Resolve(Selected, _playerMode, _team);

        public static void Set(string name)
        {
            if (!ThemeCatalog.Exists(name)) throw new ArgumentException($"unknown theme '{name}'", nameof(name));
            if (name == Selected) return;
            _selected = name;
            _resolved = null;
            PlayerPrefs.SetString(PrefKey, name);
            PlayerPrefs.Save();
            Changed?.Invoke(Current);
        }

        // 감독 모드 화면 (색 · 모양 모두 예전 그대로)
        public static void UseManager()
        {
            if (!_playerMode && _team == null) return;
            _playerMode = false;
            _team = null;
            _resolved = null;
        }

        // 육성 모드 화면. team이 null이면 소속 팀이 없는 화면(기본 색)
        public static void UsePlayer(TeamIdentity team)
        {
            if (_playerMode && ReferenceEquals(_team, team)) return;
            _playerMode = true;
            _team = team;
            _resolved = null;
        }

        // 그 팀의 육성 모드 화면 색 (타이틀 세이브 칸처럼 다른 팀 색이 필요할 때). 고른 테마가 팀 색이 아니면 지금 색
        public static Theme ForTeam(TeamIdentity team) => Resolve(Selected, true, team);

        // 소속 팀이 없는 육성 모드 화면 색
        public static Theme PlayerBase => Resolve(Selected, true, null);

        public static Theme Resolve(string selected, bool playerMode, TeamIdentity team)
        {
            bool teamColor = selected == TeamColorTheme.Name;
            Theme picked = ThemeCatalog.Get(teamColor ? ThemeCatalog.Base : selected);
            if (!playerMode)
            {
                if (!teamColor) return picked;
                Theme manager = picked.Copy();   // 감독 모드는 팀 색 대신 코트 우드 색, 이름은 고른 그대로
                manager.Name = selected;
                return manager;
            }
            Theme styled = picked.PlayerStyle();
            styled.Name = selected;   // 팀이 없는 화면에서도 고른 이름 그대로 ("팀 색"이면 색만 코트 우드)
            return teamColor && team != null ? TeamColorTheme.For(team, styled) : styled;
        }

        private const string ResetKey = "themeTeamColorReset";   // 팀 색이 기본이 된 업데이트에서 예전 "코트 우드" 저장 값을 한 번 바꿨는지

        private static string Load()
        {
            string saved = PlayerPrefs.GetString(PrefKey, ThemeCatalog.Default);
            if (PlayerPrefs.GetInt(ResetKey, 0) == 0)
            {
                // 예전 기본값 "코트 우드"를 저장해 둔 사람은 이번 한 번만 새 기본(팀 색)으로. 그 뒤 고른 값은 지킨다
                if (saved == ThemeCatalog.Base) saved = ThemeCatalog.Default;
                PlayerPrefs.SetString(PrefKey, saved);
                PlayerPrefs.SetInt(ResetKey, 1);
                PlayerPrefs.Save();
            }
            return ThemeCatalog.Exists(saved) ? saved : ThemeCatalog.Default;   // 없앤 테마(라이트 매거진 · 아레나 화이트)를 저장해 둔 사람은 기본으로
        }
    }
}
