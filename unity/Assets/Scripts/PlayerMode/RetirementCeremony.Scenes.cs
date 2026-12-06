using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴식 장면 ① 은퇴 발표 · ② 커리어 숫자 · ③ 커리어 평가 (시안 P52Announce · P52Numbers · P52Grade, 크기 · 글은 gen_p52.py 그대로)
    public sealed partial class RetirementCeremony
    {
        private const float LeftX = 140f;
        private const float GradientStop = 0.42f;   // 바탕 그라데이션: 주 색 → (42%) 바탕 → 짙은 판
        private static readonly Color Ink26 = new Color(0f, 0f, 0f, 0.26f), Ink28 = new Color(0f, 0f, 0f, 0.28f), Ink30 = new Color(0f, 0f, 0f, 0.3f);

        // 팀 색 바탕: 팀 주 색(TeamMain) → t.Bg → t.Side 로 흐르는 그라데이션
        private static void TeamBackground(Transform b, Theme t)
        {
            float stop = Mathf.Round(Ui.Reference.x * GradientStop);
            SlantGraphic.Add(b, "BgFrom", 0f, 0f, stop + 1f, Ui.Reference.y, t.TeamMain, t.Bg, 0f, false);
            SlantGraphic.Add(b, "BgTo", stop, 0f, Ui.Reference.x - stop, Ui.Reference.y, t.Bg, t.Side, 0f, false);
        }

        // ① 은퇴 발표: 왼쪽 이름 · "은퇴" · 거쳐 온 팀, 오른쪽 아주 큰 등번호와 점수판 기울기의 보조 색 사선 두 줄
        private void Announce(Transform b, Theme t)
        {
            TeamBackground(b, t);
            float slant = Ui.Reference.y * ScoreBand.Slant / ScoreBand.Height;
            StripeGraphic.Add(b, "Stripe", 1080f, 0f, 26f, Ui.Reference.y, slant, t.Me, false);
            StripeGraphic.Add(b, "Stripe2", 1128f, 0f, 14f, Ui.Reference.y, slant, Alpha(t.Me, 0.5f), false);
            Ui.Label(b, "BigNumber", _jersey.ToString(), 400f, 60f, 1400f, 1000f, 900, t.Me, TextAnchor.UpperRight, FontStyle.Bold, Ui.Num);

            const float w = 1000f;
            Ui.Label(b, "When", $"시즌 {_e.LastSeasonNumber} 종료 · {_e.LastAge}세 · 프로 {_e.SeasonCount}년", LeftX, 250f, w, 34f, 26, t.MeHi, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Name", _name, LeftX, 290f, w, 210f, Fit(_name, 190, w), Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Retire", "은퇴", LeftX, 500f, w, 140f, 120, t.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            string position = _e.PositionName.Length > 0 ? _e.PositionName + " · " : "";
            Ui.Label(b, "Who", $"{position}등번호 {_jersey} · {_e.TeamCount}개 팀", LeftX, 660f, w, 34f, 26, t.SideText, TextAnchor.MiddleLeft);
            Path(b, LeftX, 722f);
        }

        // 거쳐 온 팀 칩: "마크 + 디트로이트 · 4시즌" → 화살표 → … (넘치면 "…")
        private void Path(Transform b, float x, float y)
        {
            const float h = 52f, maxRight = 1800f;
            float cx = x;
            for (int i = 0; i < _e.Stints.Count; i++)
            {
                (string abbr, int seasons) = _e.Stints[i];
                TeamIdentity team = TeamOf(_p, abbr);
                string text = $"{ShortName(team, abbr)} · {seasons}시즌";
                float cw = 6f + 40f + 10f + Kit.TextWidth(text, 18, FontStyle.Bold) + 18f;
                if (cx + cw > maxRight)
                {
                    Ui.Label(b, "PathMore", "…", cx, y, 40f, h, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                    return;
                }
                Image chip = Ui.Rect(b, $"Path {i}", cx, y, cw, h, Ink28, 26);
                Kit.Mark(chip.transform, "Mark", team, 6f, 6f, 40f);
                Ui.Label(chip.transform, "Text", text, 56f, 0f, cw - 56f, h, 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                cx += cw + 14f;
                if (i == _e.Stints.Count - 1) break;
                Ui.Label(b, $"PathArrow {i}", "→", cx, y, 24f, h, 22, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter);
                cx += 24f + 14f;
            }
        }

        // ② 커리어 숫자: 3×2 칸, 숫자는 0에서 세어 올라간다 (우승 · MVP 칸은 보조 색, 0회면 다른 숫자로 바뀐 칸)
        private void Numbers(Transform b, Theme t)
        {
            TeamBackground(b, t);
            Ui.Label(b, "Who", $"{_name} · 등번호 {_jersey}", LeftX, 130f, 1400f, 34f, 26, t.MeHi, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Title", $"{_e.SeasonCount}년의 기록", LeftX, 166f, 1400f, 104f, 84, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);

            const float gx = LeftX, gy = 330f, gw = 1640f, gap = 24f, ch = 250f, pad = 34f;
            float cw = (gw - gap * 2f) / 3f;
            for (int i = 0; i < _e.Cells.Count; i++)
            {
                CeremonyCell cell = _e.Cells[i];
                float cx = gx + i % 3 * (cw + gap), cy = gy + i / 3 * (ch + gap);
                Image box = Ui.Rect(b, $"Cell {i}", cx, cy, cw, ch, Ink26, 18);
                Ui.Rect(box.transform, "Edge", 9f, 0f, cw - 18f, 6f, t.Me);
                Ui.Label(box.transform, "Label", cell.Label, pad, 26f, cw - pad * 2f, 30f, 24, t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
                string final = cell.Value.ToString("N0");
                float unitW = cell.Unit.Length == 0 ? 0f : Kit.TextWidth(cell.Unit, 30, FontStyle.Bold) + 10f;
                int size = Fit(final, 150, cw - pad * 2f - unitW, FontStyle.Bold, Ui.Num);
                Text value = Ui.Label(box.transform, "Value", final, pad, 62f, cw - pad * 2f, 160f, size, cell.Accent ? t.Me : Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
                value.horizontalOverflow = HorizontalWrapMode.Overflow;
                _counters.Add((value, cell.Value));
                if (unitW <= 0f) continue;
                float ux = pad + Kit.TextWidth(final, size, FontStyle.Bold, Ui.Num) + 10f;   // 다 올라간 숫자 바로 뒤 (세는 동안 단위는 움직이지 않는다)
                Ui.Label(box.transform, "Unit", cell.Unit, ux, 162f, unitW, 40f, 30, t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
        }

        // ③ 커리어 평가: 왼쪽 등급 · 톤 문구 · 한 줄 평, 오른쪽 흰 칸에 레거시 점수 내역과 등급 사다리
        private void Grade(Transform b, Theme t)
        {
            TeamBackground(b, t);
            const float w = 900f;
            Ui.Label(b, "Head", "커리어 평가", LeftX, 190f, w, 34f, 26, t.MeHi, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "GradeName", _e.GradeName, LeftX, 226f, w, 250f, Fit(_e.GradeName, 230, w), t.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Tone", $"\"{_e.Tone}\"", LeftX, 480f, w, 60f, 44, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);

            const float boxY = 580f, padX = 26f;
            float textW = Kit.TextWidth(_e.OneLine, 30, FontStyle.Bold);
            bool wraps = textW > w - padX * 2f;
            float bw = wraps ? w : textW + padX * 2f, bh = wraps ? 124f : 80f;
            Image box = Ui.Rect(b, "OneLineBox", LeftX, boxY, bw, bh, Ink30, 14);
            Text line = Ui.Label(box.transform, "OneLine", _e.OneLine, padX, 0f, bw - padX * 2f, bh, 30, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            line.lineSpacing = 1.1f;
            Ui.Label(b, "OneLineNote", "선수 유형 · 가장 큰 업적 두 가지", LeftX, boxY + bh + 16f, w, 26f, 18, t.SideText, TextAnchor.MiddleLeft);
            ScoreCard(b, t, 1130f, 170f, 650f);
        }

        // 레거시 점수 칸: 총점(주 색) · 점수가 난 항목 한 줄씩 · 등급 여섯 칸 사다리 (내 등급만 주 색)
        private void ScoreCard(Transform b, Theme t, float x, float y, float w)
        {
            const float pad = 28f, headY = 24f, headH = 80f, rowH = 44f, ladderH = 62f;
            float rowsTop = headY + headH + 12f;
            float ladderY = rowsTop + _e.Items.Count * rowH + 18f;
            float h = ladderY + ladderH + 24f;
            Transform c = Ui.Card(b, "ScoreCard", x, y, w, h, t).transform;
            float iw = w - pad * 2f;
            Ui.Label(c, "ScoreHead", "레거시 점수", pad, headY, iw, headH, 24, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "ScoreTotal", _e.ScoreText, pad, headY, iw, headH, 76, t.Accent, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            for (int i = 0; i < _e.Items.Count; i++)
            {
                LegacyItem item = _e.Items[i];
                float ry = rowsTop + i * rowH;
                Ui.Rect(c, $"ScoreLine {i}", pad, ry, iw, 1f, t.Line);
                Ui.Label(c, $"ScoreItem {i}", item.Name, pad, ry, iw - 170f, rowH, 18, t.Text, TextAnchor.MiddleLeft);
                Ui.Label(c, $"ScoreCount {i}", item.Count, pad + iw - 170f, ry, 90f, rowH, 18, t.Sub, TextAnchor.MiddleRight);
                Ui.Label(c, $"ScorePoints {i}", item.PointsText, pad + iw - 80f, ry, 80f, rowH, 26, t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            }

            const float gap = 6f;
            int steps = CareerEvaluation.Ladder.Count;
            float lw = (iw - gap * (steps - 1)) / steps;
            for (int i = 0; i < steps; i++)
            {
                (CareerGrade grade, string rule) = CareerEvaluation.Ladder[i];
                bool mine = grade == _e.Grade;
                float lx = pad + i * (lw + gap);
                Ui.Rect(c, $"Ladder {i}", lx, ladderY, lw, 12f, mine ? t.Accent : t.Line, 6);
                Ui.Label(c, $"LadderName {i}", CareerEvaluation.NameOf(grade), lx, ladderY + 18f, lw, 20f, 14, mine ? t.Text : t.Sub, TextAnchor.UpperCenter,
                    mine ? FontStyle.Bold : FontStyle.Normal);
                Ui.Label(c, $"LadderRule {i}", rule, lx, ladderY + 40f, lw, 20f, 15, t.Sub, TextAnchor.UpperCenter, FontStyle.Normal, Kit.NumFont(rule));
            }
        }
    }
}
