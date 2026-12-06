using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 기록 · 시즌별 기록 탭 (확정 시안 D12S02): 왼쪽 시즌별 표(진행 중 시즌은 금색 테두리, 아직 오지 않은 시즌은 점선 빈 줄로 채움),
    // 오른쪽 나이별 종합(시즌마다 점 하나 + 전성기 띠 + 길잡이 점선)과 기록 · 수상(항목별 한 줄)
    public sealed partial class CareerRecordPage
    {
        private const float TabPad = 22f, PastRowH = 46f, NowRowH = 52f, RowGap = 6f, ChartCardH = 392f, AwardLineH = 48f;
        private const int LastFutureAge = 40;
        private const int PrimeFrom = 23, PrimeTo = 27, GuidePeakAge = 26, GuideEndAge = 35;
        private const float GuideRise = 14f, GuideFall = 22f;
        // 2026-11-16 시안 P60Marks ②: 팀 성적 앞에 "올스타" 열 (★ 선정 · ★ [올스타 MVP]). 폭을 내려고 출전 · 득점 · 3점% · 경기 MVP 칸을 조금 줄였다.
        // 팀 성적은 글이 길어("41승 20패 (진행 중)") 넘쳐도 되게 맨 끝에 둔다
        private static readonly string[] SeasonTabHeads = { "시즌", "팀", "나이", "경기", "출전", "득점", "리바", "어시", "3점%", "종합", "경기 MVP", "올스타", "팀 성적" };
        private static readonly float[] SeasonTabSpec = { 150f, 60f, 60f, 60f, 60f, 60f, 60f, 60f, 64f, 60f, 80f, 130f, -1f };
        private const int AllStarCol = 11;
        private const int StarSize = 18;

        private void SeasonsView(Transform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows,
            float x, float y, float w, float h)
        {
            float leftW = w - SideW - BodyGap, rx = x + leftW + BodyGap;
            SeasonTable(content, p, rows, x, y, leftW, h);
            AgeCard(content, rows, rx, y, SideW, ChartCardH);
            AwardTable(content, p, rows.Select(r => r.line).ToList(), rx, y + ChartCardH + BodyGap, SideW, h - ChartCardH - BodyGap);
        }

        // 머리(제목 + 설명)가 있는 흰 카드 (안쪽 여백 22)
        private Transform TabCard(Transform content, string name, string title, string sub, float x, float y, float w, float h, int size, float top)
        {
            Transform c = Ui.Card(content, name, x, y, w, h, _t).transform;
            Kit.Head(c, "Head", title, sub, TabPad, top, w - TabPad * 2f, _t, size);
            return c;
        }

        // ── 시즌별 표 ──

        private void SeasonTable(Transform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows,
            float x, float y, float w, float h)
        {
            string sub = p.Retired ? "위아래로 넘겨 보세요" : "시즌이 끝날 때마다 한 줄씩 채워집니다 · 점선 줄은 아직 오지 않은 시즌";
            Transform c = TabCard(content, "Seasons", "시즌별 기록", sub, x, y, w, h, 20, 18f);
            float tw = w - TabPad * 2f;
            TableHead(c, "SeasonsHead", SeasonTabHeads, Columns(tw, SeasonTabSpec), TabPad, 60f, tw);
            const float listTop = 60f + TableHeadH + 2f + RowGap;
            float listH = h - 18f - listTop;
            float used = rows.Sum(r => (r.current ? NowRowH : PastRowH) + RowGap);
            int future = FutureCount(p, rows, listH - used);
            float total = Mathf.Max(0f, used + future * (PastRowH + RowGap) - RowGap);
            RectTransform list = Kit.Scroll(c, "SeasonList", TabPad, listTop, tw, listH, total, _t);
            float lw = list.sizeDelta.x;
            int peakOvr = rows.Where(r => !r.current).Select(r => r.line.Ovr).DefaultIfEmpty(0).Max();
            float ry = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].current) NowRow(list, rows[i], i, ry, lw, p.Data.Awards);
                else PastRow(list, rows[i], i, peakOvr, ry, lw, p.Data.Awards);
                ry += (rows[i].current ? NowRowH : PastRowH) + RowGap;
            }
            CareerSeasonLine last = rows.Count == 0 ? null : rows[rows.Count - 1].line;
            int lastSeason = last?.SeasonNumber ?? 0, lastAge = last?.Age ?? PlayerCareer.StartAge - 1;
            for (int k = 1; k <= future; k++) FutureRow(list, lastSeason + k, lastAge + k, k, ry + (k - 1) * (PastRowH + RowGap), lw);
            if (total > listH) list.anchoredPosition = new Vector2(list.anchoredPosition.x, total - listH);   // 넘치면 진행 중 시즌이 보이게 맨 아래부터
        }

        // 남는 자리를 채울 만큼 (은퇴했으면 없음, LastFutureAge세까지)
        private static int FutureCount(PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows, float space)
        {
            if (p.Retired || space <= 0f) return 0;
            int lastAge = rows.Count == 0 ? PlayerCareer.StartAge - 1 : rows[rows.Count - 1].line.Age;
            int fit = Mathf.FloorToInt((space + RowGap) / (PastRowH + RowGap));
            return Mathf.Clamp(fit, 0, Mathf.Max(0, LastFutureAge - lastAge));
        }

        // 시즌별 표 한 줄의 글 (올스타 열은 비워 두고 AllStarCells가 ★과 꼬리표로 그린다)
        private static string[] SeasonCells(CareerSeasonLine l, string season, string record) =>
            new[]
            {
                season, l.TeamAbbr, l.Age.ToString(), l.Games.ToString(), l.Games == 0 ? "-" : (l.TimeDs / 600.0 / l.Games).ToString("0.0"),
                PlayerLabels.Tenths(l.PointsTenths), PlayerLabels.Tenths(l.ReboundsTenths), PlayerLabels.Tenths(l.AssistsTenths), PlayerLabels.Pct(l.Tpm, l.Tpa),
                Ovr.Scale(l.Ovr).ToString(), l.GameMvps.ToString(), "", record,
            };

        private void RowCells(Transform r, int index, string[] cells, float w, float h, int size, Color color, bool bold)
        {
            (float x, float w)[] cols = Columns(w, SeasonTabSpec);
            for (int k = 0; k < cells.Length && k < cols.Length; k++) Cell(r, $"Cell {index} {SeasonTabHeads[k]}", cells[k], cols[k].x, 0f, cols[k].w, h, size, color, bold);
        }

        private void PastRow(Transform parent, (CareerSeasonLine line, string record, bool current) row, int index, int peakOvr, float y, float w,
            IReadOnlyList<string> awards)
        {
            CareerSeasonLine l = row.line;
            bool peak = l.Ovr == peakOvr && peakOvr > 0;
            Transform r = Kit.Row(parent, $"Season {index}", 0f, y, w, PastRowH, index, false, _t).transform;
            string season = FitSeasonLabel(peak ? $"시즌 {l.SeasonNumber} · 최고" : $"시즌 {l.SeasonNumber}", l.SeasonNumber, awards, w, 16, peak);
            RowCells(r, index, SeasonCells(l, season, row.record), w, PastRowH, 16, _t.Text, peak);
            AllStarCells(r, index, l.SeasonNumber, awards, season, w, PastRowH, 16, peak);
            AllRookieCell(r, index, l.SeasonNumber, awards, season, w, PastRowH, 16, peak);
        }

        // 진행 중 시즌: 옅은 금색 바탕 + 금색 테두리
        private void NowRow(Transform parent, (CareerSeasonLine line, string record, bool current) row, int index, float y, float w, IReadOnlyList<string> awards)
        {
            Image bg = Ui.Rect(parent, $"Season {index}", 0f, y, w, NowRowH, _t.MeRow, 10);
            Ui.Border(bg, _t.Me, 2f);
            string season = FitSeasonLabel($"시즌 {row.line.SeasonNumber} · 진행 중", row.line.SeasonNumber, awards, w, 17, true);
            RowCells(bg.transform, index, SeasonCells(row.line, season, row.record), w, NowRowH, 17, _t.Text, true);
            AllStarCells(bg.transform, index, row.line.SeasonNumber, awards, season, w, NowRowH, 17, true);
            AllRookieCell(bg.transform, index, row.line.SeasonNumber, awards, season, w, NowRowH, 17, true);
        }

        // 뽑힌 시즌 (시안 P60Marks ②): 시즌 이름 옆 ★, 올스타 열에 "★ 선정" 또는 "★ [올스타 MVP]"(금색 꼬리표). 안 뽑혔으면 비운다
        private void AllStarCells(Transform r, int index, int seasonNumber, IReadOnlyList<string> awards, string season, float w, float h, int size, bool bold)
        {
            if (!AllStarMarks.Selected(awards, seasonNumber)) return;
            (float x, float w)[] cols = Columns(w, SeasonTabSpec);
            Star(r, $"SeasonStar {index}", cols[0].x + Kit.TextWidth(season, size, bold ? FontStyle.Bold : FontStyle.Normal) + 6f, h);
            float ax = cols[AllStarCol].x;
            Star(r, $"AllStarStar {index}", ax, h);
            ax += Kit.TextWidth(AllStarStyle.StarMark, StarSize) + 6f;
            if (AllStarMarks.Mvp(awards, seasonNumber)) AllStarStyle.GoldTag(r, $"AllStarMvp {index}", PlayerCareerSession.AllStarMvpLabel, ax, (h - 24f) / 2f, 14);
            else Cell(r, $"AllStarPick {index}", "선정", ax, 0f, cols[AllStarCol].x + cols[AllStarCol].w - ax, h, size, _t.Text, true);
        }

        // 흰 바탕 위 금색 별 (#C99A1E)
        private static void Star(Transform r, string name, float x, float h) =>
            Cell(r, name, AllStarStyle.StarMark, x, 0f, 24f, h, StarSize, AllStarStyle.Star);

        // 아직 오지 않은 시즌: 점선 테두리 빈 줄 ("시즌 2 · 나이 20 · -")
        private void FutureRow(Transform parent, int season, int age, int k, float y, float w)
        {
            Transform r = DashedFrameGraphic.Add(parent, $"Future {k}", 0f, y, w, PastRowH, _t.Line).transform;
            string[] cells = Enumerable.Repeat("-", SeasonTabHeads.Length).ToArray();
            cells[0] = $"시즌 {season}";
            cells[2] = age.ToString();
            RowCells(r, 100 + k, cells, w, PastRowH, 16, _t.Sub, false);
        }

        // ── 나이별 종합: 시즌마다 점 하나, 전성기 띠, 보통 선수 흐름 길잡이 점선 ──

        private void AgeCard(Transform content, List<(CareerSeasonLine line, string record, bool current)> rows, float x, float y, float w, float h)
        {
            List<(CareerSeasonLine line, bool current)> pts = rows.Where(r => r.line.Age > 0).Select(r => (r.line, r.current)).ToList();
            string sub = null;
            if (pts.Count > 0)
            {
                var (l, current) = pts[pts.Count - 1];
                sub = $"{(current ? "지금 " : "")}{l.Age}세 · 종합 {Ovr.Scale(l.Ovr)}";
            }
            Transform c = TabCard(content, "Curve", "나이별 종합", sub, x, y, w, h, 18, 16f);
            const float px = TabPad, py = 52f, ph = 250f;
            float pw = w - TabPad * 2f;
            if (pts.Count == 0)
            {
                Ui.Label(c, "Empty", "첫 시즌이 끝나면 기록이 쌓입니다", px, py + 20f, pw, 30f, 16, _t.Sub);
                return;
            }
            int minAge = pts[0].line.Age, maxAge = Mathf.Max(GuideEndAge, pts[pts.Count - 1].line.Age + 1);
            float AgeX(float a) => px + pw * (a - minAge) / (maxAge - minAge);
            float start = Ovr.Scale(pts[0].line.Ovr);
            List<float> values = pts.Select(t => (float)Ovr.Scale(t.line.Ovr)).ToList();
            float lo = Mathf.Min(values.Min(), start + GuideRise - GuideFall) - 4f, hi = Mathf.Max(values.Max(), start + GuideRise) + 4f;
            float ValueY(float v) => py + ph - 10f - (v - lo) / Mathf.Max(0.001f, hi - lo) * (ph - 20f);

            PrimeBand(c, AgeX(PrimeFrom), AgeX(PrimeTo), px, pw, py, ph);
            Ui.Rect(c, "Mid", px, py + ph / 2f, pw, 1f, _t.Line2);
            Ui.Rect(c, "Axis", px, py + ph - 2f, pw, 2f, _t.Line);
            GuideCurve(c, minAge, maxAge, start, AgeX, ValueY);
            AgeDots(c, pts.Select(t => t.line).ToList(), values, AgeX, ValueY, px + pw);

            float ly = py + ph + 4f;
            Ui.Label(c, "AgeFrom", $"{minAge}세", px, ly, 100f, 20f, 12, _t.Sub);
            Ui.Label(c, "AgeMid", $"{(minAge + maxAge) / 2}세", px + pw / 2f - 50f, ly, 100f, 20f, 12, _t.Sub, TextAnchor.UpperCenter);
            Ui.Label(c, "AgeTo", $"{maxAge}세", px + pw - 100f, ly, 100f, 20f, 12, _t.Sub, TextAnchor.UpperRight);
            Ui.Label(c, "Caption", "시즌이 끝날 때마다 점이 하나씩 찍힙니다. 점선은 보통 선수의 흐름을 보여 주는 길잡이입니다.", px, py + ph + 30f, pw, 44f, 14, _t.Sub);
        }

        private void PrimeBand(Transform c, float from, float to, float px, float pw, float py, float ph)
        {
            from = Mathf.Clamp(from, px, px + pw);
            to = Mathf.Clamp(to, px, px + pw);
            if (to - from < 1f) return;
            Image band = Ui.Rect(c, "PrimeBand", from, py, to - from, ph, _t.MeRow);
            Text label = Ui.Label(band.transform, "Prime", $"전성기 {PrimeFrom}~{PrimeTo}세", 0f, 8f, to - from, 18f, 12, _t.Text, TextAnchor.UpperCenter, FontStyle.Bold);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 길잡이: 첫 시즌 종합에서 26세까지 오르고 그 뒤 내려가는 보통 흐름 (그림 설명용, 실제 성장 계산과 무관)
        private static float Guide(float age, int startAge, float start)
        {
            if (age <= GuidePeakAge) return start + GuideRise * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startAge, GuidePeakAge, age));
            float t = Mathf.InverseLerp(GuidePeakAge, GuideEndAge, age);
            return start + GuideRise - GuideFall * t * t;
        }

        private void GuideCurve(Transform c, int minAge, int maxAge, float start, System.Func<float, float> ageX, System.Func<float, float> valueY)
        {
            const float step = 0.25f;
            int n = 0;
            for (float a = minAge; a + step <= maxAge + 0.001f; a += step, n++)
            {
                if (n % 2 == 1) continue;   // 한 칸 그리고 한 칸 비워 점선
                var from = new Vector2(ageX(a), valueY(Guide(a, minAge, start)));
                var to = new Vector2(ageX(a + step), valueY(Guide(a + step, minAge, start)));
                PlayerUi.Segment(c, $"Guide {n}", from, to, 2f, _t.Sub);
            }
        }

        private void AgeDots(Transform c, List<CareerSeasonLine> lines, List<float> values, System.Func<float, float> ageX, System.Func<float, float> valueY, float right)
        {
            List<Vector2> points = lines.Select((l, i) => new Vector2(ageX(l.Age), valueY(values[i]))).ToList();
            for (int i = 1; i < points.Count; i++) PlayerUi.Segment(c, $"Line {i}", points[i - 1], points[i], 4f, _t.Accent);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 pt = points[i];
                Ui.Circle(c, $"DotRing {i}", pt.x - 11f, pt.y - 11f, 22f, _t.Panel, "", 1);
                Ui.Circle(c, $"Dot {i}", pt.x - 8f, pt.y - 8f, 16f, _t.Accent, "", 1);
            }
            Vector2 end = points[points.Count - 1];
            CareerSeasonLine last = lines[lines.Count - 1];
            bool leftSide = end.x + 140f > right;
            Ui.Label(c, "Last", $"{last.Age}세 · {Ovr.Scale(last.Ovr)}", leftSide ? end.x - 154f : end.x + 14f, end.y + 10f, 140f, 20f, 13, _t.Text,
                leftSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft, FontStyle.Bold);
        }

        // ── 기록 · 수상 (항목별 한 줄: 이름 + 숫자) ──

        private void AwardTable(Transform content, PlayerCareerSession p, List<CareerSeasonLine> lines, float x, float y, float w, float h)
        {
            Transform c = TabCard(content, "Awards", "기록 · 수상", null, x, y, w, h, 18, 16f);
            List<(string label, string num, string unit)> items = AwardItems(p, lines);
            float lw = w - TabPad * 2f;
            RectTransform list = Kit.Scroll(c, "AwardList", TabPad, 52f, lw, h - 52f - 10f, items.Count * AwardLineH, _t);
            float rw = list.sizeDelta.x;
            for (int i = 0; i < items.Count; i++)
            {
                (string label, string num, string unit) item = items[i];
                if (item.label == AllRookieRow)
                {
                    AllRookieAwardRow(list, i, rw, item);
                    continue;
                }
                bool award = item.num.Length == 0;   // 받은 상은 숫자 없이 이름만 (진하게)
                Transform r = Ui.Box(list, $"Award {i}", 0f, i * AwardLineH, rw, AwardLineH);
                Ui.Rect(r, "Line", 0f, 0f, rw, 1f, _t.Line2);
                Cell(r, "Label", item.label, 0f, 0f, rw, AwardLineH, 16, award ? _t.Text : _t.Sub, award);
                if (award) continue;
                float uw = Kit.TextWidth(item.unit, 16, FontStyle.Bold) + 2f;
                Ui.Label(r, "Unit", item.unit, rw - uw, 0f, uw, AwardLineH, 16, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
                Ui.Label(r, "Value", item.num, rw - uw - 160f, 0f, 160f, AwardLineH, 24, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            }
        }

        // 받은 상(시상식)이 먼저, 그다음 기록
        private static List<(string label, string num, string unit)> AwardItems(PlayerCareerSession p, List<CareerSeasonLine> lines)
        {
            var items = new List<(string label, string num, string unit)>();
            foreach (string a in p.Data.Awards.Where(x => !AllStarMarks.IsAllStarAward(x) && !AllRookieMarks.IsAllRookie(x))) items.Add((a, "", ""));
            items.Add(("우승", lines.Count(l => l.Champion).ToString(), "회"));
            AddAllRookieItem(items, p.Data.Awards);   // 시안 P68Career: 우승 바로 아래 "올루키 팀 · 시즌 1 [1군]"
            // 2026-11-16 시안 P60Marks ③: 올스타 선정 · 올스타 MVP는 시즌마다 한 줄이 아니라 우승 바로 아래 횟수 두 줄로
            items.Add(($"올스타 {AllStarStyle.StarMark}", AllStarMarks.Count(p.Data.Awards).ToString(), "회"));
            items.Add((PlayerCareerSession.AllStarMvpLabel, AllStarMarks.MvpCount(p.Data.Awards).ToString(), "회"));
            items.Add(("경기 MVP 통산", lines.Sum(l => l.GameMvps).ToString(), "회"));
            int[] doubles = { lines.Sum(l => l.DoubleDoubles), lines.Sum(l => l.TripleDoubles), lines.Sum(l => l.QuadrupleDoubles) };
            for (int k = 0; k < MultiDoubles.Kinds; k++)
            {
                if (doubles[k] > 0) items.Add(($"{MultiDoubles.Names[k]} 통산", doubles[k].ToString(), "회"));
            }
            CareerSeasonLine scorer = lines.Where(l => l.Games > 0).OrderByDescending(l => l.PointsTenths).FirstOrDefault();
            if (scorer != null) items.Add(("단일 시즌 최고 평균", PlayerLabels.Tenths(scorer.PointsTenths), "점"));
            items.Add(("플레이오프", lines.Sum(l => l.PlayoffGames).ToString(), "경기"));
            items.Add(("선발", lines.Sum(l => l.Starts).ToString(), "경기"));
            return items;
        }
    }
}
