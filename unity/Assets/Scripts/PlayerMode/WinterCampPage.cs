using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 겨울 훈련 캠프 (확정 시안 D01-26): 시즌 흐름 한 줄, ① 캠프 훈련 3칸 · ② 오르는 능력치 · ③ 끝난 뒤 예상.
    // 정규 시즌 중간 7일 휴식기. 경기 없이 지금 훈련 3칸으로 훈련 경험치 ×8.
    // 다음 경기 진행이 휴식기에 닿으면 이 화면이 열리고, "캠프 시작"을 누르면 남은 휴식기를 모두 진행하고 내 선수 홈으로 돌아간다
    public sealed class WinterCampPage : IPage
    {
        private const float PadX = 40f;
        private const float Bottom = 1050f;
        private const float LeftW = 420f;
        private const float RightW = 440f;
        private const float Gap = 16f;
        private const float FlowY = 116f;
        private const float FlowH = 84f;
        private const float ColY = FlowY + FlowH + 6f + Gap;
        private const float CardY = ColY + 42f;
        private const float GainRowH = 70f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private float _left, _right;

        private PlayerCareerSession P => _shell.Player;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            // 왼쪽 메뉴가 그려져 있으면 그 오른쪽, 없으면(전체 화면) 가장자리부터
            bool side = content.Find("Sidebar") != null;
            _left = side ? Shell.PlayerLeft : PadX;
            _right = side ? Shell.PlayerRight : Ui.Reference.x - PadX;
            Player me = P.Me;
            Season s = P.Season;
            int days = P.CampDaysLeft;
            int pct = s.Options.MyGrowthPct;
            int[] exp = me == null ? new int[RatingIds.Count] : GameGrowth.DrillExpPerDay(me, P.Drills, GameGrowth.WinterCampPct, pct, s.MyGear.ToList(), s.Options.AgeCurve).Select(e => e * days).ToArray();
            int[] gains = me == null ? new int[RatingIds.Count] : GameGrowth.Project(me, exp, s.MyGrowthCarry, 1);

            Ui.Label(content, "Phase", $"시즌 {P.Year} · {Labels.SeasonGames(s, P.TeamId)} · 올스타 휴식기", _left, 26f, 900f, 22f, 15, _t.Sub);
            Ui.Label(content, "Title", "겨울 훈련 캠프", _left, 48f, 1000f, 52f, 43, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Timeline(s);

            float midX = _left + LeftW + Gap, midW = _right - RightW - Gap - midX;
            DrillColumn();
            GainColumn(me, exp, gains, days, midX, midW);
            Summary(me, gains, days);
        }

        public void StartCamp()
        {
            P.RunWinterCamp();
            _shell.Navigate(Page.PlayerHome);
        }

        // 시즌 흐름 한 줄: 개막 ─ 휴식기(지금) ─ 정규 시즌 끝, 오른쪽에 캠프 숫자 칸 셋
        private void Timeline(Season s)
        {
            float w = _right - _left;
            Transform c = Ui.Card(_content, "SeasonFlow", _left, FlowY, w, FlowH, _t).transform;
            const float tileW = 120f, tileGap = 8f;
            float tilesW = tileW * 3f + tileGap * 2f;
            float barW = w - 36f - tilesW - 24f;
            int last = s.Schedule.Count == 0 ? 1 : s.Schedule[s.Schedule.Count - 1].Day + 1;
            float start = (float)s.WinterBreakStart / last, end = (float)s.WinterBreakEnd / last, now = Mathf.Clamp01((float)s.Day / last);
            int before = s.Schedule.Count(g => g.Day < s.WinterBreakStart) * 2 / Mathf.Max(1, s.League.Teams.Count);
            Ui.Label(c, "Open", $"개막 · 휴식기 전 {before}경기", 18f, 12f, barW / 2f, 20f, 14, _t.Sub);
            Ui.Label(c, "End", $"휴식기 뒤 {s.Options.GamesPerTeam - before}경기 · 정규 시즌 끝", 18f + barW / 2f, 12f, barW / 2f, 20f, 14, _t.Sub, TextAnchor.UpperRight);
            Ui.Rect(c, "Track", 18f, 40f, barW, 12f, _t.Line2, 6);
            if (now > 0f) Ui.Rect(c, "Played", 18f, 40f, barW * now, 12f, _t.Accent, 6);
            Ui.Rect(c, "Break", 18f + barW * start, 36f, Mathf.Max(8f, barW * (end - start)), 20f, _t.Me, 5);
            Ui.Label(c, "Camp", $"겨울 훈련 {SeasonOptions.WinterBreakDays}일 · 지금", 18f + barW * start - 150f, 58f, 300f + barW * (end - start), 20f, 14, _t.Text,
                TextAnchor.UpperCenter, FontStyle.Bold);

            float tx = w - 18f - tilesW;
            Kit.Tile(c, "NoGames", "경기 없이", $"{SeasonOptions.WinterBreakDays}일", tx, 12f, tileW, 60f, _t, 22);
            Kit.Tile(c, "ExpTimes", "훈련 경험치", $"×{GameGrowth.WinterCampPct / 100}", tx + tileW + tileGap, 12f, tileW, 60f, _t, 22);
            Kit.Tile(c, "Heal", "부상 회복", $"약 {SeasonOptions.CampHealGames}경기", tx + (tileW + tileGap) * 2f, 12f, tileW, 60f, _t, 22);
        }

        // ① 캠프 훈련 3칸 (지금 훈련 그대로) + 캠프 전에 훈련 바꾸기
        private void DrillColumn()
        {
            Kit.Head(_content, "DrillHead", "① 캠프 훈련 3칸", "지금 훈련 그대로", _left, ColY, LeftW, _t, 20);
            IReadOnlyList<TrainingDrill> drills = P.Drills;
            float y = CardY;
            const float h = 98f;
            for (int i = 0; i < drills.Count; i++)
            {
                DrillInfo d = TrainingDrills.Get(drills[i]);
                Transform slot = Ui.Card(_content, $"Slot {i}", _left, y, LeftW, h, _t).transform;
                Ui.Label(slot, "Line", $"훈련 {i + 1} · {TrainingDrills.LineName(d.Line)}", 16f, 12f, LeftW - 32f, 20f, 14, _t.Sub);
                Ui.Label(slot, "Name", P.DrillLabel(d), 16f, 34f, LeftW - 32f, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(slot, "Ratings", PlayerLabels.Ratings(d.Ratings), 16f, 66f, LeftW - 32f, 20f, 14, _t.Sub);
                y += h + 6f + 12f;
            }
            Kit.Secondary(_content, "ChangeDrills", "캠프 전에 훈련 바꾸기", _left, y, LeftW, 56f, _t, () => TrainingPickPage.Open(_shell), 18);
        }

        // ② 캠프 동안 오르는 능력치: 막대 = 지금 능력치 + 캠프에서 오를 몫
        private void GainColumn(Player me, int[] exp, int[] gains, int days, float x, float w)
        {
            Kit.Head(_content, "GainHead", $"② {days}일 동안 오르는 능력치", null, x, ColY, w, _t, 20);
            float h = Bottom - CardY;
            Transform c = Ui.Card(_content, "CampDrills", x, CardY, w, h, _t).transform;
            const float noteH = 44f;
            Ui.Label(c, "Note", "막대 = 지금 능력치(강조색) + 캠프에서 오를 몫(보조 강조색). 3칸을 모두 한 능력치 특훈에 몰면 그 능력치가 크게 오릅니다.",
                18f, h - 14f - noteH, w - 36f, noteH, 14, _t.Sub);
            if (me == null) return;
            var rows = Enumerable.Range(0, RatingIds.Count).Where(i => exp[i] > 0).OrderByDescending(i => gains[i]).ThenByDescending(i => exp[i]).ToList();
            RectTransform list = Kit.Scroll(c, "GainList", 18f, 14f, w - 36f, h - 28f - noteH - 10f, rows.Count * GainRowH, _t);
            float lw = list.sizeDelta.x;
            for (int r = 0; r < rows.Count; r++) GainRow(list, me, (RatingId)rows[r], gains[rows[r]], r * GainRowH, lw);
        }

        private void GainRow(Transform c, Player me, RatingId id, int gain, float y, float w)
        {
            int from = me.Ratings[id], to = Mathf.Min(RatingIds.Max, from + gain);
            Kit.Divider(c, $"GainLine {id}", 0f, y, w, _t);
            Ui.Label(c, $"GainName {id}", Labels.Rating(id), 0f, y, 130f, GainRowH, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            const float valueW = 150f;
            float barX = 144f, barW = w - barX - valueW - 14f;
            Ui.Rect(c, $"GainTrack {id}", barX, y + GainRowH / 2f - 6f, barW, 12f, _t.Line2, 6);
            Ui.Rect(c, $"GainNow {id}", barX, y + GainRowH / 2f - 6f, barW * from / 100f, 12f, _t.Accent, 6);
            if (to > from) Ui.Rect(c, $"GainAdd {id}", barX + barW * from / 100f, y + GainRowH / 2f - 6f, barW * (to - from) / 100f, 12f, _t.Me, 6);
            string value = to > from ? $"{from} → {to}" : $"{from} <size=14>게이지 +</size>";
            Ui.Label(c, $"GainValue {id}", value, w - valueW, y, valueW, GainRowH, 29, to > from ? _t.Text : _t.Sub, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        // ③ 캠프가 끝나면: 훈련 분량 · 예상 종합, 아래 캠프 시작 버튼
        private void Summary(Player me, int[] gains, int days)
        {
            float x = _right - RightW;
            Kit.Head(_content, "SummaryHead", "③ 캠프가 끝나면", null, x, ColY, RightW, _t, 20);
            const float buttonH = 68f;
            float h = Bottom - buttonH - 5f - 14f - CardY;
            Image card = Ui.Card(_content, "CampSummary", x, CardY, RightW, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            float w = RightW - 36f;
            int dayEq = days * GameGrowth.WinterCampPct / 100;
            int before = me?.DisplayOvr ?? 0, after = before;
            if (me != null)
            {
                int[] values = me.Ratings.ToArray();
                for (int i = 0; i < values.Length; i++) values[i] = Mathf.Min(RatingIds.Max, values[i] + gains[i]);
                after = Ovr.Scale(Ovr.At(new Ratings(values), me.Primary));
            }
            Kit.Tile(c, "Amount", "훈련 분량", $"{dayEq}일치", 18f, 14f, w, 92f, _t, 45);
            Kit.Tile(c, "Ovr", "예상 종합", after > before ? $"{before} → {after}" : before.ToString(), 18f, 114f, w, 92f, _t, 45, valueColor: after > before ? _t.GoodText : (Color?)null);
            string age = me == null ? "" : $" · {me.Age}세 성장 배율 ×{P.GrowthAgePct / 100.0:0.##}";
            Ui.Label(c, "Next", $"{days}일 × {GameGrowth.WinterCampPct / 100}배 · 약 {dayEq / 2}경기 분량{age} · 경기가 없는 날에도 훈련 경험치가 하루씩 쌓입니다. 캠프가 끝나면 휴식기 뒤 첫 경기로 이어집니다.",
                18f, 222f, w, 110f, 14, _t.Sub);
            Kit.Primary(_content, "StartCamp", days > 0 ? $"캠프 시작 · {days}일 진행" : "내 선수 홈으로", x, Bottom - buttonH - 5f, RightW, buttonH, _t, StartCamp, 22);
        }
    }
}
