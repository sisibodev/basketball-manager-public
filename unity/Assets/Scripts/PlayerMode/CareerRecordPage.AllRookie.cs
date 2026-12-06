using System.Collections.Generic;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 기록의 올루키 팀 (작업 목록 68 · 시안 P68Career): 시즌별 표의 시즌 이름 옆 꼬리표 "올루키 1군"(금색 채움) · "올루키 2군"(흰 바탕 + 회색 테두리),
    // 기록 · 수상 칸의 우승 바로 아래 한 줄 "올루키 팀 … 시즌 1 [1군]" (옅은 금색 + 금색 테두리, 올스타 타일과 같은 강조)
    public sealed partial class CareerRecordPage
    {
        public const string AllRookieRow = "올루키 팀";
        private static readonly Color SecondInk = Theme.Hex("#5B5F66"), SecondEdge = Theme.Hex("#8C8F96");
        private const int SeasonTagFont = 13;
        private const float SeasonTagH = 22f;

        private static float TagWidth(string text, int fontSize) => Kit.TextWidth(text, fontSize, FontStyle.Bold) + 16f;

        // 올루키 꼬리표 (1군 금색 채움 · 2군 흰 바탕 + 회색 테두리 1.5). 폭을 돌려준다
        private static float RookieTag(Transform parent, string name, string text, int team, float x, float y, int fontSize, float h)
        {
            if (team == 1) return AllStarStyle.GoldTag(parent, name, text, x, y, fontSize, h);
            float w = TagWidth(text, fontSize);
            Image box = Ui.Rect(parent, name, x, y, w, h, Color.white, 6);
            Ui.Border(box, SecondEdge, 1.5f);
            Ui.Label(box.transform, "Text", text, 0f, 0f, w, h, fontSize, SecondInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            return w;
        }

        // 시즌 이름 칸에 꼬리표(와 ★)가 들어갈 자리가 없으면 " · 진행 중" · " · 최고"를 떼고 "시즌 N"만 쓴다
        private static string FitSeasonLabel(string full, int seasonNumber, IReadOnlyList<string> awards, float rowW, int size, bool bold)
        {
            int team = AllRookieMarks.TeamOf(awards, seasonNumber);
            if (team == 0) return full;
            float colW = Columns(rowW, SeasonTabSpec)[0].w;
            float need = SeasonExtra(seasonNumber, awards) + TagWidth(SeasonAwards.AllRookieLabel(team), SeasonTagFont) + 4f;
            return Kit.TextWidth(full, size, bold ? FontStyle.Bold : FontStyle.Normal) + need <= colW ? full : $"시즌 {seasonNumber}";
        }

        // 시즌 이름 뒤 ★ 자리 (올스타로 뽑힌 시즌)
        private static float SeasonExtra(int seasonNumber, IReadOnlyList<string> awards) =>
            AllStarMarks.Selected(awards, seasonNumber) ? 6f + Kit.TextWidth(AllStarStyle.StarMark, StarSize) + 4f : 6f;

        private void AllRookieCell(Transform r, int index, int seasonNumber, IReadOnlyList<string> awards, string season, float w, float h, int size, bool bold)
        {
            int team = AllRookieMarks.TeamOf(awards, seasonNumber);
            if (team == 0) return;
            (float x, float w)[] cols = Columns(w, SeasonTabSpec);
            float x = cols[0].x + Kit.TextWidth(season, size, bold ? FontStyle.Bold : FontStyle.Normal) + SeasonExtra(seasonNumber, awards);
            RookieTag(r, $"AllRookieTag {index}", SeasonAwards.AllRookieLabel(team), team, x, (h - SeasonTagH) / 2f, SeasonTagFont, SeasonTagH);
        }

        // 기록 · 수상 칸 줄: 우승 바로 아래 (신인 시즌은 한 번뿐이라 줄도 하나)
        private static void AddAllRookieItem(List<(string label, string num, string unit)> items, IReadOnlyList<string> awards)
        {
            IReadOnlyList<(int season, int team)> picks = AllRookieMarks.Picks(awards);
            if (picks.Count == 0) return;
            items.Add((AllRookieRow, $"{picks[0].team}군", $"시즌 {picks[0].season}"));
        }

        // "올루키 팀 ………… 시즌 1 [1군]"
        private void AllRookieAwardRow(Transform list, int i, float rw, (string label, string num, string unit) item)
        {
            Transform r = Ui.Box(list, $"Award {i}", 0f, i * AwardLineH, rw, AwardLineH);
            const float rowH = AwardLineH - 4f;
            Image bg = Ui.Rect(r, "AllRookieAward", 0f, 2f, rw, rowH, AllStarStyle.MeRow, 8);
            Ui.Border(bg, AllStarStyle.Gold, 2f);
            Cell(bg.transform, "Label", item.label, 10f, 0f, rw - 20f, rowH, 16, _t.Text, true);
            int team = item.num.StartsWith("1") ? 1 : 2;
            const int tagFont = 16;
            const float tagH = 28f;
            float tx = rw - 10f - TagWidth(item.num, tagFont);
            RookieTag(bg.transform, "AllRookieTeam", item.num, team, tx, (rowH - tagH) / 2f, tagFont, tagH);
            float sw = Kit.TextWidth(item.unit, 15) + 4f;
            Ui.Label(bg.transform, "Season", item.unit, tx - 8f - sw, 0f, sw, rowH, 15, _t.Sub, TextAnchor.MiddleRight);
        }
    }
}
