using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 오프시즌 FA 시장 (확정 시안 D04-12, A 배치): 계약은 시장이 열릴 때 모두 정해지고, 소식만 7일에 걸쳐 하루씩 공개한다 (큰 계약 먼저).
    // 위 = 짙은 머리 판(몇째 날 · 날짜 동그라미), 왼쪽 = 오늘 공개된 소식(큰 소식 카드 + 작은 소식 줄, 스크롤)과 버튼 줄,
    // 오른쪽 = 우리 팀 · 지난 날 소식 (FreeAgencyDaysPage.Side.cs)
    public sealed partial class FreeAgencyDaysPage : IPage
    {
        public const int Days = 7;
        private const float Left = 40f, Right = 1880f, Top = 24f, Bottom = 1052f, Gap = 18f, ColGap = 20f;
        private const float HeadH = 108f, FootH = 84f, SideW = 480f, CardH = 116f, CardGap = 12f, LineH = 48f, LineGap = 6f;
        private const int MaxCards = 6, MaxMine = 7;

        private Shell _shell;
        private Theme _t;
        private int _day = 1;
        private int _year = -1;

        public int Day => _day;

        // 날마다 공개할 소식: 큰 소식은 종합 순으로 고르게 앞에서부터, 작은 소식은 날마다 번갈아. 내 계약은 빼고 따로 보여 준다
        public static List<LeagueNewsItem>[] Plan(IReadOnlyList<LeagueNewsItem> moves, int myId)
        {
            var days = new List<LeagueNewsItem>[Days];
            for (int i = 0; i < Days; i++) days[i] = new List<LeagueNewsItem>();
            List<LeagueNewsItem> feed = moves.Where(n => n.ToTeam.All(p => p.Id != myId)).ToList();
            List<LeagueNewsItem> big = feed.Where(n => n.Big).OrderByDescending(n => n.TopOvr).ThenBy(n => n.Day).ToList();
            int perDay = Mathf.Max(1, Mathf.CeilToInt(big.Count / (float)Days));
            for (int i = 0; i < big.Count; i++) days[Mathf.Min(Days - 1, i / perDay)].Add(big[i]);
            List<LeagueNewsItem> small = feed.Where(n => !n.Big).OrderBy(n => n.Day).ThenByDescending(n => n.TopOvr).ToList();
            for (int i = 0; i < small.Count; i++) days[i % Days].Add(small[i]);
            return days;
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            if (_year != p.Year)
            {
                _year = p.Year;
                _day = 1;
            }
            List<LeagueNewsItem>[] plan = Plan(p.Data.OffseasonNews, p.MyId);
            LeagueNewsItem mine = p.Data.OffseasonNews.FirstOrDefault(n => n.ToTeam.Any(x => x.Id == p.MyId));

            Header(content, p, mine);
            float y = Top + HeadH + Gap, leftW = Right - Left - SideW - ColGap, sideX = Left + leftW + ColGap;
            Today(content, p, plan[_day - 1], Left, y, leftW);
            Bar(content, Left, Bottom - FootH, leftW);
            float pastY = MineCard(content, p, plan, mine, sideX, y, SideW) + 16f;
            Past(content, p, plan, sideX, pastY, SideW, Bottom - pastY);
        }

        public void NextDay()
        {
            if (_day >= Days)
            {
                Finish();
                return;
            }
            _day++;
            _shell.Rebuild();
        }

        public void ShowAll()
        {
            _day = Days;
            _shell.Rebuild();
        }

        public void Finish()
        {
            _shell.Player.SeeFaMarket();
            _shell.PlayerContinueOffseason();   // 은퇴 소식이 남았으면 그 화면, 아니면 내 선수 홈
        }

        // 짙은 머리 판: 설명, "FA 시장 · N일차", 오른쪽에 날짜 동그라미 7개
        private void Header(Transform content, PlayerCareerSession p, LeagueNewsItem mine)
        {
            float w = Right - Left;
            UnityEngine.UI.Image edge = Ui.Rect(content, "Header", Left, Top, w, HeadH, _t.Accent, 18);
            if (_t.ShadowColor.a > 0f) Kit.Drop(edge, _t.ShadowColor, 8f);
            Transform head = Ui.Rect(edge.transform, "Face", 0f, 0f, w, HeadH - 8f, _t.Dark, 18).transform;

            string myDeal = mine == null ? "내 계약은 그대로" : $"내 계약 완료 ({NewsText.City(p.League, mine.TeamId)} {mine.Years}년)";
            Ui.Label(head, "Phase", $"시즌 {p.Year - 1} 오프시즌 · {myDeal}", 32f, 16f, 1000f, 22f, 15, _t.SideText, TextAnchor.MiddleLeft);
            const string lead = "FA 시장 · ";
            float lw = Kit.TextWidth(lead, 44, FontStyle.Bold), dw = Kit.TextWidth(_day.ToString(), 54, FontStyle.Bold, Ui.Num);
            Ui.Label(head, "Title", lead, 32f, 36f, lw + 4f, 56f, 44, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(head, "TitleDay", _day.ToString(), 32f + lw, 34f, dw + 4f, 60f, 54, _t.Me, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(head, "TitleUnit", "일차", 32f + lw + dw + 4f, 36f, 120f, 56f, 44, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);

            const float dotW = 62f, dotH = 46f, dotGap = 8f;
            float dx = w - 32f - Days * dotW - (Days - 1) * dotGap, dy = (HeadH - 8f - dotH) / 2f;
            for (int i = 0; i < Days; i++)
            {
                bool now = i + 1 == _day, past = i + 1 < _day;
                float x = dx + i * (dotW + dotGap);
                if (now) Ui.Rect(head, $"DotRing {i + 1}", x - 3f, dy - 3f, dotW + 6f, dotH + 6f, _t.Me, 26);
                UnityEngine.UI.Image dot = Ui.Rect(head, $"Dot {i + 1}", x, dy, dotW, dotH, now ? _t.Accent : past ? _t.DarkCell : _t.Dark, 23);
                if (!now && !past) Ui.Border(dot, _t.DarkCell, 2f);
                Ui.Label(head, $"DotText {i + 1}", $"{i + 1}일", x, dy, dotW, dotH, 18, now ? _t.OnAccent : past ? _t.SideText : _t.SideMuted, TextAnchor.MiddleCenter,
                    FontStyle.Bold);
            }
        }

        // 오늘 공개된 소식: 큰 소식은 카드, 나머지는 한 줄. 넘치면 넘겨 본다
        private void Today(RectTransform content, PlayerCareerSession p, List<LeagueNewsItem> today, float x, float y, float w)
        {
            const string head = "오늘 공개된 소식 ";
            float hw = Kit.TextWidth(head, 22, FontStyle.Bold), nw = Kit.TextWidth(today.Count.ToString(), 28, FontStyle.Bold, Ui.Num);
            Ui.Label(content, "TodayHead", head, x, y, hw + 4f, 34f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(content, "TodayCount", today.Count.ToString(), x + hw, y - 2f, nw + 4f, 36f, 28, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(content, "TodayUnit", "건", x + hw + nw + 4f, y, 40f, 34f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float top = y + 34f + 12f, bottom = Bottom - FootH - 12f;
            if (today.Count == 0)
            {
                Ui.Label(content, "Quiet", "오늘은 조용합니다", x, top, w, 30f, 17, _t.Sub);
                return;
            }
            List<LeagueNewsItem> cards = today.Where(n => n.Big).Take(MaxCards).ToList();
            List<LeagueNewsItem> lines = today.Except(cards).ToList();
            float height = cards.Count * (CardH + CardGap) + lines.Count * (LineH + LineGap) + 8f;
            RectTransform list = Kit.Scroll(content, "TodayList", x, top, w, bottom - top, height, _t);
            float lw = list.sizeDelta.x, ly = 0f;
            for (int i = 0; i < cards.Count; i++, ly += CardH + CardGap) Card(list, p, cards[i], i, ly, lw);
            for (int i = 0; i < lines.Count; i++, ly += LineH + LineGap)
            {
                Color fill = _t.Panel;
                fill.a = i % 2 == 0 ? 0.55f : 0.3f;
                Transform line = Ui.Rect(list, $"Line {i}", 0f, ly, lw, LineH, fill, 10).transform;
                Ui.Label(line, "Text", NewsText.Short(p.League, lines[i]), 18f, 0f, lw - 36f, LineH, 17, _t.Text, TextAnchor.MiddleLeft);
                _shell.AddPlayerLink(line, lines[i].ToTeam[0].Id, 0f, 0f, lw, LineH);
            }
        }

        // 큰 소식 카드: 대형 계약은 왼쪽 띠, 팀 마크, 종류 꼬리표, 제목, 계약, 오른쪽 종합. 누르면 선수 정보
        private void Card(Transform parent, PlayerCareerSession p, LeagueNewsItem n, int i, float y, float w)
        {
            Transform c = Ui.Card(parent, $"Signing {i}", 0f, y, w, CardH, _t).transform;
            bool huge = n.TopOvr >= LeagueNews.BigOvr;
            if (huge) Ui.Rect(c, "Edge", 0f, 0f, 10f, CardH, _t.Me, 5);
            Team team = p.League.Teams[n.TeamId];
            const float markS = 72f, x = 30f + markS + 20f;
            Kit.Mark(c, "Badge", team.Identity, 30f, (CardH - markS) / 2f, markS);
            bool resign = n.Kind == NewsKind.ReSign;
            float tw = Kit.Tag(c, "Kind", NewsText.Kind(n.Kind), x, 14f, resign ? _t.Panel2 : _t.GoodBg, resign ? _t.Text : _t.GoodText, 14, 24f);
            float hw = huge ? Kit.Tag(c, "Huge", "대형 계약", x + tw + 6f, 14f, _t.Me, _t.MeOn, 14, 24f) + 6f : 0f;
            string asked = RequestTag(p, n);   // 판 37: 내가 요청한 선수
            if (asked != null) Kit.Tag(c, "Requested", asked, x + tw + 6f + hw, 14f, FixedPalette.Ink, FixedPalette.Gold, 14, 24f);
            const float ovrW = 110f;
            float textW = w - x - 28f - ovrW - 20f;
            Ui.Label(c, "Title", NewsText.Title(p.League, n), x, 40f, textW, 36f, 27, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            NewsPlayer pl = n.ToTeam[0];
            Ui.Label(c, "Detail", $"{NewsText.Info(pl)} · {NewsText.Contract(n)}", x, 78f, textW, 24f, 16, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(c, "OvrHead", "종합", w - 28f - ovrW, 14f, ovrW, 20f, 14, _t.Sub, TextAnchor.UpperRight);
            Ui.Label(c, "Ovr", pl.Ovr.ToString(), w - 28f - ovrW, 34f, ovrW, 68f, 64, _t.Text, TextAnchor.UpperRight, FontStyle.Bold, Ui.Num);
            _shell.AddPlayerLink(c, pl.Id, 0f, 0f, w, CardH);   // 카드를 누르면 선수 정보
        }

        private void Bar(RectTransform content, float x, float y, float w)
        {
            Transform c = Ui.Card(content, "Bar", x, y, w, FootH, _t).transform;
            const float nextW = 200f, btnH = 60f;
            const string allLabel = "남은 소식 한 번에 보기";
            float allW = Kit.TextWidth(allLabel, 19, FontStyle.Bold) + 52f, by = (FootH - btnH) / 2f - 2f;
            Ui.Label(c, "Note", "계약은 FA 시장이 열리는 순간 모두 정해집니다. 소식만 하루씩 공개합니다 · 큰 계약일수록 먼저", 28f, 0f, w - 28f - 12f - nextW - 12f - allW - 16f, FootH, 16,
                _t.Sub, TextAnchor.MiddleLeft);
            Ui.Button(c, "ShowAll", allLabel, w - 12f - nextW - 12f - allW, by, allW, btnH, _t.Panel, _t.Text, 12, ShowAll, _t.Line2, 19);
            string next = _day >= Days ? (_shell.Player.RetireesPending ? "은퇴 소식 보기" : "새 시즌 시작") : "다음 날";
            Kit.Primary(c, "NextDay", next, w - 12f - nextW, by, nextW, btnH, _t, NextDay, 22);
        }
    }
}
