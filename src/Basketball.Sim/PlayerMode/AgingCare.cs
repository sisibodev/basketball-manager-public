using System;
using System.Collections.Generic;
using Basketball.Sim.Development;

namespace Basketball.Sim.PlayerMode
{
    // 노화 관리 아이템 등급. 세이브 옆 파일에 이름으로 남으므로 이름을 바꾸지 않는다
    public enum AgingCareTier
    {
        None,
        Recovery,      // 회복 관리: 다음 오프시즌 노화 하락 ×85%
        MedicalStaff,  // 전담 의료진: ×70%
    }

    // 육성 모드 노화 관리: 시즌이 시작하기 전(개막 전)에 MinAge세 이상이면 돈을 내고 산다.
    // 그 시즌 뒤 오프시즌 한 번만 내 선수의 능력치 하락(Progression의 음수 변화)에 비율을 곱한다. 해마다 다시 사야 한다. 은퇴 나이는 그대로.
    // 값은 곧 시작할 시즌 내 연봉에 비례하고 바닥값이 있다: 회복 관리 max($3M, 연봉 8%) · 전담 의료진 max($8M, 20%)
    public static class AgingCare
    {
        public const int MinAge = 28;

        public static IReadOnlyList<AgingCareTier> Tiers { get; } = new[] { AgingCareTier.Recovery, AgingCareTier.MedicalStaff };

        // salary = 곧 시작할 시즌 내 연봉. gentleAging (규칙 판 34 이상): 회복 관리 max($3M, 30%) · 전담 의료진 max($8M, 50%)
        // (2026-11-17 사용자: 노화 시기엔 연봉이 높아 돈 여유가 있다 — "제일 좋은 효과는 연봉에 절반, 그 앞에껀 30퍼센트". 전에는 4% · 10%)
        public static long Price(AgingCareTier tier, long salary, bool gentleAging = false) => tier switch
        {
            AgingCareTier.Recovery => gentleAging ? SalaryPrice.Of(salary, 30, 3_000_000) : SalaryPrice.Of(salary, 8, 3_000_000),
            AgingCareTier.MedicalStaff => gentleAging ? SalaryPrice.Of(salary, 50, 8_000_000) : SalaryPrice.Of(salary, 20, 8_000_000),
            _ => 0,
        };

        // 하락에 곱하는 비율 (100 = 그대로)
        public static int DeclinePct(AgingCareTier tier) => tier switch
        {
            AgingCareTier.Recovery => 85,
            AgingCareTier.MedicalStaff => 70,
            _ => Progression.FullDeclinePct,
        };

        public static string Name(AgingCareTier tier) => tier switch
        {
            AgingCareTier.Recovery => "회복 관리",
            AgingCareTier.MedicalStaff => "전담 의료진",
            _ => "없음",
        };

        public static bool IsDefined(AgingCareTier tier) => Enum.IsDefined(typeof(AgingCareTier), tier);
    }
}
