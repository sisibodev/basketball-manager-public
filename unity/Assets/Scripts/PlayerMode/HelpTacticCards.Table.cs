using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 상성표 보기 (확정 시안 D13-02): 왼쪽 칸 = 가로줄 공격 6 × 세로줄 수비 4 표 + 아래 운영 작전 칩,
    // 오른쪽 = 고른 작전의 카드와 읽는 법. 표의 작전 이름을 누르면 오른쪽 카드가 바뀐다 (버튼 이름 "HelpMatch {작전}")
    public static partial class HelpTacticCards
    {
        public enum Edge { Even, Offense, Defense }

        private const float SideW = 400f, SideGap = 16f, TablePadX = 22f, TablePadY = 18f;
        private const float LabelW = 190f, CellGap = 8f, ColHeadH = 44f, CellH = 92f, RowGap = 10f;
        private const float OpChipH = 29f, OpLineGap = 8f;

        // 공격 작전 o가 수비 작전 d를 만났을 때 어느 쪽이 유리한지 (양쪽 카드의 강함 · 약함 자료)
        public static Edge EdgeOf(TacticCardId o, TacticCardId d)
        {
            TacticCardInfo off = TacticCardInfo.Get(o), def = TacticCardInfo.Get(d);
            if (off.StrongAgainst.Contains(d) || def.WeakAgainst.Contains(o)) return Edge.Offense;
            if (off.WeakAgainst.Contains(d) || def.StrongAgainst.Contains(o)) return Edge.Defense;
            return Edge.Even;
        }

        public static void Table(Transform parent, float x, float y, float w, float h, Theme t, TacticCardId? ours, TacticCardId picked, Action<TacticCardId> pick)
        {
            float tableW = w - SideW - SideGap;
            Transform c = Ui.Card(parent, "MatchTable", x, y, tableW, h, t).transform;
            float title = Kit.TextWidth("공격 작전 대 수비 작전", 20, FontStyle.Bold) + 4f;
            Ui.Label(c, "Title", "공격 작전 대 수비 작전", TablePadX, TablePadY, title, 28f, 20, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "TitleSub", "가로줄 = 공격 작전 · 세로줄 = 맞서는 수비 작전", TablePadX + title + 10f, TablePadY + 2f, 600f, 28f, 14, t.Sub, TextAnchor.MiddleLeft);
            Grid(c, TablePadX, TablePadY + 28f + 10f, tableW - TablePadX * 2f, t, pick);
            Operations(c, tableW, h, t, pick);
            Side(parent, x + tableW + SideGap, y, t, ours, picked);
        }

        // 머리줄(수비 4) + 공격 6줄
        private static void Grid(Transform c, float x, float y, float w, Theme t, Action<TacticCardId> pick)
        {
            List<TacticBookPage.Entry> offense = OfKind(CardKind.Offense), defense = OfKind(CardKind.Defense);
            float cellW = (w - LabelW - CellGap * defense.Count) / defense.Count;
            for (int k = 0; k < defense.Count; k++)
                NameCell(c, defense[k].Id, x + LabelW + CellGap + k * (cellW + CellGap), y, cellW, ColHeadH, true, pick);

            float ry = y + ColHeadH + RowGap;
            foreach (TacticBookPage.Entry o in offense)
            {
                NameCell(c, o.Id, x, ry, LabelW, CellH, false, pick);
                for (int k = 0; k < defense.Count; k++)
                    EdgeCell(c, o.Id, defense[k].Id, x + LabelW + CellGap + k * (cellW + CellGap), ry, cellW, t);
                ry += CellH + RowGap;
            }
        }

        // 작전 이름 칸 (분류 색, 흰 글자). 누르면 오른쪽 카드가 그 작전으로 바뀐다
        private static void NameCell(Transform c, TacticCardId id, float x, float y, float w, float h, bool center, Action<TacticCardId> pick)
        {
            Button b = Ui.Button(c, $"HelpMatch {id}", "", x, y, w, h, KindColor(TacticCardInfo.Get(id).Kind), Color.white, 10, () => pick(id));
            float pad = center ? 0f : 14f;
            Ui.Label(b.transform, "Name", TacticCatalog.Get(id).Name, pad, 0f, w - pad * 2f, h, 16, Color.white,
                center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private static void EdgeCell(Transform c, TacticCardId o, TacticCardId d, float x, float y, float w, Theme t)
        {
            Edge edge = EdgeOf(o, d);
            string name = $"Edge {o} {d}";
            if (edge == Edge.Even)
            {
                Image even = Ui.Rect(c, name, x, y, w, CellH, t.Panel2, 10);
                Ui.Label(even.transform, "Text", "비슷", 0f, 0f, w, CellH, 14, t.Sub, TextAnchor.MiddleCenter);
                return;
            }
            bool off = edge == Edge.Offense;
            Image cell = Ui.Rect(c, name, x, y, w, CellH, off ? OffenseColor : DefenseColor, 10);
            Ui.Label(cell.transform, "Text", off ? "▲ 공격이 유리" : "▼ 수비가 유리", 0f, 0f, w, CellH, 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 표 아래 운영 작전: 줄마다 이름 칩 + ▲ 강함 칩들 + ▼ 약함 칩들 (없는 쪽은 뺀다)
        private static void Operations(Transform c, float w, float h, Theme t, Action<TacticCardId> pick)
        {
            List<TacticBookPage.Entry> ops = OfKind(CardKind.Operation);
            float block = 1f + 12f + 22f + OpLineGap + ops.Count * OpChipH + (ops.Count - 1) * OpLineGap;
            float y = h - TablePadY - block;
            Ui.Rect(c, "OpsLine", TablePadX, y, w - TablePadX * 2f, 1f, t.Line);
            Ui.Label(c, "OpsHead", "운영 작전", TablePadX, y + 13f, 300f, 22f, 16, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 13f + 22f + OpLineGap;
            foreach (TacticBookPage.Entry e in ops)
            {
                TacticCardInfo info = TacticCardInfo.Get(e.Id);
                TacticCardId id = e.Id;
                float x = TablePadX, cw = MatchChipWidth(id, 15);
                MatchChip(c, $"HelpMatch {id}", id, x, y, cw, OpChipH, 15, t, () => pick(id));
                x += cw + 8f;
                x = OpSide(c, id, "Strong", "▲ 강함", info.StrongAgainst, x, y, t);
                if (info.StrongAgainst.Count > 0 && info.WeakAgainst.Count > 0) x += 10f;
                OpSide(c, id, "Weak", "▼ 약함", info.WeakAgainst, x, y, t);
                y += OpChipH + OpLineGap;
            }
        }

        private static float OpSide(Transform c, TacticCardId id, string key, string label, IReadOnlyList<TacticCardId> ids, float x, float y, Theme t)
        {
            if (ids.Count == 0) return x;
            float lw = Kit.TextWidth(label, 14, FontStyle.Bold) + 4f;
            Ui.Label(c, $"Op{key}Key {id}", label, x, y, lw, OpChipH, 14, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            x += lw + 8f;
            foreach (TacticCardId other in ids)
            {
                float cw = MatchChipWidth(other, 14);
                MatchChip(c, $"Op{key} {id} {other}", other, x, y + (OpChipH - 28f) / 2f, cw, 28f, 14, t, null);
                x += cw + 8f;
            }
            return x;
        }

        // 오른쪽: 안내 글 + 고른 작전 카드 + 읽는 법
        private static void Side(Transform parent, float x, float y, Theme t, TacticCardId? ours, TacticCardId picked)
        {
            Ui.Label(parent, "MatchHint", "표에서 작전 이름을 누르면 그 카드가 여기에 나옵니다", x, y, SideW, 22f, 15, t.BgSub, TextAnchor.MiddleLeft);
            float cy = y + 22f + 12f;
            cy += Card(parent, $"HelpCard {picked}", t, TacticBookPage.EntryOf(picked), x, cy, SideW, 0f, picked == ours) + 12f;

            Image how = Ui.Card(parent, "HowToRead", x, cy, SideW, 100f, t);
            Ui.Label(how.transform, "Head", "읽는 법", 18f, 14f, SideW - 36f, 22f, 16, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text body = Ui.Label(how.transform, "Body", HowToRead(picked), 18f, 42f, SideW - 36f, 60f, 14, t.Sub);
            body.lineSpacing = 1.15f;
            float bodyH = Mathf.Max(22f, body.preferredHeight);
            body.rectTransform.sizeDelta = new Vector2(SideW - 36f, bodyH);
            how.rectTransform.sizeDelta = new Vector2(SideW, 42f + bodyH + 14f);
        }

        // 고른 작전의 상성을 한 문장으로 (표와 같은 자료)
        public static string HowToRead(TacticCardId id)
        {
            TacticCardInfo info = TacticCardInfo.Get(id);
            string name = TacticCatalog.Get(id).Name;
            switch (info.Kind)
            {
                case CardKind.Defense:
                {
                    List<TacticCardId> offense = OfKind(CardKind.Offense).Select(e => e.Id).ToList();
                    return Sentence($"상대 수비가 {Josa.Of(name, "이면", "면")}", offense.Where(o => EdgeOf(o, id) == Edge.Offense), "이", "가", " 잘 통하고",
                        offense.Where(o => EdgeOf(o, id) == Edge.Defense), "은", "는", " 막힙니다");
                }
                case CardKind.Offense:
                {
                    List<TacticCardId> defense = OfKind(CardKind.Defense).Select(e => e.Id).ToList();
                    return Sentence($"우리 공격이 {Josa.Of(name, "이면", "면")} 상대 수비가", defense.Where(d => EdgeOf(id, d) == Edge.Offense), "", "", "일 때 잘 통하고",
                        defense.Where(d => EdgeOf(id, d) == Edge.Defense), "", "", "일 때 막힙니다");
                }
                default:
                    return Sentence(Josa.Of(name, "은", "는"), info.StrongAgainst, "", "", "에 강하고", info.WeakAgainst, "", "", "에 약합니다");
            }
        }

        // "{앞말} {좋은 쪽}{조사}{좋은 말}, {나쁜 쪽}{조사}{나쁜 말}." (한쪽이 없으면 그 쪽은 빼고 끝맺는다)
        private static string Sentence(string lead, IEnumerable<TacticCardId> good, string goodFinal, string goodNoFinal, string goodWord,
            IEnumerable<TacticCardId> bad, string badFinal, string badNoFinal, string badWord)
        {
            string g = string.Join(" · ", good.Select(i => TacticCatalog.Get(i).Name)), b = string.Join(" · ", bad.Select(i => TacticCatalog.Get(i).Name));
            if (g.Length == 0 && b.Length == 0) return $"{lead} 뚜렷한 상성이 없습니다.";
            if (g.Length == 0) return $"{lead} {Josa.Of(b, badFinal, badNoFinal)}{badWord}.";
            string goodPart = Josa.Of(g, goodFinal, goodNoFinal) + goodWord;
            if (b.Length == 0) return $"{lead} {Finish(goodPart)}.";
            return $"{lead} {goodPart}, {Josa.Of(b, badFinal, badNoFinal)}{badWord}.";
        }

        // 좋은 쪽만 있을 때 "~하고"로 끝나는 말을 "~합니다"로 맺는다
        private static string Finish(string part)
        {
            if (part.EndsWith("통하고")) return part.Substring(0, part.Length - 3) + "통합니다";
            if (part.EndsWith("강하고")) return part.Substring(0, part.Length - 3) + "강합니다";
            return part;
        }
    }
}
