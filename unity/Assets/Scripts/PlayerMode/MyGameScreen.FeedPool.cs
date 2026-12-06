using System.Collections.Generic;
using Basketball.Sim.Replay;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 중계 줄 묶음 (코트 오른쪽 문자 중계 · 벤치 주요 장면): 줄 칸을 한 번 만들고 새 중계가 오면 글자 · 자리만 바꾼다.
    // 예전에는 새 중계마다 줄 20여 개(글 · 구분선 · 시간 · 내 줄 바탕 · "나" 꼬리표)를 지우고 새로 만들어 한 번에 수십 ms 걸렸다.
    // 칸 하나의 자식 순서는 예전 FeedRow와 같다: 내 줄 바탕 → 글 → 구분선 → 시간 → "나" 꼬리표 (안 쓰는 것은 숨긴다)
    public sealed partial class MyGameScreen
    {
        private sealed class FeedRowPool
        {
            private readonly Transform _parent;
            private readonly Theme _theme;
            private readonly bool _clockColumn;
            private readonly int _size;
            private readonly List<Slot> _slots = new List<Slot>();
            private int _used;

            private sealed class Slot
            {
                public RectTransform Back, Line, Tag;
                public Text Row, Clock;
            }

            public FeedRowPool(Transform parent, Theme t, int size, bool clockColumn)
            {
                _parent = parent;
                _theme = t;
                _size = size;
                _clockColumn = clockColumn;
            }

            public Transform Parent => _parent;

            public void Begin() => _used = 0;

            // 이번에 쓰지 않은 칸은 숨긴다
            public void End()
            {
                for (int i = _used; i < _slots.Count; i++)
                {
                    Slot s = _slots[i];
                    s.Back.gameObject.SetActive(false);
                    s.Row.gameObject.SetActive(false);
                    s.Line.gameObject.SetActive(false);
                    if (s.Clock != null) s.Clock.gameObject.SetActive(false);
                    if (s.Tag != null) s.Tag.gameObject.SetActive(false);
                }
            }

            // 중계 한 줄 (시안: 위 구분선, 왼쪽 시간 칸 | 글, 내 장면은 옅은 보조 강조 바탕 + 굵게 + "나" 꼬리표).
            // clockColumn이 false면 "1쿼터 06:31 · 글" 한 덩어리. 글이 길면 줄을 바꿔 높이를 늘린다 (room보다 크게는 늘리지 않는다). 쓴 높이를 돌려준다
            public float Row(ReplayFrame f, bool me, float x, float y, float w, float h, float room)
            {
                Slot s = _used < _slots.Count ? _slots[_used] : NewSlot();
                _used++;
                string clock = $"{ReplayTimeline.PeriodLabel(f.Period)} {ReplayHud.Clock(f.ClockDs)}";
                float textX = _clockColumn ? x + 8f + FeedClockW + 8f : x + 8f;
                float tagW = me && _clockColumn ? Kit.TextWidth("나", FeedTagSize, FontStyle.Bold) + 16f + 6f : 0f;
                float textW = x + w - 8f - textX - tagW;
                string body = _clockColumn ? f.Text : $"{clock} · {f.Text}";

                Text row = s.Row;
                row.gameObject.SetActive(true);
                row.text = body;
                row.fontStyle = me ? FontStyle.Bold : FontStyle.Normal;
                Place(row.rectTransform, textX + tagW, y, textW, h);
                // 이 너비로 줄을 바꿨을 때 실제로 필요한 높이 (한 줄에 들어가면 그대로)
                TextGenerator lines = row.cachedTextGeneratorForLayout;
                lines.Populate(row.text, row.GetGenerationSettings(new Vector2(textW, 0f)));
                float used = lines.lineCount > 1 ? Mathf.Min(Mathf.Max(h, lines.lineCount * _size * 1.4f + 12f), Mathf.Max(h, room)) : h;
                row.rectTransform.sizeDelta = new Vector2(textW, used);

                s.Back.gameObject.SetActive(me);   // 글 아래에 깔린다
                if (me) Place(s.Back, x, y, w, used);
                s.Line.gameObject.SetActive(true);
                Place(s.Line, x, y, w, 1f);
                if (s.Clock != null)
                {
                    s.Clock.gameObject.SetActive(true);
                    s.Clock.text = clock;
                    Place(s.Clock.rectTransform, x + 8f, y, FeedClockW, used);
                }
                if (s.Tag != null)
                {
                    s.Tag.gameObject.SetActive(tagW > 0f);
                    if (tagW > 0f) s.Tag.anchoredPosition = new Vector2(textX, -(y + (used - (FeedTagSize + 8f)) / 2f));
                }
                return used;
            }

            private Slot NewSlot()
            {
                Theme t = _theme;
                var s = new Slot
                {
                    Back = Ui.Rect(_parent, "MeRow", 0f, 0f, 0f, 0f, t.MeRow, 6).rectTransform,
                    Row = Ui.Label(_parent, "Row", "", 0f, 0f, 0f, 0f, _size, t.Text, TextAnchor.MiddleLeft),
                    Line = Kit.Divider(_parent, "RowLine", 0f, 0f, 0f, t).rectTransform,
                };
                if (_clockColumn)
                {
                    s.Clock = Ui.Label(_parent, "RowClock", "", 0f, 0f, FeedClockW, 0f, FeedClockSize, t.Sub, TextAnchor.MiddleLeft);
                    Kit.MeTag(_parent, 0f, 0f, t, FeedTagSize);
                    s.Tag = (RectTransform)_parent.GetChild(_parent.childCount - 1);
                }
                _slots.Add(s);
                return s;
            }

            private static void Place(RectTransform rt, float x, float y, float w, float h)
            {
                rt.anchoredPosition = new Vector2(x, -y);
                rt.sizeDelta = new Vector2(w, h);
            }
        }
    }
}
