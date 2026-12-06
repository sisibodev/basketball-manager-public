using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 팀 화면 "지난 시즌" 탭 (2026-11-17 사용자: 순위에서 연 팀의 지난 시즌 순위 · 성적을 보고 싶다 — "칸 보단 탭?").
    // 끝난 시즌 기록(League.SeasonHistory)에서 이 팀 줄을 최근 시즌부터: 시즌 · 전적 · 승률 · 컨퍼런스 순위 · 플레이오프 · 팀 득점 1위.
    // 내 선수가 그 시즌 이 팀에 있었으면 강조 줄
    public sealed partial class TeamRosterPage
    {
        private const int RosterTab = 0, PastTab = 1;
        private const int TabFont = 16;
        private const float TabH = 36f;
        private static readonly string[] TabLabels = { "선수 명단", "지난 시즌" };

        private int _tab = RosterTab;
        private int _tabTeam = -1;
        private Shell _shell;

        private static readonly (string head, float w, bool right)[] PastColumns =
        {
            ("시즌", 110f, false), ("전적", 130f, true), ("승률", 90f, true), ("순위", 150f, true), ("플레이오프", 220f, false), ("팀 득점 1위", 0f, false),
        };

        public int Tab => _tab;

        public void PickTab(int index)
        {
            UiSound.MarkSelect();
            _tab = index == PastTab ? PastTab : RosterTab;
            _shell?.Rebuild();
        }

        private static float TabsW()
        {
            float w = Kit.TabBarPad * 2f;
            for (int i = 0; i < TabLabels.Length; i++) w += Kit.TextWidth(TabLabels[i], TabFont, FontStyle.Bold) + 32f + (i > 0 ? 4f : 0f);
            return w;
        }

        // 명단 · 지난 시즌 카드 오른쪽 위
        private void CardTabs(Transform content, Theme t) =>
            Kit.Tabs(content, "TeamTabs", R - 18f - TabsW(), RosterY + 12f, TabLabels, _tab, t, PickTab, TabH, TabFont);

        // 이 팀의 끝난 시즌들 (최근 시즌부터)
        public static List<(SeasonSummary season, SeasonTeamLine line)> PastSeasons(League league, int teamId) =>
            league.SeasonHistory.Select(s => (s, line: s.Team(teamId))).Where(x => x.line != null).OrderByDescending(x => x.s.Year)
                .Select(x => (x.s, x.line)).ToList();

        private static void PastCard(Transform content, Theme t, PlayerCareerSession p, Team team)
        {
            float cardH = Shell.PlayerBottom - RosterY;
            Transform c = Ui.Card(content, "Past", L, RosterY, W, cardH, t).transform;
            Kit.Head(c, "PastHead", "지난 시즌", "끝난 시즌의 정규 시즌 전적 · 컨퍼런스 순위 · 플레이오프 결과 · 내 선수가 뛴 시즌은 강조 줄", 18f, 14f, W - 36f - TabsW(), t, 18);

            List<(SeasonSummary season, SeasonTeamLine line)> rows = PastSeasons(p.League, team.Id);
            if (rows.Count == 0)
            {
                Ui.Label(c, "PastEmpty", "아직 끝난 시즌이 없습니다. 첫 시즌을 마치면 여기에 쌓입니다.", 18f, 100f, W - 36f, 30f, 17, t.Sub, TextAnchor.MiddleLeft);
                return;
            }

            float tableW = W - 36f, listY = 86f, listH = cardH - listY - 14f;
            bool overflow = rows.Count * RowStep > listH;
            float rowW = overflow ? tableW - 14f : tableW;
            float[] ws = PastWidths(rowW);
            float[] xs = new float[ws.Length];
            float x = RowPad;
            for (int k = 0; k < ws.Length; k++)
            {
                xs[k] = x;
                x += ws[k] + Gap;
                Ui.Label(c, $"PastHead {PastColumns[k].head}", PastColumns[k].head, 18f + xs[k], 50f, ws[k], 30f, 13, t.Sub,
                    PastColumns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(c, "PastHeadLine", 18f, 80f, tableW, 2f, t.Line2);

            RectTransform list = Kit.Scroll(c, "PastList", 18f, listY, tableW, listH, rows.Count * RowStep, t);
            for (int i = 0; i < rows.Count; i++) PastRow(list, t, p, team, rows[i].season, rows[i].line, i, i * RowStep, rowW, xs, ws);
        }

        private static float[] PastWidths(float rowW)
        {
            float fixedW = PastColumns.Sum(col => col.w);
            float rest = rowW - RowPad * 2f - Gap * (PastColumns.Length - 1) - fixedW;
            return PastColumns.Select(col => col.w > 0f ? col.w : rest).ToArray();
        }

        private static void PastRow(Transform c, Theme t, PlayerCareerSession p, Team team, SeasonSummary s, SeasonTeamLine line, int index, float y, float w, float[] xs, float[] ws)
        {
            SeasonPlayerLine myLine = s.PlayerLine(p.MyId);
            bool mine = myLine != null && myLine.TeamId == team.Id;
            Kit.Row(c, mine ? $"PastMe {s.Year}" : $"Past {s.Year}", 0f, y, w, RowH, index, mine, t);
            int games = line.Wins + line.Losses;
            string pct = games == 0 ? "-" : ((double)line.Wins / games).ToString(".000", CultureInfo.InvariantCulture);
            string conference = line.East ? "동부" : "서부";
            string finish = string.IsNullOrEmpty(line.Finish) ? "-" : line.Finish;
            string[] cells =
            {
                $"시즌 {s.Year}", $"{line.Wins}승 {line.Losses}패", pct, $"{conference} {line.Rank}위", finish, TopScorer(p.League, s, team.Id),
            };
            for (int k = 0; k < cells.Length; k++)
            {
                bool champion = k == 4 && line.Finish == "우승";
                Color color = champion ? t.AccentText : k <= 1 || k == 3 || mine ? t.Text : t.Sub;
                bool bold = k == 0 || k == 3 || champion || mine;
                Ui.Label(c, $"Past {s.Year} {PastColumns[k].head}", cells[k], xs[k], y, ws[k], RowH, 15, color,
                    PastColumns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal);
            }
        }

        // 그 시즌 이 팀에서 경기당 득점이 가장 높은 선수 (팀 경기 절반 이상): "J.리 · 24.1점". 은퇴한 선수는 떠난 선수 장부 · 명예의 전당에서 찾고, 그래도 모르면(장부 전 옛 세이브) 점수만
        public static string TopScorer(League league, SeasonSummary s, int teamId)
        {
            List<SeasonPlayerLine> lines = s.Players.Where(l => l.TeamId == teamId && l.Games > 0).ToList();
            if (lines.Count == 0) return "-";
            int minGames = System.Math.Max(1, lines.Max(l => l.Games) / 2);
            SeasonPlayerLine best = lines.Where(l => l.Games >= minGames).OrderByDescending(l => (double)l.Points / l.Games).ThenBy(l => l.Id).First();
            string name = league.KoreanNameOf(best.Id);
            string ppg = ((double)best.Points / best.Games).ToString("0.0", CultureInfo.InvariantCulture);
            return string.IsNullOrEmpty(name) ? $"{ppg}점" : $"{name} · {ppg}점";
        }
    }
}
