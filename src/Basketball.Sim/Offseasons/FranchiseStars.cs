using Basketball.Sim.Core;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Offseasons
{
    // 규칙 판 23: 계약이 끝난 프랜차이즈 스타에게 원소속 팀이 FA 전에 먼저 재계약을 제안한다.
    // 스타는 기본적으로 받아들이지만, 사기가 낮으면 반드시, 리빌딩 팀의 30세 이상이면 60%, 그 밖에도 10%는 시장에 나간다
    public static class FranchiseStars
    {
        public const int LowMorale = 35;            // 이 사기 미만이면 떠난다
        public const int ContenderAge = 30;         // 리빌딩 팀에서 이 나이 이상이면 우승을 원해 떠나기 쉽다
        public const int RebuildVeteranLeaveBp = 6000;
        public const int BaseLeaveBp = 1000;

        public static int LeaveChanceBp(int morale, TeamDirection direction, int age)
        {
            if (morale < LowMorale) return Bp.Scale;
            if (direction == TeamDirection.Rebuild && age >= ContenderAge) return RebuildVeteranLeaveBp;
            return BaseLeaveBp;
        }
    }
}
