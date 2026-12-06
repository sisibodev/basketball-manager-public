using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 리그 소식 (확정 시안 D04-06): 왼쪽 날짜별 큰 이적 소식 카드(넘겨 보기), 오른쪽 트레이드 마감 · 이적 정리 · 작은 소식(넘겨 보기).
    // 큰 소식(종합 78+ 또는 팀 상위 3명) 제목은 두 구단 모두 마크, 작은 소식은 선수를 받는 구단만 마크
    public sealed class LeagueNewsPage : IPage
    {
        private const float L = Shell.PlayerLeft, R = Shell.PlayerRight;
        private const float TopY = 114f, BottomY = Shell.PlayerBottom;
        private const float SideW = 430f, Gap = 18f;
        private const float FeedW = R - L - SideW - Gap;
        private const float SideX = R - SideW;
        private const float DeadlineH = 202f, TallyRowH = 44f, TallyH = 248f + TallyRowH, ColumnGap = 16f;   // 이적 정리 네 줄 (작업 84 감독 줄)
        private const float PlayerRowH = 40f, DayH = 34f, CardGap = 10f;

        // 작업 84: "감독"을 FA 계약과 우리 팀 사이에
        public static readonly string[] Filters = { "전체", "트레이드", "FA 계약", "감독", "우리 팀" };
        public const int CoachFilter = 3, MineFilter = 4;
        public const string CoachTallyLabel = "감독 교체 · 기조 변경";

        private Shell _shell;
        private Theme _t;
        private int _filter;
        private int _seenBefore = -1;     // 이번에 열기 전까지 본 일차 ("새 소식" 표시용)
        private (int year, int day) _visit = (-1, -1);

        public int Filter => _filter;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            if (_visit != (p.Year, p.Season.Day))
            {
                _visit = (p.Year, p.Season.Day);
                _seenBefore = p.Data.NewsSeenDay;
            }
            p.SeeNews();

            Ui.Label(content, "Phase", $"시즌 {p.Year} · {Labels.Phase(p.Season.Phase)} · 오늘 {p.Season.Day + 1}일차", L, Shell.PlayerTop, 900f, 22f, 15, _t.Sub);
            Ui.Label(content, "Title", "리그 소식", L, Shell.PlayerTop + 22f, 900f, 54f, 44, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tabs(content, "Filters", R - TabsWidth(), Shell.PlayerTop + 14f, Filters, _filter, _t, PickFilter, 52f, 18);

            List<LeagueNewsItem> all = Shown(p).ToList();
            Feed(content, p, all.Where(n => n.Big).ToList());
            Deadline(content, p);
            Tally(content, p);
            Small(content, p, CoachRows(p, _filter), all.Where(n => !n.Big).ToList(), TopY + DeadlineH + ColumnGap + TallyH + ColumnGap);
        }

        // 작은 소식 맨 위의 감독 소식 (이번 시즌을 앞둔 오프시즌, 우리 팀 먼저 · 그다음 팀 Id 순). 전체 · 감독 탭은 모두, 우리 팀 탭은 우리 팀만
        public static IReadOnlyList<Basketball.Sim.Coaching.CoachChange> CoachRows(PlayerCareerSession p, int filter)
        {
            if (filter != 0 && filter != CoachFilter && filter != MineFilter) return new List<Basketball.Sim.Coaching.CoachChange>();
            return p.SeasonCoachChanges.Where(c => filter != MineFilter || c.TeamId == p.TeamId)
                .OrderBy(c => c.TeamId == p.TeamId ? 0 : 1).ThenBy(c => c.TeamId).ToList();
        }

        public void PickFilter(int index)
        {
            UiSound.MarkSelect();
            _filter = index;
            _shell.Rebuild();
        }

        private static float TabsWidth()
        {
            float w = Kit.TabBarPad * 2f;
            for (int i = 0; i < Filters.Length; i++) w += Kit.TextWidth(Filters[i], 18, FontStyle.Bold) + 32f + (i > 0 ? 4f : 0f);
            return w;
        }

        // 이번 시즌 소식(최근 날 먼저) + 지난 오프시즌 FA 소식(큰 계약 먼저). 고른 종류만
        private IEnumerable<LeagueNewsItem> Shown(PlayerCareerSession p) =>
            p.Season.News.Reverse()
                .Concat(p.Data.OffseasonNews.OrderByDescending(n => n.TopOvr).Select(Offseason))
                .Where(n => _filter switch
                {
                    1 => n.Kind == NewsKind.Trade,
                    2 => n.Kind == NewsKind.Signing || n.Kind == NewsKind.ReSign,
                    CoachFilter => false,   // 감독 소식은 작은 소식 줄로만 (CoachRows)
                    MineFilter => n.Involves(p.TeamId),
                    _ => true,
                });

        // 오프시즌 소식은 날짜 대신 -1 (머리말 "오프시즌 FA 시장")
        private static LeagueNewsItem Offseason(LeagueNewsItem n) => new LeagueNewsItem
        {
            Day = -1, Kind = n.Kind, TeamId = n.TeamId, OtherTeamId = n.OtherTeamId, ToTeam = n.ToTeam, ToOther = n.ToOther,
            Years = n.Years, FirstYear = n.FirstYear, Big = n.Big,
        };

        // ── 왼쪽: 날짜별 큰 소식 카드 ──

        private void Feed(RectTransform content, PlayerCareerSession p, List<LeagueNewsItem> big)
        {
            if (big.Count == 0)
            {
                Ui.Label(content, "NoNews", _filter == 0 ? "아직 큰 이적 소식이 없습니다" : "이 종류의 큰 소식이 없습니다", L, TopY, FeedW, 30f, 18, _t.Sub);
                return;
            }
            float total = 8f;
            int day = int.MinValue;
            foreach (LeagueNewsItem n in big)
            {
                if (n.Day != day) total += DayH;
                day = n.Day;
                total += CardHeight(n) + CardGap;
            }
            float viewH = BottomY - TopY;
            RectTransform list = Kit.Scroll(content, "Feed", L, TopY, FeedW, viewH, total, _t);
            float w = total > viewH ? FeedW - 14f : FeedW;
            float y = 0f;
            day = int.MinValue;
            for (int i = 0; i < big.Count; i++)
            {
                LeagueNewsItem n = big[i];
                if (n.Day != day)
                {
                    day = n.Day;
                    DayHead(list, p, n.Day, i, y);
                    y += DayH;
                }
                float h = CardHeight(n);
                Card(list, p, n, i, y, w, h);
                y += h + CardGap;
            }
        }

        // 날짜 머리: 숫자는 숫자 글꼴 ("50일차", "50일차 · 오늘", "오프시즌 FA 시장")
        private void DayHead(Transform list, PlayerCareerSession p, int day, int index, float y)
        {
            if (day < 0)
            {
                Ui.Label(list, $"Day {index}", "오프시즌 FA 시장", 0f, y, FeedW, 30f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                return;
            }
            string number = (day + 1).ToString();
            float nw = Kit.TextWidth(number, 24, FontStyle.Bold, Ui.Num) + 2f;
            Ui.Label(list, $"DayNumber {index}", number, 0f, y, nw + 4f, 30f, 24, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(list, $"Day {index}", day == p.Season.Day ? "일차 · 오늘" : "일차", nw, y, 300f, 30f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private static float CardHeight(LeagueNewsItem n) =>
            16f + 30f + 12f + 12f + 36f + 6f + Mathf.Max(1, Mathf.Max(n.ToTeam.Count, n.ToOther.Count)) * PlayerRowH + 12f + 18f;

        private void Card(Transform list, PlayerCareerSession p, LeagueNewsItem n, int index, float y, float w, float h)
        {
            bool fresh = n.Day >= 0 && n.Day > _seenBefore;
            bool mine = n.Involves(p.TeamId);
            Transform c = Ui.Card(list, $"News {index}", 0f, y, w, h, _t).transform;
            if (fresh || mine) Ui.Rect(c, "Edge", 0f, 0f, 8f, h, fresh ? _t.Me : _t.Dark, 4);

            float x = 26f;
            bool trade = n.Kind == NewsKind.Trade;
            x += Kit.Tag(c, "Tag Kind", NewsText.Kind(n.Kind), x, 19f, trade ? _t.Accent : _t.GoodBg, trade ? _t.OnAccent : _t.GoodText, 14, 26f) + 8f;
            if (fresh) x += Kit.Tag(c, "Tag New", "새 소식", x, 19f, _t.Me, _t.MeOn, 14, 26f) + 8f;
            if (mine) x += Kit.Tag(c, "Tag Mine", "우리 팀", x, 19f, _t.Dark, _t.SideTitle, 14, 26f) + 8f;
            TitleLine(c, p, n, x + 6f, 16f, 32f, 22);

            float sw = trade ? (w - 48f - 12f) / 2f : w - 48f, sy = 58f, sh = h - sy - 18f;
            Side(c, p, "A", n.TeamId, n.Kind == NewsKind.Release ? "방출" : trade ? "받음" : NewsText.Contract(n), n.ToTeam, 26f, sy, sw, sh);
            if (trade) Side(c, p, "B", n.OtherTeamId, "받음", n.ToOther, 26f + sw + 12f, sy, sw, sh);
        }

        // 큰 소식 제목 한 줄: 조각마다 앞에 그 구단 마크 (두 구단 모두)
        private void TitleLine(Transform c, PlayerCareerSession p, LeagueNewsItem n, float x, float y, float h, int size)
        {
            IReadOnlyList<(int teamId, string text)> parts = NewsText.TitleParts(p.League, n);
            float mark = Mathf.Round(size * 1.1f);
            for (int i = 0; i < parts.Count; i++)
            {
                (int teamId, string text) = parts[i];
                if (teamId >= 0 && teamId < p.League.Teams.Count)
                {
                    Kit.Mark(c, $"Title Mark {i}", p.League.Teams[teamId].Identity, x, y + (h - mark) / 2f, mark);
                    x += mark + 6f;
                }
                float tw = Kit.TextWidth(text, size, FontStyle.Bold);
                var label = Ui.Label(c, i == 0 ? "Title" : $"Title {i}", text, x, y, tw + 4f, h, size, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                x += tw;
            }
        }

        private void Side(Transform c, PlayerCareerSession p, string key, int teamId, string gets, List<NewsPlayer> players, float x, float y, float w, float h)
        {
            Transform s = Ui.Rect(c, $"Side {key}", x, y, w, h, _t.Panel2, 12).transform;
            if (teamId >= 0 && teamId < p.League.Teams.Count)
            {
                var team = p.League.Teams[teamId];
                Kit.Mark(s, "Badge", team.Identity, 16f, 12f, 36f);
                Ui.Label(s, "Team", team.Identity.KoreanName, 62f, 12f, w - 290f, 36f, 17, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Label(s, "Gets", gets, w - 230f, 12f, 214f, 36f, 14, _t.Sub, TextAnchor.MiddleRight, FontStyle.Bold);
            for (int i = 0; i < players.Count; i++)
            {
                NewsPlayer pl = players[i];
                float ry = 54f + i * PlayerRowH;
                Ui.Label(s, $"Ovr {i}", pl.Ovr.ToString(), 16f, ry, 44f, PlayerRowH, 28, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
                Ui.Label(s, $"Player {i}", $"<b>{NewsText.Name(pl)}</b>  <size=15><color=#{PlayerUi.Hex(_t.Sub)}>{NewsText.Info(pl)}</color></size>", 70f, ry,
                    w - 86f, PlayerRowH, 18, _t.Text, TextAnchor.MiddleLeft);
                _shell.AddPlayerLink(s, pl.Id, 70f, ry, w - 86f, PlayerRowH);
            }
        }

        // ── 오른쪽: 트레이드 마감 (정규 시즌에만 남은 날, 그 밖에는 안내) ──

        private void Deadline(RectTransform content, PlayerCareerSession p)
        {
            Transform c = Ui.Card(content, "Deadline", SideX, TopY, SideW, DeadlineH, _t, _t.Dark).transform;
            Season s = p.Season;
            int left = s.TradeDeadlineDay - s.Day;
            bool open = s.Phase <= SeasonPhase.RegularSeason && left >= 0;
            float iw = SideW - 48f;
            Ui.Label(c, "Head", "트레이드 마감", 24f, 20f, iw, 22f, 15, _t.SideText);
            if (open && left > 0)
            {
                string number = left.ToString();
                float nw = Kit.TextWidth(number, 64, FontStyle.Bold, Ui.Num) + 4f;
                Ui.Label(c, "LeftNumber", number, 24f, 46f, nw + 4f, 66f, 64, _t.Me, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
                Ui.Label(c, "Left", "일 남음", 24f + nw + 4f, 52f, iw - nw, 60f, 36, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            else Ui.Label(c, "Left", open ? "오늘 마감" : "마감됨", 24f, 46f, iw, 66f, 36, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Bar(c, "DeadlineBar", 24f, 120f, iw, 10f, open ? Mathf.Clamp01(s.Day / (float)Mathf.Max(1, s.TradeDeadlineDay)) : 1f, _t.DarkCell, _t.Me);
            Ui.Label(c, "Note", open ? $"{s.TradeDeadlineDay + 1}일차까지 트레이드가 열립니다. 마감 뒤에는 오프시즌 FA 시장에서 이적이 다시 열립니다."
                : "이번 시즌 트레이드는 끝났습니다. 오프시즌 FA 시장에서 이적이 다시 열립니다.", 24f, 140f, iw, 44f, 14, _t.SideText);
        }

        private void Tally(RectTransform content, PlayerCareerSession p)
        {
            const float y = TopY + DeadlineH + ColumnGap;
            Transform c = Ui.Card(content, "Tally", SideX, y, SideW, TallyH, _t).transform;
            float iw = SideW - 48f;
            Kit.Head(c, "Head", "이번 시즌 이적 정리", null, 24f, 18f, iw, _t, 18);
            IReadOnlyList<LeagueNewsItem> season = p.Season.News;
            IReadOnlyList<Basketball.Sim.Coaching.CoachChange> coaches = p.SeasonCoachChanges;
            (string k, int v)[] rows =
            {
                ("트레이드", season.Count(n => n.Kind == NewsKind.Trade)),
                ("FA 계약 (오프시즌 포함)", season.Count(n => n.Kind == NewsKind.Signing || n.Kind == NewsKind.ReSign) + p.Data.OffseasonNews.Count),
                (CoachTallyLabel, coaches.Count),
                ("우리 팀 관련", season.Concat(p.Data.OffseasonNews).Count(n => n.Involves(p.TeamId)) + coaches.Count(x => x.TeamId == p.TeamId)),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float ry = 52f + i * TallyRowH;
                Ui.Rect(c, $"Line {i}", 24f, ry, iw, 1f, _t.Line2);
                Ui.Label(c, $"Key {i}", rows[i].k, 24f, ry, iw - 100f, TallyRowH, 17, _t.Text, TextAnchor.MiddleLeft);
                Ui.Label(c, $"Unit {i}", "건", SideW - 24f - 18f, ry, 18f, TallyRowH, 15, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
                Ui.Label(c, $"Value {i}", rows[i].v.ToString(), SideW - 24f - 120f, ry, 100f, TallyRowH, 26, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            }
            Ui.Label(c, "Rule", $"큰 카드 = 종합 {LeagueNews.BigOvr} 이상이거나 팀 상위 {LeagueNews.BigRank}명이 움직인 소식입니다. 나머지는 아래 한 줄 소식입니다.", 24f, 52f + rows.Length * TallyRowH + 6f, iw, 44f,
                14, _t.Sub);
        }

        // ── 오른쪽 아래: 작은 소식 (넘겨 보기). 선수를 받는 구단만 마크, 내보내는 구단은 이름만 ──

        private const float SmallDayW = 72f, SmallMarkW = 30f, SmallLineH = 22f;

        private void Small(RectTransform content, PlayerCareerSession p, IReadOnlyList<Basketball.Sim.Coaching.CoachChange> coaches, List<LeagueNewsItem> small, float y)
        {
            float h = BottomY - y;
            Transform c = Ui.Card(content, "Small", SideX, y, SideW, h, _t).transform;
            float iw = SideW - 48f;
            Kit.Head(c, "Head", "작은 소식", null, 24f, 18f, iw, _t, 18);
            if (small.Count == 0 && coaches.Count == 0)
            {
                Ui.Label(c, "None", "아직 없습니다", 24f, 54f, iw, 24f, 15, _t.Sub);
                return;
            }
            float textW = iw - 14f - SmallDayW - SmallMarkW - 8f;   // 넘겨 보기 막대 자리까지 뺀 글 폭
            var coachHeights = new float[coaches.Count];
            var heights = new float[small.Count];
            float total = 0f;
            for (int i = 0; i < coaches.Count; i++)
            {
                (string head, string detail) = NewsText.Coach(p.League, coaches[i]);
                coachHeights[i] = 16f + (Lines(head, textW, FontStyle.Bold) + Lines(detail, textW, FontStyle.Normal)) * SmallLineH;
                total += coachHeights[i];
            }
            for (int i = 0; i < small.Count; i++)
            {
                heights[i] = 16f + Lines(NewsText.Short(p.League, small[i]), textW, FontStyle.Normal) * SmallLineH;
                total += heights[i];
            }
            const float listY = 52f;
            float viewH = h - listY - 18f;
            RectTransform list = Kit.Scroll(c, "SmallList", 24f, listY, iw, viewH, total, _t);
            float rowW = total > viewH ? iw - 14f : iw;
            float ry = 0f;
            for (int i = 0; i < coaches.Count; i++)
            {
                CoachRow(list, p, coaches[i], i, ry, rowW, coachHeights[i]);
                ry += coachHeights[i];
            }
            for (int i = 0; i < small.Count; i++)
            {
                SmallRow(list, p, small[i], i, ry, rowW, heights[i]);
                ry += heights[i];
            }
        }

        private static int Lines(string text, float w, FontStyle style) => Mathf.Max(1, Mathf.CeilToInt(Kit.TextWidth(text, 16, style) / w));

        // 감독 소식 한 줄 (두 줄 글): 날짜 자리 "오프시즌" · 팀 마크 · "새크라멘토, 감독 교체" / "새 감독 레지 보먼 · 런 앤 건".
        // 우리 팀 줄은 옅은 금색 바탕(모서리 8)에 첫 줄 굵게
        private void CoachRow(Transform list, PlayerCareerSession p, Basketball.Sim.Coaching.CoachChange change, int i, float y, float w, float h)
        {
            bool mine = change.TeamId == p.TeamId;
            if (mine) Ui.Rect(list, $"CoachMine {i}", 0f, y + 2f, w, h - 4f, FixedPalette.PickedRow, 8);
            else Ui.Rect(list, $"CoachLine {i}", 0f, y, w, 1f, _t.Line2);
            float pad = mine ? 8f : 0f;
            Ui.Label(list, $"CoachDay {i}", "오프시즌", pad, y + 8f, SmallDayW, 24f, 14, mine ? FixedPalette.Text : _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
            float x = SmallDayW + 8f;
            if (change.TeamId >= 0 && change.TeamId < p.League.Teams.Count) Kit.Mark(list, $"CoachMark {i}", p.League.Teams[change.TeamId].Identity, x, y + 8f, 24f);
            x += SmallMarkW;
            (string head, string detail) = NewsText.Coach(p.League, change);
            Color headColor = mine ? FixedPalette.Text : _t.Sub, detailColor = mine ? FixedPalette.SubText : _t.Sub;
            string text = $"{(mine ? $"<b>{head}</b>" : head)}\n<color=#{PlayerUi.Hex(detailColor)}>{detail}</color>";
            Ui.Label(list, $"CoachNews {i}", text, x, y + 8f, w - x - pad, h - 16f, 16, headColor, TextAnchor.UpperLeft).supportRichText = true;
        }

        private void SmallRow(Transform list, PlayerCareerSession p, LeagueNewsItem n, int i, float y, float w, float h)
        {
            Ui.Rect(list, $"SmallLine {i}", 0f, y, w, 1f, _t.Line2);
            bool offseason = n.Day < 0;
            Ui.Label(list, $"SmallDay {i}", offseason ? "오프시즌" : $"{n.Day + 1}일차", 0f, y + 8f, SmallDayW, 24f, offseason ? 14 : 20, _t.AccentText,
                TextAnchor.MiddleLeft, FontStyle.Bold, offseason ? null : Ui.Num);
            float x = SmallDayW + 8f;
            if (n.TeamId >= 0 && n.TeamId < p.League.Teams.Count) Kit.Mark(list, $"SmallMark {i}", p.League.Teams[n.TeamId].Identity, x, y + 8f, 24f);
            x += SmallMarkW;
            Ui.Label(list, $"SmallNews {i}", NewsText.Short(p.League, n), x, y + 8f, w - x, h - 16f, 16, _t.Sub, TextAnchor.UpperLeft);
        }
    }
}
