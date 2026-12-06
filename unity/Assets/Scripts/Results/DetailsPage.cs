using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Results
{
    // 경기 세부 정보 (디자인 BoxScoreDetail.dc.html, 화면 전체): 팀 탭(우리·상대), 선발 → 벤치 → 결장(DNP), 팀 합계. 내 선수 줄은 금색 강조.
    // 육성 모드는 확정 시안 D01-12 배치 (DetailsPage.Player.cs), 감독 모드는 이 파일의 예전 배치
    public sealed partial class DetailsPage : IPage
    {
        private const float Pad = 40f;
        private const float TableY = 120f;
        private const float RowH = 46f;

        private static readonly (string head, float x, float w)[] Columns =
        {
            ("선수", 24f, 290f), ("종합", 320f, 70f), ("출전", 396f, 64f), ("컨디션", 474f, 146f), ("득점", 630f, 70f), ("리바", 706f, 70f), ("어시", 782f, 70f),
            ("스틸", 858f, 70f), ("블록", 934f, 70f), ("턴오버", 1010f, 84f), ("파울", 1100f, 70f), ("야투", 1180f, 110f), ("3점", 1300f, 110f), ("자유투", 1420f, 110f),
            ("+/−", 1540f, 100f),
        };

        private const int ConditionColumn = 3, PointsColumn = 4, PlusMinusColumn = 14;
        private const float ConditionIconSize = 18f;

        private GameResult _shownFor;

        public int Side { get; private set; } = -1;   // 보여 주는 팀 (-1 = 우리 팀)

        public void SelectSide(Shell shell, int side)
        {
            Side = side;
            shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            Theme t = shell.T;
            GameResult r = shell.LastResult;
            if (r == null)
            {
                Ui.Label(content, "Empty", "아직 치른 경기가 없습니다.", Pad, 140f, 900f, 30f, 20, t.Sub);
                return;
            }
            int myId = shell.IsPlayerMode ? shell.Player.MyId : -1;
            int ours = ResultPage.OurSide(shell, r, GameSummary.Build(r, myId));
            if (!ReferenceEquals(_shownFor, r))
            {
                _shownFor = r;
                Side = ours;
            }
            if (Side < 0) Side = ours;
            if (shell.IsPlayerMode)
            {
                RenderPlayer(shell, content, t, r, myId, ours);
                return;
            }

            Ui.Button(content, "Back", "◀", Pad, 28f, 56f, 56f, t.Panel, t.Text, 12, () => shell.Navigate(Page.Result), t.Line2, 20);
            Ui.Label(content, "Sub", $"경기 세부 정보 · {Labels.Phase(shell.Session.Season.Phase)} {shell.Session.Season.Day}일째", Pad + 76f, 24f, 800f, 22f, 15, t.Muted);
            TeamBox us = r.Box(ours), them = r.Box(1 - ours);
            Ui.Label(content, "Title", $"{us.Team.Identity.Abbr} {us.Points} : {them.Points} {them.Team.Identity.Abbr}", Pad + 76f, 46f, 900f, 56f, 40, t.Text,
                TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(t));

            int[] sides = { ours, 1 - ours };
            float tabW = 340f, tabsX = 1920f - Pad - 2 * tabW - 18f;
            Ui.Card(content, "Tabs", tabsX, 30f, 2 * tabW + 18f, 66f, t);
            for (int i = 0; i < sides.Length; i++)
            {
                int side = sides[i];
                bool on = side == Side;
                TeamBox box = r.Box(side);
                Ui.Button(content, $"Tab {i}", $"{box.Team.Identity.Abbr} {box.Team.Identity.KoreanName}", tabsX + 6f + i * (tabW + 6f), 36f, tabW, 54f,
                    on ? t.Side : t.Panel, on ? t.SideTitle : t.Sub, 10, () => SelectSide(shell, side), fontSize: 16);
            }

            Table(shell, content, t, r.Box(Side), myId);
            Ui.Label(content, "Legend", "선발 5명 위 · 벤치 아래 · 금색 줄 = 내 선수 · DNP = 출전하지 않음", Pad, 1000f, 1100f, 56f, 15, t.Sub, TextAnchor.MiddleLeft);
            Ui.Button(content, "Home", "계속", 1920f - Pad - 220f, 1000f, 220f, 56f, t.Accent, t.OnAccent, 12, shell.LeaveResult, fontSize: 18);
        }

        private static void Table(Shell shell, RectTransform content, Theme t, TeamBox box, int myId)
        {
            float w = 1920f - Pad * 2f;
            IReadOnlyList<PlayerLine> lines = GameSummary.DetailLines(box);
            float rowH = Mathf.Min(RowH, (980f - TableY - 70f) / (lines.Count + 1));
            float scale = (w - 48f) / 1640f;
            Transform c = Ui.Card(content, "Box", Pad, TableY, w, 70f + (lines.Count + 1) * rowH + 12f, t).transform;
            for (int k = 0; k < Columns.Length; k++)
            {
                var col = Columns[k];
                bool left = k == 0 || k == ConditionColumn;
                Ui.Label(c, $"Head {col.head}", col.head, col.x * scale, 22f, col.w * scale, 22f, 14, t.Muted, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            }
            Ui.Rect(c, "HeadLine", 16f, 56f, w - 32f, 1f, t.Line);
            for (int i = 0; i < lines.Count; i++) {
                Row(c, t, lines[i], i, 62f + i * rowH, rowH, w, scale, lines[i].Player.Id == myId);
                shell.AddPlayerLink(c, lines[i].Player.Id, Columns[0].x * scale, 62f + i * rowH, Columns[0].w * scale, rowH);
            }
            Totals(c, t, box, 62f + lines.Count * rowH, rowH, w, scale);
        }

        private static void Row(Transform c, Theme t, PlayerLine l, int index, float y, float h, float w, float scale, bool me)
        {
            bool dnp = !l.Played;
            if (me) Ui.Rect(c, "MeRow", 12f, y, w - 24f, h - 2f, t.MeRow, 8);
            string tag = l.Started ? $"  <size=12><color=#{Hex(t.Muted)}>선발</color></size>" : "";
            if (me) tag += "  <size=13><b>(나)</b></size>";
            string injured = l.Injured ? $" <color=#{Hex(t.Bad)}>부상</color>" : "";
            string name = $"<size=14><color=#{Hex(t.Muted)}>{l.Player.Primary}</color></size>   <b>{l.Player.KoreanName}</b>{tag}{injured}";
            string pm = l.PlusMinus > 0 ? $"+{l.PlusMinus}" : l.PlusMinus.ToString();
            string ovr = Ovr.Scale(l.Player.Ovr).ToString();
            string[] cells = dnp
                ? new[] { name, ovr, l.OutInjured ? $"DNP · <color=#{Hex(t.Bad)}>부상</color>" : "DNP", "", "", "", "", "", "", "", "", "", "", "", "" }
                : new[]
                {
                    name, ovr, $"{l.TimeDs / 600}", "", l.Points.ToString(), l.Reb.ToString(), l.Ast.ToString(), l.Stl.ToString(), l.Blk.ToString(), l.Tov.ToString(),
                    l.Pf.ToString(), $"{l.Fgm}/{l.Fga}", $"{l.Tpm}/{l.Tpa}", $"{l.Ftm}/{l.Fta}", pm,
                };
            for (int k = 0; k < Columns.Length; k++)
            {
                if (k == ConditionColumn) continue;
                var col = Columns[k];
                Color color = k == 1 ? t.Text : dnp ? t.Dim : k == PlusMinusColumn ? (l.PlusMinus > 0 ? t.Good : l.PlusMinus < 0 ? t.Bad : t.Sub) : k == 0 || k == PointsColumn ? t.Text : t.Sub;
                // 결장 줄의 "DNP · 부상"은 오른쪽으로 이어 쓴다 (컨디션 칸 앞까지)
                bool dnpCell = dnp && k == 2;
                UnityEngine.UI.Text cell = Ui.Label(c, $"Cell {index} {col.head}", cells[k], col.x * scale, y, col.w * scale, h, 16, color,
                    k == 0 || dnpCell ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, k == PointsColumn || k == PlusMinusColumn ? FontStyle.Bold : FontStyle.Normal);
                if (dnpCell) cell.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            // 뛴 선수는 경기 후 컨디션과 깎인 만큼, 결장은 그대로인 지금 값만
            int? drop = l.Played && l.HasCondition ? l.ConditionBeforeBp / 100 - l.ConditionAfterBp / 100 : (int?)null;
            ConditionCell(c, t, $"Cell {index} 컨디션", l.HasCondition ? l.ConditionAfterBp : (int?)null, drop, y, h, scale, dnp ? t.Sub : t.Text, FontStyle.Normal);
        }

        // 작은 아이콘 + "84%" + 빨간 "−15". 기록이 없는 경기(옛 보관 경기 등)는 "-"
        private static void ConditionCell(Transform c, Theme t, string name, int? afterBp, int? drop, float y, float h, float scale, Color color, FontStyle style)
        {
            var col = Columns[ConditionColumn];
            float x = col.x * scale, w = col.w * scale;
            if (!afterBp.HasValue)
            {
                Ui.Label(c, name, "-", x, y, w, h, 16, t.Dim, TextAnchor.MiddleLeft, style);
                return;
            }
            ConditionIcon.Draw(c, $"{name} Icon", x, y + (h - ConditionIconSize) / 2f, ConditionIconSize, afterBp.Value);
            string text = $"{Condition.Percent(afterBp.Value)}%";
            if (drop.HasValue && drop.Value > 0) text += $"  <color=#{Hex(ConditionIcon.ColorOf(ConditionTier.Exhausted))}>−{drop.Value}</color>";
            float textX = x + ConditionIconSize + 8f;
            Ui.Label(c, name, text, textX, y, w - (textX - x), h, 16, color, TextAnchor.MiddleLeft, style);
        }

        private static void Totals(Transform c, Theme t, TeamBox box, float y, float h, float w, float scale)
        {
            Ui.Rect(c, "TotalRow", 12f, y, w - 24f, h - 2f, t.Panel2, 8);
            int minutes = box.Lines.Sum(l => l.TimeDs) / 600;
            string[] cells =
            {
                "팀 합계", "", minutes.ToString(), "", box.Points.ToString(), (box.Orb + box.Drb).ToString(), box.Ast.ToString(), box.Stl.ToString(), box.Blk.ToString(),
                box.Tov.ToString(), box.Pf.ToString(), $"{box.Fgm}/{box.Fga}", $"{box.Tpm}/{box.Tpa}", $"{box.Ftm}/{box.Fta}", "",
            };
            // 뛴 선수들의 평균 경기 후 컨디션과 평균으로 깎인 만큼
            List<PlayerLine> played = box.Lines.Where(l => l.Played && l.HasCondition).ToList();
            bool known = played.Count > 0 && box.Lines.All(l => l.HasCondition);
            int? after = known ? (int)played.Average(l => l.ConditionAfterBp) : (int?)null;
            int? drop = known ? Mathf.RoundToInt((float)played.Average(l => l.ConditionBeforeBp / 100 - l.ConditionAfterBp / 100)) : (int?)null;
            ConditionCell(c, t, "Total 컨디션", after, drop, y, h, scale, t.Text, FontStyle.Bold);
            for (int k = 0; k < Columns.Length; k++)
            {
                if (k == ConditionColumn) continue;
                var col = Columns[k];
                Ui.Label(c, $"Total {col.head}", cells[k], col.x * scale, y, col.w * scale, h, 16, t.Text, k == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight,
                    FontStyle.Bold);
            }
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
