using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 선수 홈 둘째 줄 "내 상태": 나(등번호 · 이름 · 종합) · 감독 평가 · 이번 시즌 평균 · 내 능력치
    public sealed partial class PlayerHomePage
    {
        private const float StatusPad = 20f;
        private const float RatingRowH = 31f;
        private const float GroupHeadH = 22f;

        // 능력치 묶음: 왼쪽 열 공격 → 신체, 오른쪽 열 수비 → 정신 (RatingId 순서 구간)
        private static readonly (string name, int from, int count, int col)[] RatingGroups =
        {
            ("공격", (int)RatingId.MidRange, 7, 0), ("수비", (int)RatingId.PerimeterD, 5, 1),
            ("신체", (int)RatingId.Speed, 4, 0), ("정신", (int)RatingId.IQ, 3, 1),
        };

        private void StatusColumn()
        {
            ColumnHead("StatusHead", "내 상태", null, Col2X, Col2W);
            float y = MeCard(CardTop);
            y = CoachCard(y + CardGap);
            y = SeasonCard(y + CardGap);
            RatingsCard(y + CardGap, Bottom - y - CardGap);
        }

        // ── 나 ──

        private float MeCard(float y)
        {
            const float h = 148f;
            Transform c = Ui.Card(_content, "Me", Col2X, y, Col2W, h, _t).transform;
            Player me = P.Me;
            if (me == null) return y + h;
            Team team = P.Team;
            Image ring = Ui.Circle(c, "Number", StatusPad, (h - 84f) / 2f, 84f, _t.TeamMain, "", 1);   // 등번호 원 테두리 = 팀 주 색 (팀 색 최소 규칙)
            Ui.Circle(ring.transform, "Fill", 3f, 3f, 78f, _t.Panel, P.Jersey.ToString(), 40, _t.Text);

            const float rightW = 130f;
            float tx = StatusPad + 84f + 18f, tw = Col2W - tx - StatusPad - rightW - 10f;
            Ui.Label(c, "Name", me.KoreanName, tx, 12f, tw, 46f, FitSize(me.KoreanName, 36, 24, tw, FontStyle.Bold), _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string build = P.Build == PlayerBuild.AllAround ? "" : $"{PlayerLabels.BuildName(P.Build)} · ";   // 포인트 분배로 만든 선수는 플레이 스타일이 없다
            string line = $"{PlayerLabels.PositionName(me.Primary)} · {build}{me.Age}세 · {me.HeightCm}cm · 프로 {P.Year}년 차";
            Text info = Ui.Label(c, "Line", line, tx, 58f, tw, 24f, FitSize(line, 15, 10, tw), _t.Sub, TextAnchor.MiddleLeft);
            info.horizontalOverflow = HorizontalWrapMode.Overflow;   // 한 줄 (두 줄이 되면 아래 팀 줄에 닿는다)
            // 팀 이름과 순위 · 승패는 두 줄로 (한 줄이면 길어져 오른쪽 '종합' 칸을 침범한다)
            if (team == null) Ui.Label(c, "Team", "무소속", tx, 84f, tw, 24f, 15, _t.Sub, TextAnchor.MiddleLeft);
            else
            {
                Kit.TeamName(c, "Team", team.Identity, team.Identity.KoreanName, tx, 84f, 24f, 15, _t.Sub, FontStyle.Normal, 20f, tw - 28f);
                string rank = RankLine(team);
                Ui.Label(c, "Rank", rank, tx, 110f, tw, 22f, FitSize(rank, 14, 12, tw), _t.Sub, TextAnchor.MiddleLeft);
            }

            int start = P.Data.OvrTrend.Count > 0 ? Ovr.Scale(P.Data.OvrTrend[0]) : me.DisplayOvr;
            int delta = me.DisplayOvr - start;
            float rx = Col2W - StatusPad - rightW;
            Ui.Label(c, "OvrHead", "종합", rx, 18f, rightW, 20f, 14, _t.Sub, TextAnchor.MiddleRight);
            Ui.Label(c, "Ovr", me.DisplayOvr.ToString(), rx, 36f, rightW, 74f, 72, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            string d = delta > 0 ? $"+{delta}" : delta < 0 ? $"−{-delta}" : "+0";
            Ui.Label(c, "OvrDelta", $"이번 시즌 {d}", rx, 110f, rightW, 20f, 14, delta > 0 ? _t.GoodText : delta < 0 ? _t.BadText : _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            return y + h;
        }

        // ── 감독 평가 ──

        private float CoachCard(float y)
        {
            const float h = 92f;
            Transform c = Ui.Card(_content, "Coach", Col2X, y, Col2W, h, _t).transform;
            string note = CoachNote(P.Me, P.Team);
            Text label = Ui.Label(c, "Text", note, StatusPad, 12f, Col2W - StatusPad * 2f, h - 24f, 17, _t.Text, TextAnchor.MiddleLeft);
            label.lineSpacing = 1.1f;
            if (Kit.TextWidth(note, 17) > (Col2W - StatusPad * 2f) * 2.6f) label.fontSize = 15;   // 세 줄이 넘으면 줄인다
            return y + h;
        }

        // 지금 선발 기준으로 주전 경쟁 상대를 알려 준다 (부상 중이면 결장 안내)
        private string CoachNote(Player me, Team team)
        {
            if (me == null) return "";
            if (team == null) return "소속 팀이 없습니다. 오프시즌에 새 팀을 찾습니다.";
            int injured = P.Season.InjuryGamesRemaining(me.Id);
            if (injured > 0 && Labels.SeasonOut(injured, Labels.GamesLeft(P.Season, team.Id))) return "부상으로 이번 시즌 복귀가 어렵습니다 (시즌 아웃). 쉬는 경기도 성장은 1/3만큼 이어집니다.";
            if (injured > 0) return $"부상으로 {injured}경기 결장 예정. 쉬는 경기도 성장은 1/3만큼 이어집니다.";
            string head = $"<color=#{PlayerUi.Hex(_t.Sub)}>감독 평가</color> · ";
            int[] lineup = StartingLineup.Pick(team.Roster, id => P.Season.InjuryGamesRemaining(id) == 0);
            if (lineup.Contains(me.Id)) return head + "<b>\"선발로 쓴다.\"</b> 출전 시간이 길수록 기록도 쌓입니다.";
            int slot = Mathf.Clamp((int)me.Primary, 0, lineup.Length - 1);
            Player rival = team.Roster.First(p => p.Id == lineup[slot]);
            return head + $"<b>\"종합 {rival.DisplayOvr + 1}이 되면 선발 경쟁이다.\"</b> 지금 주전 {rival.Primary} {rival.KoreanName} 종합 {rival.DisplayOvr}";
        }

        // ── 이번 시즌 평균 ──

        private float SeasonCard(float y)
        {
            const float h = 192f;
            Transform c = Ui.Card(_content, "Season", Col2X, y, Col2W, h, _t).transform;
            PlayerSeasonLine l = P.Me == null ? null : P.MySeasonLine;
            int g = l?.Games ?? 0;
            float w = Col2W - StatusPad * 2f;
            CardHead(c, $"{(P.ShowsPlayoffLine ? "플레이오프 평균" : "이번 시즌 평균")} · {g}경기", $"출전 {MinutesPerGame():0.0}분", StatusPad, 14f, w, _t.Text, _t.Sub);
            string Avg(int total) => g == 0 ? "-" : (total / (double)g).ToString("0.0");
            (string k, string v)[] cells =
            {
                ("득점", Avg(l?.Points ?? 0)), ("리바운드", Avg(l?.Reb ?? 0)), ("어시스트", Avg(l?.Ast ?? 0)),
                ("야투", l == null ? "-" : PlayerLabels.Pct(l.Fgm, l.Fga)), ("3점", l == null ? "-" : PlayerLabels.Pct(l.Tpm, l.Tpa)),
                ("자유투", l == null ? "-" : PlayerLabels.Pct(l.Ftm, l.Fta)), ("스틸", Avg(l?.Stl ?? 0)), ("블록", Avg(l?.Blk ?? 0)),
                ("턴오버", Avg(l?.Tov ?? 0)), ("+/−", PlusMinus(l, g)),
            };
            const int cols = 5;
            float cw = (w - (cols - 1) * 10f) / cols;
            for (int i = 0; i < cells.Length; i++)
            {
                float cx = StatusPad + i % cols * (cw + 10f), cy = 50f + i / cols * 69f;
                bool pm = cells[i].k == "+/−";
                Color value = !pm || l == null || g == 0 || l.PlusMinus == 0 ? _t.Text : l.PlusMinus > 0 ? _t.GoodText : _t.BadText;
                Transform cell = Ui.Box(c, $"Avg {cells[i].k}", cx, cy, cw, 60f);
                Ui.Label(cell, "Head", cells[i].k, 0f, 0f, cw, 18f, 13, _t.Sub);
                Ui.Label(cell, "Value", cells[i].v, 0f, 19f, cw, 38f, 29, value, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num).horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            return y + h;
        }

        // 경기당 +/− (내가 코트에 있을 때 팀 득실 차)
        private static string PlusMinus(PlayerSeasonLine l, int games)
        {
            if (l == null || games == 0) return "-";
            double v = l.PlusMinus / (double)games;
            return v > 0 ? $"+{v:0.0}" : v < 0 ? $"−{-v:0.0}" : "0.0";
        }

        // ── 내 능력치: 묶음 4개 · 두 열. 꼬리표 "훈련 중 · 팀 기조 · ▼ 감소 중", 내려가는 능력치는 빨간 막대 ──

        private void RatingsCard(float y, float h)
        {
            Transform c = Ui.Card(_content, "Ratings", Col2X, y, Col2W, h, _t).transform;
            Player me = P.Me;
            var ids = Enumerable.Range(0, RatingIds.Count).Select(i => (RatingId)i).ToList();
            int drops = me == null ? 0 : ids.Count(id => P.SeasonDrop(id) > 0);
            Ui.Label(c, "Head", "내 능력치", StatusPad, 14f, 100f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string down = drops > 0 ? $" · <color=#{PlayerUi.Hex(_t.Bad)}><b>▼ 감소 중 {drops}개</b></color>" : "";
            Ui.Label(c, "Help", $"막대 = 다음 +1까지 경험치 · ★ 강점 3개{down}", StatusPad + 96f, 14f, Col2W - StatusPad * 2f - 96f, 26f, 14, _t.Sub, TextAnchor.MiddleLeft);
            if (me == null) return;

            var strong = new HashSet<RatingId>(ids.OrderByDescending(id => me.Ratings[id]).ThenBy(id => id).Take(3));
            var trained = new HashSet<RatingId>(P.Drills.SelectMany(d => TrainingDrills.Get(d).Ratings));
            var style = new HashSet<RatingId>(StyleRatings());
            float colW = (Col2W - StatusPad * 2f - 26f) / 2f;
            var colY = new[] { 48f, 48f };
            foreach ((string name, int from, int count, int col) in RatingGroups)
            {
                float x = StatusPad + col * (colW + 26f), gy = colY[col];
                Ui.Label(c, $"Group {name}", name, x, gy, colW, 18f, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Rect(c, $"GroupLine {name}", x, gy + 19f, colW, 1f, _t.Line2);
                for (int i = 0; i < count; i++)
                {
                    var id = (RatingId)(from + i);
                    RatingRow(c, id, x, gy + GroupHeadH + i * RatingRowH, colW, strong.Contains(id), trained.Contains(id), style.Contains(id));
                }
                colY[col] = gy + GroupHeadH + count * RatingRowH + 6f;
            }
        }

        // 소속 팀 기조로 오르는 능력치 (무소속이면 없음)
        private IReadOnlyList<RatingId> StyleRatings()
        {
            Team team = P.Team;
            if (team == null) return new RatingId[0];
            return TrainingPlan.StyleRatingsFor(P.Season.TeamStyle(team.Id), P.Season.Options.RulesVersion);
        }

        // 한 줄: 이름(★ 강점) · 꼬리표 · 경험치 막대 · 값
        private void RatingRow(Transform c, RatingId id, float x, float y, float w, bool star, bool train, bool style)
        {
            int value = P.Me.Ratings[id];
            bool down = P.SeasonDrop(id) > 0;
            float barX = x + w - 26f - 6f - 44f;
            float tagRight = barX - 6f;
            if (down) tagRight -= RowTag(c, $"RatingDown {id}", "▼ 감소 중", tagRight, y, _t.Bad, Color.white, null) + 4f;
            else if (train) tagRight -= RowTag(c, $"RatingTrain {id}", "훈련 중", tagRight, y, _t.Panel2, _t.AccentText, _t.Marker) + 4f;
            else if (style) tagRight -= RowTag(c, $"RatingStyle {id}", "팀 기조", tagRight, y, _t.Panel2, _t.Sub, _t.Line2) + 4f;

            string name = star ? $"★ {Labels.Rating(id)}" : Labels.Rating(id);
            float nameW = tagRight - x;
            FontStyle fs = down ? FontStyle.Bold : FontStyle.Normal;
            Ui.Label(c, $"RatingName {id}", name, x, y, nameW, RatingRowH, FitSize(name, 15, 11, nameW, fs), _t.Text, TextAnchor.MiddleLeft, fs);

            // 값은 숫자로 보이니 막대는 경험치 게이지 (다음 +1까지, 99면 가득)
            IReadOnlyList<int> carry = P.Season.MyGrowthCarry;
            int i = (int)id;
            float gauge = value >= RatingIds.Max ? 1f : (i < carry.Count ? carry[i] : 0) / (float)(GameGrowth.ExpCost(value) * GameGrowth.ExpUnit);
            Ui.Bar(c, $"RatingBar {id}", barX, y + RatingRowH / 2f - 4f, 44f, 8f, gauge, _t.Line2, down ? _t.Bad : _t.Marker);
            Ui.Label(c, $"RatingValue {id}", value.ToString(), x + w - 26f, y, 26f, RatingRowH, 17, down ? _t.Bad : _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        // 능력치 줄 꼬리표: 오른쪽 끝을 right에 맞춘다. 폭을 돌려준다
        private static float RowTag(Transform c, string name, string text, float right, float y, Color fill, Color textColor, Color? border)
        {
            float w = Kit.TextWidth(text, 12, FontStyle.Bold) + 10f;
            const float h = 18f;
            Image tag = Ui.Rect(c, name, right - w, y + (RatingRowH - h) / 2f, w, h, fill, 4);
            if (border.HasValue) Ui.Border(tag, border.Value);
            Ui.Label(tag.transform, "Text", text, 0f, 0f, w, h, 12, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            return w;
        }
    }
}
