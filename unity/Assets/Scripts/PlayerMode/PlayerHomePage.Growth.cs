using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 선수 홈 셋째 줄 "성장": 내 훈련 3칸 · 소속 팀 기조(진한 칸) · 최근 변화
    public sealed partial class PlayerHomePage
    {
        private const float GrowthPad = 20f;
        private const float DrillBoxH = 78f;
        private const float ChangeRowH = 42f;

        // 최근 변화 한 줄: 오름/내림, 능력치, 전 값 → 지금 값, 언제
        private readonly struct RatingChange
        {
            public RatingChange(bool up, RatingId id, int from, int to, string when)
            {
                Up = up;
                Id = id;
                From = from;
                To = to;
                When = when;
            }

            public bool Up { get; }
            public RatingId Id { get; }
            public int From { get; }
            public int To { get; }
            public string When { get; }
        }

        private void GrowthColumn()
        {
            ColumnHead("GrowthHead", "성장", null, Col3X, Col3W);
            float y = DrillCard(CardTop);
            y = StyleCard(y + CardGap);
            ChangesCard(y + CardGap, Bottom - y - CardGap);
        }

        // ── 내 훈련 3칸 ──

        private float DrillCard(float y)
        {
            IReadOnlyList<TrainingDrill> drills = P.Drills;
            float h = 16f + 26f + 10f + drills.Count * (DrillBoxH + 6f) - 6f + 10f + 52f + 16f;
            Transform c = Ui.Card(_content, "Growth", Col3X, y, Col3W, h, _t).transform;
            float w = Col3W - GrowthPad * 2f;
            CardHead(c, "내 훈련 3칸", P.Season.Options.DailyTraining ? "매일 쌓입니다" : "경기마다 쌓입니다", GrowthPad, 16f, w, _t.Text, _t.Sub);
            // 칸마다 하나: 번호 · 종류, 훈련 이름, 오르는 능력치 (같은 훈련이 여러 칸이면 그대로 여러 칸)
            for (int i = 0; i < drills.Count; i++)
            {
                DrillInfo d = TrainingDrills.Get(drills[i]);
                float by = 52f + i * (DrillBoxH + 6f);
                Transform box = Ui.Card(c, $"Focus {i}", GrowthPad, by, w, DrillBoxH, _t, _t.Panel2, edge: false).transform;   // 버튼처럼 생긴 칸이라 위쪽 줄 없음
                Ui.Label(box, $"Kind {i}", $"훈련 {i + 1} · {TrainingDrills.KindName(d.Kind)}", 12f, 8f, w - 24f, 18f, 13, _t.Sub);
                Ui.Label(box, $"Slot {i}", $"{i + 1}  {P.DrillLabel(d)}", 12f, 27f, w - 24f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string rated = PlayerLabels.Ratings(d.Ratings);
                Ui.Label(box, $"DrillRatings {i}", rated, 12f, 54f, w - 24f, 18f, FitSize(rated, 13, 11, w - 24f), _t.Sub);
            }
            Kit.Secondary(c, "ChangeDrill", "훈련 바꾸기", GrowthPad, h - 16f - 52f, w, 52f, _t, OpenTraining);
            return y + h;
        }

        // ── 소속 팀 기조 (진한 칸) ──

        private float StyleCard(float y)
        {
            const float h = 157f;
            Transform c = Ui.Card(_content, "Style", Col3X, y, Col3W, h, _t, _t.Dark).transform;   // 짙은 칸 (팀 색 테마는 먹색, 위쪽 줄 없음)
            float w = Col3W - GrowthPad * 2f;
            CardHead(c, "소속 팀 기조", "경기에 뛸 때 쌓입니다", GrowthPad, 16f, w, _t.SideTitle, _t.SideText);
            Team team = P.Team;
            if (team == null)
            {
                Ui.Label(c, "Name", "소속 팀이 없습니다", GrowthPad, 48f, w, 36f, 22, _t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
                return y + h;
            }
            TacticCardId card = P.Season.TeamStyle(team.Id);
            string styleName = PlayerLabels.StyleName(card);
            Ui.Label(c, "Name", styleName, GrowthPad, 48f, w, 36f, 30, _t.MeHi, TextAnchor.MiddleLeft, FontStyle.Bold);
            Basketball.Sim.Coaching.CoachChange changed = P.MyCoachChange;   // 작업 84: 이번 시즌에 바뀐 기조 (그 시즌 내내)
            if (changed != null)
            {
                float tagX = GrowthPad + Kit.TextWidth(styleName, 30, FontStyle.Bold) + 12f;
                Kit.Tag(c, "StyleChangedTag", StyleChangedTag, tagX, 48f + (36f - 26f) / 2f, FixedPalette.Gold, FixedPalette.OnGold, 14, 26f);
            }
            float cx = GrowthPad;
            Text lead = Ui.Label(c, "RatingsHead", "함께 오르는 능력", cx, 90f, 140f, 26f, 14, _t.SideText, TextAnchor.MiddleLeft);
            cx += Kit.TextWidth(lead.text, 14) + 10f;
            IReadOnlyList<RatingId> ids = StyleRatings();
            if (ids.Count == 0) Ui.Label(c, "Ratings", "없음", cx, 90f, w - cx, 26f, 14, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            foreach (RatingId id in ids) cx += Kit.Tag(c, $"Ratings {id}", Labels.Rating(id), cx, 91f, _t.DarkCell, _t.SideTitle, 14, 24f) + 8f;
            Basketball.Sim.Coaching.Coach coach = P.Season.League.CoachOf(team.Id);   // 규칙 판 22부터
            string coachLine = coach == null ? "감독이 정합니다" : changed != null ? CoachLine(changed, coach.KoreanName, _t.SideText) : $"감독 {coach.KoreanName}";
            string plain = System.Text.RegularExpressions.Regex.Replace(coachLine, "<[^>]+>", "");   // 긴 감독 이름이면 글자를 줄인다
            Ui.Label(c, "Coach", coachLine, GrowthPad, 122f, w, 20f, FitSize(plain, 14, 11, w), _t.SideText, TextAnchor.MiddleLeft).supportRichText = true;
            return y + h;
        }

        public const string StyleChangedTag = "이번 시즌 변경";

        // 기조가 바뀐 시즌의 감독 줄: "감독 마커스 헤일 · 이번 시즌 부임 (지난 시즌 투맨 게임)" / 감독이 그대로면 "감독 도미닉 켄드릭 (지난 시즌 투맨 게임)".
        // 괄호 부분은 조금 더 옅게
        public static string CoachLine(Basketball.Sim.Coaching.CoachChange changed, string coachName, Color text)
        {
            string head = changed.Kind == Basketball.Sim.Coaching.CoachChangeKind.Fired ? $"감독 {coachName} · 이번 시즌 부임" : $"감독 {coachName}";
            var faint = new Color(text.r, text.g, text.b, text.a * 0.7f);
            return $"{head} <color=#{ColorUtility.ToHtmlStringRGBA(faint)}>(지난 시즌 {PlayerLabels.StyleName(changed.OldStyle)})</color>";
        }

        // ── 최근 변화: 지난 경기에 오른 것 → 이번 시즌에 오른 것 → 시즌 시작(오프시즌)에 내린 것 ──

        private void ChangesCard(float y, float h)
        {
            Transform c = Ui.Card(_content, "Changes", Col3X, y, Col3W, h, _t).transform;
            float w = Col3W - GrowthPad * 2f;
            Ui.Label(c, "Head", "최근 변화", GrowthPad, 16f, 100f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "HeadSub", "오른 것과 내린 것 · 최근 것이 위", GrowthPad + 92f, 16f, w - 92f, 26f, 14, _t.Sub, TextAnchor.MiddleLeft);

            string note = P.Season.Options.DailyTraining
                ? "훈련 3칸은 경기가 없는 날에도 매일 경험치가 쌓이고, 팀 기조 능력치는 경기에 뛸 때 쌓입니다. 게이지가 차면 +1. 겨울 훈련 7일은 훈련 경험치 8배."
                : "출전한 경기마다 훈련 · 팀 기조 능력치에 경험치가 쌓이고 (경기당, 나이 보정 전) 게이지가 차면 +1. 못 뛴 경기는 1/3만. 훈련 3칸은 바꿀 때까지 이어지고, 소속 팀이 바뀌면 팀 기조도 바뀝니다.";
            const float noteH = 66f;
            Ui.Label(c, "Note", note, GrowthPad, h - 14f - noteH, w, noteH, 14, _t.Sub).lineSpacing = 1.05f;

            List<RatingChange> changes = Changes();
            float listY = 50f, listH = h - listY - noteH - 22f;
            if (changes.Count == 0)
            {
                Ui.Label(c, "NoChanges", "아직 이번 시즌에 바뀐 능력치가 없습니다", GrowthPad, listY + 8f, w, 24f, 15, _t.Sub);
                return;
            }
            RectTransform list = Kit.Scroll(c, "ChangeList", GrowthPad, listY, w, listH, changes.Count * ChangeRowH, _t);
            for (int i = 0; i < changes.Count; i++) ChangeRow(list, changes[i], i * ChangeRowH, list.sizeDelta.x);
        }

        // 근거: 지난 경기 성장(Season.LastGameGrowth) · 시즌 시작 값과 지금 값의 차(SeasonGrowth) · 오프시즌에 깎인 값(SeasonDrop)
        private List<RatingChange> Changes()
        {
            var list = new List<RatingChange>();
            Player me = P.Me;
            if (me == null) return list;
            var recent = new Dictionary<RatingId, int>();
            foreach (RatingGain g in P.Season.LastGameGrowth.Where(g => g.Points > 0))
            {
                recent[g.Id] = (recent.TryGetValue(g.Id, out int p) ? p : 0) + g.Points;
            }
            foreach ((RatingId id, int pts) in recent.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value)))
            {
                int now = me.Ratings[id];
                list.Add(new RatingChange(true, id, now - pts, now, "지난 경기"));
            }
            foreach ((RatingId id, int points) in P.SeasonGrowth())
            {
                int before = recent.TryGetValue(id, out int r) ? r : 0;
                int rest = points - before;
                if (rest <= 0) continue;
                int to = me.Ratings[id] - before;
                list.Add(new RatingChange(true, id, to - rest, to, "이번 시즌"));
            }
            for (int i = 0; i < RatingIds.Count; i++)
            {
                var id = (RatingId)i;
                int drop = P.SeasonDrop(id);
                if (drop > 0) list.Add(new RatingChange(false, id, me.Ratings[id] + drop, me.Ratings[id], "오프시즌"));
            }
            return list;
        }

        private void ChangeRow(Transform c, RatingChange ch, float y, float w)
        {
            Kit.Divider(c, $"ChangeLine {y}", 0f, y, w, _t);
            Color color = ch.Up ? _t.GoodText : _t.Bad;
            string key = $"{(ch.Up ? "Up" : "Down")} {ch.Id}";
            Ui.Label(c, $"ChangeArrow {key}", ch.Up ? "▲" : "▼", 0f, y, 24f, ChangeRowH, 15, color, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, $"ChangeName {key}", Labels.Rating(ch.Id), 34f, y, w - 34f - 74f - 110f, ChangeRowH, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, $"ChangeValue {key}", $"{ch.From} → {ch.To}", w - 74f - 110f, y, 110f, ChangeRowH, 19, color, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Label(c, $"ChangeWhen {key}", ch.When, w - 64f, y, 64f, ChangeRowH, 14, _t.Sub, TextAnchor.MiddleRight);
        }
    }
}
