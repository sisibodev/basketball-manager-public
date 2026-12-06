using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.UI
{
    // 화면에 쓰는 한글 표기 (게임은 한글로 플레이한다. 선수·팀 이름만 팩의 영어 이름)
    public static class Labels
    {
        public static string ConferenceName(Conference c) => c == Conference.East ? "동부" : "서부";

        public static string Goal(OwnerGoal g) => g switch
        {
            OwnerGoal.Contend => "우승 도전",
            OwnerGoal.Playoffs => "플레이오프 진출",
            OwnerGoal.Rebuild => "리빌딩",
            _ => g.ToString(),
        };

        public static string GoalDetail(OwnerGoal g) => g switch
        {
            OwnerGoal.Contend => "플레이오프 시리즈 1번 이상 승리",
            OwnerGoal.Playoffs => "플레이오프 진출",
            OwnerGoal.Rebuild => "승률 30% 이상, 사치세 내지 않기",
            _ => g.ToString(),
        };

        public static string Focus(TrainingFocus f) => f switch
        {
            TrainingFocus.Balanced => "균형",
            TrainingFocus.Shooting => "슈팅",
            TrainingFocus.Defense => "수비",
            TrainingFocus.Conditioning => "체력",
            TrainingFocus.Playmaking => "플레이메이킹",
            TrainingFocus.Rebounding => "리바운드",
            _ => f.ToString(),
        };

        public static string Intensity(TrainingIntensity i) => i switch
        {
            TrainingIntensity.Light => "가볍게",
            TrainingIntensity.Normal => "보통",
            TrainingIntensity.Hard => "강하게",
            _ => i.ToString(),
        };

        // 분야 설명: 오르는 능력치 (시뮬의 TrainingPlan.RatingsFor와 같은 목록)
        public static string FocusDetail(TrainingFocus f)
        {
            IReadOnlyList<RatingId> ids = TrainingPlan.RatingsFor(f);
            if (ids.Count == 0) return "능력치 변화 없음 (개인 훈련만)";
            if (f == TrainingFocus.Shooting) return "가드 3점·미드 · SF 3점·미드·골밑 · 빅맨 골밑·미드 · 모두 자유투 ↑";
            string line = string.Join(", ", ids.Select(Rating)) + " ↑";
            return f == TrainingFocus.Conditioning ? line + " · 매주 컨디션 +1.5%" : line;
        }

        public static string IntensityDetail(TrainingIntensity i) => i switch
        {
            TrainingIntensity.Light => "가볍게: 성장 절반, 매주 컨디션 +3%",
            TrainingIntensity.Normal => "보통: 기본 성장, 컨디션 변화 없음",
            TrainingIntensity.Hard => "강하게: 성장 1.5배, 매주 컨디션 −3%, 경기 중 부상 위험 ×1.25",
            _ => i.ToString(),
        };

        public static string Rating(RatingId r) => r switch
        {
            RatingId.MidRange => "미드레인지",
            RatingId.Three => "3점",
            RatingId.Inside => "골밑 마무리",
            RatingId.FreeThrow => "자유투",
            RatingId.Dribble => "드리블",
            RatingId.Pass => "패스",
            RatingId.OffReb => "공격 리바운드",
            RatingId.PerimeterD => "외곽 수비",
            RatingId.InsideD => "골밑 수비",
            RatingId.Block => "블록",
            RatingId.Steal => "스틸",
            RatingId.DefReb => "수비 리바운드",
            RatingId.Speed => "스피드",
            RatingId.Jump => "점프",
            RatingId.Strength => "힘",
            RatingId.Stamina => "체력",
            RatingId.IQ => "농구 지능",
            RatingId.Clutch => "클러치",
            RatingId.Mental => "멘탈",
            _ => r.ToString(),
        };

        // "3년 · 팀 옵션 · 버드", 계약이 없으면 "-"
        public static string Contract(Contract c, bool birdRights)
        {
            if (c == null) return "-";
            var parts = new List<string> { $"{c.YearsRemaining}년" };
            if (c.Kind == ContractKind.Rookie) parts.Add("루키");
            if (c.Kind == ContractKind.Minimum) parts.Add("최저");
            if (c.FinalYearOption == ContractOption.Team) parts.Add("팀 옵션");
            if (c.FinalYearOption == ContractOption.Player) parts.Add("선수 옵션");
            if (birdRights) parts.Add("버드");
            return string.Join(" · ", parts);
        }

        public static string Phase(SeasonPhase p) => p switch
        {
            SeasonPhase.Preseason => "프리시즌",
            SeasonPhase.RegularSeason => "정규 시즌",
            SeasonPhase.Playoffs => "플레이오프",
            SeasonPhase.Completed => "시즌 종료",
            _ => p.ToString(),
        };

        // 플레이오프 라운드 이름 (라운드의 시리즈 수로 정한다)
        public static string RoundName(IReadOnlyList<PlayoffSeries> round, int index) =>
            round.Count == 1 ? "파이널" : round.Count == 2 ? "컨퍼런스 결승" : round.Count == 4 ? "컨퍼런스 준결승" : $"{index + 1}라운드";

        public static string PlayInName(PlayInKind kind) => kind switch
        {
            PlayInKind.SevenEight => "7·8위전",
            PlayInKind.NineTen => "9·10위전",
            _ => "8번 시드 결정전",
        };

        // 양수 = 연승, 음수 = 연패
        public static string Streak(int streak) => streak > 0 ? $"{streak}연승" : streak < 0 ? $"{-streak}연패" : "-";

        public static string Record(TeamRecord r) => $"{r.Wins}승 {r.Losses}패";

        // 시즌 진행: 정규 시즌이면 "82경기 중 31경기", 그 밖에는 단계 이름 (남은 일수 대신 경기 수로 보여준다)
        public static string SeasonGames(Season s, int teamId)
        {
            bool regular = s.Phase == SeasonPhase.RegularSeason || s.Phase == SeasonPhase.Preseason;
            if (!regular || teamId < 0) return Phase(s.Phase);
            return $"{s.Options.GamesPerTeam}경기 중 {s.Standings.Of(teamId).Games}경기";
        }

        // 이번 시즌 정규 경기가 몇 경기 남았나 (정규 시즌이 아니면 알 수 없어 아주 큰 값)
        public static int GamesLeft(Season s, int teamId)
        {
            bool regular = s.Phase == SeasonPhase.RegularSeason || s.Phase == SeasonPhase.Preseason;
            return !regular || teamId < 0 ? int.MaxValue : System.Math.Max(0, s.Options.GamesPerTeam - s.Standings.Of(teamId).Games);
        }

        // 부상 결장이 남은 경기보다 길면 시즌 아웃
        public static bool SeasonOut(int gamesOut, int gamesLeft) => gamesOut > gamesLeft;

        // 달러 → "$139.2M"
        public static string Money(long dollars) => $"${dollars / 1_000_000.0:0.0}M";

        // 내림 표시: 살 수 있는지 판단하는 자리에서 $4.96M이 $5.0M으로 보이지 않게 한다
        public static string MoneyDown(long dollars) => $"${dollars / 100_000 / 10.0:0.0}M";

        // 모자란 금액: 올림 표시 (0.01M 단위). $0.04M 부족
        public static string MoneyShort(long dollars) => $"${(dollars + 9_999) / 10_000 / 100.0:0.00}M";

        // 반 경기 단위 승차 → "1.5", 0이면 "-"
        public static string GamesBehind(int halfGames) => halfGames <= 0 ? "-" : (halfGames / 2.0).ToString("0.#");
    }
}
