using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 오늘의 스타팅 선수 칸 (확정 시안 D07 · D08): 줄형 · 카드형 · 코트 포메이션 동그라미.
    // 오브젝트 이름은 "IntroRow {선수 id}", 그 바로 아래에 "Ovr"(종합) · "Cond"(경기 전 컨디션 %) · "CondIcon"
    public sealed partial class MyGameScreen
    {
        private enum IntroCell { Line, Card, Token }

        private const float IntroBandW = 10f;          // 팀 색 띠
        private const float IntroRingLineW = 5f;       // 팀 색 띠 옆 보조 색 선
        private const float IntroDotRing = 3f;         // 등번호 원 둘레 보조 색 테두리
        private const float TokenW = 260f, TokenDot = 108f, TokenRing = 6f, TokenTagGap = 14f, TokenTagH = 72f;

        // 포메이션 칸: 등번호 동그라미 가운데가 (cx, cy)
        private static Rect TokenRect(float cx, float cy) =>
            new Rect(cx - TokenW / 2f, cy - TokenDot / 2f, TokenW, TokenDot + TokenTagGap + TokenTagH);

        private void Five(Theme t, int side, IntroMotion motion, int order, System.Func<int, Rect> place, IntroCell cell, bool flip)
        {
            TeamBox box = Result.Box(side);
            List<Player> five = IntroStarters(side);
            Dictionary<int, int> numbers = JerseyNumbers.Assign(box.Lines.Select(l => l.Player).ToList());
            Color team = ScoreBand.TeamColors(box.Team.Identity, t).main;
            Color? ring = TeamAccents.Secondary(box.Team.Identity);   // 팀 색이 없으면 null (보조 색 선 · 테두리 없이 지금 모양)
            for (int i = 0; i < five.Count; i++)
            {
                Rect r = place(i);
                Player p = five[i];
                var info = new CellInfo
                {
                    Player = p, Line = IntroLineOf(box, p.Id), Number = numbers[p.Id], Slot = i, Team = team, Ring = ring, Me = p.Id == MyId, Flip = flip,
                    Ovr = IntroOvr(p), Hurt = IntroPain(p) > 0,
                };
                if (info.Me) IntroGlowFor(t, r, cell);
                RectTransform rect = cell switch
                {
                    IntroCell.Card => IntroCard(t, info, r),
                    IntroCell.Token => IntroToken(t, info, r),
                    _ => IntroLine(t, info, r),
                };
                Enter(rect, r, motion, order, i, cell == IntroCell.Token);
            }
        }

        private struct CellInfo
        {
            public Player Player;
            public PlayerLine Line;
            public int Number, Slot;
            public Color Team;
            public Color? Ring;   // 보조 색
            public bool Me, Flip;
            public int Ovr;      // 화면 종합 (통증이면 낮아진 값)
            public bool Hurt;    // 판 35 통증: 종합을 주황으로, 아래에 "통증 −N"

            // 통증으로 낮아진 종합 점수 ("통증 −4")
            public string PainNote => $"통증 {HomeAwayText.Minus}{Player.DisplayOvr - Ovr}";
            public Color OvrColor => Hurt ? HomeAwayText.PainOnDark : Color.white;

            // 컨디션은 경기 전 값 (경기는 이미 계산돼 있어 시즌의 현재 값은 경기 후다). 기록이 없으면 null
            public int? Condition => Line != null && Line.HasCondition ? Line.ConditionBeforeBp : (int?)null;
            // 본래 포지션이 아니라 오늘 맡은 자리 (슬롯 0~4 = PG~C). 센터가 둘 나와도 PF·C로 보인다
            public string Position => ((Position)Slot).ToString();
        }

        // 칸 바탕: 어두운 반투명 + 바깥 가장자리 팀 색 띠 (둥근 모서리 안으로 잘라 그린다). 내 칸은 금색 테두리.
        // 띠 옆에 보조 색 선 5px (확정 시안 P51SoftIntro · P51SoftStack: 좌우 배치는 띠 안쪽 옆, 위쪽 띠는 띠 아래)
        private Image CellBase(Theme t, CellInfo c, Rect r, bool topBand)
        {
            Image row = Ui.Rect(_intro, $"IntroRow {c.Player.Id}", r.x, r.y, r.width, r.height, IntroRowColor, 14);
            row.raycastTarget = false;
            Ui.Border(row, c.Me ? t.Me : IntroRowLine, c.Me ? 3f : 1f);
            Rect band = topBand ? new Rect(0f, 0f, r.width, IntroBandW) : new Rect(c.Flip ? r.width - IntroBandW : 0f, 0f, IntroBandW, r.height);
            Ui.Rect(row.transform, "Band", band.x, band.y, band.width, band.height, c.Team, 5).raycastTarget = false;   // 둥근 칸 모서리 안에 들도록 띠도 둥글게 (Mask를 쓰지 않는다)
            if (c.Ring.HasValue)
            {
                Rect line = topBand ? new Rect(0f, IntroBandW, r.width, IntroRingLineW)
                    : new Rect(c.Flip ? r.width - IntroBandW - IntroRingLineW : IntroBandW, 0f, IntroRingLineW, r.height);
                Ui.Rect(row.transform, "BandRing", line.x, line.y, line.width, line.height, c.Ring.Value).raycastTarget = false;
            }
            return row;
        }

        // 줄형: 포지션(금색) · 팀 색 동그라미 등번호 · 이름 · 컨디션 · 종합 (뒤집힌 줄은 거울처럼)
        private RectTransform IntroLine(Theme t, CellInfo c, Rect r)
        {
            const float pad = 20f, posW = 46f, dot = 54f, gap = 14f, ovrW = 74f, condW = 92f;
            Image row = CellBase(t, c, r, false);
            Transform p = row.transform;
            float w = r.width, h = r.height;
            bool flip = c.Flip;
            float X(float near, float width) => flip ? w - near - width : near;   // 띠 쪽에서 잰 x를 실제 x로

            float x = IntroBandW + pad;
            Ui.Label(p, "Pos", c.Position, X(x, posW), 0f, posW, h, 20, t.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            x += posW + gap;
            IntroNumberDot(p, c, X(x, dot), (h - dot) / 2f, dot, 26);
            x += dot + gap;
            float nameW = w - pad - ovrW - gap - condW - gap - x;
            NameWithTag(t, p, c, X(x, nameW), 0f, nameW, h, 27);

            TextAnchor ovrAlign = flip ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            if (c.Hurt)
            {
                // 통증 (확정 시안 P61Pain ② B안): 낮아진 종합을 주황으로, 그 아래 작은 글씨 "통증 −4"
                const float noteH = 16f, numH = 46f;
                float top = (h - numH - noteH) / 2f;
                Ui.Label(p, "Ovr", c.Ovr.ToString(), X(w - pad - ovrW, ovrW), top, ovrW, numH, 50, c.OvrColor, ovrAlign, FontStyle.Bold, Ui.Num);
                Text note = Ui.Label(p, "PainNote", c.PainNote, X(w - pad - ovrW - 20f, ovrW + 20f), top + numH, ovrW + 20f, noteH, 12, HomeAwayText.PainOnDark, ovrAlign, FontStyle.Bold);
                note.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            else Ui.Label(p, "Ovr", c.Ovr.ToString(), X(w - pad - ovrW, ovrW), 0f, ovrW, h, 50, Color.white, ovrAlign, FontStyle.Bold, Ui.Num);
            if (c.Condition.HasValue) ConditionInline(p, X(w - pad - ovrW - gap - condW, condW), 0f, condW, h, c.Condition.Value, 18, 20f, !flip);
            return row.rectTransform;
        }

        // 카드형: 위쪽 팀 색 띠, 포지션과 등번호, 이름, 종합과 컨디션 칸
        private RectTransform IntroCard(Theme t, CellInfo c, Rect r)
        {
            const float padX = 18f, top = IntroBandW + 12f, dot = 44f, bottom = 14f;
            Image row = CellBase(t, c, r, true);
            Transform p = row.transform;
            float w = r.width, h = r.height;
            Ui.Label(p, "Pos", c.Position, padX, top, 60f, dot, 21, t.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (c.Me)
            {
                float mx = padX + Kit.TextWidth(c.Position, 21, FontStyle.Bold) + 10f;
                float mw = Kit.MeTag(p, mx, top + (dot - 23f) / 2f, t, 15);
                // 오늘 제 포지션이 아닌 자리로 선발 (2026-11-18 사용자: "오늘 SF로 출전 (원래 PF)")
                if ((int)c.Player.Primary != c.Slot)
                    Ui.Label(p, "OwnPos", $"원래 {c.Player.Primary}", mx + mw + 8f, top, w - padX - dot - 8f - (mx + mw + 8f), dot, 15, IntroNote, TextAnchor.MiddleLeft);
            }
            IntroNumberDot(p, c, w - padX - dot, top, dot, 22);
            Ui.Label(p, "Name", c.Player.KoreanName, padX, top + dot + 4f, w - padX * 2f, 34f, 25, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(p, "OvrHead", "종합", padX, h - bottom - 74f, 80f, 18f, 13, IntroNote, TextAnchor.LowerLeft);
            Ui.Label(p, "Ovr", c.Ovr.ToString(), padX, h - bottom - 56f, 110f, 56f, 56, c.OvrColor, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            if (c.Hurt)
            {
                float nx = padX + Kit.TextWidth(c.Ovr.ToString(), 56, FontStyle.Bold, Ui.Num) + 8f;
                Ui.Label(p, "PainNote", c.PainNote, nx, h - bottom - 30f, 90f, 18f, 12, HomeAwayText.PainOnDark, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            if (c.Condition.HasValue) IntroConditionBox(p, r, c.Condition.Value);
            return row.rectTransform;
        }

        // 코트 포메이션: 등번호 동그라미(팀 색, 흰 테두리 · 내 선수는 금색) 아래 이름표 (이름 / 포지션 · 종합 · 컨디션)
        private RectTransform IntroToken(Theme t, CellInfo c, Rect r)
        {
            RectTransform cell = Ui.Box(_intro, $"IntroRow {c.Player.Id}", r.x, r.y, r.width, r.height);
            float dotX = (TokenW - TokenDot) / 2f;
            Image ring = Ui.Rect(cell, "Ring", dotX - TokenRing, -TokenRing, TokenDot + TokenRing * 2f, TokenDot + TokenRing * 2f, c.Me ? t.Me : Color.white);
            ring.sprite = Replay.Shapes.Circle;
            ring.raycastTarget = false;
            Kit.Drop(ring, new Color(0f, 0f, 0f, 0.4f), 9f);
            IntroNumberDot(cell, c, dotX, 0f, TokenDot, 56);
            TokenTag(t, cell, c);
            return cell;
        }

        private static void TokenTag(Theme t, Transform cell, CellInfo c)
        {
            const float tagY = TokenDot + TokenTagGap, icon = 16f;
            string pct = c.Condition.HasValue ? $"{Condition.Percent(c.Condition.Value)}%" : "";
            float meW = c.Me ? 8f + Kit.TextWidth("나", 15, FontStyle.Bold) + 16f : 0f;
            float nameW = Kit.TextWidth(c.Player.KoreanName, 22, FontStyle.Bold) + meW;
            float posW = Kit.TextWidth(c.Position, 17, FontStyle.Bold) + 2f;
            float ovrW = Kit.TextWidth(c.Ovr.ToString(), 28, FontStyle.Bold, Ui.Num) + 4f;
            float painW = c.Hurt ? Kit.TextWidth(c.PainNote, 12, FontStyle.Bold) + 6f : 0f;
            float condW = c.Condition.HasValue ? icon + 4f + Kit.TextWidth(pct, 15, FontStyle.Bold) + 4f : 0f;
            float infoW = posW + 10f + ovrW + painW + (c.Condition.HasValue ? 10f + condW : 0f);
            float tagW = Mathf.Max(nameW, infoW) + 28f;
            Image tag = Ui.Rect(cell, "Tag", (TokenW - tagW) / 2f, tagY, tagW, TokenTagH, new Color(IntroRowColor.r, IntroRowColor.g, IntroRowColor.b, 0.84f), 12);
            tag.raycastTarget = false;
            if (c.Me) Ui.Border(tag, t.Me, 2f);

            float nx = (TokenW - nameW) / 2f;
            Text name = Ui.Label(cell, "Name", c.Player.KoreanName, nx, tagY + 5f, nameW - meW + 4f, 30f, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (c.Me) Kit.MeTag(cell, nx + nameW - meW + 8f, tagY + 8.5f, t, 15);

            float ix = (TokenW - infoW) / 2f, iy = tagY + 37f;
            Ui.Label(cell, "Pos", c.Position, ix, iy, posW, 30f, 17, t.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            ix += posW + 10f;
            Ui.Label(cell, "Ovr", c.Ovr.ToString(), ix, iy, ovrW, 30f, 28, c.OvrColor, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            if (c.Hurt) Ui.Label(cell, "PainNote", c.PainNote, ix + ovrW + 2f, iy, painW, 30f, 12, HomeAwayText.PainOnDark, TextAnchor.MiddleLeft, FontStyle.Bold);
            ix += ovrW + painW + 10f;
            if (c.Condition.HasValue) ConditionInline(cell, ix, iy, condW, 30f, c.Condition.Value, 15, icon, false);
        }

        // 팀 색 동그라미 안 등번호 (숫자 글꼴). 보조 색이 있으면 주 색 채움 + 보조 색 테두리 3px
        private static void IntroNumberDot(Transform parent, CellInfo c, float x, float y, float size, int fontSize)
        {
            Image dot = Ui.Rect(parent, "Number", x, y, size, size, c.Ring ?? c.Team);
            dot.sprite = Replay.Shapes.Circle;
            dot.raycastTarget = false;
            if (c.Ring.HasValue)
            {
                Image fill = Ui.Rect(dot.transform, "Fill", IntroDotRing, IntroDotRing, size - IntroDotRing * 2f, size - IntroDotRing * 2f, c.Team);
                fill.sprite = Replay.Shapes.Circle;
                fill.raycastTarget = false;
            }
            Text label = Ui.Label(dot.transform, "Text", c.Number.ToString(), 0f, 0f, size, size, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            Ui.CenterOnGlyphs(label);
        }

        // 이름 + 내 칸이면 "나" 꼬리표 (뒤집힌 줄은 꼬리표가 이름 왼쪽)
        private static void NameWithTag(Theme t, Transform parent, CellInfo c, float x, float y, float w, float h, int size)
        {
            Ui.Label(parent, "Name", c.Player.KoreanName, x, y, w, h, size, Color.white, c.Flip ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            if (!c.Me) return;
            float nameW = Mathf.Min(w, Kit.TextWidth(c.Player.KoreanName, size, FontStyle.Bold));
            float tagW = Kit.TextWidth("나", 15, FontStyle.Bold) + 16f;
            float tx = c.Flip ? x + w - nameW - 10f - tagW : x + nameW + 10f;
            Kit.MeTag(parent, tx, y + (h - 23f) / 2f, t, 15);
        }

        // 컨디션 아이콘 + 경기 전 %. toEnd면 칸의 오른쪽 끝(종합 쪽)에 붙인다
        private static void ConditionInline(Transform parent, float x, float y, float w, float h, int bp, int size, float icon, bool toEnd)
        {
            ConditionTier tier = Condition.TierOf(bp);
            string pct = $"{Condition.Percent(bp)}%";
            float textW = Kit.TextWidth(pct, size, FontStyle.Bold) + 4f;
            float start = toEnd ? x + w - icon - 4f - textW : x;
            ConditionIcon.Draw(parent, "CondIcon", start, y + (h - icon) / 2f, icon, bp);
            Ui.Label(parent, "Cond", pct, start + icon + 4f, y, textW, h, size, IntroConditionText(tier), TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        private static Color IntroConditionText(ConditionTier tier) => Color.Lerp(ConditionIcon.ColorOf(tier), Color.white, 0.35f);

        private static readonly Color IntroConditionFill = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color IntroExhaustedFill = new Color(0.79f, 0.22f, 0.17f, 0.3f);

        // 카드 오른쪽 아래 상자: "컨디션" / 아이콘 + 88%. 탈진이면 붉게
        private static void IntroConditionBox(Transform c, Rect r, int bp)
        {
            const float boxW = 104f, boxH = 56f, margin = 14f, padX = 12f, icon = 18f;
            ConditionTier tier = Condition.TierOf(bp);
            Image box = Ui.Rect(c, "CondBox", r.width - margin - boxW, r.height - margin - boxH, boxW, boxH,
                tier == ConditionTier.Exhausted ? IntroExhaustedFill : IntroConditionFill, 10);
            box.raycastTarget = false;
            Transform b = box.transform;
            Ui.Label(b, "CondHead", "컨디션", padX, 6f, boxW - padX * 2f, 17f, 12, IntroNote, TextAnchor.MiddleRight);
            ConditionInline(b, padX, 24f, boxW - padX * 2f, 26f, bp, 20, icon, true);
        }

        // 내 칸 뒤에서 한 번 번쩍이는 금빛 (칸보다 12씩 크게). 처음에는 보이지 않는다
        private void IntroGlowFor(Theme t, Rect r, IntroCell cell)
        {
            const float spread = 12f;
            Image glow;
            if (cell == IntroCell.Token)
            {
                float size = TokenDot + TokenRing * 2f + spread * 2f;
                glow = Ui.Rect(_intro, "IntroGlow", r.x + (TokenW - size) / 2f, r.y - TokenRing - spread, size, size, t.Me);
                glow.sprite = Replay.Shapes.Circle;
            }
            else
            {
                glow = Ui.Rect(_intro, "IntroGlow", r.x - spread, r.y - spread, r.width + spread * 2f, r.height + spread * 2f, t.Me, 24);
            }
            glow.raycastTarget = false;
            _glow = glow;
            IntroAlpha(_glow, 0f);
        }

        private static void IntroAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
