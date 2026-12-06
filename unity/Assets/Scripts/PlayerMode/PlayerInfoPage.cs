using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Replay;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 정보 (확정 시안 D01-15): 위 머리 한 줄(마크 · 이름 · 종합 · 계약 · 돌아가기), 왼쪽 능력치 + 스킬 칸,
    // 오른쪽 이번 시즌과 시즌별 기록(넘겨 보기). 기록은 커리어를 시작한 시즌부터 쌓인다
    public sealed partial class PlayerInfoPage : IPage
    {
        private const float PadX = 26f, TopY = 22f, BottomY = 1056f, Gap = 16f;
        private const float HeadH = 104f, LeftW = 560f;
        private const float RatingRowH = 30f, GroupHeadH = 23f, SkillH = 62f;
        private const int SkillEffectSize = 14, SkillEffectSmall = 12;
        private const float SeasonRowH = 44f, SeasonStep = 45f;

        // 능력치 묶음 (RatingId 순서: 공격 0~6, 수비 7~11, 신체 12~15, 정신 16~18)
        private static readonly (string name, int from, int count)[] Groups = { ("공격", 0, 7), ("수비", 7, 5), ("신체", 12, 4), ("정신", 16, 3) };

        private static readonly string[] SeasonHeads = { "시즌", "팀", "나이", "종합", "경기", "출전", "득점", "리바", "어시", "스틸", "블록", "야투%", "3점%", "자유투%" };
        private const int PointsColumn = 6;

        public void Render(Shell shell, RectTransform content)
        {
            Theme t = shell.T;
            Season season = shell.Session.Season;
            League league = season.League;
            Player p = league.FindPlayer(shell.ShownPlayerId);
            if (p == null && RetiredOf(shell, shell.ShownPlayerId) is RetiredPlayer gone)
            {
                RenderRetired(shell, content, t, league, gone);   // 은퇴해 리그를 떠난 선수: 커리어 요약 + 시즌별 기록
                return;
            }
            if (p == null && HallOf(league, shell.ShownPlayerId) is HallEntry hall)
            {
                RenderHall(shell, content, t, league, hall);   // 명예의 전당 (구단 전설 · 예전 은퇴 선수): 커리어 요약 + 주특기 · 스킬
                return;
            }
            if (p == null)
            {
                Kit.Secondary(content, "ClosePlayer", "◀ 돌아가기", Ui.Reference.x - PadX - 170f, TopY + 26f, 170f, 52f, t, shell.ClosePlayerInfo, 17);
                Ui.Label(content, "Missing", "선수를 찾을 수 없습니다.", PadX, 100f, 900f, 30f, 20, t.Sub);
                return;
            }
            Head(shell, content, t, league, p, AllStarMarks.CareerCount(league, p.Id, season.AllStars));
            float bodyY = TopY + HeadH + Gap;
            Abilities(content, t, p, PadX, bodyY, LeftW, BottomY - bodyY);
            float x = PadX + LeftW + Gap, w = Ui.Reference.x - PadX - x;
            float next = ThisSeason(content, t, season, p, x, bodyY, w);
            Seasons(content, t, league, p.Id, x, next + 12f, w, BottomY - next - 12f);
        }

        // 머리 한 줄: 팀 마크 · 이름과 소개 · 종합 · 계약 · 돌아가기. 올스타에 뽑힌 적이 있으면 이름 옆에 금색 꼬리표 "★ 올스타 N회"
        private static void Head(Shell shell, RectTransform content, Theme t, League league, Player p, int allStars)
        {
            float w = Ui.Reference.x - PadX * 2f;
            Image card = Ui.Card(content, "PlayerHead", PadX, TopY, w, HeadH, t);
            Ui.Border(card, t.Accent, 3f);
            Transform c = card.transform;
            Team team = league.TeamOf(p.Id);
            float tx = 22f;
            if (team != null)
            {
                Kit.Mark(c, "Badge", team.Identity, 22f, (HeadH - 76f) / 2f, 76f);
                tx = 22f + 76f + 22f;
            }
            string number = team == null ? "" : $" · #{JerseyNumbers.Assign(team.Roster)[p.Id]}";
            string teamName = team?.Identity.KoreanName ?? "소속 팀 없음";

            const float btnW = 170f, ovrW = 96f;
            Contract contract = league.Contracts.Of(p.Id);
            string contractText = contract == null ? "계약 없음" : $"{Labels.Money(contract.CurrentSalary)} · {Labels.Contract(contract, false)}";
            float contractW = Mathf.Max(140f, Kit.TextWidth(contractText, 22, FontStyle.Bold) + 32f);
            float bx = w - 22f - btnW, cx = bx - 22f - contractW, ox = cx - 22f - ovrW;
            Kit.Secondary(c, "ClosePlayer", "◀ 돌아가기", bx, (HeadH - 52f) / 2f, btnW, 52f, t, shell.ClosePlayerInfo, 17);
            Kit.Tile(c, "Contract", "계약", contractText, cx, 12f, contractW, HeadH - 24f, t);
            Kit.Tile(c, "Ovr", "종합", p.DisplayOvr.ToString(), ox, 12f, ovrW, HeadH - 24f, t, 43);

            float nameW = ox - 22f - tx;
            Ui.Label(c, "Name", p.KoreanName, tx, 14f, nameW, 50f, 38, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (allStars > 0) AllStarTag(c, p.KoreanName, allStars, tx, nameW);
            float sharedX = tx + Kit.TextWidth(p.KoreanName, 38, FontStyle.Bold) + 12f
                + (allStars > 0 ? Kit.TextWidth($"{AllStarStyle.StarMark} 올스타 {allStars}회", AllStarTagSize, FontStyle.Bold) + 24f : 0f);
            SharedTags.Draw(c, league, p.Id, sharedX, 14f + (50f - 30f) / 2f, 16, 30f);   // 작업 69: "{닉네임}의 선수"
            Ui.Label(c, "Sub", $"{p.Primary} · {p.Age}세 · {p.HeightCm}cm{number} · {teamName}{SharedTags.InfoSuffix(league, p.Id)}", tx, 64f, nameW, 24f, 16, t.Sub, TextAnchor.MiddleLeft);
        }

        // 2026-11-16 시안 P60Marks ⑤: 이름 바로 뒤 금색 꼬리표 (긴 이름이면 칸 오른쪽 끝에 맞춘다)
        private const int AllStarTagSize = 17;
        private const float AllStarTagH = 32f;

        private static void AllStarTag(Transform c, string name, int count, float x, float w)
        {
            string text = $"{AllStarStyle.StarMark} 올스타 {count}회";
            float tagW = Kit.TextWidth(text, AllStarTagSize, FontStyle.Bold) + 16f;
            float tagX = x + Mathf.Min(Kit.TextWidth(name, 38, FontStyle.Bold) + 12f, Mathf.Max(0f, w - tagW));
            AllStarStyle.GoldTag(c, "AllStarTag", text, tagX, 14f + (50f - AllStarTagH) / 2f, AllStarTagSize, AllStarTagH);
        }

        // 능력치 4묶음(2열) + 스킬 칸
        private static void Abilities(RectTransform content, Theme t, Player p, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Abilities", x, y, w, h, t).transform;
            Kit.Head(c, "RatingsHead", "능력치", null, 18f, 14f, w - 36f, t, 18);
            const float colGap = 28f, top = 50f;
            float colW = (w - 36f - colGap) / 2f;
            float row1 = Mathf.Max(GroupH(Groups[0].count), GroupH(Groups[1].count));
            float row2 = Mathf.Max(GroupH(Groups[2].count), GroupH(Groups[3].count));
            for (int g = 0; g < Groups.Length; g++)
            {
                float gx = 18f + g % 2 * (colW + colGap);
                float gy = top + (g < 2 ? 0f : row1 + 8f);
                RatingGroup(c, t, p, Groups[g], gx, gy, colW);
            }
            Skills(c, t, p.Skills, 18f, top + row1 + 8f + row2 + 14f, w - 36f);
        }

        private static float GroupH(int count) => GroupHeadH + count * RatingRowH;

        private static void RatingGroup(Transform c, Theme t, Player p, (string name, int from, int count) group, float x, float y, float w)
        {
            Ui.Label(c, $"Group {group.name}", group.name, x, y, w, 20f, 13, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(c, $"GroupLine {group.name}", x, y + 20f, w, 1f, t.Line2);
            const float barW = 60f, valueW = 28f, gap = 8f;
            for (int i = 0; i < group.count; i++)
            {
                var id = (RatingId)(group.from + i);
                int value = p.Ratings[id];
                float ry = y + GroupHeadH + i * RatingRowH;
                Ui.Label(c, $"Rating {id}", Labels.Rating(id), x, ry, w - barW - valueW - gap * 2f, RatingRowH, 15, t.Text, TextAnchor.MiddleLeft);
                Ui.Bar(c, $"RatingBar {id}", x + w - valueW - gap - barW, ry + 11f, barW, 8f, value / 99f, t.Line2, t.Accent);
                Ui.Label(c, $"RatingValue {id}", value.ToString(), x + w - valueW, ry, valueW, RatingRowH, 15, t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            }
        }

        // 스킬: 이름 + 효과 칸 2열
        private static void Skills(Transform c, Theme t, IReadOnlyList<SkillId> skills, float x, float y, float w)
        {
            Kit.Head(c, "SkillsHead", "스킬", skills.Count == 0 ? "없음" : $"{skills.Count}개", x, y, w, t, 18);
            const float gap = 8f;
            float cw = (w - gap) / 2f;
            for (int i = 0; i < skills.Count; i++)
            {
                SkillInfo info = SkillCatalog.Get(skills[i]);
                float sx = x + i % 2 * (cw + gap), sy = y + 36f + i / 2 * (SkillH + gap);
                Transform box = Ui.Rect(c, $"Skill {info.Id}", sx, sy, cw, SkillH, t.Panel2, 10).transform;
                Ui.Label(box, "Name", info.Name, 12f, 6f, cw - 24f, 22f, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                // 설명은 칸 안에: 한 줄에 들어가면 14, 아니면 12로 두 줄 (칸 높이는 그대로, 넘치면 칸 끝에서 자른다)
                bool oneLine = Kit.TextWidth(info.Effect, SkillEffectSize) <= cw - 24f;
                Text effect = Ui.Label(box, "Effect", info.Effect, 12f, 29f, cw - 24f, SkillH - 31f, oneLine ? SkillEffectSize : SkillEffectSmall, t.Sub, TextAnchor.UpperLeft);
                effect.verticalOverflow = VerticalWrapMode.Truncate;
                effect.lineSpacing = 0.95f;
            }
        }

        private static float ThisSeason(RectTransform content, Theme t, Season season, Player p, float x, float y, float w)
        {
            const float h = 136f, gap = 8f;
            Transform c = Ui.Card(content, "ThisSeason", x, y, w, h, t).transform;
            PlayerSeasonLine l = season.RegularSeasonStats.Find(p.Id);
            int g = l?.Games ?? 0;
            string Avg(int total) => g == 0 ? "-" : (total / (double)g).ToString("0.0");
            Kit.Head(c, "Head", "이번 시즌", $"시즌 {season.League.SeasonNumber} · {g}경기", 18f, 14f, w - 36f, t, 18);
            (string k, string v)[] cells =
            {
                ("득점", Avg(l?.Points ?? 0)), ("리바운드", Avg(l?.Reb ?? 0)), ("어시스트", Avg(l?.Ast ?? 0)),
                ("출전", g == 0 ? "-" : (l.TimeDs / 600.0 / g).ToString("0.0")), ("3점", l == null ? "-" : PlayerLabels.Pct(l.Tpm, l.Tpa)),
                ("+/-", g == 0 ? "-" : (l.PlusMinus > 0 ? "+" : "") + (l.PlusMinus / (double)g).ToString("0.0")),
            };
            float cw = (w - 36f - 5 * gap) / 6f;
            for (int i = 0; i < cells.Length; i++)
            {
                Kit.Tile(c, $"Season {cells[i].k}", cells[i].k, cells[i].v, 18f + i * (cw + gap), 50f, cw, 72f, t, 31);
            }
            return y + h;
        }

        private static void Seasons(RectTransform content, Theme t, League league, int playerId, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Seasons", x, y, w, h, t).transform;
            Kit.Head(c, "Head", "시즌별 기록", "시즌이 쌓이면 넘겨 볼 수 있습니다", 18f, 14f, w - 36f, t, 18);
            List<(SeasonSummary s, SeasonPlayerLine l)> rows = league.SeasonHistory.OrderByDescending(s => s.Year)
                .Select(s => (s, s.PlayerLine(playerId))).Where(r => r.Item2 != null).ToList();

            float tableW = w - 36f, listY = 86f, listH = h - listY - 46f;
            float rowW = rows.Count * SeasonStep > listH ? tableW - 14f : tableW;   // 스크롤 막대 자리
            float[] xs = SeasonXs(rowW, out float[] ws);
            for (int k = 0; k < SeasonHeads.Length; k++)
            {
                Ui.Label(c, $"Col {SeasonHeads[k]}", SeasonHeads[k], 18f + xs[k], 50f, ws[k], 30f, 13, t.Sub, k < 2 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, FontStyle.Bold);
            }
            Ui.Rect(c, "HeadLine", 18f, 80f, tableW, 2f, t.Line2);

            RectTransform list = Kit.Scroll(c, "SeasonList", 18f, listY, tableW, listH, rows.Count * SeasonStep, t);
            for (int i = 0; i < rows.Count; i++) SeasonRow(list, t, league, rows[i].s, rows[i].l, i, xs, ws, rowW);
            string note = rows.Count == 0 ? "아직 끝난 시즌 기록이 없습니다. 시즌이 끝날 때마다 여기에 쌓입니다." : "기록은 커리어를 시작한 시즌부터 쌓입니다. 그 전 기록은 없습니다. 평균은 정규 시즌 기준입니다.";
            Ui.Label(c, "Note", note, 18f, rows.Count == 0 ? 96f : h - 40f, w - 36f, 24f, 14, t.Sub);
        }

        private static void SeasonRow(Transform list, Theme t, League league, SeasonSummary s, SeasonPlayerLine l, int index, float[] xs, float[] ws, float rowW)
        {
            float ry = index * SeasonStep;
            Kit.Row(list, $"SeasonRow {s.Year}", 0f, ry, rowW, SeasonRowH, index, false, t);
            string[] cells =
            {
                $"시즌 {s.Year}", s.Team(l.TeamId)?.Name ?? "", l.Age.ToString(), Ovr.Scale(l.Ovr).ToString(), l.Games.ToString(),
                Avg(l.TimeDs / 600.0, l.Games), Avg(l.Points, l.Games), Avg(l.Reb, l.Games), Avg(l.Ast, l.Games), Avg(l.Stl, l.Games), Avg(l.Blk, l.Games),
                PlayerLabels.Pct(l.Fgm, l.Fga), PlayerLabels.Pct(l.Tpm, l.Tpa), PlayerLabels.Pct(l.Ftm, l.Fta),
            };
            for (int k = 0; k < cells.Length; k++)
            {
                string name = $"Row {s.Year} {SeasonHeads[k]}";
                if (k == 1 && l.TeamId >= 0 && l.TeamId < league.Teams.Count)
                {
                    // 팀 이름은 칸 폭에 맞춘다 (긴 이름이 옆 나이 칸에 겹치지 않게)
                    int size = Kit.FitSize(cells[k], 15, 11, ws[k] - 30f, FontStyle.Normal);
                    Kit.TeamName(list, name, league.Teams[l.TeamId].Identity, cells[k], xs[k], ry, SeasonRowH, size, t.Text, FontStyle.Normal, 22f, ws[k] - 30f);
                    continue;
                }
                bool strong = k == PointsColumn;
                Ui.Label(list, name, cells[k], xs[k], ry, ws[k], SeasonRowH, 15, strong ? t.Text : t.Sub,
                    k < 2 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, strong ? FontStyle.Bold : FontStyle.Normal);
            }
        }

        // 시즌 80 · 팀 2.6 몫 · 나머지 12칸 1 몫, 칸 사이 8, 줄 안쪽 여백 10 (팀 칸은 마크 + 긴 팀 이름이 들어가게)
        private const float TeamShare = 2.6f;

        private static float[] SeasonXs(float rowW, out float[] ws)
        {
            const float gap = 8f, pad = 10f, seasonW = 80f;
            float unit = (rowW - pad * 2f - gap * (SeasonHeads.Length - 1) - seasonW) / (TeamShare + 12f);
            ws = new float[SeasonHeads.Length];
            float[] xs = new float[SeasonHeads.Length];
            float x = pad;
            for (int k = 0; k < SeasonHeads.Length; k++)
            {
                ws[k] = k == 0 ? seasonW : k == 1 ? unit * TeamShare : unit;
                xs[k] = x;
                x += ws[k] + gap;
            }
            return xs;
        }

        private static string Avg(double total, int games) => games == 0 ? "-" : (total / games).ToString("0.0");
    }
}
