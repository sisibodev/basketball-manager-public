using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // FA 시장 오른쪽 칸: 우리 팀(짙은 판) · 지난 날 공개된 소식
    public sealed partial class FreeAgencyDaysPage
    {
        private const float SidePadX = 24f, SidePadY = 20f, MineRowH = 34f, MineRowGap = 12f, PastRowH = 46f;

        // 우리 팀: 내 계약 + 오늘까지 공개된 우리 팀 영입·재계약·떠난 선수. 칸 아래 y를 돌려준다
        private float MineCard(RectTransform content, PlayerCareerSession p, List<LeagueNewsItem>[] plan, LeagueNewsItem mine, float x, float y, float w)
        {
            int team = p.TeamId;
            var rows = new List<(string tag, string name, string info, bool left, int id)>();
            if (mine != null) rows.Add((mine.Kind == NewsKind.ReSign ? "재계약" : "이적", NewsText.Name(mine.ToTeam[0]), NewsText.Contract(mine), false, mine.ToTeam[0].Id));
            foreach (LeagueNewsItem n in plan.Take(_day).SelectMany(d => d))
            {
                NewsPlayer pl = n.ToTeam[0];
                if (n.TeamId == team) rows.Add((n.Kind == NewsKind.ReSign ? "재계약" : "영입", NewsText.Name(pl), $"{pl.Position} · {n.Years}년", false, pl.Id));
                else if (pl.FromTeamId == team) rows.Add(("떠남", NewsText.Name(pl), $"→ {NewsText.City(p.League, n.TeamId)}", true, pl.Id));
            }
            int shown = Mathf.Min(rows.Count, MaxMine);
            const float headH = 36f;
            float requestH = HasRequest(p) ? RequestBlockH + MineRowGap : 0f;   // 판 37: 팀 이름 줄 바로 아래 "내 영입 요청" 칸
            float h = SidePadY * 2f + headH + MineRowGap + requestH + Mathf.Max(1, shown) * (MineRowH + MineRowGap) - MineRowGap;
            Transform c = PlayerUi.Hero(content, "Mine", x, y, w, h, _t);
            float hx = SidePadX;
            if (p.Team != null)
            {
                Kit.Mark(c, "Mark", p.Team.Identity, SidePadX, SidePadY, headH);
                hx += headH + 10f;
            }
            Ui.Label(c, "Head", $"우리 팀 · {p.Team?.Identity.KoreanName ?? "무소속"}", hx, SidePadY, w - hx - SidePadX, headH, 16, _t.SideText, TextAnchor.MiddleLeft);
            float top = SidePadY + headH + MineRowGap;
            if (requestH > 0f)
            {
                RequestBlock(c, p, plan, SidePadX, top, w - SidePadX * 2f);
                top += requestH;
            }
            if (rows.Count == 0) Ui.Label(c, "None", "아직 움직임이 없습니다", SidePadX, top, w - SidePadX * 2f, MineRowH, 16, _t.SideTitle, TextAnchor.MiddleLeft);
            for (int i = 0; i < shown; i++)
            {
                (string tag, string name, string info, bool left, int id) = rows[i];
                float ry = top + i * (MineRowH + MineRowGap);
                float tw = Kit.Tag(c, $"Tag {i}", tag, SidePadX, ry + 5f, left ? _t.Bad : _t.Me, left ? Color.white : _t.MeOn, 14, 24f);
                Ui.Label(c, $"Name {i}", name, SidePadX + tw + 12f, ry, 220f, MineRowH, 22, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(c, $"Info {i}", info, w - SidePadX - 180f, ry, 180f, MineRowH, 16, _t.SideText, TextAnchor.MiddleRight);
                _shell.AddPlayerLink(c, id, SidePadX, ry, w - SidePadX * 2f, MineRowH);
            }
            return y + h;
        }

        // 지난 날 공개된 큰 소식 (최근 날부터, 스크롤)
        private void Past(RectTransform content, PlayerCareerSession p, List<LeagueNewsItem>[] plan, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Past", x, y, w, h, _t).transform;
            Ui.Label(c, "Head", "지난 날 공개된 소식", SidePadX, SidePadY, w - SidePadX * 2f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            var past = new List<(int day, string title)>();
            for (int d = _day - 2; d >= 0; d--)
            {
                int dayNumber = d + 1;
                past.AddRange(plan[d].Where(n => n.Big).Select(n => (dayNumber, NewsText.Title(p.League, n))));
            }
            const float noteH = 22f;
            float top = SidePadY + 26f + 8f, bottom = h - SidePadY - noteH - 6f;
            if (past.Count == 0) Ui.Label(c, "None", "아직 없습니다", SidePadX, top, w - SidePadX * 2f, 24f, 15, _t.Sub);
            else
            {
                RectTransform list = Kit.Scroll(c, "PastList", SidePadX, top, w - SidePadX * 2f, bottom - top, past.Count * PastRowH, _t);
                float lw = list.sizeDelta.x;
                for (int i = 0; i < past.Count; i++)
                {
                    Transform row = Ui.Box(list, $"PastNews {i}", 0f, i * PastRowH, lw, PastRowH);
                    Ui.Rect(row, "Line", 0f, 0f, lw, 1f, _t.Line2);
                    Ui.Label(row, "Day", $"{past[i].day}일차", 0f, 0f, 64f, PastRowH, 17, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
                    Ui.Label(row, "Title", past[i].title, 72f, 0f, lw - 72f, PastRowH, 16, _t.Text, TextAnchor.MiddleLeft);
                }
            }
            Ui.Label(c, "Keep", "새 시즌이 시작되면 이 소식들은 \"리그 소식\"에 그대로 남습니다", SidePadX, h - SidePadY - noteH, w - SidePadX * 2f, noteH, 14, _t.Sub, TextAnchor.MiddleLeft);
        }
    }
}
