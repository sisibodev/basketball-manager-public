using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.PlayerMode
{
    // 내 선수의 한 시즌 기록 (정규 시즌 + 플레이오프 경기 수)
    public sealed class CareerSeasonLine
    {
        public int SeasonNumber { get; set; }
        public int Age { get; set; }
        public int Ovr { get; set; }          // 시즌이 끝났을 때
        public string TeamAbbr { get; set; } = string.Empty;
        public int Games { get; set; }
        public int Starts { get; set; }
        public int TimeDs { get; set; }
        public int Points { get; set; }
        public int Reb { get; set; }
        public int Ast { get; set; }
        public int Stl { get; set; }
        public int Blk { get; set; }
        public int Fgm { get; set; }
        public int Fga { get; set; }
        public int Tpm { get; set; }
        public int Tpa { get; set; }
        public int Ftm { get; set; }
        public int Fta { get; set; }
        public int PlayoffGames { get; set; }
        public bool Champion { get; set; }
        public int GameMvps { get; set; }      // 그 시즌 내 선수가 받은 경기 MVP (경기 요약의 MVP, 정규 시즌·플레이오프)
        // 그 시즌 더블더블·트리플더블·쿼드러플더블(이상) 경기 수. 한 경기는 가장 높은 쪽 하나로만 센다 (정규 시즌·플레이오프)
        public int DoubleDoubles { get; set; }
        public int TripleDoubles { get; set; }
        public int QuadrupleDoubles { get; set; }

        private const int DsPerMinute = 600; // TimeDs는 0.1초 단위

        // 경기당 평균 (0.1 단위 정수: 153 = 15.3)
        public int MinutesTenths => Games == 0 ? 0 : TimeDs * 10 / DsPerMinute / Games;
        public int PointsTenths => PerGameTenths(Points);
        public int ReboundsTenths => PerGameTenths(Reb);
        public int AssistsTenths => PerGameTenths(Ast);

        private int PerGameTenths(int total) => Games == 0 ? 0 : total * 10 / Games;

        // 끝난 시즌에서 내 선수 기록을 뽑는다. 이번 시즌에 뛰지 않았으면 경기 수 0
        public static CareerSeasonLine From(Season season, int playerId)
        {
            Player? p = season.League.FindPlayer(playerId);
            PlayerSeasonLine? reg = season.RegularSeasonStats.Find(playerId);
            PlayerSeasonLine? po = season.PlayoffStats.Find(playerId);
            Team? team = season.League.TeamOf(playerId);
            var line = new CareerSeasonLine
            {
                SeasonNumber = season.League.SeasonNumber,
                Age = p?.Age ?? 0,
                Ovr = p?.Ovr ?? 0,
                TeamAbbr = team?.Identity.Abbr ?? string.Empty,
                PlayoffGames = po?.Games ?? 0,
                Champion = team != null && season.ChampionId == team.Id,
            };
            if (reg != null)
            {
                line.Games = reg.Games;
                line.Starts = reg.Starts;
                line.TimeDs = reg.TimeDs;
                line.Points = reg.Points;
                line.Reb = reg.Reb;
                line.Ast = reg.Ast;
                line.Stl = reg.Stl;
                line.Blk = reg.Blk;
                line.Fgm = reg.Fgm;
                line.Fga = reg.Fga;
                line.Tpm = reg.Tpm;
                line.Tpa = reg.Tpa;
                line.Ftm = reg.Ftm;
                line.Fta = reg.Fta;
            }
            return line;
        }
    }

    // 더블더블 계열 기록 이름과 세는 칸 (한 경기는 가장 높은 쪽 하나)
    public static class MultiDoubles
    {
        public const int Kinds = 3;   // 0 더블더블, 1 트리플더블, 2 쿼드러플더블 이상

        public static readonly string[] Names = { "더블더블", "트리플더블", "쿼드러플더블" };

        // 두 자릿수 기록 수 → 칸 (없으면 -1)
        public static int KindOf(int doubleDigits) => doubleDigits < 2 ? -1 : System.Math.Min(doubleDigits, 4) - 2;

        public static string? Name(int doubleDigits) => KindOf(doubleDigits) < 0 ? null : Names[KindOf(doubleDigits)];

        public static void Add(CareerSeasonLine line, int[] counts)
        {
            line.DoubleDoubles = counts.Length > 0 ? counts[0] : 0;
            line.TripleDoubles = counts.Length > 1 ? counts[1] : 0;
            line.QuadrupleDoubles = counts.Length > 2 ? counts[2] : 0;
        }
    }

    // 커리어 전체 (시즌 순). 은퇴 화면과 저장에 쓴다
    public sealed class CareerRecord
    {
        public List<CareerSeasonLine> Seasons { get; set; } = new List<CareerSeasonLine>();
        public bool Retired { get; set; }

        public int Games => Sum(s => s.Games);
        public int Points => Sum(s => s.Points);
        public int Rebounds => Sum(s => s.Reb);
        public int Assists => Sum(s => s.Ast);
        public int Championships => Sum(s => s.Champion ? 1 : 0);
        public int PeakOvr => Max(s => s.Ovr);

        private int Sum(System.Func<CareerSeasonLine, int> f)
        {
            int total = 0;
            foreach (CareerSeasonLine s in Seasons) total += f(s);
            return total;
        }

        private int Max(System.Func<CareerSeasonLine, int> f)
        {
            int best = 0;
            foreach (CareerSeasonLine s in Seasons) best = System.Math.Max(best, f(s));
            return best;
        }
    }
}
