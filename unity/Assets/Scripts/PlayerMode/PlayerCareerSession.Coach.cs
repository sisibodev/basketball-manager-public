using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Coaching;

namespace Basketball.Unity.PlayerMode
{
    // 작업 84 감독 교체 소식: 지난 오프시즌 감독 평가(규칙 판 25)에서 바뀐 팀 기록(League.CoachChanges, 세이브에 남는다).
    // 내 팀(지금 소속 팀)이 바뀌었으면 새 시즌 첫 홈에 알림을 한 번 띄우고, 리그 소식 · 홈 기조 카드는 그 시즌 내내 보여 준다
    public sealed partial class PlayerCareerSession
    {
        public string CoachChangeKey => $"{League.SeasonNumber}-coach";

        // 이번 시즌을 앞둔 오프시즌에 바뀐 팀 모두 (팀 Id 순)
        public IReadOnlyList<CoachChange> SeasonCoachChanges =>
            League.CoachChanges.Where(c => c.SeasonNumber == League.SeasonNumber).ToList();

        // 지금 소속 팀의 이번 시즌 변화 (없으면 null). 오프시즌에 팀을 옮겼으면 옮긴 팀 기준이다
        public CoachChange MyCoachChange =>
            TeamId < 0 ? null : League.CoachChanges.LastOrDefault(c => c.SeasonNumber == League.SeasonNumber && c.TeamId == TeamId);

        // 아직 안 본 내 팀 감독 교체 · 기조 변경 알림 (없으면 null)
        public CoachChange PendingCoachChange => Retired || Data.SeenAlerts.Contains(CoachChangeKey) ? null : MyCoachChange;

        public void SeeCoachChange() => SeeAlert(CoachChangeKey);
    }
}
