using System;
using System.Collections.Generic;
using Basketball.Sim.Model;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // UI 다시 만들기(확정 시안 D01·D04)의 공통 부품: 주 버튼 · 보조 버튼 · 가로 탭 · 숫자 칸 · 제목 줄 · 꼬리표 · 팀 이름 · 표 줄 · 스크롤 목록 · 알림창.
    // 좌표는 Ui와 같이 1920×1080 기준, 부모의 왼쪽 위에서. 색은 Theme 토큰만 쓴다
    public static class Kit
    {
        public const int CardRadius = 16;
        public const int ButtonRadius = 10;
        public const float TabBarPad = 5f;
        private static readonly Color Dim = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        // 주 버튼: 강조색 바탕(팀 색 테마는 금색), 아래로 5 떨어지는 짙은 그림자.
        // 못 누르면 팀 색 테마는 같은 모양에 회색(Disabled), 다른 테마는 예전처럼 흐리게
        public static Button Primary(Transform parent, string name, string label, float x, float y, float w, float h, Theme t,
            UnityAction onClick, int fontSize = 18, bool interactable = true)
        {
            if (Grey(t, onClick, interactable)) return DisabledButton(parent, name, label, x, y, w, h, t, fontSize);
            Button b = Ui.Button(parent, name, label, x, y, w, h, t.Accent, t.OnAccent, ButtonRadius, onClick, fontSize: fontSize, interactable: interactable);
            Drop(b.targetGraphic, t.AccentDeep, 5f);
            return b;
        }

        // 보조 버튼: 밝은 테마는 흰 바탕, 어두운 테마는 작은 칸 색 + 테두리(SecondaryLine) + 글자(AccentText).
        // 팀 색 테마는 흰 바탕 + 먹색 테두리 2px + 먹색 글자 (시안 P54 "훈련 바꾸기"), 못 누르면 회색
        public static Button Secondary(Transform parent, string name, string label, float x, float y, float w, float h, Theme t,
            UnityAction onClick, int fontSize = 18, bool interactable = true)
        {
            if (Grey(t, onClick, interactable)) return DisabledButton(parent, name, label, x, y, w, h, t, fontSize);
            Color fill = Light(t) ? Color.white : t.Panel2;
            Button b = Ui.Button(parent, name, label, x, y, w, h, fill, t.AccentText, ButtonRadius, onClick, t.TeamMinimal ? (Color?)null : t.SecondaryLine, fontSize, interactable);
            if (t.TeamMinimal) Ui.Border(b.targetGraphic, t.SecondaryLine, SecondaryLineWidth);
            return b;
        }

        private const float SecondaryLineWidth = 2f;

        // 짙은 칸 위 보조 버튼: 팀 색 테마는 투명 바탕 + 흰 테두리 2px + 흰 글자 (시안 P54 · P56BandAB "하루 진행"),
        // 다른 테마는 예전 모양 그대로 (작은 칸 색 바탕 + 옅은 메뉴 글자 테두리)
        public static Button OnDark(Transform parent, string name, string label, float x, float y, float w, float h, Theme t, UnityAction onClick,
            int fontSize = 18, int radius = 12)
        {
            if (!t.TeamMinimal) return Ui.Button(parent, name, label, x, y, w, h, t.DarkCell, t.SideTitle, radius, onClick, t.SideText, fontSize);
            Button b = Ui.Button(parent, name, label, x, y, w, h, Clear, Color.white, radius, onClick, null, fontSize);
            Ui.Border(b.targetGraphic, OnDarkLine, SecondaryLineWidth);
            return b;
        }

        private static readonly Color OnDarkLine = new Color(1f, 1f, 1f, 0.85f);   // 짙은 칸 위 보조 버튼 테두리 (시안 rgba(255,255,255,.85))

        // 팀 색 최소 규칙의 회색 버튼으로 그릴지 (못 누르는 버튼이고 테마에 Disabled 색이 있을 때)
        private static bool Grey(Theme t, UnityAction onClick, bool interactable) => (!interactable || onClick == null) && t.Disabled.a > 0f;

        // 못 누르는 버튼: 주 버튼과 같은 모양 · 그림자, 회색 바탕 + 회색 글자. 흐리게 하지 않는다 (시안 P55House offbtn)
        private static Button DisabledButton(Transform parent, string name, string label, float x, float y, float w, float h, Theme t, int fontSize)
        {
            Button b = Ui.Button(parent, name, label, x, y, w, h, t.Disabled, t.OnDisabled, ButtonRadius, null, fontSize: fontSize, interactable: false);
            ColorBlock colors = b.colors;
            colors.disabledColor = Color.white;
            b.colors = colors;
            b.GetComponentInChildren<Text>().color = t.OnDisabled;
            Drop(b.targetGraphic, t.DisabledShadow, 5f);
            return b;
        }

        // 마우스를 올리면 버튼 아래에 오른쪽 끝을 맞춰 뜨는 짙은 말풍선 (못 누르는 버튼의 "$1.00M 부족", 시안 P55House).
        // 말풍선은 따로 그리는 캔버스(맨 위 순서)라 옆 칸에 가리지 않는다. 처음에는 숨겨 둔다
        public static HoverTip Tip(Graphic target, string text, Theme t)
        {
            RectTransform rt = target.rectTransform;
            float w = TextWidth(text, TipFont, FontStyle.Bold) + 28f;
            Image tip = Ui.Rect(target.transform, "Tip", rt.sizeDelta.x - w, rt.sizeDelta.y + TipGap, w, TipH, t.Dark, 8);
            tip.raycastTarget = false;
            Ui.Border(tip, TipLine);
            Image arrow = Ui.Rect(tip.transform, "TipArrow", 0f, 0f, 12f, 12f, t.Dark);   // 위로 튀어나온 꼭지 (시안: 오른쪽에서 40, 위로 6)
            arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.anchoredPosition = new Vector2(w - 46f, 0f);
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            arrow.raycastTarget = false;
            Ui.Label(tip.transform, "Text", text, 0f, 0f, w, TipH, TipFont, TipWarn, TextAnchor.MiddleCenter, FontStyle.Bold);
            var canvas = tip.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = TipSortingOrder;
            tip.gameObject.SetActive(false);
            var hover = target.gameObject.AddComponent<HoverTip>();
            hover.Target = tip.gameObject;
            return hover;
        }

        public const float TipH = 36f, TipGap = 8f;
        private const int TipFont = 15;
        private const int TipSortingOrder = 30000;
        private static readonly Color TipWarn = Theme.Hex("#FFB3A7");           // 짙은 말풍선 위 "부족" 글자 (시안 gen_p55.py WARN_D)
        private static readonly Color TipLine = new Color(1f, 1f, 1f, 0.2f);   // 말풍선 테두리 (시안 inset 1px rgba(255,255,255,.2))

        // 켜고 끄는 칩 버튼 (속도 1x · 보기 전환 등). 켠 것은 강조색 바탕(팀 색 테마는 금색), 안 켠 것은 흰 바탕 + Line2 테두리(팀 색 테마 #D9D6D0)
        public static Button Chip(Transform parent, string name, string label, float x, float y, float w, float h, Theme t, bool on,
            UnityAction onClick, int fontSize = 15)
        {
            Button b = Ui.Button(parent, name, label, x, y, w, h, on ? t.Accent : t.Panel, on ? t.OnAccent : t.Text, 8, onClick, on ? t.Accent : t.Line2, fontSize);
            if (on && onClick == null) b.GetComponentInChildren<Text>().color = t.OnAccent;
            return b;
        }

        // 가로 탭: 짙은 판 안에 탭, 고른 탭은 보조 강조색(팀 색 테마는 금색). 탭 폭은 글자에 맞춘다. 다 그린 폭을 돌려준다
        public static float Tabs(Transform parent, string name, float x, float y, IReadOnlyList<string> labels, int selected, Theme t,
            Action<int> onPick, float tabH = 40f, int fontSize = 16, float minTabW = 0f)
        {
            float[] widths = new float[labels.Count];
            float total = TabBarPad * 2f;
            for (int i = 0; i < labels.Count; i++)
            {
                widths[i] = Mathf.Max(minTabW, TextWidth(labels[i], fontSize, FontStyle.Bold) + 32f);
                total += widths[i] + (i > 0 ? 4f : 0f);
            }
            Image bar = Ui.Rect(parent, name, x, y, total, tabH + TabBarPad * 2f, t.Dark, 12);   // 탭 통: 짙은 칸 (팀 색 테마는 먹색)
            float cx = TabBarPad;
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                bool on = i == selected;
                Button b = Ui.Button(bar.transform, $"Tab {labels[i]}", labels[i], cx, TabBarPad, widths[i], tabH, on ? t.Me : Clear, on ? t.MeOn : t.SideText, 7,
                    on || onPick == null ? (UnityAction)null : () => onPick(index), fontSize: fontSize);
                Text label = b.GetComponentInChildren<Text>();
                label.color = on ? t.MeOn : t.SideText;   // 고른 탭은 누를 수 없어도 흐리게 하지 않는다
                label.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                cx += widths[i] + 4f;
            }
            return total;
        }

        // 숫자 칸: 작은 이름 + 큰 숫자 (숫자 글꼴). onDark면 짙은 판 위 칸
        public static Image Tile(Transform parent, string name, string label, string value, float x, float y, float w, float h, Theme t,
            int valueSize = 30, bool onDark = false, Color? valueColor = null)
        {
            Image box = Ui.Rect(parent, name, x, y, w, h, onDark ? t.DarkCell : t.Panel2, 12);
            // 이름표는 한 줄 고정: 좁은 칸에서 긴 이름표("상대 평균 승률")는 글자를 줄인다 (두 줄이 되면 아래 숫자와 겹친다)
            float labelW = w - TilePad * 2f;
            Ui.Label(box.transform, "Label", label, TilePad, 8f, labelW, 20f, FitSize(label, TileLabelSize, TileLabelSize - 4, labelW, FontStyle.Normal), onDark ? t.SideText : t.Sub)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            bool numeric = IsNumeric(value);
            Ui.Label(box.transform, "Value", value, TilePad, 28f, w - TilePad * 2f, h - 34f, TileValueSize(value, valueSize),
                valueColor ?? (onDark ? Color.white : t.Text), TextAnchor.MiddleLeft, FontStyle.Bold, numeric ? Ui.Num : null);
            return box;
        }

        // 이미 그린 칸의 값만 바꾼다 (Tile이 고르는 것과 같은 크기 · 글꼴). 칸을 지우고 새로 만들지 않아도 된다
        public static void TileValue(Text value, string text, int valueSize = 30)
        {
            if (value == null || value.text == text) return;
            value.font = IsNumeric(text) ? Ui.Num : Ui.Body;
            value.fontSize = TileValueSize(text, valueSize);
            value.text = text;
        }

        public static Text TileValueLabel(Image tile) => tile.transform.Find("Value").GetComponent<Text>();

        public const int TileLabelSize = 14;
        private const float TilePad = 14f;
        private const float TileSlack = 4f;   // 잰 너비와 실제 그린 너비의 작은 차이 (글자가 두 줄로 넘어가지 않게)

        // Tile이 그리는 것과 같은 크기 · 글꼴로 잰 칸 너비 (제목과 값이 한 줄에 들어가는 가장 좁은 폭)
        public static float TileWidth(string label, string value, int valueSize = 30)
        {
            Font font = IsNumeric(value) ? Ui.Num : null;
            float v = TextWidth(value, TileValueSize(value, valueSize), FontStyle.Bold, font);
            return Mathf.Max(v, TextWidth(label, TileLabelSize)) + TilePad * 2f + TileSlack;
        }

        // 글자가 한 줄로 폭 w에 들어가는 가장 큰 크기 (max에서 min까지 줄인다. min에서도 넘치면 min)
        public static int FitSize(string text, int max, int min, float w, FontStyle style = FontStyle.Bold, Font font = null)
        {
            int size = max;
            while (size > min && TextWidth(text, size, style, font) > w) size--;
            return size;
        }

        private static int TileValueSize(string value, int valueSize) => IsNumeric(value) ? valueSize : Mathf.RoundToInt(valueSize * 0.72f);

        // 칸 제목 줄: 굵은 제목 + 옅은 설명
        public static void Head(Transform parent, string name, string title, string sub, float x, float y, float w, Theme t, int size = 20)
        {
            Text head = Ui.Label(parent, name, title, x, y, w, size + 10f, size, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (string.IsNullOrEmpty(sub)) return;
            float tw = TextWidth(title, size, FontStyle.Bold);
            head.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(parent, name + " Sub", sub, x + tw + 10f, y, Mathf.Max(0f, w - tw - 10f), size + 10f, 14, t.Sub, TextAnchor.MiddleLeft);
        }

        // 꼬리표 칩 (예: "▼ 감소 중", "훈련 중"). 폭은 글자에 맞추고 그 폭을 돌려준다
        public static float Tag(Transform parent, string name, string text, float x, float y, Color fill, Color textColor, int fontSize = 13, float h = 24f)
        {
            float w = TextWidth(text, fontSize, FontStyle.Bold) + 16f;
            Image box = Ui.Rect(parent, name, x, y, w, h, fill, 6);
            Ui.Label(box.transform, "Text", text, 0f, 0f, w, h, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            return w;
        }

        // "나" 꼬리표 (보조 강조색)
        public static float MeTag(Transform parent, float x, float y, Theme t, int fontSize = 12) =>
            Tag(parent, "Me Tag", "나", x, y, t.Me, t.MeOn, fontSize, fontSize + 8f);

        // 팀 이름 앞에 팀 마크. 글자 폭까지 포함한 전체 폭을 돌려준다
        public static float TeamName(Transform parent, string name, TeamIdentity team, string text, float x, float y, float h, int fontSize,
            Color color, FontStyle style = FontStyle.Bold, float markSize = 0f, float maxW = 600f)
        {
            float size = markSize > 0f ? markSize : Mathf.Round(fontSize * 1.5f);
            Mark(parent, name + " Mark", team, x, y + (h - size) / 2f, size);
            float tx = x + size + 8f;
            Text label = Ui.Label(parent, name, text, tx, y, maxW, h, fontSize, color, TextAnchor.MiddleLeft, style);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return size + 8f + Mathf.Min(maxW, TextWidth(text, fontSize, style));
        }

        // 흰 동그라미 안 팀 마크 (마크 그림이 없으면 팀 색 원에 약자)
        public static Image Mark(Transform parent, string name, TeamIdentity team, float x, float y, float size)
        {
            if (AllStarStyle.IsAllStar(team)) return AllStarStyle.LetterMark(parent, name, team, x, y, size);   // 올스타 팀: "동" / "서" 글자 마크
            string abbr = team?.Abbr ?? "";
            Sprite mark = TeamMarks.Of(abbr);
            if (mark == null)
            {
                Color fill = team != null && team.HasColors && ColorUtility.TryParseHtmlString(team.PrimaryColor, out Color c) ? c : Color.gray;
                return Ui.Circle(parent, name, x, y, size, fill, abbr, Mathf.Max(8, Mathf.RoundToInt(size * 0.32f)), TeamUniforms.OnColor(fill));
            }
            Image circle = Ui.Circle(parent, name, x, y, size, Color.white, "", 1);
            float inner = Mathf.Round(size * 0.86f);
            RectTransform box = Ui.Box(circle.transform, "Mark", (size - inner) / 2f, (size - inner) / 2f, inner, inner);
            var image = box.gameObject.AddComponent<Image>();
            image.sprite = mark;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return circle;
        }

        // 표 한 줄 바탕: 홀수 줄은 옅은 색, 내 줄은 보조 강조색 옅은 바탕 + 테두리
        public static Image Row(Transform parent, string name, float x, float y, float w, float h, int index, bool isMe, Theme t)
        {
            Color fill = isMe ? t.MeRow : index % 2 == 1 ? t.Panel2 : Clear;
            Image row = Ui.Rect(parent, name, x, y, w, h, fill, isMe ? 8 : 6);
            if (isMe) Ui.Border(row, t.Me, 2f);
            return row;
        }

        // 가는 가로 선
        public static Image Divider(Transform parent, string name, float x, float y, float w, Theme t) => Ui.Rect(parent, name, x, y, w, 1f, t.Line);

        // 세로로 넘겨 보는 목록. 돌려준 content 안에 (0, 0)부터 그린다. contentHeight는 다 그린 높이.
        // 내용이 칸보다 길면 오른쪽에 스크롤 막대를 그린다
        public static RectTransform Scroll(Transform parent, string name, float x, float y, float w, float h, float contentHeight, Theme t)
        {
            RectTransform root = Ui.Box(parent, name, x, y, w, h);
            bool overflow = contentHeight > h + 0.5f;
            float viewW = overflow ? w - 14f : w;
            RectTransform viewport = Ui.Box(root, "Viewport", 0f, 0f, viewW, h);
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Clear;   // 빈 곳에서도 휠 · 끌기가 먹게
            RectTransform content = Ui.Box(viewport, "Content", 0f, 0f, viewW, Mathf.Max(h, contentHeight));
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            if (!overflow) return content;

            Image track = Ui.Rect(root, "Scrollbar", w - 8f, 0f, 8f, h, t.Line, 4);
            // 손잡이는 보조 글자 색 (2026-11-17 사용자: 커리어 기록 스크롤 바가 너무 옅어 안 보였다 — 전에는 선 색 Line2)
            Image handle = Ui.Rect(track.transform, "Handle", 0f, 0f, 8f, 8f, t.Sub, 4);
            RectTransform handleRt = handle.rectTransform;
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = handleRt.offsetMax = Vector2.zero;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handleRt;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.size = Mathf.Clamp01(h / contentHeight);
            bar.value = 1f;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return content;
        }

        // 알림창: 뒤 화면을 어둡게 덮고 가운데에 둥근 창, 머리 부분은 짙은 칸 색(팀 색 테마는 먹색). 위쪽 보조 색 줄은 없다. 몸통(머리 아래)을 돌려준다
        public static RectTransform Dialog(Transform parent, string name, float w, float h, string title, Theme t, float headH = 64f)
        {
            Image dim = Ui.Rect(parent, name, 0f, 0f, Ui.Reference.x, Ui.Reference.y, Dim);
            dim.raycastTarget = true;
            float x = (Ui.Reference.x - w) / 2f, y = (Ui.Reference.y - h) / 2f;
            Image card = Ui.Card(dim.transform, "Window", x, y, w, h, t, edge: false);
            Image head = Ui.Rect(card.transform, "Head", 0f, 0f, w, headH, t.Dark, CardRadius);
            Ui.Rect(head.transform, "HeadSquare", 0f, headH - CardRadius, w, CardRadius, t.Dark);   // 아래쪽 모서리는 각지게
            Ui.Label(head.transform, "Title", title, 28f, 0f, w - 56f, headH, 22, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            return Ui.Box(card.transform, "Body", 0f, headH, w, h - headH);
        }

        // 글자 폭 (줄바꿈 없이)
        public static float TextWidth(string text, int fontSize, FontStyle style = FontStyle.Normal, Font font = null)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            var settings = new TextGenerationSettings
            {
                font = font ?? Ui.Body,
                fontSize = fontSize,
                fontStyle = style,
                scaleFactor = 1f,
                richText = true,
                horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Overflow,
                generateOutOfBounds = true,
                textAnchor = TextAnchor.UpperLeft,
                pivot = Vector2.zero,
                color = Color.white,
                lineSpacing = 1f,
            };
            return Measurer.GetPreferredWidth(text, settings);
        }

        // 글자 폭 재기용 (메인 스레드에서만 쓴다). new TextGenerator()는 정점 목록을 미리 잡아 한 번에 20KB쯤 할당해서,
        // 화면 하나를 그릴 때 수십 번 부르면 MB 단위가 됐다. 하나를 다시 써도 결과는 같다
        private static readonly TextGenerator Measurer = new TextGenerator();

        // 아래로 떨어지는 단단한 그림자
        public static void Drop(Graphic g, Color color, float distance)
        {
            var shadow = g.gameObject.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = new Vector2(0f, -distance);
        }

        // 숫자 글꼴은 한글이 없다: 글자가 모두 ASCII면 숫자 글꼴, 한글 등이 섞이면 본문 글꼴
        public static Font NumFont(string text)
        {
            if (string.IsNullOrEmpty(text)) return Ui.Num;
            foreach (char ch in text)
            {
                if (ch > 0x7E && ch != '−' && ch != '·') return Ui.Body;
            }
            return Ui.Num;
        }

        // 화면 바탕 위에 바로 놓인 글자(칸 · 판 밖의 머리글 · 설명)를 바탕용 글자색으로 바꾼다.
        // 팀 색 테마는 바탕이 짙어 칸 안 글자색(Text · Sub)을 그대로 쓰면 안 보인다. 그림(Image)을 만나면 그 안은 칸이라 건너뛴다
        public static void RecolorOnBackground(Transform root, Theme t)
        {
            if (Same(t.BgText, t.Text) && Same(t.BgSub, t.Sub)) return;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.GetComponent<Image>() != null || child.GetComponent<RawImage>() != null) continue;
                Text label = child.GetComponent<Text>();
                if (label != null)
                {
                    if (Same(label.color, t.Text)) label.color = t.BgText;
                    else if (Same(label.color, t.Sub)) label.color = t.BgSub;
                }
                RecolorOnBackground(child, t);
            }
        }

        private static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.004f && Mathf.Abs(a.g - b.g) < 0.004f && Mathf.Abs(a.b - b.b) < 0.004f && Mathf.Abs(a.a - b.a) < 0.004f;

        // 칸이 밝은 테마인지 (다크 테마가 아니면 true)
        public static bool Light(Theme t) => t.Panel.grayscale > 0.5f;

        private static bool IsNumeric(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char ch in value)
            {
                if (!(char.IsDigit(ch) || ".-+/% −$MK".IndexOf(ch) >= 0)) return false;
            }
            return true;
        }
    }
}
