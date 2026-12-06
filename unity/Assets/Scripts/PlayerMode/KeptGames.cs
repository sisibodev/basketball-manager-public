using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.PlayerMode
{
    // 명경기 보관함의 경기 한 판: 목록에 보여 줄 글과 다시 볼 기록
    public sealed class KeptGame
    {
        public string Id { get; set; } = "";
        public string When { get; set; } = "";
        public string Stage { get; set; } = "";
        public string Match { get; set; } = "";
        public string Score { get; set; } = "";
        public bool Won { get; set; }
        public string Line { get; set; } = "";
        public string Tag { get; set; } = "";
        public ArchivedGame Game { get; set; } = new ArchivedGame();
    }

    // 명경기 보관함: 마음에 든 경기 5판을 커리어에 남긴다 (디자인 ReplaySave·ReplayBox.dc.html)
    public static class KeptGames
    {
        public const int Max = 5;

        public static string IdOf(GameResult r) => r.Hash.ToString("x16");

        public static bool IsKept(PlayerCareerSession p, GameResult r)
        {
            string id = IdOf(r);
            return p.Data.KeptGames.Any(g => g.Id == id);
        }

        public static bool IsFull(PlayerCareerSession p) => p.Data.KeptGames.Count >= Max;

        // 칸이 없으면 먼저 Forget으로 비운다.
        // 좌표 기록도 함께 남겨 경기 화면과 같은 좌표 재생으로 다시 본다 (작업 90, 한 판 약 140KB).
        // 기록이 없는 경기(최근 경기 목록에서 밀려 기록을 뺀 경기 등)는 이벤트로만 다시 본다
        public static void Keep(PlayerCareerSession p, GameResult r)
        {
            if (IsFull(p)) throw new InvalidOperationException("the box is full");
            if (!IsKept(p, r)) p.Data.KeptGames.Add(Describe(p, r, withTrace: true));
        }

        public static void Forget(PlayerCareerSession p, string id) => p.Data.KeptGames.RemoveAll(g => g.Id == id);

        // 좌표 기록이 있으면 그 기록을 단 경기 (MyGameScreen이 좌표 재생을 고른다), 없으면 이벤트만
        public static GameResult Open(KeptGame g) => GameArchive.Restore(g.Game);

        public static bool HasTrace(KeptGame g) => !string.IsNullOrEmpty(g.Game?.Trace);

        // withTrace: 명경기 보관함만 좌표 기록을 넣는다 (최고 경기 · 부문별 하이 기록은 이벤트만 남겨 세이브를 작게)
        public static KeptGame Describe(PlayerCareerSession p, GameResult r, bool withTrace = false)
        {
            // 올스타전 (2026-11-16): 남겨 둔 올스타전 기록의 때 · 단계("시즌 N · 올스타전" · "올스타전")를 그대로 쓴다 (정규 시즌 날짜로 적지 않게)
            KeptGame allStar = p.Data.AllStarGames.FirstOrDefault(g => g.Id == IdOf(r));
            if (allStar != null) return Copy(allStar, withTrace && r.Trace != null ? GameArchive.Capture(r, withTrace: true) : allStar.Game);
            GameSummary sum = GameSummary.Build(r, p.MyId);
            PlayerLine me = sum.MyLine;
            int mine = sum.MySide >= 0 ? sum.MySide : GameResult.HomeSide;
            bool won = sum.WinnerSide == mine;
            return new KeptGame
            {
                Id = IdOf(r),
                When = $"시즌 {p.Year} · {p.Season.Day}일차",
                Stage = p.Season.Phase == SeasonPhase.RegularSeason ? "정규 시즌" : "플레이오프",
                Match = $"{r.Home.Team.Identity.KoreanName} vs {r.Away.Team.Identity.KoreanName}",
                Score = $"{r.HomeScore} : {r.AwayScore} {(won ? "승" : "패")}",
                Won = won,
                Line = me == null || !me.Played ? "뛰지 못한 경기" : $"{me.Points}점 · {me.Reb}리바운드 · {me.Ast}어시스트",
                Tag = TagOf(p, r),
                Game = GameArchive.Capture(r, withTrace),
            };
        }

        private static KeptGame Copy(KeptGame g, ArchivedGame game) => new KeptGame
        {
            Id = g.Id, When = g.When, Stage = g.Stage, Match = g.Match, Score = g.Score, Won = g.Won, Line = g.Line, Tag = g.Tag, Game = game,
        };

        // 방금 경기에서 세운 기록: 최고 경기가 먼저, 없으면 첫 번째 하이
        private static string TagOf(PlayerCareerSession p, GameResult r)
        {
            if (!ReferenceEquals(p.LastResult, r)) return "";
            if (p.LastBestGame != null) return p.LastBestGame;
            foreach ((string name, int value, bool career) in p.LastHighs.OrderByDescending(h => h.career))
            {
                return $"{(career ? "커리어 하이" : "시즌 하이")} {name} {value}";
            }
            return "";
        }
    }
}
