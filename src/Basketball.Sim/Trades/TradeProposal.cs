using System;
using System.Collections.Generic;

namespace Basketball.Sim.Trades
{
    // 두 팀 간 선수 교환 제안. 한쪽이 아무도 보내지 않는 것(샐러리 덤프)도 허용한다
    public sealed class TradeProposal
    {
        public TradeProposal(int teamA, IReadOnlyList<int> teamASends, int teamB, IReadOnlyList<int> teamBSends)
        {
            if (teamA == teamB) throw new ArgumentException("a trade needs two different teams", nameof(teamB));
            ASends = Copy(teamASends, nameof(teamASends));
            BSends = Copy(teamBSends, nameof(teamBSends));
            if (ASends.Count + BSends.Count == 0) throw new ArgumentException("a trade must move at least one player");

            var seen = new HashSet<int>();
            foreach (int id in ASends) if (!seen.Add(id)) throw new ArgumentException($"player {id} appears twice");
            foreach (int id in BSends) if (!seen.Add(id)) throw new ArgumentException($"player {id} appears twice");

            TeamA = teamA;
            TeamB = teamB;
        }

        public int TeamA { get; }
        public int TeamB { get; }
        public IReadOnlyList<int> ASends { get; }
        public IReadOnlyList<int> BSends { get; }

        public IReadOnlyList<int> Sends(int teamId) => teamId == TeamA ? ASends : BSends;
        public IReadOnlyList<int> Receives(int teamId) => teamId == TeamA ? BSends : ASends;

        private static IReadOnlyList<int> Copy(IReadOnlyList<int> ids, string name)
        {
            if (ids == null) throw new ArgumentNullException(name);
            var copy = new int[ids.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = ids[i];
            return Array.AsReadOnly(copy);
        }
    }
}
