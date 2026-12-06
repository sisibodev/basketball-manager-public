using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;
using UImage = UnityEngine.UI.Image;

namespace Basketball.Unity.Results
{
    // 경기 세부 정보 · 육성 모드 (확정 시안 D01-12)의 줄 칸 · 뛰지 않은 선수 칩 · 팀 합계 줄
    public sealed partial class DetailsPage
    {
        private const float InjuryTagH = 22f;
        private const float CondIconSize = 18f;

        // 한 선수 줄의 칸들. 뛰지 않았으면 "DNP"만 이어 쓴다. 부상이면 이름 옆에 빨간 "부상"
        private static void LineCells(Transform row, Theme t, PlayerLine l, string key, float[] xs, float w, float h, int size, bool me)
        {
            bool played = l.Played;
            FontStyle style = me ? FontStyle.Bold : FontStyle.Normal;
            Ui.Label(row, $"Cell {key} 포지션", l.Player.Primary.ToString(), xs[0], 0f, Width(xs, 0), h, size, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            string name = l.Player.KoreanName + (me ? " (나)" : "");
            Ui.Label(row, $"Cell {key} 선수", name, xs[PName], 0f, Width(xs, PName), h, size, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (l.Injured || l.OutInjured)
            {
                float tx = xs[PName] + Mathf.Min(Kit.TextWidth(name, size, FontStyle.Bold) + 10f, Width(xs, PName) - 50f);
                Kit.Tag(row, "Injury", "부상", tx, (h - InjuryTagH) / 2f, t.Bad, Color.white, 13, InjuryTagH);
            }
            Ui.Label(row, $"Cell {key} 종합", Ovr.Scale(l.Player.Ovr).ToString(), xs[POvr], 0f, Width(xs, POvr), h, size, t.Text, TextAnchor.MiddleLeft, style);

            if (!played)
            {
                var dnp = Ui.Label(row, $"Cell {key} 분", "DNP", xs[PMin], 0f, 300f, h, size, t.Dim, TextAnchor.MiddleLeft, style);
                dnp.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            else
            {
                StatCells(row, t, l, key, xs, h, size, style);
            }
            // 뛴 선수는 경기 후 컨디션과 깎인 만큼, 결장은 그대로인 지금 값만
            int? drop = played && l.HasCondition ? l.ConditionBeforeBp / 100 - l.ConditionAfterBp / 100 : (int?)null;
            PCondition(row, t, $"Cell {key} 컨디션", l.HasCondition ? l.ConditionAfterBp : (int?)null, drop, xs[PCond], Width(xs, PCond), h, size,
                played ? t.Text : t.Sub, style);
        }

        private static void StatCells(Transform row, Theme t, PlayerLine l, string key, float[] xs, float h, int size, FontStyle style)
        {
            string pm = l.PlusMinus > 0 ? $"+{l.PlusMinus}" : l.PlusMinus.ToString();
            string[] cells =
            {
                null, null, $"{l.TimeDs / 600}", l.Points.ToString(), l.Reb.ToString(), l.Ast.ToString(), l.Stl.ToString(), l.Blk.ToString(), l.Tov.ToString(),
                l.Pf.ToString(), $"{l.Fgm}/{l.Fga}", $"{l.Tpm}/{l.Tpa}", $"{l.Ftm}/{l.Fta}", pm,
            };
            for (int k = PMin; k < cells.Length; k++)
            {
                Color color = k == PPlusMinus ? (l.PlusMinus > 0 ? t.Good : l.PlusMinus < 0 ? t.Bad : t.Sub) : t.Text;
                FontStyle s = k == PPoints || k == PPlusMinus ? FontStyle.Bold : style;
                Ui.Label(row, $"Cell {key} {PCols[k].head}", cells[k], xs[k], 0f, Width(xs, k), h, size, color, TextAnchor.MiddleLeft, s);
            }
        }

        // 작은 아이콘 + "84%" + 빨간 "−15". 기록이 없는 경기(옛 보관 경기 등)는 "-"
        private static void PCondition(Transform parent, Theme t, string name, int? afterBp, int? drop, float x, float w, float h, int size, Color color, FontStyle style)
        {
            if (!afterBp.HasValue)
            {
                Ui.Label(parent, name, "-", x, 0f, w, h, size, t.Dim, TextAnchor.MiddleLeft, style);
                return;
            }
            ConditionIcon.Draw(parent, $"{name} Icon", x, (h - CondIconSize) / 2f, CondIconSize, afterBp.Value);
            string text = $"{Condition.Percent(afterBp.Value)}%";
            if (drop.HasValue && drop.Value > 0) text += $"  <color=#{Hex(ConditionIcon.ColorOf(ConditionTier.Exhausted))}>−{drop.Value}</color>";
            float textX = x + CondIconSize + 6f;
            var label = Ui.Label(parent, name, text, textX, 0f, w - (textX - x), h, size, color, TextAnchor.MiddleLeft, style);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 뛰지 않은 선수: 이름 칩을 가로로 흘려 놓는다 (부상은 빨간 테두리 + "부상"). 다 그린 높이를 돌려준다
        private static float DnpChips(Shell shell, Transform parent, Theme t, List<PlayerLine> dnp, float y, float w, bool draw)
        {
            float x = 0f, cy = y;
            for (int i = 0; i < dnp.Count; i++)
            {
                PlayerLine l = dnp[i];
                bool hurt = l.OutInjured || l.Injured;
                string name = l.Player.KoreanName, meta = $"{l.Player.Primary} · 종합 {Ovr.Scale(l.Player.Ovr)}";
                FontStyle ns = hurt ? FontStyle.Bold : FontStyle.Normal;
                float nw = Kit.TextWidth(name, 15, ns), mw = Kit.TextWidth(meta, 13);
                float tagW = hurt ? Kit.TextWidth("부상", 13, FontStyle.Bold) + 16f : 0f;
                float cw = 12f + nw + 8f + mw + (hurt ? 8f + tagW : 0f) + 12f;
                if (x > 0f && x + cw > w)
                {
                    x = 0f;
                    cy += ChipH + ChipGap;
                }
                if (draw)
                {
                    UImage chip = Ui.Rect(parent, $"Dnp {i}", x, cy, cw, ChipH, t.Panel2, 8);
                    if (hurt) Ui.Border(chip, t.Bad, 2f);
                    Ui.Label(chip.transform, "Name", name, 12f, 0f, nw + 4f, ChipH, 15, t.Text, TextAnchor.MiddleLeft, ns);
                    Ui.Label(chip.transform, "Meta", meta, 12f + nw + 8f, 0f, mw + 4f, ChipH, 13, t.Sub, TextAnchor.MiddleLeft);
                    if (hurt) Kit.Tag(chip.transform, "Injury", "부상", cw - 12f - tagW, (ChipH - InjuryTagH) / 2f, t.Bad, Color.white, 13, InjuryTagH);
                    shell.AddPlayerLink(parent, l.Player.Id, x, cy, cw, ChipH);
                }
                x += cw + ChipGap;
            }
            return cy + ChipH - y;
        }

        // 아래 고정 팀 합계 줄
        private static void PlayerTotals(Transform c, Theme t, TeamBox box, float[] xs, float x, float y, float w)
        {
            Transform row = Ui.Rect(c, "TotalRow", x, y, w, MyH, t.Panel2, 8).transform;
            int minutes = box.Lines.Sum(l => l.TimeDs) / 600;
            string[] cells =
            {
                "", "팀 합계", minutes.ToString(), box.Points.ToString(), (box.Orb + box.Drb).ToString(), box.Ast.ToString(), box.Stl.ToString(), box.Blk.ToString(),
                box.Tov.ToString(), box.Pf.ToString(), $"{box.Fgm}/{box.Fga}", $"{box.Tpm}/{box.Tpa}", $"{box.Ftm}/{box.Fta}", "", "",
            };
            for (int k = 0; k < cells.Length; k++)
            {
                if (cells[k].Length == 0) continue;
                Ui.Label(row, $"Total {PCols[k].head}", cells[k], xs[k], 0f, Width(xs, k), MyH, 16, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            // 뛴 선수들의 평균 경기 후 컨디션과 평균으로 깎인 만큼
            List<PlayerLine> played = box.Lines.Where(l => l.Played && l.HasCondition).ToList();
            bool known = played.Count > 0 && box.Lines.All(l => l.HasCondition);
            int? after = known ? (int)played.Average(l => l.ConditionAfterBp) : (int?)null;
            int? drop = known ? Mathf.RoundToInt((float)played.Average(l => l.ConditionBeforeBp / 100 - l.ConditionAfterBp / 100)) : (int?)null;
            PCondition(row, t, "Total 컨디션", after, drop, xs[PCond], Width(xs, PCond), MyH, 16, t.Text, FontStyle.Bold);
        }
    }
}
