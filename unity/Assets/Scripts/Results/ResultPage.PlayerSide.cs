using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;
using UImage = UnityEngine.UI.Image;

namespace Basketball.Unity.Results
{
    // 경기 요약 · 육성 모드 (확정 시안 D01-11)의 가운데 칸(경기 MVP 크게 + 양 팀 주요 선수)과 오른쪽 칸(경기 흐름)
    public sealed partial class ResultPage
    {
        private const float MvpBoxH = 164f;
        private const float MvpTileW = 86f, MvpTileGap = 8f;
        private const float TopRowH = 38f, GridHeadH = 30f;
        private const int MvpNameSize = 36, MvpNameMinSize = 22;
        private const float MvpMeTagRoom = 40f;   // 내 선수가 MVP면 이름 뒤에 붙는 "나" 꼬리표 자리

        // ── 가운데: 경기 MVP + 양 팀 주요 선수 ──

        private void MidCard(float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, "Mvp", x, y, w, h, _t).transform;
            float iw = w - In * 2f;
            MvpBox(c, In, InTop, iw, MvpBoxH);
            float ty = InTop + MvpBoxH + 14f;
            Ui.Label(c, "TopHead", "양 팀 주요 선수", In, ty, iw, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            ty += 34f;
            int[] sides = { _ours, 1 - _ours };
            for (int s = 0; s < sides.Length; s++) ty = TopTable(c, s, sides[s], In, ty, iw) + 12f;
        }

        private void MvpBox(Transform c, float x, float y, float w, float h)
        {
            // 경기 MVP 칸 (3안): 고른 칸 색 #FBF0D2 + 금색 테두리 (팀과 상관없는 고정 색)
            UImage box = Ui.Rect(c, "MvpBox", x, y, w, h, FixedPalette.PickedRow, 12);
            Ui.Border(box, FixedPalette.Gold, FixedPalette.PickedBorder);
            Transform b = box.transform;
            PlayerLine mvp = _sum.Mvp;
            _shell.AddPlayerLink(b, mvp.Player.Id, 0f, 0f, w, h);   // MVP 칸을 누르면 선수 정보
            TeamBox team = _sum.Result.Box(_sum.MvpSide);
            bool me = mvp.Player.Id == _shell.Player.MyId;
            const float pad = 18f;
            float tilesW = 3f * MvpTileW + 2f * MvpTileGap;
            float lw = w - pad * 2f - tilesW - 18f;

            string badge = _allStar ? "올스타 MVP" : "경기 MVP";
            Ui.Label(b, "MvpBadge", badge, pad, 12f, lw, 22f, 15, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            float bw = Kit.TextWidth(badge, 15, FontStyle.Bold) + 10f;
            string where = _allStar ? team.Team.Identity.KoreanName : "이긴 팀 1위";   // 올스타전: "동부 올스타"
            Ui.Label(b, "MvpScore", $"공헌도 {GameSummary.GameScoreTenths(mvp) / 10.0:0.0} · {where}", pad + bw, 12f, lw - bw, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            // 이름은 한 줄: 긴 이름(예: 샤루나스 마르치울리오니스)은 칸에 맞을 때까지 글자를 줄인다 (두 줄이 되면 위아래 줄에 겹친다)
            string name = mvp.Player.KoreanName;
            int nameSize = Kit.FitSize(name, MvpNameSize, MvpNameMinSize, me ? lw - MvpMeTagRoom : lw);
            var nameLabel = Ui.Label(b, "MvpName", name, pad, 36f, lw, 44f, nameSize, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            nameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (me) Kit.MeTag(b, pad + Mathf.Min(lw - 30f, Kit.TextWidth(name, nameSize, FontStyle.Bold) + 10f), 48f, _t);
            // 올스타전은 소속 팀 마크와 이름을 함께 (예: "C · 마이애미 히트 · 26분 · 야투 11/15")
            TeamIdentity club = _allStar ? ClubOf(mvp.Player.Id) : null;
            Kit.Mark(b, "MvpMark", club ?? team.Team.Identity, pad, 84f, 22f);
            string clubName = club == null ? "" : $"{club.KoreanName} · ";
            Ui.Label(b, "MvpLine", $"{mvp.Player.Primary} · {clubName}{mvp.TimeDs / 600}분 · 야투 {mvp.Fgm}/{mvp.Fga}", pad + 28f, 82f, lw - 28f, 26f, 15, _t.Sub,
                TextAnchor.MiddleLeft);

            (string k, string v) third = mvp.Ast >= mvp.Blk && mvp.Ast >= mvp.Stl ? ("어시", mvp.Ast.ToString())
                : mvp.Blk >= mvp.Stl ? ("블록", mvp.Blk.ToString()) : ("스틸", mvp.Stl.ToString());
            (string k, string v)[] tiles = { ("득점", mvp.Points.ToString()), ("리바", mvp.Reb.ToString()), third };
            for (int i = 0; i < tiles.Length; i++)
            {
                UImage tile = Ui.Rect(b, $"MvpTile {tiles[i].k}", w - pad - tilesW + i * (MvpTileW + MvpTileGap), 14f, MvpTileW, 90f, _t.Panel, 10);
                Ui.Label(tile.transform, "Label", tiles[i].k, 0f, 6f, MvpTileW, 18f, 13, _t.Sub, TextAnchor.MiddleCenter);
                Ui.Label(tile.transform, "Value", tiles[i].v, 0f, 24f, MvpTileW, 60f, 45, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            }
            string note = me ? "오늘 경기 최고의 선수는 나였습니다." : $"{mvp.Points}점 {mvp.Reb}리바운드 {mvp.Ast}어시스트로 {team.Team.Identity.KoreanName}의 승리를 이끌었습니다.";
            Ui.Label(b, "MvpNote", note, pad, 116f, w - pad * 2f, 36f, 15, _t.Text, TextAnchor.MiddleLeft);
        }

        // 한 팀의 주요 선수 표 (팀 마크 + 이름, 선수 | 기록). 다 그린 아래 y를 돌려준다
        private float TopTable(Transform c, int s, int side, float x, float y, float w)
        {
            TeamBox box = _sum.Result.Box(side);
            Kit.TeamName(c, $"TopTeam {s}", box.Team.Identity, box.Team.Identity.KoreanName, x, y, 26f, 15, _t.Text, FontStyle.Bold, 22f, w - 40f);
            y += 30f;
            float nameW = (w - 20f - 8f) / 2.1f, lineX = 10f + nameW + 8f;
            GridHead(c, $"TopHead {s}", new[] { ("선수", 10f, nameW), ("기록", lineX, w - lineX - 10f) }, x, y, w);
            y += GridHeadH + 1f;
            IReadOnlyList<PlayerLine> top = _sum.TopPerformers(side);
            for (int i = 0; i < top.Count; i++)
            {
                PlayerLine l = top[i];
                bool me = l.Player.Id == _shell.Player.MyId;
                bool mvp = l.Player.Id == _sum.Mvp.Player.Id;
                UImage row = Kit.Row(c, $"TopRow {s}-{i}", x, y, w, TopRowH, 0, me, _t);   // 줄마다 번갈아 칠하지 않는다 (내 줄만 강조)
                _shell.AddPlayerLink(row.transform, l.Player.Id, 0f, 0f, w, TopRowH);   // 줄을 누르면 선수 정보 (글자보다 먼저 그려 아래에 깐다)
                string name = l.Player.KoreanName + (mvp ? " · MVP" : "") + (me ? " (나)" : "");
                FontStyle style = me ? FontStyle.Bold : FontStyle.Normal;
                Ui.Label(row.transform, "Name", name, 10f, 0f, nameW, TopRowH, 16, _t.Text, TextAnchor.MiddleLeft, style);
                Ui.Label(row.transform, "Line", TopLine(l), lineX, 0f, w - lineX - 10f, TopRowH, 16, _t.Text, TextAnchor.MiddleLeft, style);
                y += TopRowH + 1f;
            }
            return y;
        }

        // 표 머리줄: 작은 굵은 글자 + 아래 굵은 선
        private void GridHead(Transform c, string name, (string head, float x, float w)[] cols, float x, float y, float w)
        {
            foreach ((string head, float cx, float cw) in cols)
            {
                Ui.Label(c, $"{name} {head}", head, x + cx, y, cw, GridHeadH, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(c, $"{name} Rule", x, y + GridHeadH - 2f, w, 2f, _t.Line2);
        }

        // ── 오른쪽: 경기 흐름 (쿼터별 점수, 점수 차 · 역전 · 동점, 주요 장면) ──

        private void FlowPanel(float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, "Flow", x, y, w, h, _t).transform;
            float iw = w - In * 2f;
            Ui.Label(c, "Head", "경기 흐름", In, InTop, iw, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float ty = QuarterGrid(c, In, InTop + 34f, iw) + 12f;
            ty = FlowTiles(c, In, ty, iw) + 12f;
            Moments(c, In, ty, iw, h - InTop);
        }

        private float QuarterGrid(Transform c, float x, float y, float w)
        {
            GameResult r = _sum.Result;
            int periods = r.Periods;
            const float teamW = 60f, gap = 8f;
            float col = Mathf.Min(46f, (w - 20f - teamW - gap * (periods + 1)) / (periods + 1));
            var heads = new List<(string head, float x, float w)>();
            for (int p = 1; p <= periods + 1; p++)
            {
                string head = p > periods ? "합계" : p <= 4 ? $"{p}Q" : $"OT{p - 4}";
                heads.Add((head, 10f + teamW + gap + (p - 1) * (col + gap), col));
            }
            GridHead(c, "QHead", heads.ToArray(), x, y, w);
            y += GridHeadH + 1f;
            TeamBox[] rows = { r.Box(_ours), r.Box(1 - _ours) };
            const float rowH = 28f;
            for (int i = 0; i < rows.Length; i++)
            {
                Transform row = Kit.Row(c, $"QRow {i}", x, y, w, rowH, 0, false, _t).transform;   // 줄 색 하나로
                Kit.Mark(row, $"QMark {i}", rows[i].Team.Identity, 10f, (rowH - 20f) / 2f, 20f);
                Ui.Label(row, $"QTeam {i}", ShortName(rows[i]), 36f, 0f, teamW - 26f + gap, rowH, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                IReadOnlyList<int> pts = rows[i].PeriodPoints;
                for (int p = 0; p < pts.Count && p < periods; p++)
                {
                    Ui.Label(row, $"Q{p + 1} {i}", pts[p].ToString(), heads[p].x, 0f, col, rowH, 15, _t.Text, TextAnchor.MiddleLeft);
                }
                Ui.Label(row, $"QTotal {i}", rows[i].Points.ToString(), heads[periods].x, 0f, col, rowH, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                y += rowH + 1f;
            }
            return y;
        }

        private float FlowTiles(Transform c, float x, float y, float w)
        {
            GameResult r = _sum.Result;
            string us = ShortName(r.Box(_ours)), them = ShortName(r.Box(1 - _ours));
            const float h = 66f, gap = 8f;
            float leadW = Mathf.Round(w * 0.5f);   // 두 팀 값이 한 줄에 들어가게 넓게
            float tw = (w - leadW - gap * 2f) / 2f;
            FlowTile(c, "Lead", "최대 점수 차", $"{us} +{_sum.BiggestLead(_ours)} · {them} +{_sum.BiggestLead(1 - _ours)}", x, y, leadW, h, 26);
            FlowTile(c, "LeadChanges", "역전", $"{_sum.LeadChanges}번", x + leadW + gap, y, tw, h, 29);
            FlowTile(c, "Ties", "동점", $"{_sum.Ties}번", x + leadW + gap + tw + gap, y, tw, h, 29);
            return y + h;
        }

        private void FlowTile(Transform c, string name, string label, string value, float x, float y, float w, float h, int size)
        {
            UImage tile = Ui.Rect(c, name, x, y, w, h, _t.Panel2, 12);
            Ui.Label(tile.transform, "Label", label, 12f, 7f, w - 24f, 18f, 13, _t.Sub, TextAnchor.MiddleLeft);
            Font font = Kit.NumFont(value);
            while (size > 14 && Kit.TextWidth(value, size, FontStyle.Bold, font) > w - 24f) size--;   // 넘치면 글자를 줄여 한 줄에
            UnityEngine.UI.Text v = Ui.Label(tile.transform, "Value", value, 12f, 26f, w - 24f, h - 30f, size, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, font);
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 주요 장면: 위에 가는 선을 두른 줄, 내 선수 장면은 굵게
        private void Moments(Transform c, float x, float y, float w, float bottom)
        {
            const float rowH = 56f;
            int myId = _shell.Player.MyId;
            foreach (KeyMoment m in _sum.Moments)
            {
                if (y + rowH > bottom) break;
                bool me = m.PlayerId == myId;
                Ui.Rect(c, $"Moment {m.Kind}", x, y, w, 1f, _t.Line);
                Ui.Label(c, $"MomentText {m.Kind}", m.Text, x, y + 1f, w, rowH - 1f, 16, _t.Text, TextAnchor.MiddleLeft, me ? FontStyle.Bold : FontStyle.Normal);
                y += rowH;
            }
            if (_sum.Moments.Count == 0) Ui.Label(c, "NoMoment", "큰 흐름 없이 끝난 경기", x, y, w, 30f, 16, _t.Sub);
        }
    }
}
