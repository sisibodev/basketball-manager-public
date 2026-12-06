using System.Collections.Generic;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Records;

namespace Basketball.Unity.Replay
{
    // 선수 모델에는 등번호가 없어서 리그 커리어 기록의 선호 번호(실제 리그 팩의 실제 번호, 없으면 선수 Id로 정한 번호)로 정한다.
    // 같은 팀에서 선호 번호가 겹치면 명성(MVP·우승 같은 업적, Records.Prestige)이 높은 선수가 지키고 나머지는 다음 빈 번호 (2026-11-15부터, 그 전에는 선수 Id 순).
    // 육성 모드 내 선수는 고른 번호를 쓴다 (Pin). 명성이 더 높은 동료의 번호는 고를 수 없게 PlayerCareerSession이 막는다
    public static class JerseyNumbers
    {
        private const int Numbers = Prestige.Numbers;
        private static readonly Dictionary<int, int> Pinned = new Dictionary<int, int>();
        private static League _league;

        public static void Pin(int playerId, int number) => Pinned[playerId] = ((number % Numbers) + Numbers) % Numbers;

        public static void ClearPins() => Pinned.Clear();

        // 지금 화면에 띄운 리그 (명성·선호 번호를 읽는다). 없으면 선수 Id로 정한 번호만 쓴다
        public static void UseLeague(League league) => _league = league;

        public static Dictionary<int, int> Assign(IEnumerable<Player> roster) => Prestige.Assign(_league, roster, Pinned);
    }
}
