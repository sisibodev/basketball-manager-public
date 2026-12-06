using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 오프시즌 유료 훈련 (시안 없음 · 겨울 훈련 캠프 D01-26과 같은 틀): ① 기본 캠프 · ② 집중 영역 · ③ 훈련 요약.
    // 시즌 마무리 버튼을 누르면 오프시즌 전에 열린다 (계약 오퍼 비교보다 먼저).
    // 기본 캠프(지금 훈련 3칸 10경기 분량) + 집중 영역 3곳까지 (계통마다 일반·고급·최고급). 건너뛸 수 있다.
    // 쓸 수 있는 돈 = 보유 자금 + 이번 시즌 수입 (시즌이 끝날 때 들어온다). 경험치는 오프시즌 노화 뒤에 쌓인다.
    // 2026-11-16 확정 시안 P56Camp: 돈 세 줄은 ③ 요약 칸 맨 아래(진행 버튼 바로 위), 계통 칸 내용은 가운데로 · 등급 버튼 76,
    // 고른 칸은 옅은 금색 + 금색 테두리, 버튼은 고정 색 (금색 · 먹색 테두리 · 회색 + 빨강 "얼마 부족" / "3곳 다 참")
    public sealed class OffseasonCampPage : IPage
    {
        private const float PadX = 40f;
        private const float Bottom = 1050f;
        private const float LeftW = 420f;
        private const float RightW = 440f;
        private const float Gap = 16f;
        private const float ColY = 116f;
        private const float CardY = ColY + 42f;
        private const float TileGap = 12f;
        private const float GainRowH = 34f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private float _left, _right;
        private int _year = -1;
        private bool _base;
        private List<CampFocus> _focus = new List<CampFocus>();

        private PlayerCareerSession P => _shell.Player;

        // 지금 고른 훈련 (기본 캠프를 넣지 않았으면 null)
        public OffseasonCampPlan Plan => _base ? new OffseasonCampPlan(_focus) : null;
        public bool BaseIncluded => _base;
        public IReadOnlyList<CampFocus> Focuses => _focus;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            bool side = content.Find("Sidebar") != null;
            _left = side ? Shell.PlayerLeft : PadX;
            _right = side ? Shell.PlayerRight : Ui.Reference.x - PadX;
            if (_year != P.Year)
            {
                _year = P.Year;
                _base = false;
                _focus = new List<CampFocus>();
            }

            Ui.Label(content, "Phase", $"시즌 {P.Year} 마무리 · 오프시즌 전", _left, 26f, 900f, 22f, 15, _t.Sub);
            Ui.Label(content, "Title", "오프시즌 유료 훈련", _left, 48f, 1000f, 52f, 43, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(content, "Help", "기본 캠프 + 집중 영역 3곳까지 · 값은 이번 시즌 연봉에 비례 · 경험치는 오프시즌 노화 뒤에 쌓입니다",
                _right - 900f, 72f, 900f, 22f, 15, _t.Sub, TextAnchor.UpperRight);
            if (!P.CanFinishSeason)
            {
                Ui.Label(content, "NotYet", "시즌이 끝나야 오프시즌 훈련을 고를 수 있습니다", _left, CardY, 900f, 30f, 20, _t.Sub);
                Kit.Primary(content, "Back", "내 선수 홈으로", _left, CardY + 50f, 220f, 56f, _t, () => _shell.Navigate(Page.PlayerHome));
                return;
            }
            BaseColumn();
            float midX = _left + LeftW + Gap;
            FocusColumn(midX, _right - RightW - Gap - midX);
            Summary();
        }

        // ── 고르기 ──

        public void ToggleBase()
        {
            UiSound.MarkSelect();
            if (_base)
            {
                _base = false;
                _focus = new List<CampFocus>();   // 집중 영역은 기본 캠프가 있어야 한다
            }
            else
            {
                _base = true;
            }
            _shell.Rebuild();
        }

        // 같은 등급을 다시 누르면 뺀다. 다른 등급이면 바꾼다. 처음 고르는 계통은 3곳까지 (기본 캠프는 자동으로 넣는다)
        public void PickTier(TrainingLine line, CampTier tier)
        {
            if (!CanPick(line, tier)) return;
            UiSound.MarkSelect();
            _focus = Toggled(line, tier);
            _base = true;
            _shell.Rebuild();
        }

        public bool CanPick(TrainingLine line, CampTier tier)
        {
            bool has = _focus.Any(f => f.Line == line);
            if (!has && _focus.Count >= OffseasonCamp.MaxFocus) return false;
            List<CampFocus> next = Toggled(line, tier);
            return P.CampPrice(new OffseasonCampPlan(next)) <= P.OffseasonBudget;
        }

        private List<CampFocus> Toggled(TrainingLine line, CampTier tier)
        {
            int i = _focus.FindIndex(f => f.Line == line);
            var next = new List<CampFocus>(_focus);
            if (i < 0) next.Add(new CampFocus(line, tier));
            else if (_focus[i].Tier == tier) next.RemoveAt(i);
            else next[i] = new CampFocus(line, tier);
            return next;
        }

        // 고른 훈련으로 오프시즌 진행 (계약이 끝나면 오퍼 비교로)
        public void Confirm()
        {
            OffseasonCampPlan plan = Plan;
            if (plan == null || !P.SetOffseasonCamp(plan)) return;
            _shell.PlayerFinishSeason();
        }

        public void Skip()
        {
            P.SkipOffseasonCamp();
            _shell.PlayerFinishSeason();
        }

        // ── ① 기본 캠프 ──

        private void BaseColumn()
        {
            Kit.Head(_content, "BaseHead", "① 기본 캠프", "집중 영역을 고르려면 꼭 넣으세요", _left, ColY, LeftW, _t, 20);
            const float h = 196f;
            Image box = Ui.Card(_content, "BaseBox", _left, CardY, LeftW, h, _t, _base ? FixedPalette.PickedRow : (Color?)null);
            if (_base) Ui.Border(box, FixedPalette.Gold, 3f);
            Transform b = box.transform;
            float w = LeftW - 32f;
            Ui.Label(b, "Name", "기본 캠프", 16f, 14f, w, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Price", Labels.Money(P.CampBasePrice), 16f, 14f, w, 30f, 24, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Label(b, "Desc", $"지금 훈련 3칸 {OffseasonCamp.BaseGames}경기 분량", 16f, 50f, w, 22f, 15, _t.Sub);
            bool baseOk = _base || P.CampBasePrice <= P.OffseasonBudget;
            if (_base) FixedButtons.Outline(b, "CampBase", "넣음 · 빼기", 16f, h - 16f - 52f - 5f, w, 52f, ToggleBase, Color.white, FixedPalette.Ink, FixedPalette.Ink, 1.5f, 17);
            else FixedButtons.Gold(b, "CampBase", "기본 캠프 넣기", 16f, h - 16f - 52f - 5f, w, 52f, ToggleBase, 17, baseOk);

            float y = CardY + h + 6f + 16f;
            Ui.Label(_content, "DrillsHead", "지금 훈련 3칸", _left, y, LeftW, 24f, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 32f;
            IReadOnlyList<TrainingDrill> drills = P.Drills;
            for (int i = 0; i < drills.Count; i++)
            {
                DrillInfo d = TrainingDrills.Get(drills[i]);
                Transform slot = Ui.Card(_content, $"Slot {i}", _left, y, LeftW, 78f, _t).transform;
                Ui.Label(slot, "Line", $"훈련 {i + 1} · {TrainingDrills.LineName(d.Line)}", 16f, 10f, LeftW - 32f, 18f, 13, _t.Sub);
                Ui.Label(slot, "Name", P.DrillLabel(d), 16f, 28f, LeftW - 32f, 26f, 19, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(slot, "Ratings", PlayerLabels.Ratings(d.Ratings), 16f, 54f, LeftW - 32f, 18f, 13, _t.Sub);
                y += 78f + 6f + 10f;
            }
        }

        // ── ② 집중 영역: 계통 8칸, 칸마다 일반 · 고급 · 최고급 ──

        private void FocusColumn(float x, float w)
        {
            Kit.Head(_content, "FocusHead", "② 집중 영역", "계통 하나에 3칸을 모두 그 계통 종합 훈련으로", x, ColY, w - 120f, _t, 20);
            Ui.Label(_content, "FocusCount", $"{_focus.Count} / {OffseasonCamp.MaxFocus}곳", x + w - 120f, ColY, 120f, 30f, 18, _t.BgText, TextAnchor.MiddleRight, FontStyle.Bold);
            float h = Bottom - CardY;
            Transform c = Ui.Card(_content, "CampChoices", x, CardY, w, h, _t).transform;
            float inner = w - 36f;
            const float noteH = 40f;
            IReadOnlyList<TrainingLine> lines = TrainingDrills.Lines;
            int rows = (lines.Count + 1) / 2;
            float tw = (inner - TileGap) / 2f, th = (h - 28f - noteH - 10f - (rows - 1) * TileGap) / rows;
            for (int i = 0; i < lines.Count; i++)
            {
                LineTile(c, lines[i], 18f + i % 2 * (tw + TileGap), 14f + i / 2 * (th + TileGap), tw, th);
            }
            Ui.Label(c, "Note", "N경기 분량 = 훈련 3칸 한 벌이 경기 한 번에 받는 경험치 × N (나이 보정·성장 배율·훈련 도구 그대로) · 같은 계통은 한 번만 고를 수 있습니다",
                18f, h - 14f - noteH, inner, noteH, 13, _t.Sub);
        }

        private const float TierH = 76f, TierGap = 8f, NameH = 28f, SubH = 20f, TierTop = 16f;

        // 계통 한 칸: 이름 · 종합 훈련 · 등급 버튼 셋을 칸 가운데로 (고른 칸은 옅은 금색 + 금색 테두리)
        private void LineTile(Transform c, TrainingLine line, float x, float y, float w, float h)
        {
            CampFocus? picked = _focus.Where(f => f.Line == line).Select(f => (CampFocus?)f).FirstOrDefault();
            Image tile = Ui.Rect(c, $"Line {line}", x, y, w, h, picked.HasValue ? FixedPalette.PickedRow : FixedPalette.Soft, 12);
            if (picked.HasValue) Ui.Border(tile, FixedPalette.Gold, FixedPalette.PickedBorder);
            Transform t = tile.transform;
            float bh = Mathf.Min(TierH, h - NameH - SubH - TierTop - 16f);
            float top = Mathf.Max(8f, (h - (NameH + SubH + TierTop + bh)) / 2f);
            DrillInfo total = TrainingDrills.Get(OffseasonCamp.TotalDrill(line));
            Ui.Label(t, "Name", TrainingDrills.LineName(line), 14f, top, w - 28f, NameH, 21, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string rated = $"{P.DrillLabel(total)} · {PlayerLabels.Ratings(total.Ratings)}";
            Ui.Label(t, "Ratings", rated, 14f, top + NameH, w - 28f, SubH, Kit.TextWidth(rated, 14) > w - 28f ? 12 : 14, FixedPalette.SubText, TextAnchor.MiddleLeft);

            IReadOnlyList<CampTier> tiers = OffseasonCamp.TierList;
            float bw = (w - 28f - (tiers.Count - 1) * TierGap) / tiers.Count, by = top + NameH + SubH + TierTop;
            for (int i = 0; i < tiers.Count; i++)
            {
                CampTier tier = tiers[i];
                TierButton(t, line, tier, picked.HasValue && picked.Value.Tier == tier, 14f + i * (bw + TierGap), by, bw, bh);
            }
        }

        // 등급 버튼: 고름 = 금색 · 고를 수 있음 = 흰 바탕 + 먹색 테두리 · 못 고름 = 회색 + 빨강 "$0.7M 부족" / "3곳 다 참"
        private void TierButton(Transform t, TrainingLine line, CampTier tier, bool on, float x, float y, float w, float h)
        {
            string name = $"Focus {line} {tier}";
            string head = $"{OffseasonCamp.TierName(tier)} · {Labels.Money(P.CampFocusPrice(tier))}";
            string games = $"<size=13>{OffseasonCamp.Games(tier)}경기 분량</size>";
            Button b;
            if (on) b = FixedButtons.Gold(t, name, $"{head}\n{games}", x, y, w, h, () => PickTier(line, tier), 16, true, 4f);
            else if (CanPick(line, tier))
                b = FixedButtons.Outline(t, name, $"{head}\n{games}", x, y, w, h, () => PickTier(line, tier), Color.white, FixedPalette.Ink, FixedPalette.Ink, 1.5f, 16);
            else
                b = FixedButtons.Off(t, name, $"{head}\n<size=13><color=#{PlayerUi.Hex(FixedPalette.Bad)}>{WhyNot(line, tier)}</color></size>", x, y, w, h,
                    () => PickTier(line, tier), 16, 0f);
            b.GetComponentInChildren<Text>().lineSpacing = 1.05f;
        }

        // 못 고르는 까닭: 세 곳이 다 찼으면 "3곳 다 참", 아니면 모자란 돈 "$0.7M 부족"
        public string WhyNot(TrainingLine line, CampTier tier)
        {
            bool has = _focus.Any(f => f.Line == line);
            if (!has && _focus.Count >= OffseasonCamp.MaxFocus) return $"{OffseasonCamp.MaxFocus}곳 다 참";
            long lack = P.CampPrice(new OffseasonCampPlan(Toggled(line, tier))) - P.OffseasonBudget;
            return lack > 0 ? $"{Labels.Money(lack)} 부족" : "";
        }

        // ── ③ 훈련 요약 + 진행 버튼 ──

        private void Summary()
        {
            float x = _right - RightW;
            Kit.Head(_content, "SummaryHead", "③ 훈련 요약", null, x, ColY, RightW, _t, 20);
            const float confirmH = 64f, skipH = 52f;
            float h = Bottom - confirmH - 5f - 12f - skipH - 12f - CardY;
            Transform c = Ui.Card(_content, "CampSummary", x, CardY, RightW, h, _t).transform;
            float inner = RightW - 36f;
            OffseasonCampPlan plan = Plan;
            long price = P.CampPrice(plan);

            // 위: 훈련 분량 · 예상 종합 · 능력치 변화. 돈 세 줄은 칸 맨 아래 (Money)
            Player me = P.Me;
            int[] exp = plan == null || me == null ? new int[RatingIds.Count] : P.CampExp(plan);
            int[] gains = me == null ? new int[RatingIds.Count] : GameGrowth.Project(me, exp, P.Season.MyGrowthCarry, 1);
            int before = me?.DisplayOvr ?? 0, after = before;
            if (me != null)
            {
                int[] values = me.Ratings.ToArray();
                for (int i = 0; i < values.Length; i++) values[i] = Mathf.Min(RatingIds.Max, values[i] + gains[i]);
                after = Ovr.Scale(Ovr.At(new Ratings(values), me.Primary));
            }
            float y = 18f, tw = (inner - 8f) / 2f;
            Kit.Tile(c, "Games", "훈련 분량", plan == null ? "훈련 없음" : $"{plan.Games}경기", 18f, y, tw, 76f, _t, 34);
            Kit.Tile(c, "Ovr", "예상 종합", after > before ? $"{before} → {after}" : before.ToString(), 18f + tw + 8f, y, tw, 76f, _t, 34,
                valueColor: after > before ? FixedPalette.Good : (Color?)null);
            y += 76f + 8f;
            Ui.Label(c, "AgeNote", me == null ? "" : $"{me.Age}세 · 성장 배율 ×{P.GrowthAgePct / 100.0:0.##} · 노화 전 기준", 18f, y, inner, 20f, 13, FixedPalette.SubText);
            y += 28f;
            float moneyY = h - 14f - MoneyBlockH;
            GainList(c, me, exp, gains, y, inner, moneyY - 14f - y);
            Money(c, price, moneyY, inner);

            bool ok = plan != null && P.CanAffordCamp(plan);
            string go = plan == null ? "기본 캠프를 넣어야 훈련한다" : ok ? $"훈련하고 오프시즌 진행 · {Labels.Money(price)}" : "돈이 모자란다";
            FixedButtons.Outline(_content, "CampSkip", "훈련 없이 오프시즌 진행", x, Bottom - confirmH - 5f - 12f - skipH, RightW, skipH, Skip,
                Color.clear, _t.BgText, _t.BgText, 2f, 17);
            FixedButtons.Gold(_content, "CampConfirm", go, x, Bottom - confirmH - 5f, RightW, confirmH, Confirm, 20, ok);
        }

        private const float MoneyRowH = 40f, LeftRowH = 62f, MoneyNoteH = 20f;
        private const float MoneyBlockH = MoneyRowH * 2f + 4f + LeftRowH + 8f + MoneyNoteH;

        // 요약 칸 맨 아래 돈 세 줄: 쓸 수 있는 돈 · 훈련비 · 남는 돈(먹색 줄에 큰 숫자), 그 아래 쓸 수 있는 돈이 어디서 왔는지
        private void Money(Transform c, long price, float y, float w)
        {
            long budget = P.OffseasonBudget;
            MoneyRow(c, 0, "쓸 수 있는 돈", Labels.Money(budget), y);
            Kit.Divider(c, "MoneyLine 1", 18f, y + MoneyRowH, w, _t);
            MoneyRow(c, 1, "훈련비", price == 0 ? "-" : $"−{Labels.Money(price)}", y + MoneyRowH);
            float ly = y + MoneyRowH * 2f + 4f;
            string left = Labels.Money(budget - price);
            Transform box = Ui.Rect(c, "MoneyLeft", 18f, ly, w, LeftRowH, FixedPalette.Ink, 10).transform;
            Ui.Label(box, "MoneyKey 2", "남는 돈", 14f, 0f, 160f, LeftRowH, 17, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "MoneyValue 2", left, w - 14f - 220f, 0f, 220f, LeftRowH, 40, FixedPalette.Gold, TextAnchor.MiddleRight, FontStyle.Bold, Kit.NumFont(left));
            Ui.Label(c, "MoneyNote", $"쓸 수 있는 돈 = 보유 자금 {Labels.Money(P.Data.Money)} + 이번 시즌 수입 {Labels.Money(P.PendingSeasonIncome)} (연봉 + 보너스)",
                18f, ly + LeftRowH + 8f, w, MoneyNoteH, 13, FixedPalette.SubText);
        }

        private void MoneyRow(Transform c, int i, string key, string value, float y)
        {
            Ui.Label(c, $"MoneyKey {i}", key, 18f, y, RightW - 36f - 180f, MoneyRowH, 16, FixedPalette.Text, TextAnchor.MiddleLeft);
            Ui.Label(c, $"MoneyValue {i}", value, RightW - 18f - 180f, y, 180f, MoneyRowH, 26, FixedPalette.Text, TextAnchor.MiddleRight, FontStyle.Bold, Kit.NumFont(value));
        }

        // 오르는 능력치 (지금 → 훈련 뒤), 넘치면 스크롤
        private void GainList(Transform c, Player me, int[] exp, int[] gains, float y, float w, float h)
        {
            var top = Enumerable.Range(0, RatingIds.Count).Where(i => exp[i] > 0).OrderByDescending(i => gains[i]).ThenByDescending(i => exp[i]).ToList();
            if (me == null || top.Count == 0)
            {
                Ui.Label(c, "NoGains", "고른 훈련이 없습니다", 18f, y, w, 24f, 15, _t.Sub);
                return;
            }
            RectTransform list = Kit.Scroll(c, "GainList", 18f, y, w, Mathf.Max(GainRowH, h), top.Count * GainRowH, _t);
            float lw = list.sizeDelta.x;
            for (int r = 0; r < top.Count; r++)
            {
                int i = top[r];
                var id = (RatingId)i;
                int from = me.Ratings[id], to = Mathf.Min(RatingIds.Max, from + gains[i]);
                float ry = r * GainRowH;
                Kit.Divider(list, $"GainLine {id}", 0f, ry, lw, _t);
                Ui.Label(list, $"GainName {id}", Labels.Rating(id), 0f, ry, 200f, GainRowH, 16, _t.Text, TextAnchor.MiddleLeft);
                Ui.Label(list, $"GainValue {id}", to > from ? $"{from} → <color=#{PlayerUi.Hex(FixedPalette.Good)}>{to}</color>" : $"{from} <size=13>게이지 +</size>",
                    lw - 200f, ry, 200f, GainRowH, 18, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            }
        }
    }
}
