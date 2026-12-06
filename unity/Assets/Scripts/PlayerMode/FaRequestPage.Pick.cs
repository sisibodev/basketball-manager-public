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
    // 감독 면담 본문: ② 선수 지명 (P65Pick) · ③ 조건 요청 (P65Cond). 위 전환 버튼 [선수 지명 | 조건 요청]과 아래 "← …으로"로 오간다
    public sealed partial class FaRequestPage
    {
        private static readonly Position[] Positions = { Position.PG, Position.SG, Position.SF, Position.PF, Position.C };
        private const float RowH = 56f, RowStep = 59f;
        private static readonly Color InBudgetBg = Theme.Hex("#E3F2EC"), OutBudgetBg = Theme.Hex("#FBE9E7");

        private int _pickId = -1;
        private Position? _pickPos;
        private Position? _condPos;      // null = 상관없음
        private int _condType = -1;
        private RatingId? _condRating;

        // 선수 지명 표의 칸 (머리, 폭, 오른쪽 맞춤). 폭 0 = 남는 폭
        private static readonly (string head, float w, bool right)[] PickColumns =
        {
            ("선수", 0f, false), ("나이", 60f, true), ("종합", 70f, true), ("유형", 130f, false), ("예상 몸값 / 년", 150f, true),
            ("지금 팀", 230f, false), ("", 160f, false), ("", 40f, false),
        };

        // ── 테스트 · 버튼 ──
        public void PickPosition(Position pos) { _pickPos = pos; _pickId = -1; _shell?.Rebuild(); }
        public void PickPlayer(int id) { UiSound.MarkSelect(); _pickId = id; _shell?.Rebuild(); }
        public void PickCondPosition(Position? pos) { _condPos = pos; _shell?.Rebuild(); }
        public void PickType(int type) { UiSound.MarkSelect(); _condType = type; _condRating = null; _shell?.Rebuild(); }
        public void PickRating(RatingId rating) { UiSound.MarkSelect(); _condRating = rating; _condType = -1; _shell?.Rebuild(); }

        public void ConfirmPick()
        {
            if (_pickId < 0) return;
            _request = FaRequest.Pick(_pickId);
            Go(Step.Done);
        }

        public void ConfirmCond()
        {
            FaRequest r = CurrentCondition();
            if (r == null) return;
            _request = r;
            Go(Step.Done);
        }

        private FaRequest CurrentCondition() =>
            _condRating is RatingId rating ? FaRequest.ByRating(_condPos, rating) : _condType >= 0 ? FaRequest.ByType(_condPos, _condType) : null;

        // 위 줄: 전환 버튼 + 오른쪽 구단이 쓸 수 있는 돈
        private void SwitchRow(Transform body, PlayerCareerSession p, bool pick)
        {
            const float w = 150f, h = 44f;
            Toggle(body, "SwitchPick", "선수 지명", 34f, 24f, w, h, pick, ShowPick);
            Toggle(body, "SwitchCond", "조건 요청", 34f + w + 6f, 24f, w, h, !pick, ShowCond);
            Ui.Label(body, "BudgetHead", "구단이 쓸 수 있는 돈", BodyW - 34f - 420f, 16f, 280f, 26f, 16, _t.Sub, TextAnchor.MiddleRight);
            Ui.Label(body, "BudgetHow", p.FaBudgetHow, BodyW - 34f - 420f, 42f, 280f, 22f, 14, _t.Sub, TextAnchor.MiddleRight);   // 판 38: 예외 조항 종류
            Ui.Label(body, "Budget", Labels.Money(p.FaBudget), BodyW - 34f - 130f, 18f, 130f, h + 8f, 30, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        // 고른 쪽은 먹색 채움(누를 수 없다), 아닌 쪽은 흰 바탕 + 테두리
        private static void Toggle(Transform parent, string name, string label, float x, float y, float w, float h, bool on, UnityAction onClick)
        {
            if (on) Ui.Button(parent, name, label, x, y, w, h, FixedPalette.Ink, Color.white, 10, null, null, 17).GetComponentInChildren<Text>().color = Color.white;
            else FixedButtons.Outline(parent, name, label, x, y, w, h, onClick, Color.white, FixedPalette.ChipLine, FixedPalette.Text, 2f, 17);
        }

        // 알약 버튼: 고른 것 금색
        private static void Pill(Transform parent, string name, string label, float x, float y, float w, bool on, UnityAction onClick)
        {
            const float h = 40f;
            if (on) Ui.Button(parent, name, label, x, y, w, h, FixedPalette.Gold, FixedPalette.OnGold, 20, null, null, 16).GetComponentInChildren<Text>().color = FixedPalette.OnGold;
            else FixedButtons.Outline(parent, name, label, x, y, w, h, onClick, Color.white, FixedPalette.ChipLine, FixedPalette.Text, 2f, 16);
        }

        private void PickBody(Transform body, Transform foot, PlayerCareerSession p)
        {
            SwitchRow(body, p, true);
            List<Player> all = p.ExpectedFreeAgents();
            _pickPos ??= all.FirstOrDefault()?.Primary ?? Position.PG;
            for (int i = 0; i < Positions.Length; i++)
            {
                Position pos = Positions[i];
                Pill(body, $"Pos {pos}", pos.ToString(), 34f + i * 84f, 88f, 76f, pos == _pickPos, () => PickPosition(pos));
            }
            List<Player> list = all.Where(x => x.Primary == _pickPos).ToList();
            Ui.Label(body, "PosNote", $"{_pickPos} · FA 예정 {list.Count}명 · 종합 순", 34f + Positions.Length * 84f + 12f, 88f, 500f, 40f, 16, _t.Sub, TextAnchor.MiddleLeft);

            float tableW = BodyW - 68f, listY = 184f, listH = BodyH - listY - 20f;
            bool overflow = list.Count * RowStep > listH;
            float rowW = overflow ? tableW - 14f : tableW;
            (float[] xs, float[] ws) = Columns(PickColumns, rowW);
            for (int k = 0; k < PickColumns.Length; k++)
            {
                Ui.Label(body, $"Head {k}", PickColumns[k].head, 34f + xs[k], 142f, ws[k], 30f, 13, _t.Sub, PickColumns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(body, "HeadLine", 34f, 174f, tableW, 2f, _t.Line2);
            if (list.Count == 0) Ui.Label(body, "None", "이 포지션에는 FA 예정 선수가 없습니다. 다른 포지션을 보거나 조건 요청으로 바꿔 보세요.", 34f, listY + 12f, tableW, 30f, 17, _t.Sub);
            RectTransform rows = Kit.Scroll(body, "PickList", 34f, listY, tableW, listH, list.Count * RowStep, _t);
            long budget = p.FaBudget;
            for (int i = 0; i < list.Count; i++) PickRow(rows, p, list[i], budget, i * RowStep, rowW, xs, ws);

            Player picked = _pickId >= 0 ? all.FirstOrDefault(x => x.Id == _pickId) : null;
            const float backW = 200f, goW = 240f, bh = 56f;
            float by = (FootH - bh) / 2f;
            FixedButtons.Outline(foot, "ToCond", "← 조건 요청으로", BodyW - 20f - goW - 12f - backW, by, backW, bh, ShowCond, Color.white, FixedPalette.Text, FixedPalette.Text, 2f, 17);
            FixedButtons.Gold(foot, "Confirm", "이 선수로 요청 ▶", BodyW - 20f - goW, by, goW, bh, ConfirmPick, 19, picked != null);
            string summary = picked == null ? "표에서 선수를 고르세요. 예산 밖 선수도 고를 수는 있습니다."
                : $"고른 선수 · <b>{picked.KoreanName}</b> {picked.Primary} · {picked.Age}세 · 종합 {picked.DisplayOvr} · {TypeName(picked)} · 예상 {Labels.Money(p.ExpectedAsking(picked))} / 년";
            FootText(foot, summary, backW + goW + 32f);
        }

        private void PickRow(Transform list, PlayerCareerSession p, Player pl, long budget, float y, float w, float[] xs, float[] ws)
        {
            bool on = pl.Id == _pickId;
            Image bg = Ui.Rect(list, $"Row {pl.Id}", 0f, y, w, RowH, on ? FixedPalette.PickedRow : FixedPalette.Soft, 10);
            if (on) Ui.Border(bg, FixedPalette.Gold, 2f);
            Transform r = bg.transform;
            long price = p.ExpectedAsking(pl);
            long ask = p.RequestPrice(pl);   // 판 39: 우승 도전 할인이 걸리면 65%
            bool ring = ask < price;
            bool inBudget = ask <= budget;
            Team club = p.League.TeamOf(pl.Id);
            Ui.Button(r, "Select", "", 0f, 0f, w, RowH, new Color(0f, 0f, 0f, 0f), FixedPalette.Text, 10, () => PickPlayer(pl.Id));   // 줄 어디를 눌러도 고른다 (글자 아래)
            Ui.Label(r, "Name", pl.KoreanName, xs[0], 0f, ws[0], RowH, 18, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, "Age", pl.Age.ToString(), xs[1], 0f, ws[1], RowH, 16, FixedPalette.SubText, TextAnchor.MiddleRight);
            Ui.Label(r, "Ovr", pl.DisplayOvr.ToString(), xs[2], 0f, ws[2], RowH, 28, FixedPalette.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Label(r, "Type", TypeName(pl), xs[3], 0f, ws[3], RowH, 16, FixedPalette.Text, TextAnchor.MiddleLeft);
            Ui.Label(r, "Price", Labels.Money(price), xs[4], 0f, ws[4], RowH, 17, inBudget ? FixedPalette.Text : FixedPalette.Bad, TextAnchor.MiddleRight, FontStyle.Bold);
            if (club != null)
            {
                Kit.Mark(r, "Mark", club.Identity, xs[5], (RowH - 24f) / 2f, 24f);
                Ui.Label(r, "Club", club.Identity.CityKo, xs[5] + 32f, 0f, ws[5] - 32f, RowH, 16, FixedPalette.Text, TextAnchor.MiddleLeft);
            }
            else Ui.Label(r, "Club", "FA", xs[5], 0f, ws[5], RowH, 16, FixedPalette.SubText, TextAnchor.MiddleLeft);
            Kit.Tag(r, "Budget", inBudget ? (ring ? "우승 할인 · 예산 안" : "예산 안") : "예산 밖 · 어려움", xs[6], (RowH - 26f) / 2f, inBudget ? InBudgetBg : OutBudgetBg, inBudget ? FixedPalette.Good : FixedPalette.Bad, 14, 26f);
            float dx = xs[7] + (ws[7] - 20f) / 2f;
            if (on) Ui.Rect(r, "Dot", dx, (RowH - 20f) / 2f, 20f, 20f, FixedPalette.Gold, 10);
            else FixedButtons.Ring(r, "Dot", dx, (RowH - 20f) / 2f, 20f, 20f, FixedPalette.ChipLine, 10, 2f);
        }

        private void CondBody(Transform body, Transform foot, PlayerCareerSession p)
        {
            SwitchRow(body, p, false);
            Ui.Label(body, "PosHead", "① 어느 자리의 선수를 원하십니까", 34f, 86f, 600f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < Positions.Length; i++)
            {
                Position pos = Positions[i];
                Pill(body, $"CondPos {pos}", pos.ToString(), 34f + i * 84f, 118f, 76f, _condPos == pos, () => PickCondPosition(pos));
            }
            Pill(body, "CondPos Any", "상관없음", 34f + Positions.Length * 84f, 118f, 110f, _condPos == null, () => PickCondPosition(null));

            Ui.Label(body, "TypeHead", "② 유형 또는 능력치 · 둘 중 한 가지만 고릅니다", 34f, 178f, 800f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            const float cardW = 240f, cardH = 96f, cardGap = 12f;
            for (int i = 0; i < FaRequests.ArchetypeNames.Count; i++)
            {
                int type = i;
                bool on = _condType == i;
                float x = 34f + i * (cardW + cardGap);
                Image card = Ui.Rect(body, $"Type {i}", x, 212f, cardW, cardH, on ? FixedPalette.PickedRow : Color.white, 14);
                Ui.Border(card, on ? FixedPalette.Gold : FixedPalette.ChipLine, on ? 3f : 2f);
                Ui.Button(card.transform, "Select", "", 0f, 0f, cardW, cardH, new Color(0f, 0f, 0f, 0f), FixedPalette.Text, 14, () => PickType(type));
                Ui.Label(card.transform, "Name", FaRequests.ArchetypeNames[i], 18f, 16f, cardW - 36f, 30f, 22, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(card.transform, "Hint", FaRequests.ArchetypeHints[i], 18f, 52f, cardW - 36f, 24f, 15, FixedPalette.SubText, TextAnchor.MiddleLeft);
            }
            Ui.Label(body, "RatingHead", "또는 · 이 능력치가 가장 높은 선수", 34f, 324f, 600f, 24f, 15, _t.Sub, TextAnchor.MiddleLeft);
            for (int i = 0; i < FaRequests.RequestRatings.Count; i++)
            {
                RatingId rating = FaRequests.RequestRatings[i];
                Pill(body, $"Rating {rating}", Labels.Rating(rating), 34f + i * 160f, 352f, 150f, _condRating == rating, () => PickRating(rating));
            }

            FaRequest cond = CurrentCondition();
            List<Player> matches = cond == null ? new List<Player>() : FaRequests.Matching(p.ExpectedFreeAgents(), cond);
            Preview(body, p, cond, matches);

            const float backW = 200f, goW = 240f, bh = 56f;
            float by = (FootH - bh) / 2f;
            FixedButtons.Outline(foot, "ToPick", "← 선수 지명으로", BodyW - 20f - goW - 12f - backW, by, backW, bh, ShowPick, Color.white, FixedPalette.Text, FixedPalette.Text, 2f, 17);
            FixedButtons.Gold(foot, "Confirm", "이 조건으로 요청 ▶", BodyW - 20f - goW, by, goW, bh, ConfirmCond, 19, cond != null);
            string best = matches.Count > 0 ? $" · 가장 높은 종합 {matches.Max(m => m.DisplayOvr)}" : "";
            string summary = cond == null ? "유형이나 능력치 가운데 하나를 고르세요." : $"정한 조건 · <b>{ConditionName(cond)}</b>  맞는 선수 {matches.Count}명{best}";
            FootText(foot, summary, backW + goW + 32f);
        }

        // 미리 보기: 지금 조건에 맞는 FA 예정 선수 (위 다섯)
        private void Preview(Transform body, PlayerCareerSession p, FaRequest cond, List<Player> matches)
        {
            float y = 416f, h = BodyH - y - 24f, w = BodyW - 68f;
            Transform box = Ui.Rect(body, "Preview", 34f, y, w, h, FixedPalette.Soft, 14).transform;
            string head = cond == null ? "조건을 고르면 맞는 FA 예정 선수가 여기에 나옵니다" : $"지금 조건에 맞는 FA 예정 선수 {matches.Count}명";
            Ui.Label(box, "Head", head, 24f, 18f, w - 48f, 28f, 19, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "Sub", "구단은 이 가운데 예산에 맞는 선수를 차례로 살핍니다", 24f, 50f, w - 48f, 22f, 15, FixedPalette.SubText, TextAnchor.MiddleLeft);
            if (cond != null && matches.Count == 0) Ui.Label(box, "None", "맞는 선수가 없습니다. 포지션을 \"상관없음\"으로 넓히거나 다른 유형을 골라 보세요.", 24f, 92f, w - 48f, 26f, 16, FixedPalette.Bad, TextAnchor.MiddleLeft);
            long budget = p.FaBudget;
            for (int i = 0; i < matches.Count && i < 5; i++)
            {
                Player pl = matches[i];
                float ry = 88f + i * 52f;
                Transform row = Ui.Rect(box, $"Match {i}", 24f, ry, w - 48f, 46f, Color.white, 10).transform;
                long price = p.ExpectedAsking(pl);
                Ui.Label(row, "Name", pl.KoreanName, 18f, 0f, 360f, 46f, 17, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(row, "Info", $"{pl.Primary} · {pl.Age}세 · {TypeName(pl)}", 380f, 0f, 320f, 46f, 15, FixedPalette.SubText, TextAnchor.MiddleLeft);
                Ui.Label(row, "Ovr", $"종합 {pl.DisplayOvr}", 720f, 0f, 140f, 46f, 17, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(row, "Price", $"예상 {Labels.Money(price)}", w - 48f - 18f - 220f, 0f, 220f, 46f, 16, price <= budget ? FixedPalette.Text : FixedPalette.Bad, TextAnchor.MiddleRight);
            }
        }

        // 칸 위치 · 폭 (폭 0인 칸이 남는 폭)
        private static (float[] xs, float[] ws) Columns((string head, float w, bool right)[] cols, float rowW)
        {
            const float pad = 16f, gap = 10f;
            float rest = rowW - pad * 2f - gap * (cols.Length - 1) - cols.Sum(c => c.w);
            float[] ws = cols.Select(c => c.w > 0f ? c.w : rest).ToArray();
            float[] xs = new float[cols.Length];
            float x = pad;
            for (int k = 0; k < cols.Length; k++)
            {
                xs[k] = x;
                x += ws[k] + gap;
            }
            return (xs, ws);
        }
    }
}
