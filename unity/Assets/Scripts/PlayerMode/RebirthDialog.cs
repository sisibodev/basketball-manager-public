using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 환생 신인 알림 (확정 시안 B안 P56RebirthB · P56RebirthGolden2, 2026-11-16): 명예의 전당 선수가 19세 신인으로 드래프트에 나왔다.
    // 먹색 창 하나에 소식 · 금색 테두리 이름 칸 · 지명 팀 띠(지명한 팀 색) · 숫자 칸 4개 · 물려받은 스킬 · 명예의 전당 보기 · 확인.
    // 여러 명이 돌아오면(황금 세대) 한 명씩 차례로: 오른쪽 위 "1 / 2" + 점, 마지막 선수만 "확인", 나머지는 "다음 선수 ▶".
    // 창 색은 팀과 상관없는 고정 색(FixedPalette). 팀 색은 지명 팀 띠에만
    public static class RebirthDialog
    {
        private const float W = 940f, Pad = 48f, Top = 40f;
        private const float NameH = 154f, BandH = 104f, StatH = 104f, ChipH = 36f, ChipRowGap = 8f, ButtonH = 64f;
        private const float GapBand = 24f, Gap = 28f;
        private const float MarkSize = 76f, BandPadX = 28f, BandGap = 18f;
        private const int TeamFont = 38, TeamFontTwoLines = 32;
        private static readonly Color Muted = Theme.Hex("#C9CBD0");
        private static readonly Color DotOff = Theme.Hex("#4A4E57");
        private static readonly Color Shade = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.66f);
        private static readonly Color WindowEdge = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color WindowShadow = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color TextShadow = new Color(0f, 0f, 0f, 0.6f);

        public static void Draw(Transform parent, PlayerCareerSession p, Player rookie, Theme t, Action confirm, Action hall)
        {
            Image shade = Ui.Rect(parent, "RebirthShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            float w = W - Pad * 2f;
            int skillRows = SkillRows(rookie, w - 150f);
            float skillsH = skillRows * ChipH + (skillRows - 1) * ChipRowGap;
            float h = Top + 72f + 18f + NameH + GapBand + BandH + Gap + 30f + Gap + StatH + Gap + skillsH + Gap + ButtonH + Top;
            Image window = Ui.Rect(parent, "RebirthDialog", (Ui.Reference.x - W) / 2f, (Ui.Reference.y - h) / 2f, W, h, FixedPalette.Ink, Kit.CardRadius);
            Kit.Drop(window, WindowShadow, 8f);
            Ui.Border(window, WindowEdge);
            Transform d = window.transform;

            HallEntry entry = HallOfFame.EntryOf(p.League, rookie)
                ?? p.League.HallOfFame.LastOrDefault(e => e.Reborn && e.FirstName == rookie.FirstName && e.LastName == rookie.LastName);
            Team team = p.League.TeamOf(rookie.Id);
            (int index, int count) = Order(p, rookie);
            bool golden = count > 1;

            float y = Top;
            Ui.Label(d, "Eyebrow", golden ? "오프시즌 드래프트 소식 · 황금 세대" : "오프시즌 드래프트 소식", Pad, y, w - 200f, 24f, 17, Muted);
            Ui.Label(d, "Title", golden ? $"전설 {count}명이 신인으로 돌아왔습니다" : "전설이 신인으로 돌아왔습니다",
                Pad, y + 28f, w - 200f, 44f, 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (golden) Pager(d, index, count);
            y += 72f + 18f;
            NameBox(d, rookie, entry, Pad, y, w);
            y += NameH + GapBand;
            TeamBand(d, t, team, p.DraftSlotOf(rookie.Id), Pad, y, w);
            y += BandH + Gap;
            Ui.Label(d, "Body", $"그때의 주특기와 스킬을 그대로 타고난 {rookie.Age}세 신인입니다.", Pad, y, w, 30f, 19, Color.white, TextAnchor.MiddleLeft);
            y += 30f + Gap;
            Stats(d, rookie, entry, Pad, y, w);
            y += StatH + Gap;
            Skills(d, rookie, Pad, y, w);

            float by = h - Top - ButtonH;
            bool last = index >= count - 1;
            FixedButtons.Gold(d, "RebirthConfirm", last ? "확인" : "다음 선수 ▶", W - Pad - 220f, by, 220f, ButtonH, () => confirm(), 22);
            FixedButtons.Outline(d, "RebirthHall", "명예의 전당 보기", W - Pad - 220f - 12f - 230f, by, 230f, ButtonH, () => hall(),
                Color.clear, Color.white, Color.white, 2f, 20);
        }

        // 이번 오프시즌에 돌아온 신인 중 몇 번째인지 (0부터)와 모두 몇 명인지 (리그에서 찾을 수 있는 선수만)
        internal static (int index, int count) Order(PlayerCareerSession p, Player rookie)
        {
            List<int> ids = p.RebornIds.Where(id => id == rookie.Id || p.League.FindPlayer(id) != null).ToList();
            int index = ids.IndexOf(rookie.Id);
            if (index < 0) return (0, 1);
            return (index, ids.Count);
        }

        // 오른쪽 위 "1 / 2"(금색 숫자) + 점 (지금 선수만 금색)
        private static void Pager(Transform d, int index, int count)
        {
            const float dot = 12f, dotGap = 8f;
            float dotsW = count * dot + (count - 1) * dotGap;
            float right = W - Pad, top = 44f;
            for (int i = 0; i < count; i++)
            {
                Ui.Circle(d, $"PagerDot {i}", right - dotsW + i * (dot + dotGap), top + 9f, dot, i == index ? FixedPalette.Gold : DotOff, "", 1);
            }
            Ui.Label(d, "Pager", $"{index + 1} / {count}", right - dotsW - 14f - 90f, top, 90f, 30f, 24, FixedPalette.Gold, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        // 돌아온 선수 이름 칸: 금색 테두리 3, 이름 금색 (팀 마크는 아래 지명 팀 띠로), 아래 한 줄에 그때의 커리어
        private static void NameBox(Transform d, Player rookie, HallEntry entry, float x, float y, float w)
        {
            Image box = Ui.Rect(d, "RebornName", x, y, w, NameH, FixedPalette.InkCell, Kit.CardRadius);
            Ui.Border(box, FixedPalette.Gold, 3f);
            Transform b = box.transform;
            float tw = w - 56f;
            Ui.Label(b, "Head", entry != null && entry.Legend ? "구단 전설에서 돌아온 선수" : "명예의 전당에서 돌아온 선수", 28f, 16f, tw, 22f, 16, Muted);
            Text name = Ui.Label(b, "Name", entry?.KoreanName ?? rookie.KoreanName, 28f, 38f, tw, 66f, 54, FixedPalette.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(b, "Past", Career(entry), 28f, 116f, tw, 22f, 15, Muted);   // 이름과 조금 띄운다 (104 → 116, 칸 높이 140 → 154)
        }

        // 지명 팀 띠: 이름 칸과 같은 폭, 지명한 팀의 주색 → 보조색. "지명 팀 ▶" · 팀 마크 · 팀 이름 · 오른쪽 "1라운드 3순위 지명"
        private static void TeamBand(Transform d, Theme t, Team team, DraftSlot? slot, float x, float y, float w)
        {
            RectTransform band = Ui.Box(d, "DraftBand", x, y, w, BandH);
            if (team == null)
            {
                Ui.Rect(band, "Fill", 0f, 0f, w, BandH, FixedPalette.InkCell, Kit.CardRadius);
                Ui.Label(band, "NoTeam", "아직 팀을 찾지 못했습니다", BandPadX, 0f, w - BandPadX * 2f, BandH, 20, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
                return;
            }
            (Color main, Color secondary) = TeamAccents.Pair(team.Identity, t);
            float solid = Mathf.Round(w * 0.4f);   // 시안: 0~40% 주색, 그 뒤 보조색으로
            SlantGraphic.Add(band, "FillMain", 0f, 0f, solid + 1f, BandH, main, main, 0f, false, Kit.CardRadius);
            SlantGraphic.Add(band, "FillBlend", solid, 0f, w - solid, BandH, secondary, main, 0f, true, Kit.CardRadius);

            float cx = BandPadX;
            Text head = Shadowed(Ui.Label(band, "Head", "지명 팀 ▶", cx, 0f, 120f, BandH, 17, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold));
            cx += Kit.TextWidth(head.text, 17, FontStyle.Bold) + BandGap;
            Kit.Mark(band, "TeamMark", team.Identity, cx, (BandH - MarkSize) / 2f, MarkSize);
            cx += MarkSize + BandGap;

            string pick = PickLabel(slot);
            float pickW = pick.Length == 0 ? 0f : Kit.TextWidth(pick, 20, FontStyle.Bold) + 4f;
            if (pick.Length > 0)
                Shadowed(Ui.Label(band, "Pick", pick, w - BandPadX - pickW, 0f, pickW, BandH, 20, Color.white, TextAnchor.MiddleRight, FontStyle.Bold));
            float nameW = w - BandPadX - pickW - BandGap - cx;
            (string text, int size) = TeamNameLines(team.Identity, nameW);
            Text name = Shadowed(Ui.Label(band, "TeamName", text, cx, 0f, nameW, BandH, size, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold));
            name.lineSpacing = 0.95f;
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private static Text Shadowed(Text label)
        {
            Kit.Drop(label, TextShadow, 2f);
            return label;
        }

        // "1라운드 3순위 지명" (드래프트 결과에 없으면 빈 글)
        public static string PickLabel(DraftSlot? slot) => slot is DraftSlot s ? $"{s.Round}라운드 {s.PickInRound}순위 지명" : "";

        // 팀 이름: 한 줄(38)에 들어가면 한 줄, 아니면 도시 이름 뒤에서 끊어 두 줄(32) ("포틀랜드\n트레일블레이저스")
        internal static (string text, int size) TeamNameLines(TeamIdentity team, float width)
        {
            string name = team.KoreanName;
            bool fits = Kit.TextWidth(name, TeamFont, FontStyle.Bold) <= width;
            if (fits || team.CityKo.Length == 0 || team.NicknameKo.Length == 0) return (name, fits ? TeamFont : Kit.FitSize(name, TeamFont, 24, width));
            return ($"{team.CityKo}\n{team.NicknameKo}", TeamFontTwoLines);
        }

        // 나이 · 종합 · 잠재력 · 주특기 (주특기 칸이 조금 넓다)
        private static void Stats(Transform d, Player rookie, HallEntry entry, float x, float y, float w)
        {
            (string k, string v, bool words)[] rows =
            {
                ("나이", $"{rookie.Age}세", false), ("종합", rookie.DisplayOvr.ToString(), false), ("잠재력", rookie.DisplayPotential.ToString(), false),
                ("주특기", entry == null || entry.Strengths.Length == 0 ? "-" : Labels.Rating(entry.Strengths[0]), true),
            };
            float unit = (w - 30f) / 4.6f, cx = x;
            for (int i = 0; i < rows.Length; i++)
            {
                float cw = i == rows.Length - 1 ? unit * 1.6f : unit;
                Transform cell = Ui.Rect(d, $"Stat {i}", cx, y, cw, StatH, FixedPalette.InkCell, 12).transform;
                Ui.Label(cell, $"Key {i}", rows[i].k, 18f, 12f, cw - 36f, 20f, 15, Muted);
                Text v = Ui.Label(cell, $"Value {i}", rows[i].v, 18f, 36f, cw - 36f, 58f, rows[i].words ? 34 : 48, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold,
                    rows[i].words ? null : Kit.NumFont(rows[i].v));
                v.horizontalOverflow = HorizontalWrapMode.Overflow;
                cx += cw + 10f;
            }
        }

        // 물려받은 스킬 n개: 금색 칩
        private static void Skills(Transform d, Player rookie, float x0, float y0, float w)
        {
            Ui.Label(d, "SkillsHead", $"물려받은 스킬 {rookie.Skills.Count}개", x0, y0, 150f, ChipH, 16, Muted, TextAnchor.MiddleLeft);
            float x = x0 + 150f, y = y0;
            foreach (SkillId id in rookie.Skills)
            {
                string name = SkillCatalog.Get(id).Name;
                float tw = Kit.TextWidth(name, 17, FontStyle.Bold) + 32f;
                if (x + tw > x0 + w)
                {
                    x = x0 + 150f;
                    y += ChipH + ChipRowGap;
                }
                Kit.Tag(d, $"Skill {id}", name, x, y, FixedPalette.Gold, FixedPalette.OnGold, 17, ChipH);
                x += tw + 8f;
            }
        }

        private static int SkillRows(Player rookie, float w)
        {
            int rows = 1;
            float x = 0f;
            foreach (SkillId id in rookie.Skills)
            {
                float tw = Kit.TextWidth(SkillCatalog.Get(id).Name, 17, FontStyle.Bold) + 32f;
                if (x + tw > w && x > 0f)
                {
                    rows++;
                    x = 0f;
                }
                x += tw + 8f;
            }
            return rows;
        }

        // "시즌 2 은퇴 · 전성기 종합 97 · MVP 2회 · 14시즌", 구단 전설은 "시카고 불스 전설 · 전성기 종합 99 · MVP 5회 · 15시즌"
        // (명예의 전당 기록이 없으면 짧게)
        internal static string Career(HallEntry entry)
        {
            if (entry == null) return "명예의 전당 선수";
            string mvp = entry.Mvps > 0 ? $" · MVP {entry.Mvps}회" : "";
            string head = entry.Legend ? $"{entry.LastTeam} 전설" : $"시즌 {entry.RetiredSeason} 은퇴";
            string seasons = entry.Seasons > 0 ? $" · {entry.Seasons}시즌" : "";
            return $"{head} · 전성기 종합 {Ovr.ShownFromRules(entry.PeakOvr)}{mvp}{seasons}";
        }
    }
}
