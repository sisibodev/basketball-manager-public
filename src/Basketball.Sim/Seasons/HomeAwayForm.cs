namespace Basketball.Sim.Seasons
{
    public enum HomeAwayStrength
    {
        None,
        Home,   // 홈 승률이 원정 승률보다 .250 이상 높다
        Away,   // 원정 승률이 홈 승률과 같거나 높다
    }

    // 규칙 판 35 홈·원정 강세 (2026-11-16 사용자): 20경기를 치른 뒤(21번째 경기부터) 홈 승률이 원정보다 .250 이상 높으면 홈 강세,
    // 원정 승률이 홈과 같거나 높으면 원정 강세. 강한 쪽 경기에서 컨디션 +3%p, 약한 쪽 경기에서 −3%p (그 경기에만, 100% 상한).
    // 기준이 다른 까닭: 시뮬의 홈 이점으로 홈 승률이 원정보다 평균 약 .145 높다 (같은 .150이면 홈 강세가 절반, 원정 강세는 거의 없었다)
    // 순위표는 정규 시즌 경기만 세므로 플레이인 · 플레이오프는 정규 시즌 최종 전적으로 고정된다 (사용자 결정)
    public static class HomeAwayForm
    {
        public const int MinGames = 20;
        public const int HomeGapPermille = 250;   // 홈 − 원정 승률이 이 이상이면 홈 강세
        public const int AwayGapPermille = 0;     // 홈 − 원정 승률이 이 이하면 원정 강세
        public const int ConditionBp = 300;

        public static HomeAwayStrength Of(TeamRecord r) => Of(r.HomeWins, r.HomeLosses, r.AwayWins, r.AwayLosses);

        // 전적만으로 (화면이 오늘 경기를 뺀 전적으로 다시 잴 때도 같은 기준을 쓴다)
        public static HomeAwayStrength Of(int homeWins, int homeLosses, int awayWins, int awayLosses)
        {
            int homeGames = homeWins + homeLosses, awayGames = awayWins + awayLosses;
            if (homeGames + awayGames < MinGames || homeGames == 0 || awayGames == 0) return HomeAwayStrength.None;
            int gap = homeWins * 1000 / homeGames - awayWins * 1000 / awayGames;
            return gap >= HomeGapPermille ? HomeAwayStrength.Home : gap <= AwayGapPermille ? HomeAwayStrength.Away : HomeAwayStrength.None;
        }

        // 그 팀이 이번 경기(atHome)에서 받는 컨디션 변화 (bp): +300 / −300 / 0
        public static int ConditionDeltaBp(HomeAwayStrength s, bool atHome) => s switch
        {
            HomeAwayStrength.Home => atHome ? ConditionBp : -ConditionBp,
            HomeAwayStrength.Away => atHome ? -ConditionBp : ConditionBp,
            _ => 0,
        };

        // 홈 · 원정 승률 (1000분율, 경기가 없으면 0)
        public static int HomePermille(TeamRecord r) => r.HomeWins + r.HomeLosses == 0 ? 0 : r.HomeWins * 1000 / (r.HomeWins + r.HomeLosses);
        public static int AwayPermille(TeamRecord r) => r.AwayWins + r.AwayLosses == 0 ? 0 : r.AwayWins * 1000 / (r.AwayWins + r.AwayLosses);
    }
}
