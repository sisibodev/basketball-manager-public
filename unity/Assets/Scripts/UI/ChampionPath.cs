using System.Collections.Generic;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.UI
{
    // 우승 팀이 플레이오프에서 지나온 길: 라운드마다 상대와 시리즈 승패 (시상식에 상이 하나일 때 B안 P53AwardsChampion)
    public sealed class ChampionRound
    {
        public string Name { get; set; } = "";   // "1라운드" · "서부 결승" · "파이널"
        public int OpponentId { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public bool Final { get; set; }
    }

    public static class ChampionPath
    {
        // 우승 팀이 치른 시리즈 (첫 라운드부터). 플레이오프가 없거나 우승 팀이 아직 없으면 빈 목록
        public static IReadOnlyList<ChampionRound> Of(PlayoffBracket bracket, League league)
        {
            var path = new List<ChampionRound>();
            if (bracket?.ChampionId is not int champ) return path;
            for (int r = 0; r < bracket.Rounds.Count; r++)
            {
                IReadOnlyList<PlayoffSeries> round = bracket.Rounds[r];
                foreach (PlayoffSeries s in round)
                {
                    if (s.HighId != champ && s.LowId != champ) continue;
                    bool high = s.HighId == champ;
                    path.Add(new ChampionRound
                    {
                        Name = RoundName(round, r, league, champ),
                        OpponentId = high ? s.LowId : s.HighId,
                        Wins = high ? s.HighWins : s.LowWins,
                        Losses = high ? s.LowWins : s.HighWins,
                        Final = round.Count == 1,
                    });
                    break;
                }
            }
            return path;
        }

        // 우승 팀의 플레이오프 시드 (첫 시리즈에서. 모르면 0)
        public static int SeedOf(PlayoffBracket bracket)
        {
            if (bracket?.ChampionId is not int champ || bracket.Rounds.Count == 0) return 0;
            foreach (PlayoffSeries s in bracket.Rounds[0])
            {
                if (s.HighId == champ) return s.HighSeed;
                if (s.LowId == champ) return s.LowSeed;
            }
            return 0;
        }

        // 컨퍼런스 결승은 "동부 결승" · "서부 결승", 나머지는 Labels.RoundName ("1라운드" · "컨퍼런스 준결승" · "파이널")
        private static string RoundName(IReadOnlyList<PlayoffSeries> round, int index, League league, int champ)
        {
            if (round.Count != 2 || league == null || champ < 0 || champ >= league.Teams.Count) return Labels.RoundName(round, index);
            return league.Teams[champ].Identity.Conference == Conference.West ? "서부 결승" : "동부 결승";
        }

        // 화면에 짧게 쓰는 팀 이름 (도시 이름, 없으면 한글 이름)
        public static string ShortName(TeamIdentity team) => team.CityKo.Length > 0 ? team.CityKo : team.KoreanName;
    }
}
