using System;
using System.Collections.Generic;
using Basketball.Unity.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 업데이트 소식 창의 예전 모양 (감독 모드 설정·저장에서 연다. 감독 모드 화면은 바꾸지 않는다)
    public static partial class PatchNotesWindow
    {
        private static void DrawLegacy(Transform parent, Theme t, IReadOnlyList<PatchNote> notes, int index, bool withList, Action<int> pick, Action close)
        {
            Ui.Rect(parent, "NotesDim", 0f, 0f, Ui.Reference.x, Ui.Reference.y, LegacyDim);   // 뒤 화면을 누르지 못하게 막는다
            if (withList) LegacyWithList(parent, t, notes, index, pick, close);
            else LegacyLatest(parent, t, notes[index], close);
        }

        private const float LegacyBodySize = 18f;
        private const float LegacyLineHeight = 1.45f;
        private static readonly Color LegacyDim = new Color(0.13f, 0.11f, 0.09f, 0.6f);

        private static void LegacyLatest(Transform parent, Theme t, PatchNote note, Action close)
        {
            const float X = 310f, Y = 110f, W = 1300f, H = 860f;
            Transform panel = Ui.Rect(parent, "Notes", X, Y, W, H, t.Panel, 18).transform;
            Ui.Rect(panel, "Header", 0f, 0f, W, 110f, t.Side, 18);
            Ui.Rect(panel, "HeaderFoot", 0f, 92f, W, 18f, t.Side);   // 아래 모서리는 각지게
            Ui.Label(panel, "Kicker", "업데이트 소식 · 새 버전을 처음 켰을 때 한 번", 40f, 20f, W - 80f, 24f, 16, t.SideAccent, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(panel, "NoteTitle", $"{note.Title} 버전에서 바뀐 점", 40f, 46f, W - 80f, 46f, 32, t.SideTitle, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(t));
            LegacyBody(panel, t, note, 40f, 136f, W - 80f, 600f, false);
            Ui.Rect(panel, "FootLine", 0f, 756f, W, 1f, t.Line);
            Ui.Label(panel, "Hint", "지난 패치노트는 타이틀의 '업데이트 소식'과 설정·저장 화면에서 다시 볼 수 있습니다", 40f, 778f, W - 340f, 60f, 16, t.Muted, TextAnchor.MiddleLeft);
            Ui.Button(panel, "NotesOk", "확인", W - 280f, 778f, 240f, 60f, t.Accent, t.OnAccent, 10, () => close(), fontSize: 22);
        }

        private static void LegacyWithList(Transform parent, Theme t, IReadOnlyList<PatchNote> notes, int index, Action<int> pick, Action close)
        {
            const float X = 260f, Y = 100f, W = 1400f, H = 880f, Head = 96f, NavW = 340f;
            Transform panel = Ui.Rect(parent, "Notes", X, Y, W, H, t.Panel, 18).transform;
            Ui.Rect(panel, "Header", 0f, 0f, W, Head, t.Side, 18);
            Ui.Rect(panel, "HeaderFoot", 0f, Head - 18f, W, 18f, t.Side);
            Ui.Label(panel, "WindowTitle", "업데이트 소식", 40f, 0f, 600f, Head, 30, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Display(t));
            Ui.Button(panel, "NotesClose", "✕", W - 92f, 22f, 52f, 52f, t.SideActive, t.SideTitle, 10, () => close(), fontSize: 24);

            Ui.Rect(panel, "Nav", 0f, Head, NavW, H - Head, t.Panel2);
            int shown = Mathf.Min(notes.Count, 8);
            for (int i = 0; i < shown; i++)
            {
                int pickIndex = i;
                bool on = i == index;
                Button b = Ui.Button(panel, $"Note {notes[i].Id}", "", 20f, Head + 24f + i * 86f, NavW - 40f, 76f, on ? t.Panel : t.Panel2, t.Text, 10,
                    () => pick(pickIndex), on ? t.Accent : t.Line2);
                Transform bt = b.transform;
                Ui.Label(bt, "Version", notes[i].Title, 18f, 10f, NavW - 76f, 28f, 19, t.Text, TextAnchor.UpperLeft, on ? FontStyle.Bold : FontStyle.Normal);
                string sub = i == 0 ? $"지금 버전 · {LegacyShort(notes[i].Summary, 13)}" : LegacyShort(notes[i].Summary, 20);
                Ui.Label(bt, "Summary", sub, 18f, 40f, NavW - 76f, 24f, 14, i == 0 ? t.AccentText : t.Muted);
            }
            Ui.Label(panel, "NoteTitle", $"{notes[index].Title} 버전", NavW + 40f, Head + 22f, W - NavW - 80f, 40f, 26, t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(t));
            LegacyBody(panel, t, notes[index], NavW + 40f, Head + 74f, W - NavW - 80f, H - Head - 100f, true);
        }

        // 스크롤되는 본문: 태그 꼬리표 + 제목, 그 아래 항목들
        private static void LegacyBody(Transform panel, Theme t, PatchNote note, float x, float y, float w, float h, bool compact)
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

            float cw = w - 24f, cy = 0f;
            int headSize = compact ? 22 : 24;
            for (int s = 0; s < note.Sections.Count; s++)
            {
                PatchSection section = note.Sections[s];
                float pillW = section.Tag.Length * 17f + 28f;
                Image pill = Ui.Rect(content, $"Tag {s}", 0f, cy + 4f, pillW, 30f, TagColor(t, section.Tag), 6);
                Ui.Label(pill.transform, "Label", section.Tag, 0f, 0f, pillW, 30f, 16, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                if (section.Heading.Length > 0)
                {
                    Text head = Ui.Label(content, $"Heading {s}", section.Heading, pillW + 12f, cy, cw - pillW - 12f, 38f, headSize, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cy += Mathf.Max(38f, LegacyMeasure(head, cw - pillW - 12f, headSize));
                }
                else cy += 38f;
                cy += 8f;
                foreach (string item in section.Items)
                {
                    Ui.Label(content, "Bullet", "•", 6f, cy, 20f, 28f, (int)LegacyBodySize, t.Sub);
                    Text body = Ui.Label(content, "Item", item, 28f, cy, cw - 28f, 28f, (int)LegacyBodySize, t.Sub);
                    float used = LegacyMeasure(body, cw - 28f, LegacyBodySize);
                    body.rectTransform.sizeDelta = new Vector2(cw - 28f, used);
                    cy += used + 6f;
                }
                cy += 20f;
            }
            content.sizeDelta = new Vector2(cw, Mathf.Max(h, cy));
            if (cy > h) Ui.Label(panel, "MoreHint", "↓", x, y + h + 4f, w, 22f, 18, t.Muted, TextAnchor.UpperCenter, FontStyle.Bold);   // 화살표만 (2026-11-16 사용자)
        }

        // 목록 칸 한 줄에 들어가게 자른다
        private static string LegacyShort(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 1) + "…";

        // 이 너비에서 줄을 바꿨을 때의 높이
        private static float LegacyMeasure(Text label, float width, float size)
        {
            TextGenerator lines = label.cachedTextGeneratorForLayout;
            lines.Populate(label.text, label.GetGenerationSettings(new Vector2(width, 0f)));
            return Mathf.Max(1, lines.lineCount) * size * LegacyLineHeight + 4f;
        }
    }
}
