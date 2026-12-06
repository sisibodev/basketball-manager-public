using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Core;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 팀 감독 교체 · 기조 변경 알림 (확정 시안 P84All ① · ②, 2026-11-22): 새 시즌 첫 홈에 한 번.
    // 먹색 창 1000 × 800: 소식 · 제목 · 팀 띠(팀 색) · 감독 칸(교체면 둘, 기조만이면 하나) · 사유 · 기조 칸 둘 · 안내 두 줄 · [소속 팀 보기] [확인].
    // 창 색은 팀과 상관없는 고정 색(FixedPalette). 팀 색은 팀 띠에만
    public static class CoachChangeDialog
    {
        private const float W = 1000f, H = 800f, Pad = 48f, Top = 40f;
        private const float BandH = 92f, CellH = 124f, ArrowW = 48f, ButtonH = 64f, ButtonW = 220f;
        private const float MarkSize = 68f, BandPadX = 24f, BandGap = 16f, CellPadX = 22f, CellPadY = 16f, TagH = 28f;
        private static readonly Color Muted = Theme.Hex("#C9CBD0");
        private static readonly Color Shade = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.66f);
        private static readonly Color WindowEdge = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color WindowShadow = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color TextShadow = new Color(0f, 0f, 0f, 0.6f);

        public static string Title(CoachChange c) => c.Kind == CoachChangeKind.Fired ? "새 감독이 부임했습니다" : "감독이 팀 기조를 바꿨습니다";

        public static string BandTag(CoachChange c) => c.Kind == CoachChangeKind.Fired ? "감독 교체" : "기조 변경";

        // 사유 한 줄 (경질 사유 세 가지 · 기조만 바꿈)
        public static string Reason(CoachChange c)
        {
            if (c.Kind == CoachChangeKind.Adapted) return "지금 선수단에 더 잘 맞는 기조로 바꿨습니다.";
            switch (c.Reason)
            {
                case CoachFireReason.LosingSeasons: return "두 시즌 연속 부진해 구단이 감독을 바꿨습니다.";
                case CoachFireReason.LongTenureMissedPlayoffs: return "두 시즌 연속 플레이오프에 오르지 못해 구단이 감독을 바꿨습니다.";
                default: return "지난 시즌 플레이오프에 오르지 못해 구단이 감독을 바꿨습니다.";
            }
        }

        // 새 기조로 오르는 능력 · 더 이상 오르지 않는 능력 (두 기조에 같은 능력은 둘째 쪽에서 뺀다)
        public static (IReadOnlyList<RatingId> gained, IReadOnlyList<RatingId> lost) Ratings(CoachChange c, int rulesVersion)
        {
            IReadOnlyList<RatingId> now = TrainingPlan.StyleRatingsFor(c.NewStyle, rulesVersion);
            IReadOnlyList<RatingId> before = TrainingPlan.StyleRatingsFor(c.OldStyle, rulesVersion);
            return (now, before.Where(id => !now.Contains(id)).ToList());
        }

        // 안내 첫 줄 (능력 이름만 금색 굵게): "이번 시즌부터 경기에 뛰면 외곽 수비 · 골밑 수비가 함께 오릅니다."
        public static string GainLine(IReadOnlyList<RatingId> gained)
        {
            if (gained.Count == 0) return "이번 시즌 팀 기조로 함께 오르는 능력은 없습니다.";
            string names = string.Join(" · ", gained.Select(Labels.Rating));
            string particle = Josa.Of(names, "이", "가").Substring(names.Length);
            return $"이번 시즌부터 경기에 뛰면 <b><color=#{PlayerUi.Hex(FixedPalette.Gold)}>{names}</color></b>{particle} 함께 오릅니다.";
        }

        // 안내 둘째 줄 (없으면 빈 글): "드리블 · 패스는 더 이상 팀 기조로 오르지 않습니다."
        public static string LostLine(IReadOnlyList<RatingId> lost) =>
            lost.Count == 0 ? "" : $"{Josa.Of(string.Join(" · ", lost.Select(Labels.Rating)), "은", "는")} 더 이상 팀 기조로 오르지 않습니다.";

        public static void Draw(Transform parent, PlayerCareerSession p, CoachChange change, Theme t, Action confirm, Action openTeam)
        {
            Image shade = Ui.Rect(parent, "CoachChangeShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Image window = Ui.Rect(parent, "CoachChangeDialog", (Ui.Reference.x - W) / 2f, (Ui.Reference.y - H) / 2f, W, H, FixedPalette.Ink, Kit.CardRadius);
            Kit.Drop(window, WindowShadow, 8f);
            Ui.Border(window, WindowEdge);
            Transform d = window.transform;
            float w = W - Pad * 2f;
            bool fired = change.Kind == CoachChangeKind.Fired;

            float y = Top;
            Ui.Label(d, "Eyebrow", $"시즌 {p.League.SeasonNumber} 시작 · 소속 팀 소식", Pad, y, w, 24f, 17, Muted);
            Ui.Label(d, "Title", Title(change), Pad, y + 26f, w, 48f, 38, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 26f + 48f + 20f;
            Team team = change.TeamId >= 0 && change.TeamId < p.League.Teams.Count ? p.League.Teams[change.TeamId] : null;
            TeamBand(d, t, team, BandTag(change), Pad, y, w);
            y += BandH + 16f;

            string oldName = KoreanNames.Of(change.OldCoach), newName = KoreanNames.Of(change.NewCoach);
            if (fired)
            {
                Pair(d, "Coach", Pad, y, w, ("떠난 감독", oldName, $"{change.OldTenure}시즌 지휘"), ("새 감독", newName, "이번 시즌 부임"), null, null);
            }
            else Cell(d, "Coach", Pad, y, w, "감독", newName, Color.white, false, c => Ui.Label(c, "Sub", "감독은 그대로입니다", CellPadX, 84f, w - CellPadX * 2f, 24f, 16, Muted));
            y += CellH + 14f;

            Ui.Label(d, "Reason", Reason(change), Pad, y, w, 28f, 19, Muted);
            y += 28f + 14f;

            int rules = p.Season.Options.RulesVersion;
            (IReadOnlyList<RatingId> gained, IReadOnlyList<RatingId> lost) = Ratings(change, rules);
            Pair(d, "Style", Pad, y, w, ("지난 시즌 팀 기조", PlayerLabels.StyleName(change.OldStyle), ""), ("이번 시즌 팀 기조", PlayerLabels.StyleName(change.NewStyle), ""),
                c => RatingTags(c, "함께 오르던 능력", TrainingPlan.StyleRatingsFor(change.OldStyle, rules), FixedPalette.InkCell2, Color.white),
                c => RatingTags(c, "함께 오르는 능력", gained, FixedPalette.Gold, FixedPalette.OnGold));
            y += CellH + 16f;

            Ui.Label(d, "Gain", GainLine(gained), Pad, y, w, 30f, 19, Color.white).supportRichText = true;
            string lostLine = LostLine(lost);
            if (lostLine.Length > 0) Ui.Label(d, "Lost", lostLine, Pad, y + 30f, w, 30f, 19, Muted);

            float by = H - Top - ButtonH;
            FixedButtons.Gold(d, "CoachChangeConfirm", "확인", W - Pad - ButtonW, by, ButtonW, ButtonH, () => confirm(), 22);
            FixedButtons.Outline(d, "CoachChangeTeam", "소속 팀 보기", W - Pad - ButtonW * 2f - 12f, by, ButtonW, ButtonH, () => openTeam(),
                Color.clear, Color.white, Color.white, 2f, 20);
        }

        // 팀 띠: 팀 주색 → 보조색 (환생 창의 지명 팀 띠와 같은 방식). 마크 · 팀 이름 · 오른쪽 "감독 교체"
        private static void TeamBand(Transform d, Theme t, Team team, string tag, float x, float y, float w)
        {
            RectTransform band = Ui.Box(d, "TeamBand", x, y, w, BandH);
            float tagW = Kit.TextWidth(tag, 20, FontStyle.Bold) + 4f;
            if (team == null)
            {
                Ui.Rect(band, "Fill", 0f, 0f, w, BandH, FixedPalette.InkCell, Kit.CardRadius);
            }
            else
            {
                (Color main, Color secondary) = TeamAccents.Pair(team.Identity, t);
                float solid = Mathf.Round(w * 0.4f);
                SlantGraphic.Add(band, "FillMain", 0f, 0f, solid + 1f, BandH, main, main, 0f, false, Kit.CardRadius);
                SlantGraphic.Add(band, "FillBlend", solid, 0f, w - solid, BandH, secondary, main, 0f, true, Kit.CardRadius);
                Kit.Mark(band, "TeamMark", team.Identity, BandPadX, (BandH - MarkSize) / 2f, MarkSize);
                float nx = BandPadX + MarkSize + BandGap, nameW = w - BandPadX - tagW - BandGap - nx;
                string name = team.Identity.KoreanName;
                Text label = Shadowed(Ui.Label(band, "TeamName", name, nx, 0f, nameW, BandH, Kit.FitSize(name, 34, 24, nameW, FontStyle.Bold), Color.white,
                    TextAnchor.MiddleLeft, FontStyle.Bold));
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            Shadowed(Ui.Label(band, "Tag", tag, w - BandPadX - tagW, 0f, tagW, BandH, 20, Color.white, TextAnchor.MiddleRight, FontStyle.Bold));
        }

        private static Text Shadowed(Text label)
        {
            Kit.Drop(label, TextShadow, 2f);
            return label;
        }

        // 나란히 두 칸 + 가운데 금색 "→" (오른쪽 칸은 금색 테두리 3 · 금색 이름). 아래 줄은 글(sub) 또는 그리는 함수(bottom)
        private static void Pair(Transform d, string key, float x, float y, float w, (string label, string name, string sub) left, (string label, string name, string sub) right,
            Action<Transform> leftBottom, Action<Transform> rightBottom)
        {
            float cw = (w - ArrowW) / 2f;
            Cell(d, $"{key} Old", x, y, cw, left.label, left.name, Color.white, false,
                leftBottom ?? (c => Ui.Label(c, "Sub", left.sub, CellPadX, 84f, cw - CellPadX * 2f, 24f, 16, Muted)));
            Ui.Label(d, $"{key} Arrow", "→", x + cw, y, ArrowW, CellH, 28, FixedPalette.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Cell(d, $"{key} New", x + cw + ArrowW, y, cw, right.label, right.name, FixedPalette.Gold, true,
                rightBottom ?? (c => Ui.Label(c, "Sub", right.sub, CellPadX, 84f, cw - CellPadX * 2f, 24f, 16, Muted)));
        }

        // 칸 하나: 라벨 15 · 이름 30 굵게 · 아래 줄
        private static void Cell(Transform d, string name, float x, float y, float w, string label, string value, Color valueColor, bool gold, Action<Transform> bottom)
        {
            Image box = Ui.Rect(d, name, x, y, w, CellH, FixedPalette.InkCell, 14);
            if (gold) Ui.Border(box, FixedPalette.Gold, 3f);
            Transform c = box.transform;
            float iw = w - CellPadX * 2f;
            Ui.Label(c, "Label", label, CellPadX, CellPadY, iw, 20f, 15, Muted);
            Ui.Label(c, "Name", value, CellPadX, CellPadY + 22f, iw, 42f, Kit.FitSize(value, 30, 22, iw, FontStyle.Bold), valueColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            bottom(c);
        }

        // "함께 오르는 능력" + 꼬리표 (높이 28, 16 굵게). 능력이 없으면 "없음"
        private static void RatingTags(Transform c, string lead, IReadOnlyList<RatingId> ids, Color fill, Color text)
        {
            const float ty = 80f;
            float x = CellPadX;
            Ui.Label(c, "RatingsHead", lead, x, ty, 150f, TagH, 16, Muted, TextAnchor.MiddleLeft);
            x += Kit.TextWidth(lead, 16) + 12f;
            if (ids.Count == 0) Ui.Label(c, "Ratings", "없음", x, ty, 120f, TagH, 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            foreach (RatingId id in ids) x += Kit.Tag(c, $"Rating {id}", Labels.Rating(id), x, ty, fill, text, 16, TagH) + 8f;
        }
    }
}
