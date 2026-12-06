using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Rankings
{
    // 육성 모드 지난 시즌 (확정 시안 D01-19): 왼쪽 시즌 고르기, 오른쪽 그 시즌의 우리 팀 · 우승과 수상 · 결과(순위 · 플레이인 · 플레이오프)
    public sealed partial class StandingsPage
    {
        private const float PHistListW = 340f, PHistRowH = 64f, PHistRowGap = 8f;
        private const float PHistOursH = 124f, PHistAwardsH = 192f, PHistTileH = 60f;

        private void PlayerHistoryTab()
        {
            List<SeasonSummary> seasons = Season.League.SeasonHistory.OrderByDescending(s => s.Year).ToList();
            if (seasons.Count == 0)
            {
                Ui.Label(_content, "HistoryEmpty", "아직 끝난 시즌 기록이 없습니다. 시즌이 끝날 때마다 여기에 쌓입니다.", PL, PBodyY + 10f, 1200f, 30f, 20, _t.Sub);
                return;
            }
            SeasonSummary shown = seasons.FirstOrDefault(s => s.Year == _historyYear) ?? seasons[0];
            PlayerHistoryList(seasons, shown);
            float x = PL + PHistListW + PGap, w = PR - x;
            float y = PlayerHistoryOurs(shown, x, PBodyY, w);
            y = PlayerHistoryAwards(shown, x, y + 12f, w);
            Transform c = Ui.Card(_content, "HistoryDetail", x, y + 12f, w, PBottom - y - 12f, _t).transform;
            HistoryResults(c, shown, 18f, 14f, w - 36f);
        }

        // 시즌 고르기: 한 줄에 시즌 · 우승 팀 · 우리 팀 순위 (넘겨 보기)
        private void PlayerHistoryList(List<SeasonSummary> seasons, SeasonSummary shown)
        {
            float h = PBottom - PBodyY;
            Transform c = Ui.Card(_content, "HistoryList", PL, PBodyY, PHistListW, h, _t).transform;
            Kit.Head(c, "Head", "시즌 고르기", "최근 시즌이 위", 18f, 14f, PHistListW - 36f, _t, 18);
            const float listY = 54f;
            float viewH = h - listY - 14f;
            float total = seasons.Count * (PHistRowH + PHistRowGap);
            RectTransform list = Kit.Scroll(c, "Seasons", 18f, listY, PHistListW - 36f, viewH, total, _t);
            float rowW = total > viewH ? PHistListW - 50f : PHistListW - 36f;
            for (int i = 0; i < seasons.Count; i++)
            {
                SeasonSummary s = seasons[i];
                bool on = s.Year == shown.Year;
                int year = s.Year;
                Button b = Ui.Button(list, $"HistorySeason {s.Year}", "", 0f, i * (PHistRowH + PHistRowGap), rowW, PHistRowH, on ? _t.Panel : _t.Panel2, _t.Text, 12,
                    () => SelectHistoryYear(year));
                if (on) Ui.Border(b.targetGraphic, _t.Accent, 3f);
                Transform r = b.transform;
                Ui.Label(r, "Year", $"시즌 {s.Year}", 14f, 8f, rowW - 28f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(r, "Line", HistoryListLine(s), 14f, 34f, rowW - 28f, 22f, 14, _t.Sub, TextAnchor.MiddleLeft);
            }
        }

        private static string HistoryListLine(SeasonSummary s)
        {
            SeasonTeamLine champ = s.Team(s.ChampionId), ours = s.Team(s.MyTeamId);
            string first = champ == null ? "우승 팀 없음" : $"우승 {champ.Name}";
            return ours == null ? first : $"{first} · 우리 팀 {(ours.East ? "동부" : "서부")} {ours.Rank}위";
        }

        // 그 시즌의 우리 팀 · 내 선수
        private float PlayerHistoryOurs(SeasonSummary s, float x, float y, float w)
        {
            Image card = Ui.Card(_content, "HistoryOurs", x, y, w, PHistOursH, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            Kit.Head(c, "Head", "그 시즌의 우리 팀 · 내 선수", null, 18f, 14f, w - 36f, _t, 18);
            SeasonTeamLine ours = s.Team(s.MyTeamId);
            var tiles = new List<(string k, string v)>();
            if (ours == null) tiles.Add(("우리 팀", "기록 없음"));
            else
            {
                string conf = ours.East ? "동부" : "서부";
                tiles.Add(("우리 팀", $"{ours.Name} · {ours.Wins}승 {ours.Losses}패"));
                tiles.Add(("순위 · 결과", ours.Finish.Length == 0 ? $"{conf} {ours.Rank}위" : $"{conf} {ours.Rank}위 · {ours.Finish}"));
            }
            tiles.Add(("내 선수", s.MyPlayerLine.Length == 0 ? "-" : s.MyPlayerLine));
            HistoryTiles(c, "Ours", tiles, 3, 50f, w - 36f, 28);
            return y + PHistOursH;
        }

        // 우승 · 수상: 우승 팀(마크) · 파이널 · 시즌 수상 (3열 2줄)
        private float PlayerHistoryAwards(SeasonSummary s, float x, float y, float w)
        {
            Transform c = Ui.Card(_content, "HistoryAwards", x, y, w, PHistAwardsH, _t).transform;
            Kit.Head(c, "Head", "우승 · 수상", null, 18f, 14f, w - 36f, _t, 18);
            const float gap = 8f;
            float tw = (w - 36f - gap * 2f) / 3f;
            SeasonTeamLine champ = s.Team(s.ChampionId), loser = s.Team(s.FinalsLoserId);
            Transform box = Ui.Rect(c, "ChampionTile", 18f, 50f, tw, PHistTileH, _t.Panel2, 12).transform;
            Ui.Label(box, "ChampionHead", $"시즌 {s.Year} 우승", 12f, 6f, tw - 24f, 20f, 13, _t.Sub);
            if (champ == null) Ui.Label(box, "ChampionName", "우승 팀 없음", 12f, 26f, tw - 24f, 28f, 18, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            else if (champ.TeamId >= 0 && champ.TeamId < Season.League.Teams.Count)
            {
                Kit.TeamName(box, "ChampionName", Season.League.Teams[champ.TeamId].Identity, champ.Name, 12f, 26f, 28f, 18, _t.Text, FontStyle.Bold, 22f, tw - 60f);
            }
            else Ui.Label(box, "ChampionName", champ.Name, 12f, 26f, tw - 24f, 28f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

            var tiles = new List<(string k, string v)> { ("준우승", loser == null ? "-" : $"파이널 {s.FinalsScore} {loser.Name}") };
            tiles.AddRange(s.Leaders.Take(4).Select(l => (l.Title, string.IsNullOrEmpty(l.Value) ? l.Name : $"{l.Name} · {l.Value}")));
            for (int i = 0; i < tiles.Count; i++)
            {
                int slot = i + 1;
                float tx = 18f + slot % 3 * (tw + gap), ty = 50f + slot / 3 * (PHistTileH + gap);
                Kit.Tile(c, $"Leader {tiles[i].k}", tiles[i].k, tiles[i].v, tx, ty, tw, PHistTileH, _t, 25);
            }
            return y + PHistAwardsH;
        }

        private void HistoryTiles(Transform c, string name, IReadOnlyList<(string k, string v)> tiles, int columns, float y, float w, int valueSize)
        {
            const float gap = 8f;
            float tw = (w - gap * (columns - 1)) / columns;
            for (int i = 0; i < tiles.Count; i++)
            {
                Kit.Tile(c, $"{name} {tiles[i].k}", tiles[i].k, tiles[i].v, 18f + i % columns * (tw + gap), y + i / columns * (PHistTileH + gap), tw, PHistTileH, _t, valueSize);
            }
        }
    }
}
