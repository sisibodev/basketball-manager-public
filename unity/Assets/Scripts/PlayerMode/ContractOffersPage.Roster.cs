using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 오퍼를 낸 구단의 선수단 창 (알림창 모양): 주전을 포지션 순서로, 벤치를 종합 순으로 (스크롤). 합류 전이라 나는 뺀다.
    // 다음 시즌 모습으로 보인다 (해가 바뀌며 오르거나 깎인 종합·나이). 아래에 내 자리 한 줄
    public sealed partial class ContractOffersPage
    {
        private const float RosterW = 820f, RosterH = 940f, RosterPad = 22f, RosterRowH = 42f, RosterLabelH = 28f, MySpotH = 46f;
        private static readonly string[] RosterHeads = { "포지션", "선수", "종합", "나이", "계약" };

        private void RosterWindow(Transform content, PlayerCareerSession p, MyContractOffer o)
        {
            Team team = p.League.Teams[o.TeamId];
            RectTransform body = Kit.Dialog(content, "OfferRoster", RosterW, RosterH, $"{team.Identity.KoreanName} 선수단", _t);
            Transform head = body.parent.Find("Head");
            if (head != null)
            {
                Kit.Mark(head, "Mark", team.Identity, 24f, 10f, 44f);
                if (head.Find("Title") is RectTransform title) title.anchoredPosition += new Vector2(56f, 0f);
                Ui.Button(head, "CloseRoster", "닫기", RosterW - 24f - 96f, 12f, 96f, 40f, _t.DarkCell, _t.SideTitle, 10, () => ShowRoster(_rosterOffer), fontSize: 15);
            }
            float iw = RosterW - RosterPad * 2f, bh = RosterH - 64f;
            Ui.Label(body, "Line", $"{Labels.Record(p.Season.Standings.Of(team.Id))} · 팀 기조 {TacticCatalog.Get(p.Season.StyleOf(team.Id)).Name}",
                RosterPad, 14f, iw, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);

            List<Player> others = team.Roster.Where(x => x.Id != p.MyId).Select(p.NextSeason).ToList();
            List<Player> order = TeamRosterPage.Ordered(others, id => p.Season.InjuryGamesRemaining(id) == 0, out int starters, p.Season.Options.UsesLineupFit);
            (float x, float w)[] cols = RosterCols(iw);
            RectTransform headRow = Ui.Box(body, "RosterHead", RosterPad, 44f, iw, 32f);
            for (int i = 0; i < RosterHeads.Length; i++)
            {
                Ui.Label(headRow, $"Col {RosterHeads[i]}", RosterHeads[i], cols[i].x, 0f, cols[i].w, 30f, 13, _t.Sub, i >= 2 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                    FontStyle.Bold);
            }
            Ui.Rect(headRow, "Line", 0f, 30f, iw, 2f, _t.Line2);

            float listTop = 44f + 35f, listH = bh - listTop - MySpotH - RosterPad - 12f;
            bool bench = order.Count > starters;
            float contentH = RosterLabelH + order.Count * (RosterRowH + 1f) + (bench ? RosterLabelH + 8f : 0f);
            RectTransform list = Kit.Scroll(body, "RosterList", RosterPad, listTop, iw, listH, contentH, _t);
            float lw = list.sizeDelta.x, y = 0f;
            cols = RosterCols(lw);
            Ui.Label(list, "StartersHead", "주전", 10f, y, 200f, RosterLabelH, 14, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += RosterLabelH;
            for (int i = 0; i < order.Count; i++)
            {
                if (i == starters)
                {
                    y += 8f;
                    Ui.Label(list, "BenchHead", "벤치 · 종합 순", 10f, y, 200f, RosterLabelH, 14, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                    y += RosterLabelH;
                }
                RosterRow(list, p, order[i], i < starters ? ((Position)i).ToString() : order[i].Primary.ToString(), i, y, lw, cols);
                y += RosterRowH + 1f;
            }

            Player me = p.Me;
            // 경쟁 상대: 내 포지션 자리의 지금 주전
            Player rival = me != null && (int)me.Primary < starters ? order[(int)me.Primary] : null;
            string note = me == null ? RoleName(o.Role) : $"<b>내 자리:</b> {me.Primary} {RoleName(o.Role)} 예상{(rival == null ? "" : $" · 같은 포지션 경쟁 {rival.KoreanName} (종합 {rival.DisplayOvr})")}";
            UnityEngine.UI.Image box = Ui.Rect(body, "MySpot", RosterPad, bh - RosterPad - MySpotH, iw, MySpotH, _t.MeRow, 10);
            Ui.Border(box, _t.Me, 2f);
            Ui.Label(box.transform, "Text", note, 14f, 0f, iw - 28f, MySpotH, 15, _t.Text, TextAnchor.MiddleLeft);
        }

        // 포지션 44 · 선수(남는 폭) · 종합 82 · 나이 50 · 계약 170
        private static (float x, float w)[] RosterCols(float w)
        {
            const float pad = 10f, gap = 8f;
            float[] widths = { 44f, w - pad * 2f - gap * 4f - 44f - 82f - 50f - 170f, 82f, 50f, 170f };
            var cols = new (float x, float w)[widths.Length];
            float x = pad;
            for (int i = 0; i < widths.Length; i++)
            {
                cols[i] = (x, widths[i]);
                x += widths[i] + gap;
            }
            return cols;
        }

        private void RosterRow(Transform parent, PlayerCareerSession p, Player pl, string position, int index, float y, float w, (float x, float w)[] cols)
        {
            Contract contract = p.League.Contracts.Of(pl.Id);
            Transform r = Kit.Row(parent, $"RosterRow {index}", 0f, y, w, RosterRowH, index, false, _t).transform;
            Ui.Label(r, $"Pos {pl.Id}", position, cols[0].x, 0f, cols[0].w, RosterRowH, 15, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(r, $"Player {pl.Id}", $"{pl.KoreanName} ›", cols[1].x, 0f, cols[1].w, RosterRowH, 15, _t.AccentText, TextAnchor.MiddleLeft);
            _shell.AddPlayerLink(r, pl.Id, cols[1].x, 0f, cols[1].w, RosterRowH);
            Ui.Label(r, $"Ovr {pl.Id}", OvrText(p, pl), cols[2].x, 0f, cols[2].w, RosterRowH, 16, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            Ui.Label(r, $"Age {pl.Id}", $"{pl.Age}세", cols[3].x, 0f, cols[3].w, RosterRowH, 14, _t.Sub, TextAnchor.MiddleRight);
            Ui.Label(r, $"Contract {pl.Id}", contract == null ? "-" : $"{Labels.Money(contract.CurrentSalary)} · {Labels.Contract(contract, false)}", cols[4].x, 0f, cols[4].w,
                RosterRowH, 13, _t.Sub, TextAnchor.MiddleRight);
        }
    }
}
