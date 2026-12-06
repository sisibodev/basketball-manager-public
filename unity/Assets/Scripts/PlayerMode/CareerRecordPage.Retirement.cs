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
    // 은퇴 (화면 전체, 확정 시안 D01-23 + 은퇴식 시안 P52Record): 위 머리 카드(등번호 · 이름과 등급 꼬리표 · 한 줄 평 · 레거시 점수/우승/플레이오프/최고 종합),
    // 왼쪽 통산 기록 · 기록과 수상(영구결번 · 명예의 전당 줄이 맨 위), 오른쪽 나이별 종합 · 시즌별 기록(스크롤),
    // 아래 왼쪽 "은퇴식 다시 보기", 오른쪽 "메인 메뉴" · "새 선수로 다시 시작".
    // 은퇴가 정해지면(OpenCeremony) 이 화면 위에 은퇴식(RetirementCeremony)을 먼저 띄우고, 끝나거나 건너뛰면 이 화면이 보인다
    public sealed partial class CareerRecordPage
    {
        private const float RetLeft = 26f, RetRight = 1894f, RetTop = 22f, RetBottom = 1056f, RetGap = 16f;
        private const float RetHeadH = 150f, RetFootH = 64f, RetTotalsH = 322f, RetChartH = 260f, AwardRowH = 40f;
        private const float ReplayW = 250f;

        private bool _ceremonyOpen;
        private int _ceremonyScene;

        // 지금 떠 있는 은퇴식 (없으면 null)
        public RetirementCeremony Ceremony { get; private set; }

        // 은퇴식을 처음 장면부터 띄운다 (다음에 그릴 때). 은퇴가 정해졌을 때 Shell이 부른다
        public void OpenCeremony()
        {
            _ceremonyOpen = true;
            _ceremonyScene = 0;
        }

        // [은퇴식 다시 보기]: ①부터 다시
        public void ReplayCeremony()
        {
            OpenCeremony();
            _shell?.Rebuild();
        }

        private void CloseCeremony()
        {
            _ceremonyOpen = false;
            _ceremonyScene = 0;
            Ceremony = null;
            _shell?.Rebuild();
        }

        private void RetirementView(Shell shell, RectTransform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows)
        {
            List<CareerSeasonLine> lines = rows.Select(r => r.line).ToList();
            CareerEvaluation e = RetirementCeremony.Evaluate(p);
            RetireHeader(content, p, rows, e, RetLeft, RetTop, RetRight - RetLeft, RetHeadH);
            float y = RetTop + RetHeadH + RetGap, footY = RetBottom - RetFootH, h = footY - RetGap - y;
            float rx = RetLeft + RightW + RetGap, rw = RetRight - rx;
            TotalsCard(content, lines, RetLeft, y, RightW, RetTotalsH);
            AwardRows(content, RetirementAwards(p, lines, e), RetLeft, y + RetTotalsH + StackGap, RightW, h - RetTotalsH - StackGap);
            Chart(content, rows, rx, y, rw, RetChartH);
            Table(content, rows, "위아래로 넘겨 보세요", rx, y + RetChartH + StackGap, rw, h - RetChartH - StackGap);

            Button replay = Ui.Button(content, "ReplayCeremony", "은퇴식 다시 보기", RetLeft, footY, ReplayW, RetFootH, new Color(1f, 1f, 1f, 0.06f), _t.BgText,
                Kit.ButtonRadius + 2, ReplayCeremony, fontSize: 21);
            Ui.Border(replay.targetGraphic, new Color(_t.BgText.r, _t.BgText.g, _t.BgText.b, 0.85f), 2f);
            const float newW = 360f;
            Kit.Primary(content, "NewPlayer", "새 선수로 다시 시작 ▶", RetRight - newW, footY, newW, RetFootH, _t, shell.RequestNewPlayer, 21);
            float titleW = Kit.TextWidth("메인 메뉴", 21, FontStyle.Bold) + 40f;
            Kit.Secondary(content, "ToTitle", "메인 메뉴", RetRight - newW - 12f - titleW, footY, titleW, RetFootH, _t, shell.ExitToTitle, 21);
            ShareFoot(content, p, e, RetRight - newW - 12f - titleW, footY);   // 작업 69: [서버에 올리기 ↑] (CareerRecordPage.Share.cs)

            Ceremony = _ceremonyOpen ? RetirementCeremony.Open(content, p, e, _ceremonyScene, i => _ceremonyScene = i, CloseCeremony) : null;
        }

        // 머리 카드: 등번호 동그라미, 맨 윗줄(시즌 · 나이 · 프로 연차 · 포지션 · 팀 수), 이름 + 등급 꼬리표, 한 줄 평 + 톤 문구, 오른쪽 숫자 칸 넷
        private void RetireHeader(Transform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows, CareerEvaluation e,
            float x, float y, float w, float h)
        {
            Image card = Ui.Card(content, "Career", x, y, w, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            Player me = p.Me;
            List<CareerSeasonLine> lines = rows.Select(r => r.line).ToList();
            CareerSeasonLine last = lines.Count == 0 ? null : lines[lines.Count - 1];
            int age = last?.Age ?? me?.Age ?? PlayerCareer.StartAge;
            CareerSeasonLine best = lines.Where(l => l.Ovr > 0).OrderByDescending(l => l.Ovr).ThenBy(l => l.Age).FirstOrDefault();
            int peakOvr = Ovr.Scale(best?.Ovr ?? me?.Ovr ?? 0);

            const float ring = 84f;
            float ry = (h - ring) / 2f;
            Ui.Circle(c, "NumberRing", 24f, ry, ring, _t.Accent, "", 1);
            Ui.Circle(c, "Number", 27f, ry + 3f, ring - 6f, _t.Panel, p.Jersey.ToString(), 40, _t.Text);

            (string k, string v)[] tiles =
            {
                ("레거시 점수", e.ScoreText), ("우승", $"{lines.Count(l => l.Champion)}회"), ("플레이오프 진출", $"{lines.Count(l => l.PlayoffGames > 0)}회"), ("최고 종합", peakOvr.ToString()),
            };
            const float tileW = 160f, tileH = 80f, tileGap = 8f;
            float tx = w - 24f - tiles.Length * tileW - (tiles.Length - 1) * tileGap;
            for (int i = 0; i < tiles.Length; i++)
            {
                bool legacy = i == 0;
                Image tile = Kit.Tile(c, $"Head {tiles[i].k}", tiles[i].k, tiles[i].v, tx + i * (tileW + tileGap), (h - tileH) / 2f, tileW, tileH, _t, 34,
                    valueColor: legacy ? _t.OnAccent : (Color?)null);
                if (!legacy) continue;
                tile.color = _t.Accent;   // 레거시 점수 칸은 주 색 채움 + 흰 글자로 강조
                Text label = tile.transform.Find("Label")?.GetComponent<Text>();
                if (label != null) label.color = new Color(_t.OnAccent.r, _t.OnAccent.g, _t.OnAccent.b, 0.9f);
            }

            float nx = 24f + ring + 22f, nw = tx - 22f - nx;
            int teams = lines.Select(l => l.TeamAbbr).Where(a => a.Length > 0).Distinct().Count();
            string pos = me == null ? "" : " · " + PlayerLabels.PositionName(me.Primary);
            Ui.Label(c, "Sub", $"시즌 {rows.Count} 종료 · {age}세 · 프로 {rows.Count}년{pos} · {teams}개 팀", nx, 10f, nw, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);

            const int nameSize = 49, tagSize = 24;
            const float tagH = 44f, tagGap = 18f;
            string name = $"{me?.KoreanName ?? "내 선수"} 은퇴";
            float tagW = Kit.TextWidth(e.GradeName, tagSize, FontStyle.Bold) + 16f;
            float nameW = Mathf.Min(Kit.TextWidth(name, nameSize, FontStyle.Bold) + 4f, nw - tagW - tagGap);
            Ui.Label(c, "Name", name, nx, 34f, nameW, 62f, nameSize, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tag(c, "GradeTag", e.GradeName, nx + nameW + tagGap, 34f + (62f - tagH) / 2f, _t.Me, _t.MeOn, tagSize, tagH);

            float lineW = Mathf.Min(Kit.TextWidth(e.OneLine, 18, FontStyle.Bold) + 2f, nw);
            Text oneLine = Ui.Label(c, "OneLine", e.OneLine, nx, 100f, lineW, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            oneLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(c, "Tone", $" · \"{e.Tone}\"", nx + lineW, 100f, Mathf.Max(0f, nw - lineW), 26f, 18, _t.Sub, TextAnchor.MiddleLeft);
        }

        // 은퇴 화면의 기록 · 수상: 영구결번 · 명예의 전당 헌액(굵게, 보조 색 점) → 정규 시즌 MVP → 나머지(우승 줄 바로 뒤에 파이널 MVP).
        // 받은 상 글 중 MVP · 플레이오프 MVP는 위의 모은 줄로 대신한다
        private static List<(string text, bool strong)> RetirementAwards(PlayerCareerSession p, List<CareerSeasonLine> lines, CareerEvaluation e)
        {
            var list = new List<(string text, bool strong)>();
            if (e.RetiredNumber != null)
            {
                TeamIdentity team = RetirementCeremony.TeamOf(p, e.RetiredNumber.TeamAbbr);
                list.Add(($"영구결번 · {team?.KoreanName ?? e.RetiredNumber.TeamAbbr} {p.Jersey}번", true));
            }
            if (e.HallInducted) list.Add(($"명예의 전당 헌액 (시즌 {e.LastSeasonNumber})", true));
            if (e.Mvps > 0) list.Add(($"정규 시즌 MVP {e.Mvps}회 (시즌 {string.Join(", ", e.MvpSeasons)})", false));
            string finals = e.FinalsMvps > 0 ? $"파이널 MVP {e.FinalsMvps}회 (시즌 {string.Join(", ", e.FinalsMvpSeasons)})" : null;

            string mvpName = SeasonAwards.Name(AwardKind.Mvp), finalsName = SeasonAwards.Name(AwardKind.PlayoffMvp);
            List<string> rest = AwardList(p, lines).Where(a =>
            {
                string n = CareerEvaluation.ParseAward(a).name;
                return n != mvpName && n != finalsName;
            }).ToList();
            int title = rest.FindIndex(a => a.StartsWith("우승 "));
            if (title < 0 && finals != null) list.Add((finals, false));
            for (int i = 0; i < rest.Count; i++)
            {
                list.Add((rest[i], false));
                if (i == title && finals != null) list.Add((finals, false));
            }
            return list;
        }

        // 통산 기록 6칸 (두 줄씩)
        private void TotalsCard(Transform content, List<CareerSeasonLine> lines, float x, float y, float w, float h)
        {
            Transform c = Card(content, "Totals", "통산 기록", null, x, y, w, h);
            int games = lines.Sum(l => l.Games), pts = lines.Sum(l => l.Points);
            (string k, string v)[] totals =
            {
                ("경기", games.ToString("N0")), ("통산 득점", pts.ToString("N0")), ("평균 득점", games == 0 ? "-" : (pts / (double)games).ToString("0.0")),
                ("통산 리바운드", lines.Sum(l => l.Reb).ToString("N0")), ("통산 어시스트", lines.Sum(l => l.Ast).ToString("N0")), ("3점 성공", lines.Sum(l => l.Tpm).ToString("N0")),
            };
            const float gap = 8f, tileH = 80f;
            float tw = (w - CardPadX * 2f - gap) / 2f;
            for (int i = 0; i < totals.Length; i++)
            {
                Kit.Tile(c, $"Total {totals[i].k}", totals[i].k, totals[i].v, CardPadX + i % 2 * (tw + gap), BodyTop + i / 2 * (tileH + gap), tw, tileH, _t, 34);
            }
        }

        // 기록 · 수상: 한 줄에 하나 (넘치면 스크롤). 굵은 줄(영구결번 · 명예의 전당)은 앞에 보조 색 점
        private void AwardRows(Transform content, List<(string text, bool strong)> awards, float x, float y, float w, float h)
        {
            Transform c = Card(content, "Awards", "기록 · 수상", "리그에 있는 것만", x, y, w, h);
            float lw = w - CardPadX * 2f;
            RectTransform list = Kit.Scroll(c, "AwardList", CardPadX, BodyTop, lw, h - BodyTop - CardPadY, awards.Count * AwardRowH, _t);
            for (int i = 0; i < awards.Count; i++)
            {
                (string text, bool strong) = awards[i];
                Ui.Rect(list, $"AwardLine {i}", 0f, i * AwardRowH, list.sizeDelta.x, 1f, _t.Line);
                float tx = 0f;
                if (strong)
                {
                    const float dot = 10f;
                    Ui.Circle(list, $"AwardDot {i}", 0f, i * AwardRowH + (AwardRowH - dot) / 2f, dot, _t.Me, "", 1);
                    tx = dot + 10f;
                }
                Ui.Label(list, $"Award {i}", text, tx, i * AwardRowH, list.sizeDelta.x - tx, AwardRowH, 16, _t.Text, TextAnchor.MiddleLeft,
                    strong ? FontStyle.Bold : FontStyle.Normal);
            }
        }
    }
}
