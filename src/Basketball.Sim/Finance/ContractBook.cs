using System.Collections.Generic;

namespace Basketball.Sim.Finance
{
    // 선수 Id → 계약, 현 소속 팀에서 보낸 시즌 수 (버드 권리 판정). 트레이드되면 계약과 버드 권리가 함께 따라간다.
    // 팀별 데드 머니(웨이브한 선수의 남은 연봉)도 여기서 관리한다
    public sealed class ContractBook
    {
        private readonly Dictionary<int, Contract> _contracts = new Dictionary<int, Contract>();
        private readonly Dictionary<int, int> _seasonsWithTeam = new Dictionary<int, int>();
        private readonly Dictionary<int, List<Contract>> _deadMoney = new Dictionary<int, List<Contract>>();

        public int Count => _contracts.Count;

        public Contract? Of(int playerId) => _contracts.TryGetValue(playerId, out Contract? c) ? c : null;

        public int SeasonsWithTeam(int playerId) => _seasonsWithTeam.TryGetValue(playerId, out int n) ? n : 0;

        public bool HasBirdRights(int playerId, LeagueRules rules) => SeasonsWithTeam(playerId) >= rules.BirdRightsSeasons;

        // 팀이 이번 시즌 부담하는 데드 머니 합계
        public long DeadMoney(int teamId)
        {
            if (!_deadMoney.TryGetValue(teamId, out List<Contract>? list)) return 0;
            long total = 0;
            foreach (Contract c in list) total += c.CurrentSalary;
            return total;
        }

        internal void Set(int playerId, Contract contract, int seasonsWithTeam)
        {
            _contracts[playerId] = contract;
            _seasonsWithTeam[playerId] = seasonsWithTeam;
        }

        internal Contract? Remove(int playerId)
        {
            if (!_contracts.TryGetValue(playerId, out Contract? c)) return null;
            _contracts.Remove(playerId);
            _seasonsWithTeam.Remove(playerId);
            return c;
        }

        internal void AddDeadMoney(int teamId, Contract remaining)
        {
            if (!_deadMoney.TryGetValue(teamId, out List<Contract>? list))
            {
                list = new List<Contract>();
                _deadMoney[teamId] = list;
            }
            list.Add(remaining);
        }

        // 새 시즌: 계약은 호출자가 개별로 넘기고(옵션·만료 처리 때문에), 데드 머니는 1년씩 줄인다
        internal void AdvanceDeadMoney(IEnumerable<int> teamIds)
        {
            foreach (int teamId in teamIds)
            {
                if (!_deadMoney.TryGetValue(teamId, out List<Contract>? list)) continue;
                var next = new List<Contract>();
                foreach (Contract c in list)
                {
                    Contract? rest = c.Advance();
                    if (rest != null) next.Add(rest);
                }
                _deadMoney[teamId] = next;
            }
        }

        internal void IncrementTenure(int playerId) => _seasonsWithTeam[playerId] = SeasonsWithTeam(playerId) + 1;

        // 저장용: 계약이 있는 선수 Id (오름차순)
        internal List<int> PlayerIds()
        {
            var ids = new List<int>(_contracts.Keys);
            ids.Sort();
            return ids;
        }

        internal IReadOnlyList<Contract> DeadMoneyOf(int teamId) =>
            _deadMoney.TryGetValue(teamId, out List<Contract>? list) ? list : (IReadOnlyList<Contract>)System.Array.Empty<Contract>();
    }
}
