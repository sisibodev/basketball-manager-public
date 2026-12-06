using Basketball.Sim.Game;

namespace Basketball.Sim.Coaching
{
    public enum CoachChangeKind
    {
        Fired,     // 감독 경질 → 새 감독 부임 (새 기조)
        Adapted,   // 감독은 그대로, 로스터에 맞게 기조만 바꿈
    }

    // 경질 사유 (CoachChanges.OnHotSeat의 세 조건, 여럿이면 앞의 것)
    public enum CoachFireReason
    {
        None,
        WinNowMissedPlayoffs,       // 윈나우 팀 플레이오프 탈락
        LosingSeasons,              // 승률 .350 미만 2시즌 연속
        LongTenureMissedPlayoffs,   // 5시즌 이상 맡고 플레이오프 2번 연속 탈락
    }

    // 작업 84: 오프시즌 감독 평가(규칙 판 25)에서 바뀐 팀 하나의 기록. 화면(내 팀 알림 · 리그 소식 · 홈 기조 카드)에 쓰고 세이브에 남는다.
    // 기록만 한다 (시뮬 결과에는 쓰지 않는다)
    public sealed class CoachChange
    {
        public int SeasonNumber { get; set; }   // 새 감독 · 새 기조로 시작하는 시즌 (평가한 시즌 + 1)
        public int TeamId { get; set; }
        public CoachChangeKind Kind { get; set; }
        public string OldCoach { get; set; } = "";   // 영어 이름 (화면은 KoreanNames.Of)
        public string NewCoach { get; set; } = "";   // 기조만 바꿨으면 OldCoach와 같다
        public int OldTenure { get; set; }            // 떠난(또는 그대로인) 감독이 이 팀에서 마친 시즌 수 (평가한 시즌 포함)
        public TacticCardId OldStyle { get; set; }
        public TacticCardId NewStyle { get; set; }
        public CoachFireReason Reason { get; set; }   // Adapted는 None

        public CoachChange Copy() => new CoachChange
        {
            SeasonNumber = SeasonNumber, TeamId = TeamId, Kind = Kind, OldCoach = OldCoach, NewCoach = NewCoach, OldTenure = OldTenure,
            OldStyle = OldStyle, NewStyle = NewStyle, Reason = Reason,
        };
    }
}
