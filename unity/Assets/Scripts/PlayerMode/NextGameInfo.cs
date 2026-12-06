using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;

namespace Basketball.Unity.PlayerMode
{
    // 다음 경기 정보 (상대가 없으면 Opp가 null이고 Message에 까닭)
    internal struct NextGameInfo
    {
        public Team Opp;
        public bool Home;
        public string Title;     // "다음 경기 · 내일 · 원정"
        public string Right;     // "82경기 중 3경기" / "시리즈 1승 0패"
        public string Message;

        // "@ 새크라멘토" / "vs 보스턴" (상대가 없으면 까닭)
        public string OppLine => Opp == null ? Message : $"{(Home ? "vs" : "@")} {NextGames.ShortName(Opp.Identity)}";
    }

    // 다음 경기 안내: 내 선수 홈 "다음 경기" 판과 경기 요약 아래 줄(확정 시안 D11S01)이 같이 쓴다
    internal static class NextGames
    {
        public static NextGameInfo Of(PlayerCareerSession p)
        {
            PlayInGame playIn = p.MyPlayInGame;
            if (playIn != null)
            {
                bool home = playIn.HomeId == p.TeamId;
                return new NextGameInfo
                {
                    Opp = p.League.Teams[home ? playIn.AwayId : playIn.HomeId], Home = home,
                    Title = $"플레이인 {Labels.PlayInName(playIn.Kind)} · {(home ? "홈" : "원정")}", Right = "단판",
                };
            }
            PlayoffSeries series = p.MySeries;
            if (series != null && !series.IsOver) return SeriesGame(p, series);
            ScheduledGame? g = p.NextScheduledGame();
            if (g.HasValue && p.Team != null)
            {
                bool home = g.Value.HomeId == p.TeamId;
                int days = g.Value.Day - p.Season.Day;
                string when = days <= 0 ? "오늘" : days == 1 ? "내일" : $"{days}일 뒤";
                return new NextGameInfo
                {
                    Opp = p.League.Teams[home ? g.Value.AwayId : g.Value.HomeId], Home = home,
                    Title = $"다음 경기 · {when} · {(home ? "홈" : "원정")}", Right = Labels.SeasonGames(p.Season, p.TeamId),
                };
            }
            return new NextGameInfo { Title = "다음 경기", Right = Labels.SeasonGames(p.Season, p.TeamId), Message = NoGameText(p) };
        }

        private static NextGameInfo SeriesGame(PlayerCareerSession p, PlayoffSeries series)
        {
            bool home = series.NextHomeId == p.TeamId;
            bool high = series.HighId == p.TeamId;
            int won = high ? series.HighWins : series.LowWins, lost = high ? series.LowWins : series.HighWins;
            int round = p.Season.Playoffs.Rounds.Count - 1;
            return new NextGameInfo
            {
                Opp = p.League.Teams[home ? series.NextAwayId : series.NextHomeId], Home = home,
                Title = $"{GameName(p.Season.Playoffs, round, series.GamesPlayed + 1)} · {(home ? "홈" : "원정")}", Right = $"시리즈 {won}승 {lost}패",
            };
        }

        // 플레이오프 경기 이름 ("플레이오프 1라운드 2차전", "컨퍼런스 결승 3차전")
        public static string GameName(PlayoffBracket bracket, int round, int gameNumber)
        {
            string name = Labels.RoundName(bracket.Rounds[round], round);
            return $"{(round == 0 ? "플레이오프 " : "")}{name} {gameNumber}차전";
        }

        public static string NoGameText(PlayerCareerSession p) =>
            p.IsFinished ? "시즌이 끝났습니다"
            : p.Season.Phase == SeasonPhase.Playoffs && p.Season.Playoffs == null ? (p.StillInPlayoffs ? "플레이인이 끝나면 1라운드가 시작됩니다" : "플레이오프에 못 나갔습니다 · 다른 팀 경기 진행 중")
            : p.Season.Phase == SeasonPhase.Playoffs ? (p.StillInPlayoffs ? "다음 라운드를 기다리는 중" : "플레이오프 탈락 · 다른 팀 경기 진행 중")
            : p.Team == null ? "소속 팀이 없습니다" : "남은 경기가 없습니다";

        // 짧은 팀 이름 (도시 이름, 없으면 전체 이름)
        public static string ShortName(TeamIdentity id) => string.IsNullOrEmpty(id.CityKo) ? id.KoreanName : id.CityKo;

        // 플레이오프에서 탈락해 남은 플레이오프를 한 번에 진행하는 때
        public static bool Eliminated(PlayerCareerSession p) => p.Season.Phase == SeasonPhase.Playoffs && !p.StillInPlayoffs;

        // 부상으로 남은 결장 경기 (시즌이 끝났거나 겨울 캠프 중이면 0)
        public static int InjuryGames(PlayerCareerSession p) => p.IsFinished || p.AtWinterCamp ? 0 : p.Season.InjuryGamesRemaining(p.MyId);

        public static bool SeasonOut(PlayerCareerSession p, int hurt) => p.Team != null && Labels.SeasonOut(hurt, Labels.GamesLeft(p.Season, p.Team.Id));

        // 홈 붉은 띠 (확정 시안 D11S06): "부상 중 · 6경기 결장 · 복귀 예정 10번째 경기"
        public static string InjuryBand(PlayerCareerSession p, int hurt)
        {
            if (SeasonOut(p, hurt)) return "부상 중 · 시즌 아웃 · 복귀 예정 다음 시즌";
            string text = $"부상 중 · {hurt}경기 결장";
            bool regular = p.Season.Phase == SeasonPhase.RegularSeason || p.Season.Phase == SeasonPhase.Preseason;
            if (!regular || p.Team == null) return text;
            int back = p.Season.Standings.Of(p.Team.Id).Games + hurt + 1;
            return back > p.Season.Options.GamesPerTeam ? $"{text} · 복귀 예정 플레이오프" : $"{text} · 복귀 예정 {back}번째 경기";
        }

        // 경기 요약 아래 줄 붉은 칩 (확정 시안 D11S05): "부상 · 6경기 결장"
        public static string InjuryChip(PlayerCareerSession p, int hurt) => SeasonOut(p, hurt) ? "부상 · 시즌 아웃" : $"부상 · {hurt}경기 결장";

        // 홈 "추천" 칸에 켜진 줄 수 (PlayerHomePage.TodoCard와 같은 기준: 집 안내 · 노화 관리 · 무료 스킬 칸 · 새 리그 소식)
        public static int TodoCount(PlayerCareerSession p)
        {
            int n = 0;
            if (p.StarterHint != null) n++;
            if (p.AgingCareOpen) n++;
            if (p.FreeSkillPicks > 0) n++;
            if (p.UnseenNews.Count > 0) n++;
            return n;
        }

        // 내 선수 홈에 먼저 볼 알림창이 있다 (PlayerHomePage.Dialogs: 등번호 · 시상식 · 플레이오프 알림 · 환생)
        public static bool HomeAlertPending(PlayerCareerSession p) =>
            p.JerseyTaken || (p.PendingAwards != null && p.PendingAwards.Any()) || p.CurrentPlayoffAlert != null
            || p.PendingTeamChanges.Count > 0 || p.PendingRebirth != null;
    }
}
