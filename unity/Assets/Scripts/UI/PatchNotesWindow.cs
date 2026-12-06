using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Unity.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 업데이트 소식 창 (확정 시안 D04-02, 기본 색): 화면 전체를 어둡게 덮고 그 위에 패치노트를 띄운다.
    // 한 편만 (타이틀 첫 실행: 아래 '확인') 또는 버전 목록 + 내용 (타이틀 버튼·설정·저장: 오른쪽 위 ✕).
    // legacy = 감독 모드 설정·저장에서 연 창 (예전 모양, PatchNotesWindow.Legacy)
    public static partial class PatchNotesWindow
    {
        private const float X = 260f, Y = 100f, W = 1400f, H = 880f, Head = 96f, NavW = 340f;
        private const float BodySize = 18f, LineHeight = 1.6f, TagW = 112f;
        private static readonly Color Dim = new Color(0.13f, 0.09f, 0.06f, 0.66f);
        private static readonly Color Changed = new Color(0.18f, 0.43f, 0.56f);

        public static void Draw(Transform parent, Theme t, IReadOnlyList<PatchNote> notes, int index, bool withList, Action<int> pick, Action close, bool legacy = false)
        {
            if (notes.Count == 0) return;
            index = Mathf.Clamp(index, 0, notes.Count - 1);
            if (legacy)
            {
                DrawLegacy(parent, t, notes, index, withList, pick, close);
                return;
            }
            Image dim = Ui.Rect(parent, "NotesDim", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Dim);   // 뒤 화면을 누르지 못하게 막는다
            dim.raycastTarget = true;
            Image panel = Ui.Rect(parent, "Notes", X, Y, W, H, t.Panel, 22);
            Kit.Drop(panel, new Color(0.08f, 0.05f, 0.03f, 0.45f), 12f);
            if (withList) DrawWithList(panel.transform, t, notes, index, pick, close);
            else DrawLatest(panel.transform, t, notes[index], close);
        }

        // 머리 띠: 짙은 판 + 아래 강조색 줄
        private static void Header(Transform panel, Theme t)
        {
            Ui.Rect(panel, "Header", 0f, 0f, W, Head, t.Side, 22);
            Ui.Rect(panel, "HeaderFoot", 0f, Head - 22f, W, 22f, t.Side);
            Ui.Rect(panel, "HeaderEdge", 0f, Head, W, 6f, t.Accent);
        }

        // 첫 실행: 최신 한 편 + 아래 '확인'
        private static void DrawLatest(Transform panel, Theme t, PatchNote note, Action close)
        {
            Header(panel, t);
            Ui.Label(panel, "Kicker", "업데이트 소식 · 새 버전을 처음 켰을 때 한 번", 40f, 14f, W - 80f, 24f, 15, t.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(panel, "NoteTitle", $"{note.Title} 버전에서 바뀐 점", 40f, 40f, W - 80f, 50f, 32, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Counts(panel, t, note, W - 44f, 28f, true);
            const float footH = 96f;
            Body(panel, t, note, 44f, Head + 26f, W - 88f, H - Head - 26f - footH);
            Ui.Rect(panel, "FootLine", 0f, H - footH, W, 1f, t.Line);
            Ui.Label(panel, "Hint", "지난 패치노트는 타이틀의 '업데이트 소식'과 저장·불러오기 화면 · ESC 메뉴에서 다시 볼 수 있습니다", 44f, H - footH, W - 380f, footH, 16, t.Sub, TextAnchor.MiddleLeft);
            Kit.Primary(panel, "NotesOk", "확인", W - 44f - 240f, H - footH + 18f, 240f, 60f, t, () => close(), 22);
        }

        // 버전 목록(최신 8개) + 고른 버전 내용
        private static void DrawWithList(Transform panel, Theme t, IReadOnlyList<PatchNote> notes, int index, Action<int> pick, Action close)
        {
            Header(panel, t);
            Ui.Label(panel, "WindowTitle", "업데이트 소식", 40f, 0f, 400f, Head, 32, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(panel, "Count", $"버전 {notes.Count}개", W - 22f - 56f - 20f - 200f, 0f, 200f, Head, 15, t.SideText, TextAnchor.MiddleRight);
            Ui.Button(panel, "NotesClose", "✕", W - 22f - 56f, (Head - 56f) / 2f, 56f, 56f, t.SideActive, t.SideTitle, 12, () => close(), fontSize: 24);

            Ui.Rect(panel, "Nav", 0f, Head + 6f, NavW, H - Head - 6f, t.Panel2);
            int shown = Mathf.Min(notes.Count, 8);
            for (int i = 0; i < shown; i++) NavItem(panel, t, notes[i], i, i == index, pick);

            PatchNote note = notes[index];
            float cx = NavW + 44f, cw = W - NavW - 88f;
            Ui.Label(panel, "NoteTitle", $"<size=44>{note.Title}</size>  버전", cx, Head + 24f, cw - 360f, 56f, 26, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Counts(panel, t, note, W - 44f, Head + 34f, false);
            Body(panel, t, note, cx, Head + 92f, cw, H - Head - 92f - 14f);
        }

        private static void NavItem(Transform panel, Theme t, PatchNote note, int i, bool on, Action<int> pick)
        {
            float w = NavW - 40f;
            Button b = Ui.Button(panel, $"Note {note.Id}", "", 20f, Head + 26f + i * 86f, w, 78f, on ? t.Side : new Color(0f, 0f, 0f, 0f), t.Text, 12,
                () => pick(i), on ? (Color?)null : t.Line2);
            if (on) Kit.Drop(b.targetGraphic, new Color(0f, 0f, 0f, 0.3f), 5f);
            Transform bt = b.transform;
            Text version = Ui.Label(bt, "Version", note.Title, 18f, 10f, w - 36f, 32f, 24, on ? t.SideTitle : t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            version.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (i == 0) Kit.Tag(bt, "Now", "지금 버전", 18f + Mathf.Min(w - 140f, Kit.TextWidth(note.Title, 24, FontStyle.Bold, Ui.Num)) + 10f, 14f, t.Me, t.MeOn, 13, 22f);
            Ui.Label(bt, "Summary", Short(note.Summary, 20), 18f, 44f, w - 36f, 24f, 14, on ? t.SideText : t.Sub);
        }

        // 묶음 종류별 개수 칩 (새 기능 2 · 고침 2). right = 오른쪽 끝
        private static void Counts(Transform panel, Theme t, PatchNote note, float right, float y, bool onDark)
        {
            var groups = note.Sections.GroupBy(s => s.Tag).Select(g => (tag: g.Key, count: g.Count())).Reverse().ToList();
            float x = right;
            foreach ((string tag, int count) in groups)
            {
                float w = Kit.TextWidth(tag, 15, FontStyle.Bold) + 64f;
                x -= w;
                Image chip = Ui.Rect(panel, $"Count {tag}", x, y, w, 36f, onDark ? t.SideActive : t.Side, 8);
                Ui.Rect(chip.transform, "Swatch", 12f, 12f, 12f, 12f, TagColor(t, tag), 3);
                Ui.Label(chip.transform, "Tag", tag, 32f, 0f, w - 60f, 36f, 15, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(chip.transform, "N", count.ToString(), w - 28f, 0f, 18f, 36f, 20, t.SideTitle, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
                x -= 8f;
            }
        }

        // 스크롤되는 본문: 왼쪽 꼬리표 칸(112) + 오른쪽 제목 · 항목. 묶음 사이 가는 선
        private static void Body(Transform panel, Theme t, PatchNote note, float x, float y, float w, float h)
        {
            RectTransform viewport = Ui.Box(panel, "NotesBody", x, y, w, h);
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);   // 휠·끌기를 받는다
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Ui.Box(viewport, "Content", 0f, 0f, w - 24f, h);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            float cw = w - 24f, tx = TagW + 18f, tw = cw - tx, cy = 0f;
            for (int s = 0; s < note.Sections.Count; s++)
            {
                PatchSection section = note.Sections[s];
                if (s > 0) Ui.Rect(content, $"SectionLine {s}", 0f, cy, cw, 1f, t.Line);
                cy += 20f;
                Kit.Tag(content, $"Tag {s}", section.Tag, 0f, cy + 3f, TagColor(t, section.Tag), Color.white, 16, 30f);
                if (section.Heading.Length > 0)
                {
                    Text head = Ui.Label(content, $"Heading {s}", section.Heading, tx, cy, tw, 36f, 25, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cy += Mathf.Max(36f, Measure(head, tw, 25f, 1.3f)) + 10f;
                }
                else cy += 46f;
                foreach (string item in section.Items)
                {
                    Ui.Label(content, "Bullet", "•", tx + 4f, cy, 20f, 28f, (int)BodySize, t.Sub);
                    Text body = Ui.Label(content, "Item", item, tx + 22f, cy, tw - 22f, 28f, (int)BodySize, t.Sub);
                    body.lineSpacing = 1.2f;
                    float used = Measure(body, tw - 22f, BodySize, LineHeight);
                    body.rectTransform.sizeDelta = new Vector2(tw - 22f, used);
                    cy += used + 6f;
                }
                cy += 14f;
            }
            content.sizeDelta = new Vector2(cw, Mathf.Max(h, cy));
            if (cy <= h) return;
            // 내용이 더 있으면 아래 가운데에 화살표만 (글로 안내하지 않는다, 2026-11-16 사용자)
            const float arrow = 32f;
            Image pill = Ui.Rect(panel, "MoreHint", x + (w - arrow) / 2f, y + h - arrow - 6f, arrow, arrow, t.Side, 16);
            Ui.Label(pill.transform, "Text", "↓", 0f, 0f, arrow, arrow, 18, t.SideTitle, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 목록 칸 한 줄에 들어가게 자른다
        private static string Short(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 1) + "…";

        // 이 너비에서 줄을 바꿨을 때의 높이
        private static float Measure(Text label, float width, float size, float lineHeight)
        {
            TextGenerator lines = label.cachedTextGeneratorForLayout;
            lines.Populate(label.text, label.GetGenerationSettings(new Vector2(width, 0f)));
            return Mathf.Max(1, lines.lineCount) * size * lineHeight + 4f;
        }

        public static Color TagColor(Theme t, string tag)
        {
            switch (tag)
            {
                case "새 기능": return t.Accent;
                case "바뀜": return Changed;
                case "고침": return t.Good;
                case "알려진 문제": return t.Warn;
                default: return t.Muted;
            }
        }
    }
}
