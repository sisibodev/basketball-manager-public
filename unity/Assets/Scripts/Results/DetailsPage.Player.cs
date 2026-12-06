using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Unity.UI;
using UnityEngine;
using UImage = UnityEngine.UI.Image;

namespace Basketball.Unity.Results
{
    // 경기 세부 정보 · 육성 모드 (확정 시안 D01-12): 점수판 머리띠, 팀 탭(마크), 내 줄은 맨 위 한 줄로만,
    // 선발 → 벤치 → 뛰지 않음(부상은 빨간 표시), 팀 합계 줄은 아래에 고정. 목록이 길면 스크롤
    public sealed partial class DetailsPage
    {
        private const float DX = 26f, DTop = 22f, DGap = 16f;
        private const float DW = 1920f - DX * 2f;
        private const float DCardY = DTop + ScoreBand.Height + DGap;
        private const float DFootH = 56f, DFootY = 1056f - DFootH;
        private const float DCardH = DFootY - DGap - DCardY;
        private const float DIn = 18f, DInTop = 14f;
        private const float CellPad = 10f, ColGap = 8f;
        private const float GroupH = 28f, LineH = 38f, MyH = 44f, HeadH = 30f;
        private const float ChipH = 36f, ChipGap = 8f;

        // 시안 표 칸 (폭 0 = 선수 이름 칸이 남는 폭을 다 쓴다)
        private static readonly (string head, float w)[] PCols =
        {
            ("", 40f), ("선수", 0f), ("분", 44f), ("득점", 44f), ("리바", 44f), ("어시", 44f), ("스틸", 44f), ("블록", 44f), ("턴오버", 50f), ("파울", 44f),
            ("야투", 64f), ("3점", 56f), ("자유투", 64f), ("+/−", 50f), ("종합", 50f), ("컨디션", 110f),
        };

        private const int PName = 1, PMin = 2, PPoints = 3, PPlusMinus = 13, POvr = 14, PCond = 15;

        private void RenderPlayer(Shell shell, RectTransform content, Theme t, GameResult r, int myId, int ours)
        {
            TeamBox us = r.Box(ours), them = r.Box(1 - ours);
            bool allStar = AllStarStyle.IsAllStar(r);   // 올스타전: 순위표에 없는 팀이라 전적 대신 "올스타전 · 개최 OO"
            string sub = allStar ? "올스타전" : $"{Labels.Phase(shell.Session.Season.Phase)} {shell.Session.Season.Day}일째";
            ScoreBand.Side left = allStar ? ResultPage.AllStarSide(us, ResultPage.AllStarSubline(shell.Player, r)) : BandSide(shell, us);
            ScoreBand.Side right = allStar ? ResultPage.AllStarSide(them, ResultPage.AllStarSubline(shell.Player, r)) : BandSide(shell, them);
            UImage band = ScoreBand.Draw(content, DX, DTop, DW, left, right, "", sub, t);
            // 머리띠 가운데 글자는 숫자 글꼴이라 한글 제목은 따로 그린다
            Ui.Label(band.transform, "Title", "경기 세부 정보", DW / 2f - 150f, 14f, 300f, 40f, 20, t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);

            Transform c = Ui.Card(content, "Box", DX, DCardY, DW, DCardH, t).transform;
            TeamBox box = r.Box(Side);
            PlayerLine mine = box.Lines.FirstOrDefault(l => l.Player.Id == myId);
            TopRow(shell, c, t, r, ours, mine != null);
            PlayerTable(shell, c, t, box, mine);

            Ui.Label(content, "Legend", "금색 줄 = 내 선수 · 컨디션 옆 숫자는 이 경기에서 줄어든 양 · 빨간 표시 = 부상", DX + 4f, DFootY, 1200f, DFootH, 14, t.Sub,
                TextAnchor.MiddleLeft);
            Kit.Primary(content, "Home", "계속 ▶", 1920f - DX - 260f, DFootY - 2f, 260f, DFootH, t, shell.LeaveResult, 18);
        }

        private static ScoreBand.Side BandSide(Shell shell, TeamBox box) => new ScoreBand.Side
        {
            Team = box.Team.Identity, Name = box.Team.Identity.KoreanName, Record = Labels.Record(shell.Session.Season.Standings.Of(box.Team.Id)),
            Score = box.Points.ToString(),
        };

        // 맨 위 줄: ◀ 경기 요약 · "내 선수" · 오른쪽 팀 탭 (마크 + 약자 + 이름, 고른 탭은 보조 강조색)
        private void TopRow(Shell shell, Transform c, Theme t, GameResult r, int ours, bool mineShown)
        {
            const string back = "◀ 경기 요약";
            float bw = Kit.TextWidth(back, 16, FontStyle.Bold) + 40f;
            Kit.Secondary(c, "Back", back, DIn, DInTop, bw, 44f, t, () => shell.Navigate(Page.Result), 16);
            if (mineShown) Ui.Label(c, "MyHead", "내 선수", DIn + bw + 14f, DInTop, 200f, 44f, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

            int[] sides = { ours, 1 - ours };
            const float tabH = 40f, pad = Kit.TabBarPad, mark = 22f;
            var widths = new float[sides.Length];
            float total = pad * 2f + 4f * (sides.Length - 1);
            for (int i = 0; i < sides.Length; i++)
            {
                widths[i] = 16f + mark + 6f + Kit.TextWidth(TabLabel(r.Box(sides[i])), 16, FontStyle.Bold) + 16f;
                total += widths[i];
            }
            UImage bar = Ui.Rect(c, "Tabs", DW - DIn - total, DInTop - 3f, total, tabH + pad * 2f, t.Side, 12);
            float tx = pad;
            for (int i = 0; i < sides.Length; i++)
            {
                int side = sides[i];
                bool on = side == Side;
                Color ink = on ? t.MeOn : t.SideText;
                UnityEngine.UI.Button b = Ui.Button(bar.transform, $"Tab {i}", "", tx, pad, widths[i], tabH, on ? t.Me : new Color(0f, 0f, 0f, 0f), ink, 7,
                    () => SelectSide(shell, side));
                Kit.Mark(b.transform, "Mark", r.Box(side).Team.Identity, 16f, (tabH - mark) / 2f, mark);
                Ui.Label(b.transform, "Text", TabLabel(r.Box(side)), 16f + mark + 6f, 0f, widths[i] - mark - 38f, tabH, 16, ink, TextAnchor.MiddleLeft,
                    on ? FontStyle.Bold : FontStyle.Normal);
                tx += widths[i] + 4f;
            }
        }

        private static string TabLabel(TeamBox box) =>
            AllStarStyle.IsAllStar(box.Team.Identity) ? box.Team.Identity.KoreanName : $"{box.Team.Identity.Abbr} {box.Team.Identity.KoreanName}";   // 올스타: "동부 올스타"

        // 표: 머리줄 → (내 줄) → 선발 · 벤치 · 뛰지 않음 (스크롤) → 아래 고정 팀 합계
        private static void PlayerTable(Shell shell, Transform c, Theme t, TeamBox box, PlayerLine mine)
        {
            float iw = DW - DIn * 2f;
            int myId = mine?.Player.Id ?? -1;
            List<PlayerLine> lines = GameSummary.DetailLines(box).Where(l => l.Player.Id != myId).ToList();
            List<PlayerLine> starters = lines.Where(l => l.Played && l.Started).ToList();
            List<PlayerLine> bench = lines.Where(l => l.Played && !l.Started).ToList();
            List<PlayerLine> dnp = lines.Where(l => !l.Played).ToList();

            float y = DInTop + 54f;
            float totalsY = DCardH - DInTop - MyH, listBottom = totalsY - 34f - 10f;
            float listTop = y + HeadH + 1f + (mine != null ? MyH + 10f : 0f) + 34f;
            float listH = listBottom - listTop;
            float contentH = ListHeight(starters.Count, bench.Count, dnp, iw - 14f);
            float tableW = contentH > listH + 0.5f ? iw - 14f : iw;   // 스크롤 막대가 생기면 그 폭만큼 줄여 칸을 맞춘다
            float[] xs = ColumnX(tableW);

            Header(c, t, xs, DIn, y, tableW);
            y += HeadH + 1f;
            if (mine != null)
            {
                UImage row = Kit.Row(c, "MeRow", DIn, y, tableW, MyH, 0, true, t);
                LineCells(row.transform, t, mine, "me", xs, tableW, MyH, 16, true);
                shell.AddPlayerLink(c, mine.Player.Id, DIn + xs[PName], y, Width(xs, PName), MyH);
                y += MyH + 10f;
            }
            string order = "선발 → 벤치 → 뛰지 않음 순" + (mine != null ? " · 내 선수는 위 줄에만 나옵니다" : "");
            Kit.Head(c, "ListHead", "선수 기록", order, DIn, y, iw, t, 17);

            RectTransform list = Kit.Scroll(c, "List", DIn, listTop, iw, listH, contentH, t);
            float ly = Group(shell, list, t, "선발", starters, xs, tableW, 0f, 0);
            ly = Group(shell, list, t, "벤치", bench, xs, tableW, ly, starters.Count);
            if (dnp.Count > 0)
            {
                GroupLabel(list, t, "뛰지 않음", 0f, ly, tableW);
                DnpChips(shell, list, t, dnp, ly + GroupH + 4f, tableW, true);
            }

            Ui.Label(c, "TotalHead", "팀 합계", DIn, totalsY - 34f, 300f, 26f, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            PlayerTotals(c, t, box, xs, DIn, totalsY, tableW);
        }

        private static float ListHeight(int starters, int bench, List<PlayerLine> dnp, float w)
        {
            float h = 0f;
            if (starters > 0) h += GroupH + starters * (LineH + 1f) + 6f;
            if (bench > 0) h += GroupH + bench * (LineH + 1f) + 6f;
            if (dnp.Count > 0) h += GroupH + 4f + DnpChips(null, null, null, dnp, 0f, w, false);
            return h;
        }

        private static float[] ColumnX(float tableW)
        {
            float fixedW = PCols.Sum(col => col.w);
            float nameW = tableW - CellPad * 2f - fixedW - ColGap * (PCols.Length - 1);
            var xs = new float[PCols.Length + 1];
            float x = CellPad;
            for (int k = 0; k < PCols.Length; k++)
            {
                xs[k] = x;
                x += (PCols[k].w > 0f ? PCols[k].w : nameW) + ColGap;
            }
            xs[PCols.Length] = x;
            return xs;
        }

        private static float Width(float[] xs, int k) => xs[k + 1] - xs[k] - ColGap;

        private static void Header(Transform c, Theme t, float[] xs, float x, float y, float w)
        {
            for (int k = 0; k < PCols.Length; k++)
            {
                if (PCols[k].head.Length == 0) continue;
                Ui.Label(c, $"Head {PCols[k].head}", PCols[k].head, x + xs[k], y, Width(xs, k), HeadH, 13, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(c, "HeadLine", x, y + HeadH - 2f, w, 2f, t.Line2);
        }

        // "선발" 같은 작은 제목 + 옆으로 그은 선
        private static void GroupLabel(Transform parent, Theme t, string text, float x, float y, float w)
        {
            float tw = Kit.TextWidth(text, 14, FontStyle.Bold);
            Ui.Label(parent, $"Group {text}", text, x, y, tw + 4f, GroupH, 14, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(parent, $"GroupLine {text}", x + tw + 8f, y + GroupH / 2f - 1f, w - tw - 8f, 2f, t.Line2);
        }

        private static float Group(Shell shell, Transform parent, Theme t, string title, List<PlayerLine> lines, float[] xs, float w, float y, int startIndex)
        {
            if (lines.Count == 0) return y;
            GroupLabel(parent, t, title, 0f, y, w);
            y += GroupH;
            for (int i = 0; i < lines.Count; i++)
            {
                int index = startIndex + i;
                UImage row = Kit.Row(parent, $"Row {index}", 0f, y, w, LineH, i, false, t);
                if (lines[i].Injured) Ui.Border(row, t.Bad, 2f);   // 경기 중 다친 선수는 줄 테두리도 빨갛게
                LineCells(row.transform, t, lines[i], index.ToString(), xs, w, LineH, 15, false);
                shell.AddPlayerLink(parent, lines[i].Player.Id, xs[PName], y, Width(xs, PName), LineH);
                y += LineH + 1f;
            }
            return y + 6f;
        }
    }
}
