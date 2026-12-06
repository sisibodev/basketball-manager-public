using System;
using System.Collections.Generic;
using System.Linq;

namespace Basketball.Sim.Offseasons
{
    // 드래프트 지명 자리: 몇 라운드 몇 순위 (순위는 그 라운드 안에서 1부터. DraftResult.Pick은 전체 순번)
    public readonly struct DraftSlot
    {
        public DraftSlot(int round, int pickInRound, int teamId)
        {
            Round = round;
            PickInRound = pickInRound;
            TeamId = teamId;
        }

        public int Round { get; }
        public int PickInRound { get; }
        public int TeamId { get; }   // 지명한 팀

        // 지난 드래프트 결과에서 그 선수의 지명 자리 (지명되지 않았거나 결과가 없으면 null).
        // 라운드 안 순위 = 같은 라운드에서 전체 순번이 그 선수 이하인 지명 수 (팀 수가 바뀌어도 맞다)
        public static DraftSlot? Of(IReadOnlyList<DraftResult>? results, int playerId)
        {
            if (results == null) return null;
            DraftResult? mine = results.FirstOrDefault(r => r != null && r.PlayerId == playerId);
            if (mine == null) return null;
            int pick = results.Count(r => r != null && r.Round == mine.Round && r.Pick <= mine.Pick);
            return new DraftSlot(Math.Max(1, mine.Round), Math.Max(1, pick), mine.TeamId);
        }
    }
}
