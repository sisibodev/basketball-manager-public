using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;

namespace Basketball.Unity.Editor
{
    // 은퇴식 · 은퇴 기록 화면 캡처용 가짜 커리어 (PlayerModeShots의 Retirement · Ceremony1~5 · CeremonyLow)
    public static partial class PlayerModeShots
    {
        // 은퇴식 시안 예시 (P52): 19시즌 DET 4 → BOS 6 → MIA 9 · MVP 1 (시즌 7) · 파이널 MVP 1 (시즌 10) · 우승 2 (시즌 7, 10) · 36,975점
        // → 레거시 176.5점 레전드, 마이애미 영구결번, 명예의 전당 헌액
        private static void FakeLegend(PlayerCareerSession p)
        {
            int[] shown = { 47, 59, 75, 88, 95, 98, 99, 99, 98, 96, 94, 92, 90, 87, 85, 81, 77, 73, 68 };
            for (int i = 0; i < shown.Length; i++)
            {
                int s = i + 1;
                const int g = 76;
                p.Data.Seasons.Add(new CareerSeasonLine
                {
                    SeasonNumber = s, Age = 19 + i, Ovr = RawFor(shown[i]), TeamAbbr = s <= 4 ? "DET" : s <= 10 ? "BOS" : "MIA", Games = g, Starts = g, TimeDs = g * 2000 * 10,
                    Points = i == 0 ? 1947 : 1946, Reb = i == 0 ? 300 : 305, Ast = i == 0 ? 228 : 229, Tpm = i == 0 ? 146 : 153, Tpa = 400, Stl = 80, Blk = 20,
                    PlayoffGames = s >= 3 && s <= 14 ? 10 : 0, Champion = s == 7 || s == 10,
                });
                p.Data.TeamRecords.Add($"{40 + i % 7 * 3}승 {42 - i % 7 * 3}패");
            }
            p.Data.Awards.Add("시즌 7 MVP");
            p.Data.Awards.Add("시즌 10 플레이오프 MVP");
        }

        // 낮은 등급 예시: 지금 소속 팀에서 5시즌, 선발 없이 조금씩 → 벤치 (은퇴식은 ③에서 끝난다)
        private static void FakeBench(PlayerCareerSession p)
        {
            int[] shown = { 52, 58, 63, 66, 64 };
            string team = p.Team?.Identity.Abbr ?? "";
            for (int i = 0; i < shown.Length; i++)
            {
                const int g = 40;
                p.Data.Seasons.Add(new CareerSeasonLine
                {
                    SeasonNumber = i + 1, Age = 19 + i, Ovr = RawFor(shown[i]), TeamAbbr = team, Games = g, Starts = 0, TimeDs = g * 900 * 10,
                    Points = g * 4, Reb = g * 2, Ast = g, Tpm = g / 2, Tpa = g * 2,
                });
                p.Data.TeamRecords.Add($"{30 + i}승 {52 - i}패");
            }
        }

        // 화면 종합이 shown 이상이 되는 가장 낮은 원래 값
        private static int RawFor(int shown)
        {
            for (int raw = 0; raw < 100; raw++)
            {
                if (Ovr.Scale(raw) >= shown) return raw;
            }
            return 99;
        }

        // 올루키 팀 캡처 (-rookieRank N): 내 선수를 올루키 순위 N(0부터, 0~4 1군 · 5~9 2군 · 10~ 못 듦)에 넣은 시상식을 위에 다시 연다
        private static AwardsCeremony AllRookieShot(Shell shell, PlayerCareerSession p, int rank)
        {
            IReadOnlyList<SeasonAward> awards = p.PendingAwards;
            SeasonAward all = awards.FirstOrDefault(a => a.Kind == AwardKind.AllRookie);
            PlayerSeasonLine line = p.Season.RegularSeasonStats.All.FirstOrDefault(l => l.Player.Id == p.MyId);
            if (all == null || line == null || all.Top.Count == 0) return ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).Ceremony;
            List<AwardVote> top = all.Top.Where(v => v.Player.Id != p.MyId).ToList();
            rank = System.Math.Max(0, System.Math.Min(rank, top.Count));
            top.Insert(rank, new AwardVote(p.Me, line, rank < top.Count ? top[rank].Score : top[top.Count - 1].Score, 0));
            var list = awards.Select(a => a.Kind == AwardKind.AllRookie ? new SeasonAward(AwardKind.AllRookie, top) : a).ToList();
            return AwardsCeremony.Open(shell.Canvas.transform, p.Season, list, p.MyId, $"시즌 {p.Year} 시상식",
                $"정규 시즌 종료 · {p.Season.Options.GamesPerTeam}경기 기준", "플레이오프로", () => { });
        }
    }
}
