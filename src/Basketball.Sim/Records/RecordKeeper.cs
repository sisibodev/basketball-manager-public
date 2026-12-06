using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Records
{
    // 하루 경기가 끝날 때마다 리그 기록판을 따진다 (정규 시즌만). 난수·시뮬 상태를 건드리지 않아 경기 결과와 상관없다.
    // 한 경기 기록 = 그날 박스 스코어, 단일 시즌·통산 합계 = 지금까지 누계 (매일), 평균 기록 = 정규 시즌이 끝난 뒤 한 번
    public static class RecordKeeper
    {
        public const int AverageMinGamesPct = 70;   // 평균 기록 자격: 팀 경기 수의 70% 이상 출전 (NBA 기준)

        // 하루를 치르기 전에 부른다: 그날 경기가 정규 시즌인가 (개막일은 아직 Preseason이고 그날 하루가 정규 시즌을 연다)
        public static bool IsRegularDay(Season season) =>
            season.Phase == SeasonPhase.Preseason || season.Phase == SeasonPhase.RegularSeason;

        // regular = 그날 경기가 정규 시즌이었나 (하루를 치르기 전 단계로 정한다). 이번에 이력에 새로 남은 변경을 돌려준다
        public static IReadOnlyList<RecordChange> AfterDay(LeagueRecordBook book, Season season, IReadOnlyList<GameResult> results, bool regular)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            if (season == null) throw new ArgumentNullException(nameof(season));
            int before = book.History.Count;
            int n = season.League.SeasonNumber;
            if (regular)
            {
                Games(book, results ?? Array.Empty<GameResult>(), n);
                SeasonTotals(book, season, n);
                CareerTotals(book, season, n);
            }
            bool regularOver = season.Phase == SeasonPhase.Playoffs || season.Phase == SeasonPhase.Completed;
            if (regularOver && book.AveragesSeason != n)
            {
                Averages(book, season, n);
                book.AveragesSeason = n;
            }
            return book.History.Skip(before).ToList();
        }

        // ── 한 경기 ──

        private static readonly (string id, Func<PlayerLine, int> value)[] GameStats =
        {
            ("game-pts", l => l.Points), ("game-reb", l => l.Reb), ("game-ast", l => l.Ast), ("game-stl", l => l.Stl),
            ("game-blk", l => l.Blk), ("game-3pm", l => l.Tpm), ("game-ftm", l => l.Ftm),
        };

        private static void Games(LeagueRecordBook book, IReadOnlyList<GameResult> results, int n)
        {
            var lines = new List<(PlayerLine line, TeamBox own, TeamBox rival)>();
            foreach (GameResult r in results)
            {
                foreach (PlayerLine l in r.Home.Lines) if (l.Played) lines.Add((l, r.Home, r.Away));
                foreach (PlayerLine l in r.Away.Lines) if (l.Played) lines.Add((l, r.Away, r.Home));
            }
            foreach ((string id, Func<PlayerLine, int> value) in GameStats)
            {
                // 같은 날 여러 명이 넘으면 가장 큰 기록 하나만 이력에 남긴다 (같으면 선수 Id가 작은 쪽. 그날 두 번째 기록은 남기지 않는다)
                var best = lines.OrderByDescending(x => value(x.line)).ThenBy(x => x.line.Player.Id).FirstOrDefault();
                if (best.line == null) continue;
                book.Offer(Candidate(id, value(best.line), best.line.Player, best.own.Team.Identity.KoreanName, n,
                    $"vs {best.rival.Team.Identity.KoreanName}"));
            }
        }

        // ── 단일 시즌 합계 ──

        private static readonly (string id, Func<PlayerSeasonLine, int> value)[] SeasonStats =
        {
            ("season-pts", l => l.Points), ("season-reb", l => l.Reb), ("season-ast", l => l.Ast),
            ("season-stl", l => l.Stl), ("season-blk", l => l.Blk), ("season-3pm", l => l.Tpm),
        };

        private static void SeasonTotals(LeagueRecordBook book, Season season, int n)
        {
            List<PlayerSeasonLine> lines = season.RegularSeasonStats.All.Where(l => l.Games > 0).ToList();
            foreach ((string id, Func<PlayerSeasonLine, int> value) in SeasonStats) OfferBest(book, season.League, lines, id, value, n);
        }

        // ── 단일 시즌 평균 (정규 시즌이 끝난 뒤) ──

        private static void Averages(LeagueRecordBook book, Season season, int n)
        {
            int minGames = Math.Max(1, (season.Options.GamesPerTeam * AverageMinGamesPct + 99) / 100);
            List<PlayerSeasonLine> lines = season.RegularSeasonStats.All.Where(l => l.Games >= minGames).ToList();
            OfferBest(book, season.League, lines, "season-ppg", l => l.Points * 100 / l.Games, n);
            OfferBest(book, season.League, lines, "season-rpg", l => l.Reb * 100 / l.Games, n);
            OfferBest(book, season.League, lines, "season-apg", l => l.Ast * 100 / l.Games, n);
        }

        private static void OfferBest(LeagueRecordBook book, League league, List<PlayerSeasonLine> lines, string id, Func<PlayerSeasonLine, int> value, int n)
        {
            PlayerSeasonLine? best = lines.OrderByDescending(value).ThenBy(l => l.Player.Id).FirstOrDefault();
            if (best == null) return;
            Player p = league.FindPlayer(best.Player.Id) ?? best.Player;
            book.Offer(Candidate(id, value(best), p, TeamName(league, p.Id, best.TeamId), n, ""));
        }

        // ── 통산 (끝난 시즌 기록 + 이번 시즌) ──

        private const int CareerStatCount = 8;
        private static readonly string[] CareerIds = { "career-pts", "career-reb", "career-ast", "career-stl", "career-blk", "career-3pm", "career-ftm", "career-gp" };

        // 끝난 시즌 요약의 칸 (SeasonPlayerLine.S): 득점 2, 리바 3, 어시 4, 스틸 5, 블록 6, 3점 성공 9, 자유투 성공 11, 경기 0
        private static readonly int[] HistoryIndex = { 2, 3, 4, 5, 6, 9, 11, 0 };
        private const int HistoryStride = 13;

        // 이번 시즌 전까지 끝난 정규 시즌 합계 (선수 Id별, CareerIds 순서)
        public static Dictionary<int, int[]> PastCareerTotals(League league)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            var totals = new Dictionary<int, int[]>();
            foreach (SeasonSummary s in league.SeasonHistory.Where(s => s.Year < league.SeasonNumber))
            {
                foreach (SeasonPlayerLine l in s.Players ?? Array.Empty<SeasonPlayerLine>())
                {
                    if (l.S == null || l.S.Length < HistoryStride) continue;
                    if (!totals.TryGetValue(l.Id, out int[]? t)) totals[l.Id] = t = new int[CareerStatCount];
                    for (int i = 0; i < CareerStatCount; i++) t[i] += l.S[HistoryIndex[i]];
                }
            }
            return totals;
        }

        private static int[] Current(PlayerSeasonLine? l) => l == null
            ? new int[CareerStatCount]
            : new[] { l.Points, l.Reb, l.Ast, l.Stl, l.Blk, l.Tpm, l.Ftm, l.Games };

        private static void CareerTotals(LeagueRecordBook book, Season season, int n)
        {
            League league = season.League;
            Dictionary<int, int[]> past = PastCareerTotals(league);
            var ids = new HashSet<int>(past.Keys);
            foreach (PlayerSeasonLine l in season.RegularSeasonStats.All) if (l.Games > 0) ids.Add(l.Player.Id);

            var careers = new List<(Player player, int teamId, int[] totals)>();
            foreach (int id in ids)
            {
                Player? p = league.FindPlayer(id);   // 은퇴한 선수는 기록이 더 늘지 않는다
                if (p == null) continue;
                PlayerSeasonLine? now = season.RegularSeasonStats.Find(id);
                int[] totals = Current(now);
                if (past.TryGetValue(id, out int[]? before)) for (int i = 0; i < CareerStatCount; i++) totals[i] += before[i];
                careers.Add((p, now?.TeamId ?? -1, totals));
            }
            for (int i = 0; i < CareerStatCount; i++)
            {
                int best = -1;   // 가장 큰 값 (같으면 선수 Id가 작은 쪽). 매일 부르니 정렬 없이 한 번 훑는다
                for (int c = 0; c < careers.Count; c++)
                {
                    if (best < 0 || careers[c].totals[i] > careers[best].totals[i]
                        || (careers[c].totals[i] == careers[best].totals[i] && careers[c].player.Id < careers[best].player.Id)) best = c;
                }
                if (best < 0) continue;
                var top = careers[best];
                book.Offer(Candidate(CareerIds[i], top.totals[i], top.player, TeamName(league, top.player.Id, top.teamId), n, ""));
            }
        }

        private static string TeamName(League league, int playerId, int fallbackTeamId)
        {
            Team? team = league.TeamOf(playerId);
            if (team != null) return team.Identity.KoreanName;
            return fallbackTeamId >= 0 && fallbackTeamId < league.Teams.Count ? league.Teams[fallbackTeamId].Identity.KoreanName : "";
        }

        private static LeagueRecord Candidate(string id, int value, Player p, string team, int n, string detail) => new LeagueRecord
        {
            Id = id, Value = value, Holder = p.KoreanName, Team = team, Detail = detail, PlayerId = p.Id, SeasonNumber = n,
        };
    }
}
