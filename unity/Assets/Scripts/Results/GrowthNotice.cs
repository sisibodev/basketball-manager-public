using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Results
{
    // 경기 요약에 들어올 때 능력치가 1이라도 바뀌었으면 띄우는 알림창 (확정 시안 D11S04).
    // 머리(팀 메뉴 색): 등번호 · "오늘 경기 뒤 · 이름" · "능력치가 바뀌었다" · 종합 전 → 후. 몸통: 줄마다 ▲ 이름 전 → 후 까닭
    public static class GrowthNotice
    {
        private const float W = 820f, HeadH = 104f, Pad = 30f;
        private const float RowH = 54f, BodyTop = 10f, FootH = 20f + 60f + 28f;
        private const int MaxRows = 8;   // 넘치면 스크롤

        public readonly struct Row
        {
            public Row(RatingId id, int from, int to, string why)
            {
                Id = id;
                From = from;
                To = to;
                Why = why;
            }

            public RatingId Id { get; }
            public int From { get; }
            public int To { get; }
            public string Why { get; }
        }

        public sealed class Changes
        {
            public string Name;
            public int Jersey;
            public int OvrFrom, OvrTo;
            public IReadOnlyList<Row> Rows;
        }

        // 방금 치른 경기(그 전 경기 뒤부터 쌓인 것 포함)로 바뀐 능력치. 없으면 null.
        // 근거: PlayerCareerSession.LastGrowth(오른 점수) · Data.OvrTrend(경기마다 종합). 시즌 중에는 능력치가 내려가지 않는다
        public static Changes Of(PlayerCareerSession p)
        {
            Player me = p.Me;
            if (me == null) return null;
            var points = new Dictionary<RatingId, int>();
            foreach (RatingGain g in p.LastGrowth.Where(g => g.Points > 0))
            {
                points[g.Id] = (points.TryGetValue(g.Id, out int n) ? n : 0) + g.Points;
            }
            if (points.Count == 0) return null;
            var drills = new HashSet<RatingId>(p.Drills.SelectMany(d => TrainingDrills.Get(d).Ratings));
            var style = new HashSet<RatingId>(p.Team == null ? new RatingId[0] : TrainingPlan.StyleRatingsFor(p.Season.TeamStyle(p.Team.Id), p.Season.Options.RulesVersion));
            List<Row> rows = points.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
                .Select(kv => new Row(kv.Key, me.Ratings[kv.Key] - kv.Value, me.Ratings[kv.Key], Why(kv.Key, drills, style))).ToList();
            List<int> trend = p.Data.OvrTrend;
            int to = me.DisplayOvr;
            int from = trend.Count >= 2 ? Ovr.Scale(trend[trend.Count - 2]) : to;
            return new Changes { Name = me.KoreanName, Jersey = p.Jersey, OvrFrom = from, OvrTo = to, Rows = rows };
        }

        private static string Why(RatingId id, HashSet<RatingId> drills, HashSet<RatingId> style) =>
            drills.Contains(id) && style.Contains(id) ? "훈련 · 팀 기조" : drills.Contains(id) ? "훈련" : style.Contains(id) ? "팀 기조" : "성장";

        // primaryHome: 주 버튼이 이미 홈으로 가는 버튼이면 "내 선수 홈에서 보기"를 빼고 주 버튼만
        public static void Draw(Transform parent, Theme t, Changes ch, string primaryLabel, bool primaryHome, Action primary, Action home, Action close)
        {
            int shown = Mathf.Min(ch.Rows.Count, MaxRows);
            float h = HeadH + BodyTop + shown * RowH + FootH;
            RectTransform body = Kit.Dialog(parent, "GrowthShade", W, h, "", t, HeadH);
            Transform window = body.parent;
            window.name = "GrowthDialog";
            Head(window.Find("Head"), t, ch);
            RowsArea(body, t, ch.Rows, shown);
            Buttons(body, t, h - HeadH - 28f - 60f, primaryLabel, primaryHome, primary, home, close);
        }

        private static void Head(Transform head, Theme t, Changes ch)
        {
            Image ring = Ui.Circle(head, "Number", Pad, (HeadH - 60f) / 2f, 60f, t.Me, "", 1);
            Ui.Circle(ring.transform, "Fill", 4f, 4f, 52f, Color.white, ch.Jersey.ToString(), 28, t.Side);
            float tx = Pad + 60f + 18f;
            Ui.Label(head, "When", $"오늘 경기 뒤 · {ch.Name}", tx, 22f, 420f, 20f, 15, t.SideText, TextAnchor.MiddleLeft);
            Ui.Label(head, "GrowthTitle", "능력치가 바뀌었습니다", tx, 44f, 420f, 40f, 30, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(head, "OvrHead", "종합", W - Pad - 240f, 24f, 240f, 18f, 14, t.SideText, TextAnchor.MiddleRight);
            Ui.Label(head, "Ovr", $"{ch.OvrFrom} → {ch.OvrTo}", W - Pad - 240f, 42f, 240f, 48f, 46, t.Me, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        private static void RowsArea(Transform body, Theme t, IReadOnlyList<Row> rows, int shown)
        {
            float w = W - Pad * 2f;
            Transform list = body;
            float x = Pad, y = BodyTop;
            if (rows.Count > shown)
            {
                RectTransform content = Kit.Scroll(body, "GrowthList", Pad, BodyTop, w, shown * RowH, rows.Count * RowH, t);
                list = content;
                w = content.sizeDelta.x;
                x = 0f;
                y = 0f;
            }
            for (int i = 0; i < rows.Count; i++) RowLine(list, t, rows[i], x, y + i * RowH, w);
        }

        // 30 | 이름 | 150 | 110 (시안 grid)
        private static void RowLine(Transform c, Theme t, Row r, float x, float y, float w)
        {
            string key = r.Id.ToString();
            Ui.Rect(c, $"GrowthLine {key}", x, y, w, 1f, t.Line2);
            Ui.Label(c, $"GrowthArrow {key}", "▲", x, y, 30f, RowH, 16, t.GoodText, TextAnchor.MiddleLeft);
            Ui.Label(c, $"GrowthName {key}", Labels.Rating(r.Id), x + 30f, y, w - 30f - 260f, RowH, 18, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, $"GrowthValue {key}", $"{r.From} → {r.To}", x + w - 260f, y, 150f, RowH, 26, t.GoodText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, $"GrowthWhy {key}", r.Why, x + w - 110f, y, 110f, RowH, 14, t.Sub, TextAnchor.MiddleRight);
        }

        // 오른쪽부터: 주 버튼(금색 280) · 내 선수 홈에서 보기. 왼쪽 끝: 경기 요약 보기(창만 닫는다)
        private static void Buttons(Transform body, Theme t, float y, string primaryLabel, bool primaryHome, Action primary, Action home, Action close)
        {
            float x = W - Pad - 280f;
            ResultPage.GoldButton(body, primaryHome ? "GrowthGoHome" : "GrowthNext", primaryLabel, x, y, 280f, t, () => primary());
            if (!primaryHome)
            {
                const string label = "내 선수 홈에서 보기";
                float hw = Kit.TextWidth(label, 18, FontStyle.Bold) + 44f;
                x -= 14f + hw;
                Kit.Secondary(body, "GrowthHome", label, x, y, hw, 60f, t, () => home(), 18);
            }
            const string back = "경기 요약 보기";
            Ui.Button(body, "GrowthClose", back, Pad, y, Kit.TextWidth(back, 17, FontStyle.Bold) + 40f, 60f, t.Panel, t.Sub, Kit.ButtonRadius, () => close(), t.Line2, 17);
        }
    }
}
