using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 기록 · 은퇴가 같이 쓰는 조각: 화면 머리, 제목 줄 카드, 시즌별 표(스크롤), 나이별 종합 그래프
    public sealed partial class CareerRecordPage
    {
        private const float CardPadX = 18f, CardPadY = 14f, TableHeadH = 30f, SeasonRowH = 40f;
        private static float BodyTop => CardPadY + 28f + 10f;

        private static readonly string[] SeasonHeads = { "시즌", "팀", "나이", "경기", "출전", "득점", "리바", "어시", "3점%", "종합", "경기 MVP", "팀 성적" };
        private static readonly float[] SeasonSpec = { 110f, 46f, 40f, 40f, 50f, 50f, 44f, 44f, 60f, 44f, 70f, -1f };

        // 화면 머리: 작은 설명 + 큰 제목. 머리 높이를 돌려준다
        private float Header(Transform parent, string sub, string title, float x, float y, float w)
        {
            Ui.Label(parent, "Help", sub, x, y, w, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(parent, "Title", title, x, y + 20f, w, 48f, 40, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            return 68f;
        }

        // 제목 줄이 있는 카드 (안쪽 여백 14 · 18)
        private Transform Card(Transform parent, string name, string title, string sub, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(parent, name, x, y, w, h, _t).transform;
            Kit.Head(c, "Head", title, sub, CardPadX, CardPadY, w - CardPadX * 2f, _t, 18);
            return c;
        }

        // 표 칸 나누기: 양수 = 고정 폭, 음수 = 남는 폭의 비율. 줄 안쪽 여백 10, 칸 사이 8
        private static (float x, float w)[] Columns(float width, IReadOnlyList<float> spec)
        {
            const float gap = 8f, pad = 10f;
            float fixedW = spec.Where(s => s >= 0f).Sum(), fr = -spec.Where(s => s < 0f).Sum();
            float free = Mathf.Max(0f, width - pad * 2f - gap * (spec.Count - 1) - fixedW);
            var cols = new (float x, float w)[spec.Count];
            float cx = pad;
            for (int i = 0; i < spec.Count; i++)
            {
                float w = spec[i] >= 0f ? spec[i] : free * -spec[i] / Mathf.Max(0.001f, fr);
                cols[i] = (cx, w);
                cx += w + gap;
            }
            return cols;
        }

        // 표 머리줄: 굵은 작은 글자 + 아래 2px 선
        private void TableHead(Transform parent, string name, IReadOnlyList<string> heads, (float x, float w)[] cols, float x, float y, float w)
        {
            RectTransform head = Ui.Box(parent, name, x, y, w, TableHeadH + 2f);
            for (int i = 0; i < heads.Count; i++)
            {
                Ui.Label(head, $"Col {heads[i]}", heads[i], cols[i].x, 0f, cols[i].w, TableHeadH, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(head, "Line", 0f, TableHeadH, w, 2f, _t.Line2);
        }

        private static Text Cell(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color, bool bold = false)
        {
            Text label = Ui.Label(parent, name, text, x, y, w, h, size, color, TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return label;
        }

        // 시즌별 표: 지난 시즌은 스크롤, 진행 중인 시즌은 맨 아래 고정. 최고 종합 시즌은 보조 강조 줄
        private void Table(Transform content, List<(CareerSeasonLine line, string record, bool current)> rows, string sub, float x, float y, float w, float h)
        {
            Transform c = Card(content, "Seasons", "시즌별 기록", sub, x, y, w, h);
            float tw = w - CardPadX * 2f;
            TableHead(c, "SeasonsHead", SeasonHeads, Columns(tw, SeasonSpec), CardPadX, BodyTop, tw);
            int peakOvr = rows.Count == 0 ? 0 : rows.Max(r => r.line.Ovr);
            var past = rows.Where(r => !r.current).ToList();
            var current = rows.Where(r => r.current).ToList();
            float listTop = BodyTop + TableHeadH + 3f, listBottom = h - CardPadY;
            if (current.Count > 0)
            {
                float pinY = h - CardPadY - SeasonRowH;
                Ui.Rect(c, "PinLine", CardPadX, pinY - 6f, tw, 2f, _t.Line2);
                SeasonRow(c, current[0], past.Count, peakOvr, CardPadX, pinY, tw);
                listBottom = pinY - 10f;
            }
            RectTransform list = Kit.Scroll(c, "SeasonList", CardPadX, listTop, tw, listBottom - listTop, past.Count * (SeasonRowH + 1f), _t);
            for (int i = 0; i < past.Count; i++) SeasonRow(list, past[i], i, peakOvr, 0f, i * (SeasonRowH + 1f), list.sizeDelta.x);
        }

        private void SeasonRow(Transform parent, (CareerSeasonLine line, string record, bool current) row, int index, int peakOvr, float x, float y, float w)
        {
            var (l, record, current) = row;
            bool peak = l.Ovr == peakOvr && peakOvr > 0;
            Transform r = Kit.Row(parent, $"Season {index}", x, y, w, SeasonRowH, index, peak, _t).transform;
            string season = current ? $"시즌 {l.SeasonNumber}* 진행 중" : peak ? $"시즌 {l.SeasonNumber} · 최고" : $"시즌 {l.SeasonNumber}";
            string[] cells =
            {
                season, l.TeamAbbr, l.Age.ToString(), l.Games.ToString(), l.Games == 0 ? "-" : (l.TimeDs / 600.0 / l.Games).ToString("0.0"),
                PlayerLabels.Tenths(l.PointsTenths), PlayerLabels.Tenths(l.ReboundsTenths), PlayerLabels.Tenths(l.AssistsTenths), PlayerLabels.Pct(l.Tpm, l.Tpa),
                Ovr.Scale(l.Ovr).ToString(), l.GameMvps.ToString(), record,
            };
            (float x, float w)[] cols = Columns(w, SeasonSpec);
            for (int k = 0; k < cells.Length; k++) Cell(r, $"Cell {index} {SeasonHeads[k]}", cells[k], cols[k].x, 0f, cols[k].w, SeasonRowH, 15, _t.Text, peak);
        }

        // 나이별 종합 (전성기 23~27세 띠)
        private void Chart(Transform content, List<(CareerSeasonLine line, string record, bool current)> rows, float x, float y, float w, float h)
        {
            List<CareerSeasonLine> lines = rows.Select(r => r.line).Where(l => l.Age > 0).ToList();
            string summary = null;
            if (lines.Count > 0)
            {
                CareerSeasonLine peak = lines.OrderByDescending(l => l.Ovr).ThenBy(l => l.Age).First();
                CareerSeasonLine first0 = lines[0], last0 = lines[lines.Count - 1];
                summary = $"{first0.Age}세 {Ovr.Scale(first0.Ovr)} → {peak.Age}세 {Ovr.Scale(peak.Ovr)} → {last0.Age}세 {Ovr.Scale(last0.Ovr)}";
            }
            Transform c = Card(content, "Curve", "나이별 종합", summary, x, y, w, h);
            if (lines.Count == 0)
            {
                Ui.Label(c, "Empty", "첫 시즌이 끝나면 기록이 쌓입니다", CardPadX, BodyTop + 20f, w - CardPadX * 2f, 30f, 16, _t.Sub);
                return;
            }
            CareerSeasonLine first = lines[0], last = lines[lines.Count - 1];
            float bx = CardPadX, by = BodyTop, bw = w - CardPadX * 2f, bh = h - BodyTop - CardPadY - 26f;
            int minAge = first.Age, maxAge = Mathf.Max(first.Age + 1, last.Age);
            float AgeX(int a) => bx + bw * (a - minAge) / (maxAge - minAge);
            float primeFrom = Mathf.Clamp(AgeX(23), bx, bx + bw), primeTo = Mathf.Clamp(AgeX(27), bx, bx + bw);
            if (primeTo > primeFrom) Ui.Rect(c, "PrimeBand", primeFrom, by, primeTo - primeFrom, bh, _t.MeRow);
            Ui.Rect(c, "AxisY", bx, by, 2f, bh, _t.Line2);
            float min = Ovr.Scale(lines.Min(l => l.Ovr)) - 4, max = Ovr.Scale(lines.Max(l => l.Ovr)) + 4;
            PlayerUi.LineChart(c, "Chart", bx + 2f, by, bw - 2f, bh, lines.Select(l => (float)Ovr.Scale(l.Ovr)).ToList(), min, max, _t.Accent, _t.Line2);
            float fy = by + bh + 4f;
            Ui.Label(c, "AgeFrom", $"{minAge}세", bx, fy, 100f, 20f, 13, _t.Sub);
            Ui.Label(c, "Prime", "전성기 23~27세", bx + bw / 2f - 100f, fy, 200f, 20f, 14, _t.Sub, TextAnchor.UpperCenter);
            Ui.Label(c, "AgeTo", $"{maxAge}세", bx + bw - 100f, fy, 100f, 20f, 13, _t.Sub, TextAnchor.UpperRight);
        }
    }
}
