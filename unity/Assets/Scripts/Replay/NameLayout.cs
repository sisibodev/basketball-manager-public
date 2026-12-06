using System.Collections.Generic;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 선수 이름표 자리 정하기: 아래 → 위 → 오른쪽 → 왼쪽 중 다른 이름표·선수 동그라미와 겹치지 않는 첫 자리.
    // 지난 프레임 자리가 아직 비어 있으면 그대로 써서 이름표가 깜빡이지 않게 한다. 모두 겹치면 가장 덜 겹치는 자리.
    // 육성 모드 내 선수(me)가 먼저 자리를 잡고, 금색 빛·"나" 태그도 다른 이름표가 피해 간다 (내 이름표는 태그가 있는 위 칸을 쓰지 않는다)
    public static class NameLayout
    {
        public const int SlotCount = 4;   // 0 아래, 1 위, 2 오른쪽, 3 왼쪽
        public const float NameHeight = 0.85f;
        private const float LatinWidth = 0.55f;   // 글자 하나 폭 (이름표 높이 대비 어림): 라틴·숫자·점
        private const float WideWidth = 1.0f;     // 한글은 거의 정사각형
        private const float SpaceWidth = 0.35f;
        private const float Margin = 0.1f;
        private const int TopSlot = 1;

        public static float WidthOf(string name)
        {
            float w = 0f;
            foreach (char ch in name) w += ch == ' ' ? SpaceWidth : IsWide(ch) ? WideWidth : LatinWidth;
            return w * NameHeight;
        }

        private static bool IsWide(char ch) => ch >= '\u1100' && (ch <= '\u11FF' || ch >= '\u3000');   // 한글 자모·음절, 한자, 전각

        // 토큰 중심에서 이름표 중심까지
        public static Vector2 Offset(int slot, float width)
        {
            float r = PlayerToken.Diameter / 2f;
            switch (slot)
            {
                case 1: return new Vector2(0f, r + NameHeight);
                case 2: return new Vector2(r + width / 2f + 0.3f, 0f);
                case 3: return new Vector2(-(r + width / 2f + 0.3f), 0f);
                default: return new Vector2(0f, -(r + NameHeight));
            }
        }

        // centers·widths·previous는 같은 순서(결정론적으로 정렬해 넘긴다). previous가 범위 밖이면 아래부터. me = 내 선수 순번 (없으면 -1)
        public static int[] Place(IReadOnlyList<Vector2> centers, IReadOnlyList<float> widths, IReadOnlyList<int> previous, int me = -1)
        {
            var buffers = new Buffers();
            buffers.Centers.AddRange(centers);
            buffers.Widths.AddRange(widths);
            buffers.Previous.AddRange(previous);
            return Place(buffers, me).ToArray();
        }

        // 매 프레임 자리를 잡는 화면이 다시 쓰는 목록 (넣는 값: Centers · Widths · Previous, 결과: Place가 돌려주는 목록)
        public sealed class Buffers
        {
            public readonly List<Vector2> Centers = new List<Vector2>();
            public readonly List<float> Widths = new List<float>();
            public readonly List<int> Previous = new List<int>();
            internal readonly List<int> Slots = new List<int>();
            internal readonly List<Rect> Placed = new List<Rect>();
            internal readonly List<(int Owner, Rect Box)> Obstacles = new List<(int Owner, Rect Box)>();

            public void Clear()
            {
                Centers.Clear();
                Widths.Clear();
                Previous.Clear();
            }
        }

        // 할당 없는 판: 결과는 b 안의 목록 (다음 호출에서 덮어쓴다)
        public static List<int> Place(Buffers b, int me = -1)
        {
            List<Vector2> centers = b.Centers;
            List<float> widths = b.Widths;
            List<int> previous = b.Previous;
            int n = centers.Count;
            List<int> slots = b.Slots;
            slots.Clear();
            for (int i = 0; i < n; i++) slots.Add(0);
            List<Rect> placed = b.Placed;
            placed.Clear();
            List<(int Owner, Rect Box)> obstacles = b.Obstacles;
            obstacles.Clear();
            for (int i = 0; i < n; i++)
            {
                float d = i == me ? PlayerToken.MeGlowDiameter : PlayerToken.Diameter;
                obstacles.Add((i, new Rect(centers[i].x - d / 2f, centers[i].y - d / 2f, d, d)));
            }
            if (me >= 0 && me < n)
            {
                Vector2 tag = centers[me] + PlayerToken.MeTagAt, size = PlayerToken.MeTagSize;
                obstacles.Add((me, new Rect(tag.x - size.x / 2f, tag.y - size.y / 2f, size.x, size.y)));
            }

            // 내 선수 먼저, 나머지는 넘겨받은 순서 (k = -1이 내 선수)
            bool hasMe = me >= 0 && me < n;
            for (int k0 = hasMe ? -1 : 0; k0 < n; k0++)
            {
                if (k0 >= 0 && hasMe && k0 == me) continue;
                int i = k0 < 0 ? me : k0;
                int prev = previous[i] >= 0 && previous[i] < SlotCount ? previous[i] : 0;
                if (i == me && prev == TopSlot) prev = 0;
                int best = prev;
                float bestOverlap = float.MaxValue;
                for (int k = 0; k < SlotCount; k++)
                {
                    int slot = k == 0 ? prev : k <= prev ? k - 1 : k;   // 지난 자리 먼저, 나머지는 기본 순서
                    if (i == me && slot == TopSlot) continue;
                    float overlap = Overlap(Box(centers[i], widths[i], slot), placed, obstacles, i);
                    if (overlap < bestOverlap)
                    {
                        best = slot;
                        bestOverlap = overlap;
                    }
                    if (overlap <= 0f) break;
                }
                slots[i] = best;
                placed.Add(Box(centers[i], widths[i], best));
            }
            return slots;
        }

        public static Rect Box(Vector2 center, float width, int slot)
        {
            Vector2 c = center + Offset(slot, width);
            return new Rect(c.x - width / 2f - Margin, c.y - NameHeight / 2f - Margin, width + 2f * Margin, NameHeight + 2f * Margin);
        }

        private static float Overlap(Rect box, List<Rect> placed, List<(int Owner, Rect Box)> obstacles, int self)
        {
            float total = 0f;
            for (int i = 0; i < placed.Count; i++) total += Area(box, placed[i]);
            for (int i = 0; i < obstacles.Count; i++)
            {
                if (obstacles[i].Owner != self) total += Area(box, obstacles[i].Box);
            }
            return total;
        }

        private static float Area(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }
    }
}
