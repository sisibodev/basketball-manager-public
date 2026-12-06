using UnityEngine;

namespace Basketball.Unity.UI
{
    // 팀 색 최소 규칙의 고정 색 (2026-11-16 확정 시안 "페이즈 50 · 팀 색 최소", ui-handover-2026-11-16.md 1장).
    // 팀 색은 메뉴 바탕(t.Side) · 내용 바탕(t.Bg) · 흰 칸 위쪽 줄 · 등번호 원 테두리 · 팀 띠 · 점수판 · 코트 · 팀 마크에만 쓰고,
    // 버튼 · 고른 것 · 내 선수 표시 · 강조 숫자 · 짙은 칸 · 글자는 모든 팀이 아래 같은 색을 쓴다
    public static class FixedPalette
    {
        // 금색: 주 버튼, 고른 것(메뉴 · 탭 · 칩), 내 선수 표시, 강조 숫자
        public static readonly Color Gold = Theme.Hex("#F2C14E");
        public static readonly Color OnGold = Theme.Hex("#3A2A1C");
        public static readonly Color GoldShadow = Theme.Hex("#B98A1E");

        // 먹색: 짙은 칸(다음 경기 칸 · 팀 기조 칸 · 보유 자금 칸 · 탭 통 · 알림창)과 그 안의 작은 칸
        public static readonly Color Ink = Theme.Hex("#1B1D22");
        public static readonly Color InkCell = Theme.Hex("#2A2D34");
        public static readonly Color InkCell2 = Theme.Hex("#3A3D45");

        // 고른 줄 · 내 줄 · 고른 칸 바탕 (+ 금색 테두리 2px)
        public static readonly Color PickedRow = Theme.Hex("#FBF0D2");
        public const float PickedBorder = 2f;

        // 흰 칸 안 옅은 칸 · 줄
        public static readonly Color Soft = Theme.Hex("#F4F3F0");
        public static readonly Color SoftLine = Theme.Hex("#E7E5E1");

        // 글자
        public static readonly Color Text = Theme.Hex("#1C1D20");
        public static readonly Color SubText = Theme.Hex("#5B5F66");

        // 좋음 · 승리 / 나쁨 · 패배 · 부족
        public static readonly Color Good = Theme.Hex("#0F7A5C");
        public static readonly Color Bad = Theme.Hex("#B3261E");

        // 못 누르는 버튼 (다른 버튼과 같은 모양)
        public static readonly Color Disabled = Theme.Hex("#CFCBC3");
        public static readonly Color OnDisabled = Theme.Hex("#7C776E");
        public static readonly Color DisabledShadow = Theme.Hex("#9F9A90");

        // 안 고른 칩 테두리
        public static readonly Color ChipLine = Theme.Hex("#D9D6D0");

        // 진 팀 점수 (경기 요약)
        public static readonly Color LoserScore = Theme.Hex("#A9A49B");

        // 내 선수 고리: 원 바깥 어두운 선 3px + 그 바깥 금색 4px
        public static readonly Color MeRingDark = Theme.Hex("#0E0F12");
        public const float MeRingDarkWidth = 3f;
        public const float MeRingGoldWidth = 4f;

        // 샷 클락 칸 (11초 이상 · 10초 이하 · 5초 이하)
        public static readonly Color ClockWarn = Theme.Hex("#B86E00");
        public static readonly Color ClockDanger = Theme.Hex("#D0271D");
        public static readonly Color ClockDangerFill = Theme.Hex("#FDECEA");
    }
}
