using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 코트 아래 내 기록 한 줄 (확정 시안 P46GameFull · P46GameMine, 색은 2026-11-16 P55Game): 먹색 판 위 왼쪽에 등번호 · 이름 · 출전 · 체력.
    // 득점 · 리바 · 어시는 칸 없이 판 위에 금색 큰 숫자 (칸 너비 104, 사이 세로선), 나머지 아홉 가지는 오른쪽 짙은 칸 하나 안의 두 줄 작은 표.
    // 윗줄: 포지션 · 야투 · 3점 · 자유투, 아랫줄: 스틸 · 블록 · 턴오버 · 파울 · +/-
    public sealed partial class MyGameScreen
    {
        private const float MyLinePadR = 14f;
        // 등번호 (P55Badge): 코트 위 내 선수와 같은 모양. 유니폼 원 44 (테두리 4) 바깥에 어두운 선 3 · 금색 4
        public const float MyLineBadge = 44f, MyLineBadgeRing = 4f;
        private const float MyLineBadgeX = 22f, MyLineTextX = 84f, MyLineTextW = 200f;
        private const float MyLineCellY = 12f, MyLineCellH = 72f;
        private const float MyLineBigX = 320f, MyLineBigW = 104f, MyLineTableGap = 16f;   // 큰 숫자 셋의 시작 · 칸 너비, 표 앞 간격
        private const float MyLineItemGap = 7f;                                            // 작은 표: 이름과 숫자 사이
        private const int MyLineBigHeadSize = 14, MyLineBigSize = 56, MyLineSmallSize = 22, MyLineHeadSize = 13;
        private const int MyLineFoulTrouble = 5;

        // 팀과 상관없는 고정 색 (시안 값)
        private static readonly Color MyLineInk = MyLineHex("#0E0F12");         // 표 바탕 (먹색 판보다 한 단계 짙게)
        private static readonly Color MyLineSubText = MyLineHex("#E4E4E4");     // 출전 · 체력 글자
        // 칸 테두리 · 큰 숫자 사이 선 · 체력 막대 바탕: 먹색 판 위 흰색 20% (시안 rgba(255,255,255,.2))
        private static readonly Color MyLineCellLine = new Color(1f, 1f, 1f, 0.2f);
        private static readonly Color MyLineHeadColor = MyLineHex("#B9BDC7");   // 작은 표 칸 이름
        private static readonly Color MyLineTableRule = MyLineHex("#2C2F38");   // 작은 표 두 줄 사이 선
        private static readonly Color MyLinePlus = MyLineHex("#5BD68A");
        private static readonly Color MyLineMinus = MyLineHex("#FF8F85");
        private static readonly Color MyLineFoul = MyLineHex("#FFA9A0");
        private static readonly Color MyLineFoulOut = MyLineHex("#FF6B5E");

        private static Color MyLineHex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        // MyLineHeads 번호: 큰 숫자 셋, 작은 표 윗줄, 아랫줄
        private static readonly int[] MyLineBigHeads = { 1, 8, 9 };
        private static readonly int[] MyLineTopRow = { 0, 4, 5, 6 };
        private static readonly int[] MyLineBottomRow = { 10, 11, 7, 3, 2 };

        private void MyLineCard(Transform parent, Theme t)
        {
            _spectatorCard = null;
            if (Spectating)
            {
                SpectatorCard(parent, t);   // 올스타전에 내 선수가 없다: 같은 자리에 관전 칸 (MyGameScreen.AllStar.cs)
                return;
            }
            // 2026-11-16 확정 (P55Game): 판은 팀과 상관없는 먹색, 강조(큰 숫자 · 체력 막대 · 등번호 고리)는 고정 금색. 짙은 칸이라 위쪽 줄은 없다.
            // 파울 · +/- 색은 그대로
            Transform card = Ui.Card(parent, "MyLine", CourtX, MyStripY, CourtW, MyStripH, t, FixedPalette.Ink, edge: false).transform;
            MyLineBadgeCircle(card, SideUniform(_mySide, t), _player.Jersey.ToString());
            MyLineNameBlock(card, _player.Me);
            MyLineSubLine(card);
            _energyBar = null;
            MyLineBigCells(card);
            MyLineTable(card);
            _myCard = card;
        }

        // 코트 위 내 선수와 같은 등번호 (P55Badge): 금색 고리 > 어두운 선 > 그 경기 유니폼 테두리 > 유니폼 원 + 번호.
        // 유니폼은 코트 토큰과 같은 규칙 (홈 흰색 · 원정 팀 색, TeamUniforms.Game)
        internal static Image MyLineBadgeCircle(Transform card, TeamUniform uniform, string jersey)
        {
            float dark = FixedPalette.MeRingDarkWidth, gold = FixedPalette.MeRingGoldWidth;
            float outer = MyLineBadge + (dark + gold) * 2f;
            float x = MyLineBadgeX - dark - gold, y = (MyStripH - MyLineBadge) / 2f - dark - gold;
            Image goldRing = Ui.Circle(card, "Number", x, y, outer, FixedPalette.Gold, "", 10);
            Image darkRing = Ui.Circle(goldRing.transform, "Dark", gold, gold, MyLineBadge + dark * 2f, FixedPalette.MeRingDark, "", 10);
            Image ring = Ui.Circle(darkRing.transform, "Ring", dark, dark, MyLineBadge, uniform.Ring, "", 10);
            Image fill = Ui.Circle(ring.transform, "Fill", MyLineBadgeRing, MyLineBadgeRing, MyLineBadge - MyLineBadgeRing * 2f,
                uniform.Fill, jersey, 22, uniform.Text);
            Text number = fill.GetComponentInChildren<Text>();
            number.font = Ui.Num;
            number.rectTransform.anchoredPosition = Vector2.zero;   // Circle이 본문 글꼴로 맞춘 자리를 되돌리고 숫자 글꼴로 다시 맞춘다
            Ui.CenterOnGlyphs(number);
            return goldRing;
        }

        // "나 · 이름" (긴 이름은 한 줄에 들어가게 글자를 줄인다)
        private static void MyLineNameBlock(Transform card, Player me)
        {
            Text nameLabel = Ui.Label(card, "Name", $"나 · {me?.KoreanName}", MyLineTextX, 13f, MyLineTextW, 26f, 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            nameLabel.verticalOverflow = VerticalWrapMode.Truncate;
            nameLabel.resizeTextForBestFit = true;
            nameLabel.resizeTextMinSize = 12;
            nameLabel.resizeTextMaxSize = 18;
        }

        // "출전 30분 · 체력 83%" (체력 막대는 값이 들어올 때 그린다)
        private void MyLineSubLine(Transform card)
        {
            float tx = MyLineTextX, y = 44f, h = 20f;
            Ui.Label(card, "MinutesHead", "출전", tx, y, 30f, h, MyLineHeadSize, MyLineSubText, TextAnchor.MiddleLeft);
            _minutesLabel = Ui.Label(card, "Minutes", "", tx + 30f, y, 58f, h, MyLineHeadSize, MyLineSubText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(card, "EnergyHead", "· 체력", tx + 88f, y, 46f, h, MyLineHeadSize, MyLineSubText, TextAnchor.MiddleLeft);
            _energyValue = Ui.Label(card, "EnergyValue", "", tx + 134f, y, MyLineTextW - 134f, h, MyLineHeadSize, MyLineSubText, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 득점 · 리바 · 어시: 칸 없이 판 위에 이름 14px + 숫자 56px (둘 다 금색). 칸 사이 1px 세로선 (칸 테두리 색)
        private void MyLineBigCells(Transform card)
        {
            for (int i = 0; i < MyLineBigHeads.Length; i++)
            {
                int head = MyLineBigHeads[i];
                float x = MyLineBigX + i * MyLineBigW;
                RectTransform cell = Ui.Box(card, $"Cell {MyLineHeads[head]}", x, MyLineCellY, MyLineBigW, MyLineCellH);
                if (i > 0) Ui.Rect(cell, "Rule", 0f, 0f, 1f, MyLineCellH, MyLineCellLine);
                Ui.Label(cell, "Head", MyLineHeads[head], 0f, 1f, MyLineBigW, 18f, MyLineBigHeadSize, FixedPalette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
                Text value = Ui.Label(cell, "Value", "", 0f, 18f, MyLineBigW, 54f, MyLineBigSize, FixedPalette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                _cellValues[head] = value;
            }
        }

        // 나머지 아홉 가지: 오른쪽 짙은 칸 하나(테두리 그대로 · 모서리 10) 안에 두 줄. 줄마다 칸을 같은 너비로 나눈다
        private void MyLineTable(Transform card)
        {
            float x = MyLineBigX + MyLineBigHeads.Length * MyLineBigW + MyLineTableGap;
            float w = CourtW - MyLinePadR - x, rowH = MyLineCellH / 2f;
            Image table = Ui.Rect(card, "MyLineTable", x, MyLineCellY, w, MyLineCellH, MyLineInk, 10);
            Ui.Border(table, MyLineCellLine, 1f);
            MyLineTableRow(table.transform, MyLineTopRow, 0f, w, rowH);
            Ui.Rect(table.transform, "TableRule", 0f, rowH, w, 1f, MyLineTableRule);
            MyLineTableRow(table.transform, MyLineBottomRow, rowH, w, rowH);
        }

        // 표 한 줄: 칸마다 "이름 13px 굵게 + 숫자 22px"를 한 줄에 나란히 (이름은 칸 가운데의 왼쪽, 숫자는 오른쪽)
        private void MyLineTableRow(Transform table, int[] heads, float y, float w, float h)
        {
            float cw = w / heads.Length, half = cw / 2f - MyLineItemGap / 2f;
            for (int i = 0; i < heads.Length; i++)
            {
                int head = heads[i];
                RectTransform cell = Ui.Box(table, $"Cell {MyLineHeads[head]}", i * cw, y, cw, h);
                Ui.Label(cell, "Head", MyLineHeads[head], 0f, 1f, half, h, MyLineHeadSize, MyLineHeadColor, TextAnchor.MiddleRight, FontStyle.Bold);
                Text value = Ui.Label(cell, "Value", "", cw - half, 0f, half, h, MyLineSmallSize, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                _cellValues[head] = value;
            }
        }

        private void MyLineValues(Theme t, LiveLine mine, Player me)
        {
            string[] values =
            {
                PositionNow(me), mine.Points.ToString(), PlusMinusText(mine.PlusMinus), mine.Pf.ToString(),
                $"{mine.Fgm}/{mine.Fga}", $"{mine.Tpm}/{mine.Tpa}", $"{mine.Ftm}/{mine.Fta}", mine.Tov.ToString(),
                mine.Reb.ToString(), mine.Ast.ToString(), mine.Stl.ToString(), mine.Blk.ToString(),
            };
            for (int i = 0; i < values.Length; i++) _cellValues[i].text = values[i];
            _cellValues[2].color = mine.PlusMinus > 0 ? MyLinePlus : mine.PlusMinus < 0 ? MyLineMinus : Color.white;
            _cellValues[3].color = mine.Pf >= MyLineFoulTrouble ? MyLineFoulOut : MyLineFoul;
            _minutesLabel.text = mine.Minutes;
            _energyValue.text = $"{mine.EnergyPct}%";
            if (_energyBar != null) Clear(_energyBar);
            _energyBar = Ui.Bar(_myCard, "EnergyBar", MyLineTextX, 72f, MyLineTextW, 8f, mine.EnergyPct / 100f, MyLineCellLine, FixedPalette.Gold).rectTransform;
        }
    }
}
