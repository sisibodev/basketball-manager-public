using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 스킬 (확정 시안 D01-05): 왼쪽 내 스킬 칸 8개, 가운데 분야 탭 + 스킬 목록, 오른쪽 고른 스킬과 버튼 하나.
    // 처음 3칸은 무료, 4~8번째는 돈으로 산다. 목록에서 스킬을 누르면 오른쪽에 나오고, 오른쪽 버튼으로 산다.
    // 8칸이 모두 차면 같은 자리에서 교체: 목록에서 넣을 스킬, 왼쪽 칸에서 뺄 스킬을 고르고 가장 비싼 칸 값으로 바꾼다
    public sealed class MySkillsPage : IPage
    {
        private const float Top = Shell.PlayerTop;
        private const float Bottom = Shell.PlayerBottom;
        private const float LeftW = 400f;
        private const float RightW = 480f;
        private const float Gap = 18f;
        private const float LeftX = Shell.PlayerLeft;
        private const float MidX = LeftX + LeftW + Gap;
        private const float RightX = Shell.PlayerRight - RightW;
        private const float MidW = RightX - Gap - MidX;
        private const float CardY = Top + 42f;
        private const float SlotH = 52f;
        private const float SlotGap = 12f;
        private const float ItemH = 64f;
        private const float TabH = 40f, TabPad = 5f;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private TrainingLine _line;
        private SkillId? _picked;   // 8칸이 차기 전: 목록에서 고른 스킬
        private string _done;

        private PlayerCareerSession P => _shell.Player;

        // 교체로 고른 두 스킬 (8칸이 다 찼을 때만)
        public SkillId? SwapOut { get; private set; }
        public SkillId? SwapIn { get; private set; }

        // 분야를 바꾸면 그 분야 첫 스킬(아직 없는 것 먼저)을 고른 채로 보여 준다
        public void PickLine(TrainingLine line)
        {
            UiSound.MarkSelect();
            _line = line;
            _picked = FirstOf(line);
            _shell?.Rebuild();
        }

        public void PickSkill(SkillId id)
        {
            UiSound.MarkSelect();
            _picked = id;
            _shell.Rebuild();
        }

        public void PickOut(SkillId id)
        {
            UiSound.MarkSelect();
            SwapOut = SwapOut == id ? (SkillId?)null : id;
            _done = null;
            _shell.Rebuild();
        }

        public void PickIn(SkillId id)
        {
            if (P.MySkills.Contains(id)) return;
            UiSound.MarkSelect();
            SwapIn = SwapIn == id ? (SkillId?)null : id;
            _done = null;
            _shell.Rebuild();
        }

        public void ConfirmSwap()
        {
            if (!SwapOut.HasValue || !SwapIn.HasValue || !P.SwapSkill(SwapOut.Value, SwapIn.Value)) return;
            _done = $"{SkillCatalog.Get(SwapOut.Value).Name} → {SkillCatalog.Get(SwapIn.Value).Name} 교체 완료 · {Labels.Money(PlayerCareerSession.SkillSwapPrice)}";
            SwapOut = SwapIn = null;
            _shell.SaveNow();
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            bool full = P.SkillsFull;
            if (!full) SwapOut = SwapIn = null;
            if (!_picked.HasValue || SkillCatalog.Get(_picked.Value).Line != _line) _picked = FirstOf(_line);
            SlotColumn(full);
            ListColumn(full);
            if (full) SwapPanel();
            else PickedPanel();
        }

        private SkillId? FirstOf(TrainingLine line)
        {
            IReadOnlyList<SkillInfo> skills = SkillCatalog.Of(line);
            if (skills.Count == 0) return null;
            SkillInfo first = _shell?.Player == null ? null : skills.FirstOrDefault(s => !P.MySkills.Contains(s.Id));
            return (first ?? skills[0]).Id;
        }

        private void ColumnHead(string name, string title, string sub, float x, float w) => Kit.Head(_content, name, title, sub, x, Top, w, _t, 20);

        // ── 왼쪽: 내 스킬 칸 8개 ──

        private void SlotColumn(bool full)
        {
            IReadOnlyList<SkillId> mine = P.MySkills;
            ColumnHead("SlotsHead", "내 스킬 칸", $"{mine.Count} / {SkillCatalog.MaxCount}", LeftX, LeftW);
            Transform c = Ui.Box(_content, "Slots", LeftX, CardY, LeftW, Bottom - CardY);
            for (int i = 0; i < SkillCatalog.MaxCount; i++)
            {
                float y = i * (SlotH + SlotGap);
                if (i < mine.Count) OwnedSlot(c, i, mine[i], y, full);
                else EmptySlot(c, i, y, i == mine.Count);
            }
            // 내용마다 한 줄씩 (한 문단으로 이어지면 읽기 어렵다, 2026-11-16 사용자)
            string help = full
                ? $"8칸이 모두 찼습니다\n가진 스킬 하나를 빼고 없는 스킬을 넣을 수 있습니다 ({Labels.Money(PlayerCareerSession.SkillSwapPrice)})\n뺀 스킬은 돌려받지 못합니다"
                : "처음 3칸은 무료로 고릅니다\n칸을 늘릴수록 값이 오릅니다\n스킬은 코트 위에서 항상 효과가 있습니다\n8칸이 다 차면 가진 스킬을 다른 스킬로 바꿀 수 있습니다";
            Ui.Label(c, "Help", help, 0f, SkillCatalog.MaxCount * (SlotH + SlotGap) + 2f, LeftW, 90f, 14, _t.Sub);
        }

        // 가진 스킬 칸. 8칸이 다 찼으면 누르면 빼는 스킬로 고른다
        private void OwnedSlot(Transform c, int i, SkillId id, float y, bool full)
        {
            SkillInfo s = SkillCatalog.Get(id);
            bool outPick = SwapOut == id;
            Transform slot = full
                ? Ui.Button(c, $"SwapPickOut {id}", "", 0f, y, LeftW, SlotH, outPick ? _t.BadBg : _t.Panel, _t.Text, Kit.CardRadius, () => PickOut(id)).transform
                : Ui.Rect(c, $"Slot {i}", 0f, y, LeftW, SlotH, _t.Panel, Kit.CardRadius).transform;
            Graphic g = slot.GetComponent<Graphic>();
            Kit.Drop(g, _t.ShadowColor.a > 0f ? _t.ShadowColor : _t.Line2, 6f);
            if (outPick) Ui.Border(g, _t.Bad, 3f);
            Ui.Label(slot, "No", (i + 1).ToString(), 14f, 0f, 24f, SlotH, 20, outPick ? _t.BadText : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(slot, "Name", s.Name, 50f, 0f, 170f, SlotH, 18, outPick ? _t.BadText : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (outPick)
            {
                Kit.Tag(slot, "OutTag", "빼는 스킬", LeftW - 14f - Kit.TextWidth("빼는 스킬", 12, FontStyle.Bold) - 16f, (SlotH - 24f) / 2f, _t.Bad, Color.white, 12);
                return;
            }
            Ui.Label(slot, "Effect", s.Effect, 220f, 0f, LeftW - 234f, SlotH, 12, _t.Sub, TextAnchor.MiddleRight);
        }

        // 빈 칸: 다음에 살 칸은 강조 테두리, 그 뒤는 잠김
        private void EmptySlot(Transform c, int i, float y, bool next)
        {
            long price = i < SkillCatalog.StartCount ? 0L : SkillCatalog.Prices[i - SkillCatalog.StartCount];
            Image frame = Ui.Rect(c, $"Slot {i}", 0f, y, LeftW, SlotH, next ? _t.Panel : _t.Panel2, Kit.CardRadius);
            Ui.Border(frame, next ? _t.Accent : _t.Line2, next ? 3f : 2f);
            Transform e = frame.transform;
            Color text = next ? _t.Text : _t.Sub;
            Ui.Label(e, "No", (i + 1).ToString(), 14f, 0f, 24f, SlotH, 20, text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(e, "Name", next ? "빈 칸 · 다음에 살 칸" : "잠김", 50f, 0f, 220f, SlotH, next ? 17 : 15, text, TextAnchor.MiddleLeft);
            Ui.Label(e, "Price", price == 0 ? "무료" : Labels.Money(price), LeftW - 154f, 0f, 140f, SlotH, 15, text, TextAnchor.MiddleRight, next ? FontStyle.Bold : FontStyle.Normal);
        }

        // ── 가운데: 분야 탭 + 스킬 목록 ──

        private void ListColumn(bool full)
        {
            ColumnHead("ListHead", "스킬 고르기", full ? "넣을 스킬을 누르세요 · 이미 가진 스킬은 고를 수 없습니다" : null, MidX, MidW);
            float h = Bottom - CardY;
            Transform c = Ui.Card(_content, "Skills", MidX, CardY, MidW, h, _t).transform;
            float inner = MidW - 36f;
            float y = LineTabs(c, 18f, 14f, inner) + 10f;
            IReadOnlyList<SkillInfo> skills = SkillCatalog.Of(_line);
            RectTransform list = Kit.Scroll(c, "SkillList", 18f, y, inner, h - y - 14f, skills.Count * ItemH, _t);
            for (int i = 0; i < skills.Count; i++) SkillRow(list, skills[i], i * ItemH, list.sizeDelta.x, full);
        }

        // 분야 탭: 짙은 판 안의 탭 (고른 탭은 보조 강조색), 가진 스킬 수를 붙인다. 한 줄에 안 들어가면 다음 판. 아래 y를 돌려준다
        private float LineTabs(Transform c, float x, float y, float w)
        {
            IReadOnlyList<SkillId> mine = P.MySkills;
            var rows = new List<List<(TrainingLine line, string label, float w)>> { new List<(TrainingLine, string, float)>() };
            float used = TabPad * 2f;
            int perRow = (TrainingDrills.Lines.Count + 1) / 2;   // 8분야 = 4개 + 4개 두 줄, 탭은 같은 폭
            float cellW = (w - TabPad * 2f - (perRow - 1) * 4f) / perRow;
            foreach (TrainingLine line in TrainingDrills.Lines)
            {
                int count = mine.Count(s => SkillCatalog.Get(s).Line == line);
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
                Transform bar = Ui.Rect(c, $"SkillLineBar {r}", x, y, barW, TabH + TabPad * 2f, _t.Dark, 12).transform;
                float cx = TabPad;
                foreach ((TrainingLine line, string label, float tw) in rows[r])
                {
                    bool on = line == _line;
                    Button b = Ui.Button(bar, $"SkillLine {line}", label, cx, TabPad, tw, TabH, on ? _t.Me : Clear, on ? _t.MeOn : _t.SideText, 7, () => PickLine(line), fontSize: 16);
                    Text text = b.GetComponentInChildren<Text>();
                    text.color = on ? _t.MeOn : _t.SideText;
                    text.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                    cx += tw + 4f;
                }
                y += TabH + TabPad * 2f + 8f;
            }
            return y - 8f;
        }

        // 스킬 한 줄 (줄 전체가 버튼): 이름 · 효과, 가진 스킬은 "보유". 고른 줄은 옅은 보조 강조 바탕 + 테두리
        private void SkillRow(Transform c, SkillInfo s, float y, float w, bool full)
        {
            bool has = P.MySkills.Contains(s.Id);
            bool on = full ? SwapIn == s.Id : _picked == s.Id;
            Kit.Divider(c, $"SkillDivider {s.Id}", 0f, y, w, _t);
            string name = full ? $"SwapPickIn {s.Id}" : $"SkillPick {s.Id}";
            UnityAction pick = full ? (UnityAction)(() => PickIn(s.Id)) : () => PickSkill(s.Id);
            Button row = Ui.Button(c, name, "", 0f, y + 2f, w, ItemH - 4f, on ? _t.MeRow : Clear, _t.Text, 8, pick, null, 14, !(full && has));
            if (on) Ui.Border(row.targetGraphic, _t.Me, 2f);
            Transform r = row.transform;
            Ui.Label(r, "Name", s.Name, 12f, 6f, w - 110f, 28f, 19, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Effect", s.Effect, 12f, 33f, w - 110f, 22f, 14, _t.Sub, TextAnchor.MiddleLeft);
            if (has) Ui.Label(r, "Has", "보유", w - 92f, 0f, 80f, ItemH - 4f, 14, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        // ── 오른쪽: 고른 스킬과 버튼 하나 ──

        private void PickedPanel()
        {
            ColumnHead("PickedHead", "고른 스킬", null, RightX, RightW);
            float h = Bottom - CardY;
            Image card = Ui.Card(_content, "Picked", RightX, CardY, RightW, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            if (!_picked.HasValue) return;
            SkillInfo s = SkillCatalog.Get(_picked.Value);
            float w = RightW - 36f;
            float y = SkillInfoBlock(c, s, w);

            bool has = P.MySkills.Contains(s.Id);
            bool can = P.CanBuySkill(s.Id);
            long? price = P.NextSkillPrice;
            long money = P.Data.Money;
            y += 8f;   // 값 · 보유 자금 칸은 두지 않는다 (값은 아래 버튼에 있다)
            // "N번 칸에 들어간다 · 돈은 시즌이 끝날 때…" 안내는 두지 않는다 (2026-11-16 사용자). 못 고르는 이유만 적는다
            string note = has ? "이미 가진 스킬입니다." : price == null ? "8칸이 모두 찼습니다." : null;
            if (note != null) Ui.Label(c, "Note", note, 18f, y, w, 66f, 14, _t.Sub);
            if (!has && price is long p && p > 0 && money < p)   // 버튼이 흐려지는 이유
                Ui.Label(c, "Short", $"보유 자금이 모자랍니다 · 지금 {Labels.Money(money)}", 18f, h - 18f - 64f - 5f - 34f, w, 26f, 15, _t.Bad, TextAnchor.MiddleLeft, FontStyle.Bold);

            string label = has ? "보유" : price == null ? "칸이 없음" : price == 0 ? "무료 고르기" : $"{Labels.Money(price.Value)}에 사기";
            Kit.Primary(c, $"SkillBuy {s.Id}", label, 18f, h - 18f - 64f - 5f, w, 64f, _t, () => Buy(s.Id), 21, can);
        }

        // 8칸이 다 찼을 때: 넣는 스킬(목록에서) → 바꿀 칸(왼쪽에서) → 교체 버튼
        private void SwapPanel()
        {
            ColumnHead("PickedHead", "고른 스킬", "교체", RightX, RightW);
            float h = Bottom - CardY;
            Image card = Ui.Card(_content, "SwapBar", RightX, CardY, RightW, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            float w = RightW - 36f, y = 14f;
            if (SwapIn.HasValue) y = SkillInfoBlock(c, SkillCatalog.Get(SwapIn.Value), w);
            else
            {
                Ui.Label(c, "Name", "넣을 스킬을 고르세요", 18f, y, w, 44f, 26, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                y += 56f;
            }
            long money = P.Data.Money, cost = PlayerCareerSession.SkillSwapPrice;
            y += 8f;

            Image outBox = Ui.Rect(c, "SwapOut", 18f, y, w, 76f, SwapOut.HasValue ? _t.BadBg : _t.Panel2, 12);
            if (SwapOut.HasValue) Ui.Border(outBox, _t.Bad, 2f);
            Ui.Label(outBox.transform, "Head", "바꿀 칸 고르기 · 왼쪽 칸 하나를 누르세요", 14f, 8f, w - 28f, 20f, 13, _t.Sub);
            Ui.Label(outBox.transform, "Name", SwapOut.HasValue ? $"빼는 스킬 · {SkillCatalog.Get(SwapOut.Value).Name}" : "아직 안 골랐습니다", 14f, 30f, w - 28f, 36f, 20,
                SwapOut.HasValue ? _t.BadText : _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 76f + 12f;
            if (_done != null)
            {
                Transform done = Ui.Rect(c, "SwapDone", 18f, y, w, 48f, _t.GoodBg, 10).transform;
                Ui.Label(done, "Text", _done, 14f, 0f, w - 28f, 48f, 15, _t.GoodText, TextAnchor.MiddleLeft, FontStyle.Bold);
            }

            bool rich = money >= cost;
            bool ready = rich && SwapOut.HasValue && SwapIn.HasValue;
            string label = ready ? $"{Labels.Money(cost)} 교체하기" : !rich ? "돈이 모자라다" : "둘 다 고르면 교체";
            Kit.Primary(c, "SwapConfirm", label, 18f, h - 18f - 64f - 5f, w, 64f, _t, ConfirmSwap, 21, ready);
        }

        // 스킬 이름(크게) · 분야 · 효과. 아래 y를 돌려준다
        private float SkillInfoBlock(Transform c, SkillInfo s, float w)
        {
            Ui.Label(c, "Name", s.Name, 18f, 14f, w, 44f, 34, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Line", $"{TrainingDrills.LineName(s.Line)} 분야", 18f, 60f, w, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(c, "Effect", s.Effect, 18f, 88f, w, 60f, 18, _t.Text);
            return 156f;
        }

        private void Buy(SkillId id)
        {
            if (P.BuySkill(id)) _shell.Rebuild();
        }
    }
}
