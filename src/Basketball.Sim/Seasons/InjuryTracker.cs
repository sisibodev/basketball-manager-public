using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 시즌 부상자 명단. 결장은 날짜가 아니라 "소속 팀 경기 수"로 센다 (정규 시즌·플레이오프 공통)
    internal sealed class InjuryTracker
    {
        private readonly Dictionary<int, int> _gamesOut = new Dictionary<int, int>();

        public int GamesOut(int playerId) => _gamesOut.TryGetValue(playerId, out int n) ? n : 0;

        // 남은 결장 경기를 줄인다 (육성 모드 부상 재활). 적어도 한 경기는 남긴다
        public void Shorten(int playerId, int games)
        {
            if (games <= 0 || !_gamesOut.TryGetValue(playerId, out int n)) return;
            _gamesOut[playerId] = System.Math.Max(1, n - games);
        }

        // 세이브: 선수 Id 순
        public Saves.IdCountSave[] Capture()
        {
            var ids = new List<int>(_gamesOut.Keys);
            ids.Sort();
            return ids.ConvertAll(id => new Saves.IdCountSave { Id = id, Count = _gamesOut[id] }).ToArray();
        }

        public void Load(IReadOnlyList<Saves.IdCountSave> saved)
        {
            _gamesOut.Clear();
            foreach (Saves.IdCountSave s in saved) _gamesOut[s.Id] = s.Count;
        }

        // NBA 규정처럼 경기마다 최소 8명은 뛸 수 있어야 한다
        public const int MinHealthyPlayers = 8;

        // 부상자 명단 (로스터 순서, 결정론적)
        public List<int> OutPlayers(Team team)
        {
            var ids = new List<int>();
            foreach (Player p in team.Roster)
            {
                if (GamesOut(p.Id) > 0) ids.Add(p.Id);
            }
            return ids;
        }

        // 이번 경기에 실제로 빠지는 선수. 건강한 선수가 8명보다 적으면 복귀가 가장 가까운 선수부터
        // 출전시킨다 (이 경기에 뛴 선수는 결장 경기 수를 차감하지 않는다)
        public List<int> SittingOut(Team team)
        {
            List<int> out_ = OutPlayers(team);
            int mustPlay = MinHealthyPlayers - (team.Roster.Count - out_.Count);
            if (mustPlay <= 0) return out_;

            // 남은 결장 경기 수가 적은 순, 같으면 로스터 순서 (List.Sort는 불안정하므로 인덱스로 동률 정리)
            var order = new List<(int id, int games, int index)>();
            for (int i = 0; i < out_.Count; i++) order.Add((out_[i], GamesOut(out_[i]), i));
            order.Sort((a, b) => a.games != b.games ? a.games.CompareTo(b.games) : a.index.CompareTo(b.index));

            var returning = new HashSet<int>();
            for (int i = 0; i < mustPlay && i < order.Count; i++) returning.Add(order[i].id);
            return out_.FindAll(id => !returning.Contains(id));
        }

        // 경기 없이 쉰 만큼 회복: 부상자 모두 결장 경기 수가 하나 줄어든다
        public void HealOneGame()
        {
            foreach (int id in new List<int>(_gamesOut.Keys))
            {
                int left = _gamesOut[id] - 1;
                if (left > 0) _gamesOut[id] = left;
                else _gamesOut.Remove(id);
            }
        }

        // wereOut: 이 경기에 결장한 선수. 한 경기씩 차감하고, 이 경기에서 다친 선수를 명단에 올린다
        public void AfterGame(IReadOnlyList<int> wereOut, GameResult result)
        {
            foreach (int id in wereOut)
            {
                int left = GamesOut(id) - 1;
                if (left > 0) _gamesOut[id] = left;
                else _gamesOut.Remove(id);
            }
            foreach (InjuryReport injury in result.Injuries)
            {
                _gamesOut[injury.PlayerId] = injury.GamesOut;
            }
        }
    }
}
