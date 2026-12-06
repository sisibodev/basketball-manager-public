using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Game;

namespace Basketball.Sim.Seasons
{
    // 규칙 판 35 통증 명단: 선수별 남은 경기 수 (소속 팀 경기마다 하나씩 준다, 뛰든 안 뛰든)
    internal sealed class PainTracker
    {
        private const ulong PainSalt = 0x7A11;   // 경기 시드에서 떼어 낸 통증 굴림 (경기 결과 난수와 겹치지 않게)

        private readonly Dictionary<int, int> _gamesLeft = new Dictionary<int, int>();

        public int GamesLeft(int playerId) => _gamesLeft.TryGetValue(playerId, out int n) ? n : 0;

        public IEnumerable<int> Hurt => _gamesLeft.Keys;

        // 세이브: 선수 Id 순
        public Saves.IdCountSave[] Capture()
        {
            var ids = new List<int>(_gamesLeft.Keys);
            ids.Sort();
            return ids.ConvertAll(id => new Saves.IdCountSave { Id = id, Count = _gamesLeft[id] }).ToArray();
        }

        public void Load(IReadOnlyList<Saves.IdCountSave>? saved)
        {
            _gamesLeft.Clear();
            if (saved == null) return;
            foreach (Saves.IdCountSave s in saved) _gamesLeft[s.Id] = s.Count;
        }

        // 경기 없이 쉰 만큼 낫는다 (겨울 캠프 휴식)
        public void HealOneGame()
        {
            foreach (int id in new List<int>(_gamesLeft.Keys)) Step(id);
        }

        // 경기 뒤: 두 팀 명단의 통증을 한 경기씩 줄이고, 뛴 선수(이 경기에서 다친 선수 빼고)는 뛴 시간만큼 새 통증을 굴린다
        public void AfterGame(GameResult result)
        {
            var injured = new HashSet<int>();
            foreach (InjuryReport x in result.Injuries) injured.Add(x.PlayerId);
            Rng rng = Rng.Derive(result.Seed, PainSalt);
            foreach (TeamBox box in new[] { result.Home, result.Away })
            {
                foreach (PlayerLine line in box.Lines)
                {
                    int id = line.Player.Id;
                    if (injured.Contains(id))
                    {
                        _gamesLeft.Remove(id);   // 결장 부상이 생기면 통증은 지운다 (결장이 더 무겁다)
                        continue;
                    }
                    if (_gamesLeft.ContainsKey(id))
                    {
                        Step(id);
                        continue;   // 통증이 있던 선수는 이 경기에서 새로 굴리지 않는다
                    }
                    int chance = PlayingHurt.ChancePpm(line.TimeDs);
                    if (chance > 0 && rng.NextInt(PlayingHurt.Ppm) < chance) _gamesLeft[id] = PlayingHurt.Games;
                }
            }
        }

        private void Step(int id)
        {
            int left = GamesLeft(id) - 1;
            if (left > 0) _gamesLeft[id] = left;
            else _gamesLeft.Remove(id);
        }
    }
}
