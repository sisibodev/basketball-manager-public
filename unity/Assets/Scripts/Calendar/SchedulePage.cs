using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;

// 네임스페이스를 Schedule로 하면 Season.Schedule과 헷갈린다
namespace Basketball.Unity.Calendar
{
    // 일정: 4주 달력(우리 경기·결과·연전·트레이드 마감), 고른 날의 리그 전체 경기, 남은 일정 요약
    public sealed partial class SchedulePage : IPage
    {
        public const int DaysPerBlock = 28;
        private const int Cols = 7;
        private const float TopY = 140f;
        private const float BodyH = 860f;
        private const float CalW = 1080f;
        private const float Gap = 20f;
        private const float DayCardH = 520f;
        private const int NextShown = 5;
        private static readonly string[] WeekDays = { "월", "화", "수", "목", "금", "토", "일" };

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private int? _block;        // null = 오늘이 든 구간
        private int? _selectedDay;  // null = 구간 기본 날

        private CareerSession Session => _shell.Session;
        private Season Season => Session.Season;
        private int RegularLastDay => Season.Schedule.Count == 0 ? 0 : Season.Schedule[Season.Schedule.Count - 1].Day;
        private int LastDay => Math.Max(RegularLastDay, PlayoffDays().Keys.DefaultIfEmpty(0).Max());
        private int BlockCount => LastDay / DaysPerBlock + 1;
        private int Today => Math.Min(Season.Day, LastDay);

        public int Block => Math.Min(_block ?? Today / DaysPerBlock, BlockCount - 1);
        public int SelectedDay => _selectedDay ?? DefaultDay();

        public void StepBlock(int delta)
        {
            _block = Math.Max(0, Math.Min(BlockCount - 1, Block + delta));
            _selectedDay = null;
            _shell.Rebuild();
        }

        public void SelectDay(int day)
        {
            _selectedDay = day;
            _block = day / DaysPerBlock;
            _shell.Rebuild();
        }

        // 지금 구간에 오늘이 있으면 오늘, 없으면 구간의 첫 우리 경기 날(없으면 구간 첫날)
        private int DefaultDay()
        {
            int first = Block * DaysPerBlock;
            if (Today >= first && Today < first + DaysPerBlock) return Today;
            foreach (var g in OurGames())
            {
                if (g.game.Day >= first) return g.game.Day < first + DaysPerBlock ? g.game.Day : first;
            }
            return first;
        }

        // 우리 경기: (일정 번호, 경기)
        private IEnumerable<(int index, ScheduledGame game)> OurGames()
        {
            IReadOnlyList<ScheduledGame> all = Season.Schedule;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].HomeId == Session.TeamId || all[i].AwayId == Session.TeamId) yield return (i, all[i]);
            }
        }

        private bool Played(int index) => index < Season.RegularSeasonScores.Count;

        // 우리 점수, 상대 점수
        private (int us, int them) Score(int index, ScheduledGame g)
        {
            GameScore s = Season.RegularSeasonScores[index];
            return g.HomeId == Session.TeamId ? (s.Home, s.Away) : (s.Away, s.Home);
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            if (shell.IsPlayerMode)
            {
                RenderPlayer();   // 육성 모드 새 모양 (SchedulePage.Player.cs)
                return;
            }
            Header();
            CalendarCard();
            float x = Shell.Left + CalW + Gap;
            DayCard(x, Shell.Right - x);
            SummaryCard(x, Shell.Right - x);
        }

        private void Header()
        {
            int played = Session.Record.Games, total = Season.Options.GamesPerTeam;
            bool regular = Season.Phase == SeasonPhase.RegularSeason || Season.Phase == SeasonPhase.Preseason;
            string sub = regular
                ? $"{Labels.Phase(Season.Phase)} · {total}경기 중 {played}경기 · 오늘 {Season.Day + 1}일차"
                : $"{Labels.Phase(Season.Phase)} · 정규 시즌 {played}경기 끝 · 플레이오프 경기와 다음 라운드 예정일도 달력에 나온다";
            Ui.Label(_content, "Sub", sub, Shell.Left, 32f, 1100f, 22f, 15, _t.Muted);
            Ui.Label(_content, "Title", "일정", Shell.Left, 58f, 600f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));

            int first = Block * DaysPerBlock;
            float right = Shell.Left + CalW;
            Ui.Button(_content, "PrevBlock", "◀ 이전", right - 440f, 64f, 110f, 44f, _t.Panel, _t.Text, 10,
                Block > 0 ? () => StepBlock(-1) : (UnityAction)null, _t.Line2, 15);
            Ui.Label(_content, "BlockLabel", $"{first / Cols + 1}~{(first + DaysPerBlock) / Cols}주차 · {first + 1}~{first + DaysPerBlock}일차",
                right - 324f, 64f, 208f, 44f, 15, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Button(_content, "NextBlock", "다음 ▶", right - 110f, 64f, 110f, 44f, _t.Panel, _t.Text, 10,
                Block < BlockCount - 1 ? () => StepBlock(1) : (UnityAction)null, _t.Line2, 15);
            if (!regular)
            {
                Ui.Button(_content, "BracketLink", "플레이오프 대진 →", Shell.Right - 200f, 64f, 200f, 44f, _t.Panel, _t.AccentText, 10, OpenBracket, _t.Line2, 15);
            }
        }

        private void OpenBracket()
        {
            _shell.Navigate(Page.Standings);
            ((Rankings.StandingsPage)_shell.PageOf(Page.Standings)).SelectTab(Rankings.StandingsPage.BracketTab(Season));
        }

        // ── 달력 ──

        private void CalendarCard()
        {
            Transform c = Ui.Card(_content, "Calendar", Shell.Left, TopY, CalW, BodyH, _t).transform;
            const float gridY = 50f, cellGap = 6f;
            float cellW = (CalW - 36f - (Cols - 1) * cellGap) / Cols;
            float cellH = (BodyH - gridY - 60f - 3 * cellGap) / 4f;
            for (int i = 0; i < Cols; i++)
            {
                Ui.Label(c, $"WeekDay {i}", WeekDays[i], 18f + i * (cellW + cellGap), 18f, cellW, 24f, 14, _t.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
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
                    PlayoffCell(c, po, x, y, cellW, cellH);
                    continue;
                }
                (int, ScheduledGame)? game = ours.TryGetValue(day, out var g) ? g : ((int, ScheduledGame)?)null;
                Cell(c, day, x, y, cellW, cellH, game, game.HasValue && ours.ContainsKey(day - 1));
            }
            Legend(c, BodyH - 44f);
        }

        private void Cell(Transform c, int day, float x, float y, float w, float h, (int index, ScheduledGame game)? g, bool backToBack)
        {
            bool selected = day == SelectedDay, today = day == Season.Day;
            bool played = g.HasValue && Played(g.Value.index);
            (int us, int them) score = played ? Score(g.Value.index, g.Value.game) : (0, 0);
            Color fill = !g.HasValue ? _t.Panel : !played ? _t.Panel2 : score.us > score.them ? _t.GoodBg : _t.BadBg;
            Color border = selected ? _t.Accent : today ? _t.Text : _t.Line;
            int d = day;
            UnityEngine.UI.Button button = Ui.Button(c, $"Day {day}", "", x, y, w, h, fill, _t.Text, 10, () => SelectDay(d));
            Ui.Border(button.targetGraphic, border, selected ? 3f : 1f);
            Transform cell = button.transform;

            Ui.Label(cell, "Num", $"{day + 1}", 10f, 8f, 60f, 20f, 14, today ? _t.AccentText : _t.Muted, TextAnchor.UpperLeft, today ? FontStyle.Bold : FontStyle.Normal);
            if (today) Ui.Label(cell, "Today", "오늘", w - 60f, 8f, 50f, 20f, 12, _t.AccentText, TextAnchor.UpperRight, FontStyle.Bold);
            if (day == Season.TradeDeadlineDay) Ui.Label(cell, "Deadline", "트레이드 마감", 10f, h - 26f, w - 20f, 18f, 12, _t.Warn, TextAnchor.UpperLeft, FontStyle.Bold);
            else if (Season.IsWinterBreak(day)) Ui.Label(cell, "Camp", "겨울 훈련", 10f, h - 26f, w - 20f, 18f, 12, _t.AccentText, TextAnchor.UpperLeft, FontStyle.Bold);
            else if (day == RegularLastDay && Season.Schedule.Count > 0) Ui.Label(cell, "SeasonEnd", "정규 시즌 끝", 10f, h - 26f, w - 20f, 18f, 12, _t.AccentText, TextAnchor.UpperLeft, FontStyle.Bold);
            if (!g.HasValue) return;

            bool home = g.Value.game.HomeId == Session.TeamId;
            Team opp = Session.League.Teams[home ? g.Value.game.AwayId : g.Value.game.HomeId];
            Ui.Label(cell, "Opp", $"{(home ? "vs" : "@")} {opp.Identity.Abbr}", 0f, 36f, w, 34f, 24, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            string result = played ? $"{(score.us > score.them ? "승" : "패")} {score.us}-{score.them}" : home ? "홈 예정" : "원정 예정";
            Color color = !played ? _t.Sub : score.us > score.them ? _t.GoodText : _t.BadText;
            Ui.Label(cell, "Result", result, 0f, 74f, w, 24f, 16, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (backToBack) Ui.Label(cell, "BackToBack", "연전", w - 60f, h - 26f, 50f, 18f, 12, _t.Warn, TextAnchor.UpperRight, FontStyle.Bold);
        }

        // ── 플레이오프 날 (치른 경기 · 남은 차전 · 필요하면 열리는 차전 · 다음 라운드 예정) ──

        private readonly struct PlayoffDay
        {
            public PlayoffDay(int day, int round, int game, int oppId, bool home, int us, int them, bool played, bool maybe, bool plan)
            {
                Day = day;
                Round = round;
                Game = game;
                OppId = oppId;
                Home = home;
                Us = us;
                Them = them;
                Played = played;
                Maybe = maybe;
                Plan = plan;
            }

            public int Day { get; }
            public int Round { get; }     // 1부터
            public int Game { get; }      // 몇 차전 (예정 라운드는 1)
            public int OppId { get; }     // 예정 라운드는 -1
            public bool Home { get; }
            public int Us { get; }
            public int Them { get; }
            public bool Played { get; }
            public bool Maybe { get; }    // 시리즈가 일찍 끝나면 열리지 않는 차전
            public bool Plan { get; }     // 다음 라운드 첫 경기 예정 (상대 미정)
        }

        private Dictionary<int, PlayoffDay> PlayoffDays()
        {
            var days = new Dictionary<int, PlayoffDay>();
            int team = Session.TeamId;
            foreach (PlayoffGame g in Season.PlayoffGames)
            {
                if (g.HomeId != team && g.AwayId != team) continue;
                bool home = g.HomeId == team;
                days[g.Day] = new PlayoffDay(g.Day, g.Round, g.GameNumber, home ? g.AwayId : g.HomeId, home, home ? g.HomeScore : g.AwayScore,
                    home ? g.AwayScore : g.HomeScore, true, false, false);
            }
            PlayoffBracket bracket = Season.Playoffs;
            if (bracket == null)
            {
                // 플레이인: 다음 경기만 예정으로 (Round 0, Game = 플레이인 종류)
                PlayInGame pi = Season.PlayIn?.Pending.FirstOrDefault(g => g.Involves(team));
                if (pi != null)
                {
                    int piDay = Math.Max(Season.NextPlayoffDay, Season.Day);
                    days[piDay] = new PlayoffDay(piDay, 0, (int)pi.Kind, pi.HomeId == team ? pi.AwayId : pi.HomeId, pi.HomeId == team, 0, 0, false, false, false);
                }
                return days;
            }
            if (bracket.IsComplete) return days;
            PlayoffSeries mine = bracket.CurrentRound.FirstOrDefault(s => s.HighId == team || s.LowId == team);
            if (mine == null || (mine.IsOver && mine.WinnerId != team)) return days;   // 못 올랐거나 탈락
            int next = Math.Max(Season.NextPlayoffDay, Season.Day);
            if (!mine.IsOver)
            {
                int sure = PlayoffSeries.WinsNeeded - Math.Max(mine.HighWins, mine.LowWins);
                for (int k = 0; mine.GamesPlayed + 1 + k <= PlayoffSeries.MaxGames; k++)
                {
                    int number = mine.GamesPlayed + 1 + k, day = next + k * SeasonOptions.PlayoffDaysBetweenGames;
                    bool home = mine.HomeIdOfGame(number) == team;
                    days[day] = new PlayoffDay(day, mine.Round, number, mine.HighId == team ? mine.LowId : mine.HighId, home, 0, 0, false, k >= sure, false);
                }
            }
            if (bracket.CurrentRound.Count > 1)
            {
                int left = bracket.CurrentRound.Where(s => !s.IsOver).Select(s => PlayoffSeries.MaxGames - s.GamesPlayed).DefaultIfEmpty(0).Max();
                int start = next + left * SeasonOptions.PlayoffDaysBetweenGames;
                days[start] = new PlayoffDay(start, mine.Round + 1, 1, -1, false, 0, 0, false, false, true);
            }
            return days;
        }

        // round(1부터) 라운드 이름
        private string RoundNameOf(int round)
        {
            PlayoffBracket b = Season.Playoffs;
            int count = b == null ? 1 : Math.Max(1, b.Rounds[0].Count >> (round - 1));
            return Labels.RoundName(new PlayoffSeries[count], round - 1);
        }

        private void PlayoffCell(Transform c, PlayoffDay po, float x, float y, float w, float h)
        {
            int day = po.Day;
            bool selected = day == SelectedDay, today = day == Season.Day;
            bool won = po.Played && po.Us > po.Them, tentative = po.Maybe || po.Plan;
            Color fill = po.Played ? (won ? _t.GoodBg : _t.BadBg) : tentative ? _t.Panel : _t.Panel2;
            UnityEngine.UI.Button button = Ui.Button(c, $"Day {day}", "", x, y, w, h, fill, _t.Text, 10, () => SelectDay(day));
            Ui.Border(button.targetGraphic, selected ? _t.Accent : today ? _t.Text : tentative ? _t.Line2 : _t.Line, selected ? 3f : tentative ? 2f : 1f);
            Transform cell = button.transform;
            Ui.Label(cell, "Num", $"{day + 1}", 10f, 8f, 60f, 20f, 14, today ? _t.AccentText : _t.Muted, TextAnchor.UpperLeft, today ? FontStyle.Bold : FontStyle.Normal);
            UnityEngine.UI.Image tag = Ui.Rect(cell, "Tag", w - 58f, 8f, 48f, 20f, _t.Accent, 6);
            Ui.Label(tag.transform, "Text", po.Round == 0 ? "플레이인" : $"PO {po.Round}R", 0f, 0f, 48f, 20f, 11, _t.OnAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            if (po.Plan)
            {
                Ui.Label(cell, "Opp", RoundNameOf(po.Round), 0f, 36f, w, 30f, 16, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.Label(cell, "Result", "상대 미정 · 예정", 0f, 70f, w, 22f, 13, _t.Muted, TextAnchor.MiddleCenter);
                return;
            }
            Team opp = Session.League.Teams[po.OppId];
            Ui.Label(cell, "Opp", $"{(po.Home ? "vs" : "@")} {opp.Identity.Abbr}", 0f, 36f, w, 34f, 24, po.Maybe ? _t.Sub : _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            string gameName = po.Round == 0 ? Labels.PlayInName((PlayInKind)po.Game) : $"{po.Game}차전";
            string result = po.Played ? $"{(won ? "승" : "패")} {po.Us}-{po.Them}" : po.Maybe ? $"{gameName} · 필요하면" : $"{gameName} 예정";
            Color color = !po.Played ? _t.Sub : won ? _t.GoodText : _t.BadText;
            Ui.Label(cell, "Result", result, 0f, 74f, w, 24f, po.Played ? 16 : 14, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (po.Played) Ui.Label(cell, "Game", gameName, 10f, h - 26f, w - 20f, 18f, 12, _t.Muted, TextAnchor.UpperLeft);
        }

        private void Legend(Transform c, float y)
        {
            float x = 18f;
            (string label, Color fill)[] items = { ("승", _t.GoodBg), ("패", _t.BadBg), ("예정", _t.Panel2), ("경기 없음", _t.Panel) };
            foreach (var (label, fill) in items)
            {
                UnityEngine.UI.Image swatch = Ui.Rect(c, $"Legend {label}", x, y + 4f, 18f, 18f, fill, 4);
                Ui.Border(swatch, _t.Line2);
                Ui.Label(c, $"LegendLabel {label}", label, x + 26f, y, 90f, 26f, 13, _t.Sub, TextAnchor.MiddleLeft);
                x += 110f;
            }
            Ui.Label(c, "LegendNote", "vs = 홈, @ = 원정 · 연전 = 전날에도 경기 · 칸을 누르면 그날 리그 경기", x, y, CalW - x - 18f, 26f, 13, _t.Muted,
                TextAnchor.MiddleLeft);
        }

        // ── 고른 날의 리그 경기 ──

        private void DayCard(float x, float w)
        {
            int day = SelectedDay;
            Transform c = Ui.Card(_content, "Day", x, TopY, w, DayCardH, _t).transform;
            List<int> games = Enumerable.Range(0, Season.Schedule.Count).Where(i => Season.Schedule[i].Day == day).ToList();
            Ui.Label(c, "Title", $"{day + 1}일차", 24f, 20f, w - 48f, 34f, 26, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            List<PlayoffGame> playoff = Season.PlayoffGames.Where(g => g.Day == day).ToList();
            if (games.Count == 0 && playoff.Count > 0)
            {
                Ui.Label(c, "Count", $"플레이오프 경기 {playoff.Count}개 · 원정 @ 홈", 24f, 60f, w - 48f, 22f, 14, _t.Muted);
                for (int i = 0; i < playoff.Count; i++)
                {
                    PlayoffGame g = playoff[i];
                    bool ours = g.HomeId == Session.TeamId || g.AwayId == Session.TeamId;
                    float py = 92f + i * 28f;
                    if (ours) Ui.Rect(c, "Ours", 14f, py - 2f, w - 28f, 28f, _t.RowHi, 6);
                    string line = $"{Session.League.Teams[g.AwayId].Identity.Abbr} {g.AwayScore}  @  {Session.League.Teams[g.HomeId].Identity.Abbr} {g.HomeScore}  <size=13>{(g.Round == 0 ? $"플레이인 {Labels.PlayInName((PlayInKind)g.GameNumber)}" : $"{g.Round}R {g.GameNumber}차전")}</size>";
                    Ui.Label(c, $"Playoff {i}", line, 24f, py, w - 48f, 24f, 15, ours ? _t.Text : _t.Sub, TextAnchor.MiddleLeft, ours ? FontStyle.Bold : FontStyle.Normal);
                }
                return;
            }
            Ui.Label(c, "Count", games.Count == 0 ? "이날은 경기가 없다" : $"리그 경기 {games.Count}개 · 원정 @ 홈", 24f, 60f, w - 48f, 22f, 14, _t.Muted);

            const float rowH = 28f;
            for (int i = 0; i < games.Count; i++)
            {
                int index = games[i];
                ScheduledGame g = Season.Schedule[index];
                float y = 92f + i * rowH;
                bool ours = g.HomeId == Session.TeamId || g.AwayId == Session.TeamId;
                if (ours) Ui.Rect(c, "Ours", 14f, y - 2f, w - 28f, rowH, _t.RowHi, 6);
                string away = Session.League.Teams[g.AwayId].Identity.Abbr, home = Session.League.Teams[g.HomeId].Identity.Abbr;
                string line = $"{away}  @  {home}";
                if (Played(index))
                {
                    GameScore s = Season.RegularSeasonScores[index];
                    line = $"{away} {s.Away}  @  {home} {s.Home}";
                }
                Ui.Label(c, $"Game {index}", line, 24f, y, w - 48f, rowH - 4f, 15, ours ? _t.Text : _t.Sub, TextAnchor.MiddleLeft,
                    ours ? FontStyle.Bold : FontStyle.Normal);
                if (!Played(index)) Ui.Label(c, $"Upcoming {index}", "예정", w - 84f, y, 60f, rowH - 4f, 13, _t.Muted, TextAnchor.MiddleRight);
            }
        }

        // ── 남은 일정 ──

        private void SummaryCard(float x, float w)
        {
            Transform c = Ui.Card(_content, "Summary", x, TopY + DayCardH + Gap, w, BodyH - DayCardH - Gap, _t).transform;
            Ui.Label(c, "Title", "남은 정규 시즌", 24f, 20f, w - 48f, 30f, 20, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            List<(int index, ScheduledGame game)> left = OurGames().Where(g => !Played(g.index)).ToList();
            if (left.Count == 0)
            {
                Ui.Label(c, "Done", "정규 시즌 경기를 모두 치렀다.", 24f, 64f, w - 48f, 24f, 16, _t.Sub);
                return;
            }

            int homeLeft = left.Count(g => g.game.HomeId == Session.TeamId);
            var days = new HashSet<int>(left.Select(g => g.game.Day));
            int backToBacks = left.Count(g => days.Contains(g.game.Day - 1));
            double oppPct = left.Average(g => Pct(g.game.HomeId == Session.TeamId ? g.game.AwayId : g.game.HomeId));
            Ui.Label(c, "Left", $"남은 경기 {left.Count} (홈 {homeLeft} · 원정 {left.Count - homeLeft}) · 연전 {backToBacks}번 · 상대 평균 승률 {oppPct:.000}",
                24f, 60f, w - 48f, 24f, 15, _t.Text);

            Ui.Label(c, "NextTitle", $"다음 {NextShown}경기", 24f, 96f, w - 48f, 22f, 14, _t.Muted);
            for (int i = 0; i < Math.Min(NextShown, left.Count); i++)
            {
                ScheduledGame g = left[i].game;
                bool home = g.HomeId == Session.TeamId;
                Team opp = Session.League.Teams[home ? g.AwayId : g.HomeId];
                Ui.Label(c, $"Next {i}", $"{g.Day + 1}일차  {(home ? "vs" : "@")} {opp.Identity.KoreanName}  <size=13>{Labels.Record(Season.Standings.Of(opp.Id))}</size>",
                    24f, 122f + i * 30f, w - 48f, 26f, 15, _t.Sub);
            }
        }

        private double Pct(int teamId)
        {
            TeamRecord r = Season.Standings.Of(teamId);
            return r.Games == 0 ? 0.5 : (double)r.Wins / r.Games;
        }
    }
}
