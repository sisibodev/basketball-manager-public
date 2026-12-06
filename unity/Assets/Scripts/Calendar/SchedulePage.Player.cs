using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Calendar
{
    // 육성 모드 일정 (확정 시안 D01-13): 왼쪽 4주 달력, 오른쪽 다음 5경기 · 남은 정규 시즌 · 고른 날의 리그 경기.
    // 감독 모드는 SchedulePage.cs의 예전 모양 그대로
    public sealed partial class SchedulePage
    {
        private const float PL = Shell.PlayerLeft, PR = Shell.PlayerRight;
        private const float PBodyY = 110f, PSideW = 500f, PGap = 18f;
        private const float PCalW = PR - PL - PSideW - PGap;
        private const float PNextRowH = 42f, PNextStep = 43f, PDayRowH = 38f;
        private const float PNextH = 14f + 26f + 10f + 32f + NextShown * PNextStep + 14f;
        private const float PSummaryH = 126f;

        private void RenderPlayer()
        {
            PlayerHeader();
            PlayerCalendar();
            float x = PR - PSideW;
            float y = PlayerNextGames(x, PBodyY, PSideW);
            y = PlayerSummary(x, y + 12f, PSideW);
            PlayerDayCard(x, y + 12f, PSideW, Shell.PlayerBottom - y - 12f);
        }

        private void PlayerHeader()
        {
            int played = Session.Record.Games, total = Season.Options.GamesPerTeam;
            bool regular = Season.Phase == SeasonPhase.RegularSeason || Season.Phase == SeasonPhase.Preseason;
            string sub = regular
                ? $"{Labels.Phase(Season.Phase)} · {total}경기 중 {played}경기 · 오늘 {Season.Day + 1}일차"
                : $"{Labels.Phase(Season.Phase)} · 정규 시즌 {played}경기 끝 · 플레이오프 경기와 다음 라운드 예정일도 달력에 나옵니다";
            Ui.Label(_content, "Sub", sub, PL, Shell.PlayerTop, 1100f, 22f, 15, _t.Sub);
            Ui.Label(_content, "Title", "일정", PL, Shell.PlayerTop + 22f, 600f, 48f, 40, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

            int first = Block * DaysPerBlock;
            string block = $"{first / Cols + 1}~{(first + DaysPerBlock) / Cols}주차 · {first + 1}~{first + DaysPerBlock}일차";
            const float btnW = 120f, btnH = 44f, by = 48f;
            float right = regular ? PR : PR - 220f;
            float labelW = Kit.TextWidth(block, 17, FontStyle.Bold) + 40f;
            bool canNext = Block < BlockCount - 1, canPrev = Block > 0;
            Kit.Secondary(_content, "NextBlock", "다음 ▶", right - btnW, by, btnW, btnH, _t, canNext ? () => StepBlock(1) : (UnityAction)null, 16, canNext);
            Ui.Label(_content, "BlockLabel", block, right - btnW - labelW, by, labelW, btnH, 17, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Kit.Secondary(_content, "PrevBlock", "◀ 이전", right - btnW * 2f - labelW, by, btnW, btnH, _t, canPrev ? () => StepBlock(-1) : (UnityAction)null, 16, canPrev);
            if (!regular) Kit.Secondary(_content, "BracketLink", "플레이오프 대진 →", PR - 200f, by, 200f, btnH, _t, OpenBracket, 16);
        }

        // ── 달력 ──

        private void PlayerCalendar()
        {
            float h = Shell.PlayerBottom - PBodyY;
            Transform c = Ui.Card(_content, "Calendar", PL, PBodyY, PCalW, h, _t).transform;
            Kit.Head(c, "Head", "달력", "vs = 홈, @ = 원정 · 연전 = 전날에도 경기 · 칸을 누르면 그날 리그 경기", 18f, 14f, PCalW - 36f, _t, 18);
            const float weekY = 50f, gridY = 78f, cellGap = 6f;
            float cellW = (PCalW - 36f - (Cols - 1) * cellGap) / Cols;
            float cellH = (h - gridY - 18f - 3 * cellGap) / 4f;
            for (int i = 0; i < Cols; i++)
            {
                Ui.Label(c, $"WeekDay {i}", WeekDays[i], 18f + i * (cellW + cellGap), weekY, cellW, 22f, 14, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            Dictionary<int, (int index, ScheduledGame game)> ours = OurGames().ToDictionary(g => g.game.Day);
            Dictionary<int, PlayoffDay> playoffs = PlayoffDays();
            int first = Block * DaysPerBlock;
            for (int i = 0; i < DaysPerBlock && first + i <= LastDay; i++)
            {
                int day = first + i;
                float x = 18f + i % Cols * (cellW + cellGap), y = gridY + i / Cols * (cellH + cellGap);
                if (playoffs.TryGetValue(day, out PlayoffDay po))
                {
                    PlayerPlayoffCell(c, po, x, y, cellW, cellH);
                    continue;
                }
                (int, ScheduledGame)? game = ours.TryGetValue(day, out var g) ? g : ((int, ScheduledGame)?)null;
                PlayerGameCell(c, day, x, y, cellW, cellH, game, game.HasValue && ours.ContainsKey(day - 1));
            }
        }

        // 날 칸 바탕: 경기 있는 날은 칸 색, 없는 날은 작은 칸 색. 고른 날은 강조 테두리 3
        private Transform PlayerCellBase(Transform c, int day, float x, float y, float w, float h, bool hasGame, bool tentative)
        {
            bool selected = day == SelectedDay, today = day == Season.Day;
            int d = day;
            Button button = Ui.Button(c, $"Day {day}", "", x, y, w, h, hasGame && !tentative ? _t.Panel : _t.Panel2, _t.Text, 12, () => SelectDay(d));
            Ui.Border(button.targetGraphic, selected ? _t.Accent : _t.Line2, selected ? 3f : tentative ? 2f : 1f);
            Transform cell = button.transform;
            Ui.Label(cell, "Num", today ? $"{day + 1} · 오늘" : $"{day + 1}", 10f, 6f, w - 20f, 22f, 14, today ? _t.AccentText : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            return cell;
        }

        private void PlayerGameCell(Transform c, int day, float x, float y, float w, float h, (int index, ScheduledGame game)? g, bool backToBack)
        {
            Transform cell = PlayerCellBase(c, day, x, y, w, h, g.HasValue, false);
            if (day == Season.TradeDeadlineDay) Note(cell, "Deadline", "트레이드 마감", w, h, _t.Warn);
            else if (Season.IsWinterBreak(day)) Note(cell, "Camp", "겨울 훈련", w, h, _t.AccentText);
            else if (day == RegularLastDay && Season.Schedule.Count > 0) Note(cell, "SeasonEnd", "정규 시즌 끝", w, h, _t.AccentText);
            if (!g.HasValue) return;

            bool home = g.Value.game.HomeId == Session.TeamId;
            bool played = Played(g.Value.index);
            (int us, int them) score = played ? Score(g.Value.index, g.Value.game) : (0, 0);
            Team opp = Session.League.Teams[home ? g.Value.game.AwayId : g.Value.game.HomeId];
            PlayerMatch(cell, opp, home, w, _t.Text);
            string result = played ? $"{(score.us > score.them ? "승" : "패")} {score.us}-{score.them}" : home ? "홈 예정" : "원정 예정";
            Color color = !played ? _t.Sub : score.us > score.them ? _t.GoodText : _t.BadText;
            Ui.Label(cell, "Result", result, 10f, 64f, w - 20f, 22f, played ? 15 : 13, color, TextAnchor.MiddleLeft, played ? FontStyle.Bold : FontStyle.Normal);
            if (backToBack) Ui.Label(cell, "BackToBack", "연전", w - 60f, h - 26f, 50f, 20f, 12, _t.Warn, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private static void Note(Transform cell, string name, string text, float w, float h, Color color) =>
            Ui.Label(cell, name, text, 10f, h - 26f, w - 20f, 20f, 12, color, TextAnchor.MiddleLeft, FontStyle.Bold);

        // 상대: 마크 + "vs IND" / "@ BKN"
        private static void PlayerMatch(Transform cell, Team opp, bool home, float w, Color color)
        {
            const float mark = 24f;
            Kit.Mark(cell, "OppMark", opp.Identity, 10f, 34f, mark);
            Ui.Label(cell, "Opp", $"{(home ? "vs" : "@")} {opp.Identity.Abbr}", 10f + mark + 6f, 30f, w - mark - 26f, 32f, 20, color, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private void PlayerPlayoffCell(Transform c, PlayoffDay po, float x, float y, float w, float h)
        {
            bool won = po.Played && po.Us > po.Them, tentative = po.Maybe || po.Plan;
            Transform cell = PlayerCellBase(c, po.Day, x, y, w, h, true, tentative);
            string tagText = po.Round == 0 ? "플레이인" : $"PO {po.Round}R";
            float tw = Kit.TextWidth(tagText, 11, FontStyle.Bold) + 16f;
            Kit.Tag(cell, "Tag", tagText, w - 10f - tw, 7f, _t.Accent, _t.OnAccent, 11, 20f);

            if (po.Plan)
            {
                Ui.Label(cell, "Opp", RoundNameOf(po.Round), 10f, 30f, w - 20f, 32f, 16, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(cell, "Result", "상대 미정 · 예정", 10f, 64f, w - 20f, 22f, 13, _t.Sub, TextAnchor.MiddleLeft);
                return;
            }
            PlayerMatch(cell, Session.League.Teams[po.OppId], po.Home, w, po.Maybe ? _t.Sub : _t.Text);
            string gameName = po.Round == 0 ? Labels.PlayInName((PlayInKind)po.Game) : $"{po.Game}차전";
            string result = po.Played ? $"{(won ? "승" : "패")} {po.Us}-{po.Them}" : po.Maybe ? $"{gameName} · 필요하면" : $"{gameName} 예정";
            Color color = !po.Played ? _t.Sub : won ? _t.GoodText : _t.BadText;
            Ui.Label(cell, "Result", result, 10f, 64f, w - 20f, 22f, po.Played ? 15 : 13, color, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (po.Played) Ui.Label(cell, "Game", gameName, 10f, h - 26f, w - 20f, 20f, 12, _t.Sub, TextAnchor.MiddleLeft);
        }

        // ── 오른쪽: 다음 5경기 (가장 가까운 경기는 보조 강조 줄) ──

        private float PlayerNextGames(float x, float y, float w)
        {
            Image card = Ui.Card(_content, "NextGames", x, y, w, PNextH, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            Kit.Head(c, "Head", $"다음 {NextShown}경기", null, 18f, 14f, w - 36f, _t, 18);
            float tableW = w - 36f;
            (string head, float x, float w)[] cols = { ("날", 10f, 64f), ("상대", 82f, tableW - 82f - 98f), ("전적", tableW - 90f, 80f) };
            foreach (var col in cols) Ui.Label(c, $"Col {col.head}", col.head, 18f + col.x, 50f, col.w, 30f, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(c, "HeadLine", 18f, 80f, tableW, 2f, _t.Line2);

            List<(int index, ScheduledGame game)> left = OurGames().Where(g => !Played(g.index)).Take(NextShown).ToList();
            if (left.Count == 0) Ui.Label(c, "NoNext", "남은 정규 시즌 경기가 없습니다.", 28f, 92f, tableW - 20f, 30f, 15, _t.Sub);
            for (int i = 0; i < left.Count; i++)
            {
                ScheduledGame g = left[i].game;
                bool home = g.HomeId == Session.TeamId;
                Team opp = Session.League.Teams[home ? g.AwayId : g.HomeId];
                float ry = 84f + i * PNextStep;
                FontStyle style = i == 0 ? FontStyle.Bold : FontStyle.Normal;
                Kit.Row(c, i == 0 ? "NextRow Me" : $"NextRow {i}", 18f, ry, tableW, PNextRowH, i, i == 0, _t);
                Ui.Label(c, $"Next {i}", $"{g.Day + 1}일차", 18f + cols[0].x, ry, cols[0].w, PNextRowH, 16, _t.Text, TextAnchor.MiddleLeft, style);
                Kit.TeamName(c, $"NextOpp {i}", opp.Identity, $"{(home ? "vs" : "@")} {opp.Identity.KoreanName}", 18f + cols[1].x, ry, PNextRowH, 16, _t.Text,
                    style, 24f, cols[1].w - 32f);
                Ui.Label(c, $"NextRecord {i}", Labels.Record(Season.Standings.Of(opp.Id)), 18f + cols[2].x, ry, cols[2].w, PNextRowH, 16, _t.Text, TextAnchor.MiddleLeft, style);
            }
            return y + PNextH;
        }

        // ── 남은 정규 시즌: 숫자 칸 4개 ──

        private float PlayerSummary(float x, float y, float w)
        {
            Transform c = Ui.Card(_content, "Summary", x, y, w, PSummaryH, _t).transform;
            Kit.Head(c, "Title", "남은 정규 시즌", null, 18f, 14f, w - 36f, _t, 18);
            List<(int index, ScheduledGame game)> left = OurGames().Where(g => !Played(g.index)).ToList();
            if (left.Count == 0)
            {
                Ui.Label(c, "Done", "정규 시즌 경기를 모두 치렀습니다.", 18f, 56f, w - 36f, 30f, 16, _t.Sub);
                return y + PSummaryH;
            }
            int homeLeft = left.Count(g => g.game.HomeId == Session.TeamId);
            var days = new HashSet<int>(left.Select(g => g.game.Day));
            int backToBacks = left.Count(g => days.Contains(g.game.Day - 1));
            double oppPct = left.Average(g => Pct(g.game.HomeId == Session.TeamId ? g.game.AwayId : g.game.HomeId));
            (string k, string v)[] tiles =
            {
                ("남은 경기", left.Count.ToString()), ("홈 · 원정", $"{homeLeft} · {left.Count - homeLeft}"), ("연전", $"{backToBacks}번"), ("상대 평균 승률", $"{oppPct:.000}"),
            };
            const float gap = 8f;
            float tw = (w - 36f - gap * 3f) / 4f;
            for (int i = 0; i < tiles.Length; i++) Kit.Tile(c, $"Left {tiles[i].k}", tiles[i].k, tiles[i].v, 18f + i * (tw + gap), 50f, tw, 62f, _t);
            return y + PSummaryH;
        }

        // ── 고른 날의 리그 경기 (넘겨 보기) ──

        private void PlayerDayCard(float x, float y, float w, float h)
        {
            int day = SelectedDay;
            Transform c = Ui.Card(_content, "Day", x, y, w, h, _t).transform;
            List<int> games = Enumerable.Range(0, Season.Schedule.Count).Where(i => Season.Schedule[i].Day == day).ToList();
            List<PlayoffGame> playoff = Season.PlayoffGames.Where(g => g.Day == day).ToList();
            bool isPlayoff = games.Count == 0 && playoff.Count > 0;
            string count = isPlayoff ? $"플레이오프 경기 {playoff.Count}개 · 원정 @ 홈" : games.Count == 0 ? "이날은 경기가 없습니다" : $"리그 경기 {games.Count}개 · 원정 @ 홈";
            Ui.Label(c, "Title", $"{day + 1}일차 리그 경기", 18f, 14f, w - 36f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Count", count, 18f, 40f, w - 36f, 22f, 14, _t.Sub, TextAnchor.MiddleLeft);

            var rows = new List<(string name, string line, string right, bool ours)>();
            if (isPlayoff) rows.AddRange(playoff.Select((g, i) => ($"Playoff {i}", PlayoffLine(g), "", g.HomeId == Session.TeamId || g.AwayId == Session.TeamId)));
            else rows.AddRange(games.Select(index => ($"Game {index}", GameLine(index), Played(index) ? "" : "예정", IsOurs(Season.Schedule[index]))));
            const float listY = 70f;
            float viewH = h - listY - 14f;
            RectTransform list = Kit.Scroll(c, "DayList", 18f, listY, w - 36f, viewH, rows.Count * PDayRowH, _t);
            float rowW = rows.Count * PDayRowH > viewH ? w - 50f : w - 36f;
            for (int i = 0; i < rows.Count; i++) DayRow(list, rows[i], i * PDayRowH, rowW);
        }

        private void DayRow(Transform list, (string name, string line, string right, bool ours) row, float ry, float rowW)
        {
            if (row.ours) Kit.Row(list, "Ours", 0f, ry + 2f, rowW, PDayRowH - 4f, 0, true, _t);
            else Ui.Rect(list, $"{row.name} Line", 0f, ry, rowW, 1f, _t.Line);
            Ui.Label(list, row.name, row.line, 10f, ry, rowW - 90f, PDayRowH, 15, row.ours ? _t.Text : _t.Sub, TextAnchor.MiddleLeft,
                row.ours ? FontStyle.Bold : FontStyle.Normal);
            if (row.right.Length > 0) Ui.Label(list, row.name.Replace("Game", "Upcoming"), row.right, rowW - 80f, ry, 70f, PDayRowH, 15, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private bool IsOurs(ScheduledGame g) => g.HomeId == Session.TeamId || g.AwayId == Session.TeamId;

        private string GameLine(int index)
        {
            ScheduledGame g = Season.Schedule[index];
            string away = Session.League.Teams[g.AwayId].Identity.Abbr, home = Session.League.Teams[g.HomeId].Identity.Abbr;
            if (!Played(index)) return $"{away}  @  {home}";
            GameScore s = Season.RegularSeasonScores[index];
            return $"{away} {s.Away}  @  {home} {s.Home}";
        }

        private string PlayoffLine(PlayoffGame g) =>
            $"{Session.League.Teams[g.AwayId].Identity.Abbr} {g.AwayScore}  @  {Session.League.Teams[g.HomeId].Identity.Abbr} {g.HomeScore}  <size=13>" +
            $"{(g.Round == 0 ? $"플레이인 {Labels.PlayInName((PlayInKind)g.GameNumber)}" : $"{g.Round}R {g.GameNumber}차전")}</size>";
    }
}
