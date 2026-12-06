using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Rankings
{
    // 지난 시즌 탭 (디자인 P9LeagueHistory): 왼쪽 시즌 목록, 오른쪽 우승 팀·수상·우리 팀과 시즌 결과 (HistoryResults)
    public sealed partial class StandingsPage
    {
        private const float HistoryListW = 340f;
        private const float HistoryRowH = 76f;
        private const int HistoryRows = 10;

        private int _historyYear = -1;

        public int HistoryYear => _historyYear;

        public void SelectHistoryYear(int year)
        {
            _historyYear = year;
            _shell.Rebuild();
        }

        private void HistoryTab()
        {
            List<SeasonSummary> seasons = Season.League.SeasonHistory.OrderByDescending(s => s.Year).ToList();
            if (seasons.Count == 0)
            {
                Ui.Label(_content, "HistoryEmpty", "아직 끝난 시즌 기록이 없다. 시즌이 끝날 때마다 여기에 쌓인다.", Shell.Left, TopY + 20f, 1200f, 30f, 20, _t.Sub);
                return;
            }
            SeasonSummary shown = seasons.FirstOrDefault(s => s.Year == _historyYear) ?? seasons[0];
            HistoryList(seasons, shown);
            HistoryDetail(shown);
        }

        private void HistoryList(List<SeasonSummary> seasons, SeasonSummary shown)
        {
            Transform c = Ui.Card(_content, "HistoryList", Shell.Left, TopY, HistoryListW, BodyH, _t).transform;
            for (int i = 0; i < Mathf.Min(seasons.Count, HistoryRows); i++)
            {
                SeasonSummary s = seasons[i];
                bool on = s.Year == shown.Year;
                int year = s.Year;
                float y = 14f + i * (HistoryRowH + 8f);
                Transform r = Ui.Button(c, $"HistorySeason {s.Year}", "", 14f, y, HistoryListW - 28f, HistoryRowH, on ? _t.RowHi : _t.Panel, _t.Text, 10, () => SelectHistoryYear(year)).transform;
                SeasonTeamLine champ = s.Team(s.ChampionId);
                Ui.Label(r, "Year", $"시즌 {s.Year}", 10f, 0f, 58f, HistoryRowH, 14, _t.Sub, TextAnchor.MiddleLeft);
                if (champ == null)
                {
                    Ui.Label(r, "Champion", "우승 팀 없음", 70f, 0f, 230f, HistoryRowH, 17, _t.Muted, TextAnchor.MiddleLeft);
                    continue;
                }
                Ui.TeamMark(r, "Mark", 66f, (HistoryRowH - 38f) / 2f, 38f, champ.Abbr, _t.Dim);
                Ui.Label(r, "Champion", champ.Name, 108f, 12f, 200f, 28f, 17, _t.Text, TextAnchor.MiddleLeft, on ? FontStyle.Bold : FontStyle.Normal);
                SeasonTeamLine loser = s.Team(s.FinalsLoserId);
                Ui.Label(r, "Finals", loser == null ? "" : $"파이널 {s.FinalsScore} {loser.Name}", 108f, 40f, 200f, 22f, 13, _t.Muted, TextAnchor.MiddleLeft);
            }
        }

        private void HistoryDetail(SeasonSummary s)
        {
            float x = Shell.Left + HistoryListW + Gap, w = Shell.Right - x;
            Transform c = Ui.Card(_content, "HistoryDetail", x, TopY, w, BodyH, _t).transform;
            const float pad = 24f;
            SeasonTeamLine champ = s.Team(s.ChampionId);
            if (champ != null)
            {
                SeasonTeamLine loser = s.Team(s.FinalsLoserId);
                Ui.TeamMark(c, "ChampionMark", pad, pad, 84f, champ.Abbr, _t.Dim);
                Ui.Label(c, "ChampionHead", $"시즌 {s.Year} 우승", pad + 102f, pad, w - 180f, 22f, 15, _t.Muted);
                Ui.Label(c, "ChampionName", champ.Name, pad + 102f, pad + 22f, w - 180f, 44f, 34, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
                Ui.Label(c, "ChampionLine", $"정규 시즌 {champ.Wins}승 {champ.Losses}패{(loser == null ? "" : $" · 파이널 {s.FinalsScore} {loser.Name}")}", pad + 102f, pad + 66f, w - 180f, 24f, 15, _t.Sub);
            }
            else
            {
                Ui.Label(c, "ChampionName", $"시즌 {s.Year}", pad, pad, w - 48f, 44f, 34, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            }

            float cw = (w - pad * 2f - 30f) / 4f, cy = 138f;
            for (int i = 0; i < s.Leaders.Length && i < 4; i++)
            {
                SeasonLeader l = s.Leaders[i];
                Transform cell = Ui.Rect(c, $"Leader {l.Title}", pad + i * (cw + 10f), cy, cw, 104f, _t.Panel2, 10).transform;
                Ui.Label(cell, "Title", l.Title, 14f, 12f, cw - 28f, 20f, 13, _t.Muted);
                Ui.Label(cell, "Name", l.Name, 14f, 34f, cw - 28f, 28f, 18, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
                Ui.Label(cell, "Value", l.Value, 14f, 68f, cw - 28f, 22f, 14, _t.Sub);
            }

            float y = cy + 122f;
            SeasonTeamLine ours = s.Team(s.MyTeamId);
            if (ours != null)
            {
                string conf = ours.East ? "동부" : "서부";
                string finish = ours.Finish.Length == 0 ? "" : $" · {ours.Finish}";
                string me = s.MyPlayerLine.Length == 0 ? "" : $"   |   <b>내 선수:</b> {s.MyPlayerLine}";
                Transform box = Ui.Rect(c, "HistoryOurs", pad, y, w - pad * 2f, 52f, _t.MeRow, 10).transform;
                Ui.Label(box, "Text", $"<b>우리 팀:</b> {ours.Name} · {ours.Wins}승 {ours.Losses}패 · {conf} {ours.Rank}위{finish}{me}", 16f, 0f, w - pad * 2f - 32f, 52f, 15, _t.Text, TextAnchor.MiddleLeft);
                y += 70f;
            }

            HistoryResults(c, s, pad, y, w - pad * 2f);
        }
    }
}
