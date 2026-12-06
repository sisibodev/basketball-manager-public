using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 집 (확정 시안 D01-07): 위 가로 한 줄에 집 등급(차례로 이사), 왼쪽 지금 집에 놓은 도구(빈 칸 포함), 오른쪽 도구 사기(지금 훈련 3칸 + 분야 탭 + 목록).
    // 도구를 놓으면 그 훈련 경험치 +25%. 집이 넓을수록 많이 놓는다. 돈은 시즌이 끝날 때 들어온다
    public sealed class MyHousePage : IPage
    {
        private const float Top = Shell.PlayerTop;
        private const float Bottom = Shell.PlayerBottom;
        private const float Left = Shell.PlayerLeft;
        private const float Right = Shell.PlayerRight;
        private const float Gap = 18f;
        private const float TierY = Top + 40f;
        private const float TierH = 88f;
        private const float ColY = TierY + TierH + 6f + 18f;       // 그림자 6 + 사이 18
        private const float CardY = ColY + 42f;
        private const float PlacedW = 560f;
        private const float BuyX = Left + PlacedW + Gap;
        private const float BuyW = Right - BuyX;
        private const float PlacedCellH = 88f;
        private const float ItemH = 70f;
        private const float TrainH = 68f;
        private const float TabH = 40f, TabPad = 5f;
        public const float MoveW = 340f;   // 이사 버튼 폭 (시안 P55House, 높이는 집 등급 칸과 같은 TierH)
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private TrainingLine? _line;

        private PlayerCareerSession P => _shell.Player;

        // 고른 계통 (아직 안 골랐으면 첫 훈련의 계통)
        private TrainingLine Line => _line ?? TrainingDrills.Get(P.Drills[0]).Line;

        public void PickLine(TrainingLine line)
        {
            UiSound.MarkSelect();
            _line = line;
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            HouseRow();
            PlacedColumn();
            BuyColumn();
        }

        // ── 위: 집 등급 가로 한 줄 + 이사 버튼 ──

        private void HouseRow()
        {
            Kit.Head(_content, "HouseHead", "집 · 클수록 도구를 더 놓습니다", "이사는 차례로 합니다", Left, Top, Right - Left - AgingW - 18f, _t, 20);
            AgingEntry();
            // 이사 버튼: 집 등급 칸과 같은 줄 · 같은 높이 (시안 P55House). 돈이 모자라면 못 누르는 버튼, 모자란 금액은 마우스를 올리면 말풍선으로
            HouseTier next = P.NextHouse;
            string label = next == null ? "가장 좋은 집이다" : $"{next.Name} 이사 · {Labels.Money(next.Price)}";
            Button move = Kit.Primary(_content, "UpgradeHouse", label, Right - MoveW, TierY, MoveW, TierH, _t, BuyHouse, 20, P.CanBuyNextHouse);
            if (next != null && P.Data.Money < next.Price) Kit.Tip(move.targetGraphic, ShortText(next.Price - P.Data.Money), _t);

            IReadOnlyList<HouseTier> tiers = MyHouse.Tiers;
            const float arrowW = 36f;
            float space = Right - MoveW - 18f - Left;
            float w = (space - (tiers.Count - 1) * arrowW) / tiers.Count;
            for (int i = 0; i < tiers.Count; i++)
            {
                float x = Left + i * (w + arrowW);
                TierBox(i, tiers[i], x, w);
                if (i < tiers.Count - 1) Ui.Label(_content, $"TierArrow {i}", "→", x + w, TierY, arrowW, TierH, 20, _t.Sub, TextAnchor.MiddleCenter);
            }
        }

        // 노화 관리 상시 메뉴 (2026-11-17 사용자: 추천에 안 뜨면 볼 곳이 없었다): 머리 줄 오른쪽에 지금 상태 한 줄 + 버튼.
        // 28세 이상이면 시즌이 끝날 때까지 언제든 산다 (2026-11-19), 산 뒤에는 아이템과 효과를 보러 들어간다
        private const float AgingW = 620f, AgingButtonW = 150f;

        private void AgingEntry()
        {
            float x = Right - AgingW;
            Kit.Secondary(_content, "AgingCareLink", "노화 관리 ▶", Right - AgingButtonW, Top - 4f, AgingButtonW, 36f, _t, () => AgingCarePage.Open(_shell, Page.MyHouse), 15);
            bool on = P.ActiveAgingCare != AgingCareTier.None;
            string status = AgingCarePage.StatusLine(P);
            float tw = AgingW - AgingButtonW - 12f;
            Ui.Label(_content, "AgingCareStatus", status, x, Top - 4f, tw, 36f, Kit.FitSize(status, 15, 12, tw, FontStyle.Normal), on ? _t.AccentText : _t.Sub,
                TextAnchor.MiddleRight, on ? FontStyle.Bold : FontStyle.Normal).horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 못 누르는 버튼 말풍선 글: "$1.00M 부족" (모자란 금액은 올림, 0.01M 단위)
        public static string ShortText(long missing) => $"{Labels.MoneyShort(missing)} 부족";

        private void BuyHouse()
        {
            if (P.BuyNextHouse()) _shell.Rebuild();
        }

        // 집 한 칸: 지금 집은 옅은 보조 강조 + 테두리, 아직 안 산 집은 짙은 칸
        private void TierBox(int index, HouseTier tier, float x, float w)
        {
            bool current = index == P.HouseLevel - 1, owned = index < P.HouseLevel - 1;
            Image box = current || owned ? Ui.Card(_content, $"Tier {index}", x, TierY, w, TierH, _t, current ? _t.MeRow : (Color?)null)
                : Ui.Rect(_content, $"Tier {index}", x, TierY, w, TierH, _t.Panel2, Kit.CardRadius);
            if (current) Ui.Border(box, _t.Me, 3f);
            else if (!owned) Ui.Border(box, _t.Line2, 2f);
            Transform r = box.transform;
            Ui.Label(r, "Name", tier.Name, 14f, 10f, w - 28f, 26f, 19, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Slots", $"도구 {tier.Slots}칸", 14f, 37f, w - 28f, 20f, 14, _t.Sub, TextAnchor.MiddleLeft);
            string price = current ? "지금" : owned ? "보유" : Labels.Money(tier.Price);
            Ui.Label(r, "Price", price, 14f, 58f, w - 28f, 22f, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // ── 왼쪽: 지금 집에 놓은 도구 (빈 칸까지) ──

        private void PlacedColumn()
        {
            int placed = P.Season.MyGear.Count, cap = P.HouseSlots;
            Kit.Head(_content, "PlacedHead", "지금 집에 놓은 도구", $"{placed} / {cap}칸", Left, ColY, PlacedW, _t, 20);
            string hint = P.StarterHint;
            string note = (hint != null ? $"드래프트 계약금을 받았습니다 · {hint} · " : "") + "도구를 놓으면 그 훈련의 경험치가 25% 늘어납니다. 지금 그 훈련을 하고 있는지 도구마다 표시합니다.";
            const float noteH = 48f;
            float listH = Bottom - CardY - noteH - 10f;
            if (cap == 0)
            {
                Ui.Label(_content, "PlacedNone", "아직 집이 없습니다. 집을 사야 도구를 놓을 수 있습니다", Left, CardY, PlacedW, 30f, 16, _t.Sub);
            }
            else
            {
                const float gap = 8f;
                int rows = (cap + 1) / 2;
                RectTransform list = Kit.Scroll(_content, "PlacedList", Left, CardY, PlacedW, listH, rows * (PlacedCellH + gap + 6f), _t);
                float cw = (list.sizeDelta.x - gap) / 2f;
                for (int i = 0; i < cap; i++)
                {
                    float x = i % 2 * (cw + gap), y = i / 2 * (PlacedCellH + gap + 6f);
                    if (i < placed) PlacedCell(list, P.Season.MyGear[i], x, y, cw);
                    else EmptyCell(list, i, x, y, cw);
                }
            }
            Ui.Label(_content, "PlacedNote", note, Left, Bottom - noteH, PlacedW, noteH, 14, hint != null ? _t.AccentText : _t.Sub);
        }

        private void PlacedCell(Transform c, TrainingDrill drill, float x, float y, float w)
        {
            Transform r = Ui.Card(c, $"Placed {drill}", x, y, w, PlacedCellH, _t).transform;
            DrillInfo d = TrainingDrills.Get(drill);
            Ui.Label(r, "Gear", MyHouse.GearName(drill), 14f, 8f, w - 28f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Drill", $"{d.Name} +{MyHouse.GearBonusPct}%", 14f, 34f, w - 28f, 20f, 14, _t.Sub, TextAnchor.MiddleLeft);
            bool training = P.Drills.Contains(drill);
            string tag = training ? "지금 훈련 중" : "훈련 안 함";
            float tw = Kit.TextWidth(tag, 13, FontStyle.Bold) + 14f;
            Image box = Ui.Rect(r, "InTraining", 14f, 58f, tw, 22f, training ? _t.Panel : _t.Panel2, 5);
            Ui.Border(box, training ? _t.Marker : _t.Line2);
            Ui.Label(box.transform, "Text", tag, 0f, 0f, tw, 22f, 13, training ? _t.AccentText : _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private void EmptyCell(Transform c, int index, float x, float y, float w)
        {
            Image box = Ui.Rect(c, $"EmptySlot {index}", x, y, w, PlacedCellH, _t.Panel2, Kit.CardRadius);
            Ui.Border(box, _t.Line2, 2f);
            Ui.Label(box.transform, "Text", "빈 칸", 0f, 0f, w, PlacedCellH, 15, _t.Sub, TextAnchor.MiddleCenter);
        }

        // ── 오른쪽: 도구 사기 (지금 훈련 3칸 + 분야 탭 + 목록) ──

        private void BuyColumn()
        {
            Kit.Head(_content, "BuyHead", "도구 사기", null, BuyX, ColY, BuyW, _t, 20);
            float h = Bottom - CardY, inner = BuyW - 36f;
            Transform c = Ui.Card(_content, "Gear", BuyX, CardY, BuyW, h, _t).transform;
            float y = TrainingCards(c, 14f, inner);
            y = LineTabs(c, 18f, y + 14f, inner) + 10f;

            string hint = P.HouseSlots == 0 ? "아직 집이 없습니다. 집을 사야 도구를 살 수 있습니다 · " : "";
            const float noteH = 22f;
            IReadOnlyList<DrillInfo> drills = TrainingDrills.Of(Line);
            RectTransform list = Kit.Scroll(c, "GearList", 18f, y, inner, h - y - noteH - 22f, drills.Count * ItemH, _t);
            for (int i = 0; i < drills.Count; i++) GearRow(list, drills[i], i * ItemH, list.sizeDelta.x);
            string gearNote = $"{hint}도구는 하나에 {Labels.Money(MyHouse.GearPrice)} · 빈 칸이 있어야 살 수 있습니다 · 한 번 놓은 도구는 치울 수 없습니다";
            Ui.Label(c, "Note", gearNote, 18f, h - noteH - 12f, inner, noteH, Kit.FitSize(gearNote, 13, 11, inner, FontStyle.Normal), _t.Sub);
        }

        // 지금 훈련 3칸의 도구: 목록을 따로 찾지 않고 여기서 바로 사거나 놓는다. 아래 y를 돌려준다
        private float TrainingCards(Transform c, float y, float inner)
        {
            Ui.Label(c, "TrainHead", "지금 훈련 중인 3칸", 18f, y, inner, 24f, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 30f;
            IReadOnlyList<TrainingDrill> drills = P.Drills;
            const float gap = 10f;
            float w = (inner - (drills.Count - 1) * gap) / drills.Count;
            for (int i = 0; i < drills.Count; i++)
            {
                DrillInfo d = TrainingDrills.Get(drills[i]);
                bool placed = P.IsGearPlaced(d.Id);
                Image box = Ui.Rect(c, $"Train {i}", 18f + i * (w + gap), y, w, TrainH, placed ? _t.MeRow : _t.Panel2, 12);
                if (placed) Ui.Border(box, _t.Me, 2f);
                Transform r = box.transform;
                Ui.Label(r, "Drill", d.Name, 12f, 10f, w - 128f, 24f, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string gear = placed ? $"{MyHouse.GearName(d.Id)} · +{MyHouse.GearBonusPct}%" : MyHouse.GearName(d.Id);
                Ui.Label(r, "Gear", gear, 12f, 36f, w - 128f, 20f, 13, _t.Sub, TextAnchor.MiddleLeft);
                ActButton(r, $"TrainGear {i}", d.Id, w - 112f, (TrainH - 44f) / 2f - 2f, 100f, true);
            }
            return y + TrainH;
        }

        // 분야 탭: 짙은 판 안의 탭 (고른 탭은 보조 강조색), 놓은 도구 수를 붙인다. 한 줄에 안 들어가면 다음 판. 아래 y를 돌려준다
        private float LineTabs(Transform c, float x, float y, float w)
        {
            var rows = new List<List<(TrainingLine line, string label, float w)>> { new List<(TrainingLine, string, float)>() };
            float used = TabPad * 2f;
            int perRow = (TrainingDrills.Lines.Count + 1) / 2;   // 8분야 = 4개 + 4개 두 줄, 탭은 같은 폭
            float cellW = (w - TabPad * 2f - (perRow - 1) * 4f) / perRow;
            foreach (TrainingLine line in TrainingDrills.Lines)
            {
                int count = P.Season.MyGear.Count(d => TrainingDrills.Get(d).Line == line);
                string label = count > 0 ? $"{TrainingDrills.LineName(line)} {count}" : TrainingDrills.LineName(line);
                float tw = cellW;
                if (rows[rows.Count - 1].Count >= perRow)
                {
                    rows.Add(new List<(TrainingLine, string, float)>());
                    used = TabPad * 2f;
                }
                rows[rows.Count - 1].Add((line, label, tw));
                used += tw + 4f;
            }
            for (int r = 0; r < rows.Count; r++)
            {
                float barW = TabPad * 2f + rows[r].Sum(t => t.w) + (rows[r].Count - 1) * 4f;
                Transform bar = Ui.Rect(c, $"GearLineBar {r}", x, y, barW, TabH + TabPad * 2f, _t.Dark, 12).transform;   // 탭 통: 짙은 칸 (팀 색 테마는 먹색)
                float cx = TabPad;
                foreach ((TrainingLine line, string label, float tw) in rows[r])
                {
                    bool on = line == Line;
                    Button b = Ui.Button(bar, $"GearLine {line}", label, cx, TabPad, tw, TabH, on ? _t.Me : Clear, on ? _t.MeOn : _t.SideText, 7, () => PickLine(line), fontSize: 16);
                    Text text = b.GetComponentInChildren<Text>();
                    text.color = on ? _t.MeOn : _t.SideText;
                    text.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                    cx += tw + 4f;
                }
                y += TabH + TabPad * 2f + 8f;
            }
            return y - 8f;
        }

        // 도구 한 줄: 이름 · 훈련 +25% · 지금 쓰는지, 값, 버튼
        private void GearRow(Transform parent, DrillInfo d, float y, float w)
        {
            bool placed = P.IsGearPlaced(d.Id);
            Kit.Divider(parent, $"ItemLine {d.Id}", 0f, y, w, _t);
            Image row = Ui.Rect(parent, $"Item {d.Id}", 0f, y + 1f, w, ItemH - 1f, placed ? _t.MeRow : Clear, 8);
            Transform r = row.transform;
            int slot = P.Drills.ToList().IndexOf(d.Id);
            string state = placed ? "집에 놓음" : slot >= 0 ? $"훈련 {slot + 1}에서 쓰는 중" : "지금 훈련 안 함";
            const float btnW = 124f, priceW = 80f;
            Ui.Label(r, "Gear", MyHouse.GearName(d.Id), 8f, 8f, w - btnW - priceW - 40f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Drill", $"{d.Name} <color=#{PlayerUi.Hex(_t.GoodText)}><b>+{MyHouse.GearBonusPct}%</b></color> · {state}", 8f, 36f, w - btnW - priceW - 40f, 22f, 14, _t.Sub, TextAnchor.MiddleLeft);
            string price = placed || P.OwnsGear(d.Id) ? "" : Labels.Money(MyHouse.GearPrice);
            Ui.Label(r, "Price", price, w - btnW - 14f - priceW, 0f, priceW, ItemH - 1f, 18, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            ActButton(r, $"GearAct {d.Id}", d.Id, w - btnW - 4f, (ItemH - 44f) / 2f - 2f, btnW, slot >= 0);
        }

        // 도구 버튼: 놓였으면 "놓임"(눌리지 않는다), 있으면 놓기, 없으면 사서 놓기. 지금 훈련 중인 도구는 주 버튼, 나머지는 보조 버튼
        private void ActButton(Transform parent, string name, TrainingDrill drill, float x, float y, float w, bool primary)
        {
            bool placed = P.IsGearPlaced(drill), owned = P.OwnsGear(drill), full = !P.HasFreeSlot;
            bool enabled = !placed && !full && (owned || P.Data.Money >= MyHouse.GearPrice);
            string label = placed ? "놓임" : full ? "칸이 없음" : owned ? "놓기" : "사서 놓기";
            if (placed)
            {
                Ui.Button(parent, name, label, x, y, w, 44f, _t.Me, _t.MeOn, Kit.ButtonRadius, () => Act(drill), null, 15);   // "놓임"은 흐려지지 않게 (눌러도 아무 일 없다)
                return;
            }
            if (primary) Kit.Primary(parent, name, label, x, y, w, 44f, _t, () => Act(drill), 15, enabled);
            else Kit.Secondary(parent, name, label, x, y, w, 44f, _t, () => Act(drill), 15, enabled);
        }

        // 산 도구는 놓고, 없는 도구는 산다 (빈 칸이 있으면 바로 놓인다)
        private void Act(TrainingDrill drill)
        {
            if (P.OwnsGear(drill)) P.PlaceGear(drill);
            else P.BuyGear(drill);
            _shell.Rebuild();
        }
    }
}
