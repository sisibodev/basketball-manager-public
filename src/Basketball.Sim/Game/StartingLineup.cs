using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 선발 5명 (슬롯 0 PG ~ 4 C). 감독이 고른 선수를 먼저 세우고, 비었거나 뛸 수 없는 슬롯은
    // 그 포지션(±1)에서 OVR이 가장 높은 선수로 채운다. 경기 준비 화면과 시뮬이 같은 규칙을 쓴다
    public static class StartingLineup
    {
        // fit (규칙 판 38, 2026-11-18 사용자): 다섯 명은 그대로 고르고, 감독이 고른 선발이 없으면 자리만 다시 나눈다 (FitSlots)
        public static int[] Pick(IReadOnlyList<Player> roster, Func<int, bool> isAvailable, IReadOnlyList<int>? chosen = null, bool fit = false)
        {
            int[] lineup = Greedy(roster, isAvailable, chosen);
            return fit && (chosen == null || chosen.Count == 0) ? FitSlots(roster, lineup) : lineup;
        }

        // 다섯 명을 PG~C 자리에 다시 나눈다: 포지션이 어긋나는 거리 합이 가장 작은 배치, 같으면 키 큰 선수가 큰 자리(C → PF → SF …),
        // 그것도 같으면 종합이 높은 선수가 제 포지션에 선다. (앞 자리부터 차례로 채우면 센터 둘 중 더 좋은 쪽이 PF로 밀려났다)
        public static int[] FitSlots(IReadOnlyList<Player> roster, int[] lineup)
        {
            var five = new Player[lineup.Length];
            for (int i = 0; i < lineup.Length; i++)
            {
                five[i] = Find(roster, lineup[i]) ?? throw new InvalidOperationException($"player {lineup[i]} is not on the roster");
            }
            int[] best = lineup;
            (int dist, long height, long natural) bestKey = Key(five, IdentityOrder(lineup.Length));
            foreach (int[] order in Permutations(lineup.Length))
            {
                (int dist, long height, long natural) key = Key(five, order);
                bool better = key.dist < bestKey.dist
                    || (key.dist == bestKey.dist && (key.height > bestKey.height || (key.height == bestKey.height && key.natural > bestKey.natural)));
                if (!better) continue;
                bestKey = key;
                best = new int[lineup.Length];
                for (int slot = 0; slot < order.Length; slot++) best[slot] = five[order[slot]].Id;
            }
            return best;
        }

        // order[slot] = 그 자리에 설 선수 (five의 번호)
        private static (int dist, long height, long natural) Key(Player[] five, int[] order)
        {
            int dist = 0;
            long height = 0, natural = 0;
            for (int slot = 0; slot < order.Length; slot++)
            {
                Player p = five[order[slot]];
                int d = Distance(p, slot);
                dist += d > 1 ? d * OffPositionWeight : d;   // 두 칸 넘게 어긋나는 배치는 거의 쓰지 않는다
                height += (long)p.HeightCm * slot;
                if (d == 0) natural += p.Ovr;
            }
            return (dist, height, natural);
        }

        private const int OffPositionWeight = 10;

        private static int[] IdentityOrder(int n)
        {
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            return order;
        }

        // 0..n-1의 모든 순서 (Heap 알고리즘, 다섯이면 120가지)
        private static IEnumerable<int[]> Permutations(int n)
        {
            int[] a = IdentityOrder(n);
            var c = new int[n];
            yield return (int[])a.Clone();
            int i = 0;
            while (i < n)
            {
                if (c[i] < i)
                {
                    int j = i % 2 == 0 ? 0 : c[i];
                    (a[j], a[i]) = (a[i], a[j]);
                    yield return (int[])a.Clone();
                    c[i]++;
                    i = 0;
                }
                else
                {
                    c[i] = 0;
                    i++;
                }
            }
        }

        private static Player? Find(IReadOnlyList<Player> roster, int id)
        {
            foreach (Player p in roster)
            {
                if (p.Id == id) return p;
            }
            return null;
        }

        private static int[] Greedy(IReadOnlyList<Player> roster, Func<int, bool> isAvailable, IReadOnlyList<int>? chosen)
        {
            if (roster == null) throw new ArgumentNullException(nameof(roster));
            if (isAvailable == null) throw new ArgumentNullException(nameof(isAvailable));
            var lineup = new int[Positions.Count];
            var used = new HashSet<int>();

            if (chosen != null)
            {
                for (int slot = 0; slot < lineup.Length && slot < chosen.Count; slot++)
                {
                    int id = chosen[slot];
                    // 로스터를 먼저 본다: 고른 뒤 트레이드·FA로 떠난 선수는 뛸 수 있는지 물을 수 없다
                    if (id == 0 || used.Contains(id) || !Contains(roster, id) || !isAvailable(id)) continue;
                    lineup[slot] = id;
                    used.Add(id);
                }
            }

            for (int slot = 0; slot < lineup.Length; slot++)
            {
                if (lineup[slot] != 0) continue;
                Player? best = null;
                int bestValue = int.MinValue;
                foreach (Player p in roster)
                {
                    if (used.Contains(p.Id) || !isAvailable(p.Id)) continue;
                    int dist = Distance(p, slot);
                    if (dist > 1) continue;
                    int value = p.Ovr - dist * SimTuning.OutOfPositionPenalty;
                    if (value > bestValue)
                    {
                        best = p;
                        bestValue = value;
                    }
                }
                best ??= FirstFree(roster, used, isAvailable);
                lineup[slot] = best.Id;
                used.Add(best.Id);
            }
            return lineup;
        }

        public static int Distance(Player p, int slot)
        {
            var pos = (Position)slot;
            int d = Positions.Distance(p.Primary, pos);
            if (p.Secondary.HasValue)
            {
                int d2 = Positions.Distance(p.Secondary.Value, pos);
                if (d2 < d) d = d2;
            }
            return d;
        }

        private static bool Contains(IReadOnlyList<Player> roster, int id)
        {
            foreach (Player p in roster)
            {
                if (p.Id == id) return true;
            }
            return false;
        }

        // 포지션에 맞는 선수가 없을 때: 출전 가능한 아무나, 그래도 없으면 결장자라도 세운다 (코트 5명 유지)
        private static Player FirstFree(IReadOnlyList<Player> roster, HashSet<int> used, Func<int, bool> isAvailable)
        {
            foreach (Player p in roster)
            {
                if (!used.Contains(p.Id) && isAvailable(p.Id)) return p;
            }
            foreach (Player p in roster)
            {
                if (!used.Contains(p.Id)) return p;
            }
            throw new InvalidOperationException("not enough players to fill the court");
        }
    }
}
