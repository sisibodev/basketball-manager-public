using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 끝난 시즌 한 팀의 성적
    public sealed class SeasonTeamLine
    {
        public int TeamId { get; set; }
        public string Abbr { get; set; } = "";
        public string Name { get; set; } = "";
        public bool East { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int Rank { get; set; }                  // 컨퍼런스 순위 (1부터)
        public string Finish { get; set; } = "";       // "우승", "파이널 준우승", "컨퍼런스 파이널", "플레이오프 1라운드", "플레이오프 탈락"
    }

    // 끝난 시즌 플레이오프 시리즈 하나
    public sealed class SeasonSeriesLine
    {
        public int Round { get; set; }                 // 1부터
        public int Pool { get; set; }                  // 0 = 동부(또는 단일 풀), 1 = 서부, -1 = 파이널
        public int HighId { get; set; }
        public int HighSeed { get; set; }
        public int LowId { get; set; }
        public int LowSeed { get; set; }
        public int HighWins { get; set; }
        public int LowWins { get; set; }
    }

    // 끝난 시즌 플레이인 경기 하나
    public sealed class SeasonPlayInLine
    {
        public int Pool { get; set; }                  // 0 = 동부, 1 = 서부
        public PlayInKind Kind { get; set; }
        public int HomeId { get; set; }
        public int HomeSeed { get; set; }
        public int AwayId { get; set; }
        public int AwaySeed { get; set; }
        public int WinnerId { get; set; }
        public int HomeScore { get; set; }
        public int AwayScore { get; set; }
    }

    // 끝난 시즌 수상·1위 기록 한 칸
    public sealed class SeasonLeader
    {
        public string Title { get; set; } = "";
        public string Name { get; set; } = "";
        public string Abbr { get; set; } = "";
        public string Value { get; set; } = "";
    }

    // 끝난 시즌 한 선수의 정규 시즌 기록. 세이브가 커지지 않게 숫자는 배열로 둔다
    public sealed class SeasonPlayerLine
    {
        public int Id { get; set; }
        public int TeamId { get; set; }
        public int Age { get; set; }
        public int Ovr { get; set; }                   // 시즌이 끝났을 때 (화면에는 Ovr.Scale로)
        public int[] S { get; set; } = System.Array.Empty<int>();   // 경기, 출전(0.1초), 득점, 리바, 어시, 스틸, 블록, 야투 성공·시도, 3점 성공·시도, 자유투 성공·시도

        public int Games => S[0];
        public int TimeDs => S[1];
        public int Points => S[2];
        public int Reb => S[3];
        public int Ast => S[4];
        public int Stl => S[5];
        public int Blk => S[6];
        public int Fgm => S[7];
        public int Fga => S[8];
        public int Tpm => S[9];
        public int Tpa => S[10];
        public int Ftm => S[11];
        public int Fta => S[12];
    }

    // 끝난 시즌 하나의 기록. 세이브에 그대로 들어가고 만든 뒤에는 바뀌지 않는다
    public sealed class SeasonSummary
    {
        public int Year { get; set; }
        public int ChampionId { get; set; } = -1;
        public int FinalsLoserId { get; set; } = -1;
        public string FinalsScore { get; set; } = "";  // "4-2" (우승 팀 먼저)
        public int MyTeamId { get; set; } = -1;        // 그 시즌 우리 팀
        public string MyPlayerLine { get; set; } = ""; // 육성 모드 내 선수 기록 "18.4점 · 7.1리바 · 3.2어시"
        public SeasonTeamLine[] Teams { get; set; } = System.Array.Empty<SeasonTeamLine>();
        public SeasonLeader[] Leaders { get; set; } = System.Array.Empty<SeasonLeader>();
        public SeasonPlayerLine[] Players { get; set; } = System.Array.Empty<SeasonPlayerLine>();
        public SeasonSeriesLine[] Series { get; set; } = System.Array.Empty<SeasonSeriesLine>();     // 이 기능 전에 끝난 시즌은 비어 있다
        public SeasonPlayInLine[] PlayIn { get; set; } = System.Array.Empty<SeasonPlayInLine>();     // 플레이인 없는 리그·이 기능 전에 끝난 시즌은 비어 있다

        public SeasonPlayerLine? PlayerLine(int id) => Players.FirstOrDefault(p => p.Id == id);

        public SeasonTeamLine? Team(int id) => Teams.FirstOrDefault(t => t.TeamId == id);
    }

    public static class SeasonHistoryBook
    {
        private const int MinGamesPct = 50;   // 평균 기록 1위는 팀 경기의 절반 이상 뛴 선수만

        // 오프시즌을 시작할 때 부른다. 난수를 쓰지 않아 경기 결과와 상관없다
        public static void Record(League league, Season season)
        {
            int year = league.SeasonNumber;
            if (league.SeasonHistory.Any(s => s.Year == year)) return;
            league.SeasonHistory.Add(Summarize(league, season, year));
        }

        public static SeasonSummary Summarize(League league, Season season, int year)
        {
            PlayoffBracket? bracket = season.Playoffs;
            PlayoffSeries? finals = bracket != null && bracket.IsComplete ? bracket.Rounds[bracket.Rounds.Count - 1][0] : null;
            int champion = bracket?.ChampionId ?? -1;
            int loser = finals == null ? -1 : finals.HighId == champion ? finals.LowId : finals.HighId;
            string score = finals == null ? "" : $"{System.Math.Max(finals.HighWins, finals.LowWins)}-{System.Math.Min(finals.HighWins, finals.LowWins)}";

            int me = season.Options.MyPlayerId;
            int myTeam = me >= 0 ? league.TeamOf(me)?.Id ?? -1 : season.Options.HumanTeamId;
            return new SeasonSummary
            {
                Year = year,
                ChampionId = champion,
                FinalsLoserId = loser,
                FinalsScore = score,
                MyTeamId = myTeam,
                MyPlayerLine = me >= 0 ? PlayerLine(season.RegularSeasonStats.Find(me)) : "",
                Teams = TeamLines(season, bracket, champion, loser),
                Leaders = Leaders(league, season),
                Players = PlayerLines(league, season),
                Series = SeriesLines(bracket),
                PlayIn = PlayInLines(season.PlayIn),
            };
        }

        private static SeasonSeriesLine[] SeriesLines(PlayoffBracket? bracket) =>
            bracket == null ? System.Array.Empty<SeasonSeriesLine>() : bracket.Rounds.SelectMany(r => r).Select(s => new SeasonSeriesLine
            {
                Round = s.Round, Pool = s.Pool, HighId = s.HighId, HighSeed = s.HighSeed, LowId = s.LowId, LowSeed = s.LowSeed, HighWins = s.HighWins, LowWins = s.LowWins,
            }).ToArray();

        private static SeasonPlayInLine[] PlayInLines(PlayInTournament? playIn)
        {
            if (playIn == null) return System.Array.Empty<SeasonPlayInLine>();
            var lines = new List<SeasonPlayInLine>();
            foreach (int pool in new[] { 0, 1 })
            {
                foreach (PlayInKind kind in new[] { PlayInKind.SevenEight, PlayInKind.NineTen, PlayInKind.Final })
                {
                    PlayInGame? g = playIn.Game(pool, kind);
                    if (g == null || !g.Played) continue;
                    lines.Add(new SeasonPlayInLine
                    {
                        Pool = pool, Kind = kind, HomeId = g.HomeId, HomeSeed = g.HomeSeed, AwayId = g.AwayId, AwaySeed = g.AwaySeed, WinnerId = g.WinnerId, HomeScore = g.HomeScore, AwayScore = g.AwayScore,
                    });
                }
            }
            return lines.ToArray();
        }

        private static SeasonTeamLine[] TeamLines(Season season, PlayoffBracket? bracket, int champion, int loser)
        {
            var lines = new List<SeasonTeamLine>();
            foreach (Conference conf in new[] { Conference.East, Conference.West })
            {
                IReadOnlyList<TeamRecord> ranked = season.Standings.Ranked(conf);
                for (int i = 0; i < ranked.Count; i++)
                {
                    TeamRecord r = ranked[i];
                    lines.Add(new SeasonTeamLine
                    {
                        TeamId = r.TeamId, Abbr = r.Team.Identity.Abbr, Name = r.Team.Identity.KoreanName, East = conf == Conference.East,
                        Wins = r.Wins, Losses = r.Losses, Rank = i + 1, Finish = FinishOf(season.PlayIn, bracket, r.TeamId, champion, loser),
                    });
                }
            }
            return lines.ToArray();
        }

        private static bool PlayedPlayIn(PlayInTournament? playIn, int teamId)
        {
            if (playIn == null) return false;
            foreach (int pool in new[] { 0, 1 })
            {
                foreach (PlayInKind kind in new[] { PlayInKind.SevenEight, PlayInKind.NineTen, PlayInKind.Final })
                {
                    PlayInGame? g = playIn.Game(pool, kind);
                    if (g != null && (g.HomeId == teamId || g.AwayId == teamId)) return true;
                }
            }
            return false;
        }

        private static string FinishOf(PlayInTournament? playIn, PlayoffBracket? bracket, int teamId, int champion, int loser)
        {
            if (bracket == null) return "";
            if (teamId == champion) return "우승";
            if (teamId == loser) return "파이널 준우승";
            int reached = 0;
            for (int r = 0; r < bracket.Rounds.Count; r++)
            {
                if (bracket.Rounds[r].Any(s => s.HighId == teamId || s.LowId == teamId)) reached = r + 1;
            }
            if (reached == 0) return PlayedPlayIn(playIn, teamId) ? "플레이인 탈락" : "플레이오프 탈락";
            return reached == bracket.Rounds.Count - 1 ? "컨퍼런스 파이널" : $"플레이오프 {reached}라운드";
        }

        private static SeasonPlayerLine[] PlayerLines(League league, Season season) =>
            season.RegularSeasonStats.All.Where(l => l.Games > 0).Select(l =>
            {
                Player p = league.FindPlayer(l.Player.Id) ?? l.Player;
                return new SeasonPlayerLine
                {
                    Id = p.Id, TeamId = l.TeamId, Age = p.Age, Ovr = p.Ovr,
                    S = new[] { l.Games, l.TimeDs, l.Points, l.Reb, l.Ast, l.Stl, l.Blk, l.Fgm, l.Fga, l.Tpm, l.Tpa, l.Ftm, l.Fta },
                };
            }).ToArray();

        private static SeasonLeader[] Leaders(League league, Season season)
        {
            var result = new List<SeasonLeader>();
            string AbbrOf(int teamId) => teamId >= 0 && teamId < league.Teams.Count ? league.Teams[teamId].Identity.Abbr : "";
            List<PlayerSeasonLine> lines = season.RegularSeasonStats.All.Where(l => l.Games > 0).ToList();
            if (lines.Count == 0) return result.ToArray();

            int minGames = System.Math.Max(1, lines.Max(l => l.Games) * MinGamesPct / 100);
            PlayerSeasonLine Best(System.Func<PlayerSeasonLine, double> value) => lines.Where(l => l.Games >= minGames).OrderByDescending(value).ThenBy(l => l.Player.Id).First();
            void Add(string title, PlayerSeasonLine l, string value) => result.Add(new SeasonLeader { Title = title, Name = l.Player.KoreanName, Abbr = AbbrOf(l.TeamId), Value = value });

            AwardVote? mvp = SeasonAwards.Regular(season).FirstOrDefault(a => a.Kind == AwardKind.Mvp)?.Winner;
            if (mvp != null) Add("MVP", mvp.Line, $"{AbbrOf(mvp.Line.TeamId)} · {PerGame(mvp.Line.Points, mvp.Line.Games)}점");
            PlayerSeasonLine scorer = Best(l => (double)l.Points / l.Games);
            Add("득점왕", scorer, $"{PerGame(scorer.Points, scorer.Games)}점");
            PlayerSeasonLine rebounder = Best(l => (double)l.Reb / l.Games);
            Add("리바운드왕", rebounder, $"{PerGame(rebounder.Reb, rebounder.Games)}개");
            PlayerSeasonLine shooter = lines.OrderByDescending(l => l.Tpm).ThenBy(l => l.Player.Id).First();
            Add("3점슛왕", shooter, $"{shooter.Tpm}개");
            return result.ToArray();
        }

        private static string PlayerLine(PlayerSeasonLine? l)
        {
            if (l == null || l.Games == 0) return "";
            return $"{PerGame(l.Points, l.Games)}점 · {PerGame(l.Reb, l.Games)}리바 · {PerGame(l.Ast, l.Games)}어시";
        }

        private static string PerGame(int total, int games) => ((double)total / games).ToString("0.0", CultureInfo.InvariantCulture);
    }
}
