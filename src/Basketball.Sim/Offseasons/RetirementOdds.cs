using System;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;

namespace Basketball.Sim.Offseasons
{
    // 규칙 판 34 (2026-11-15) 은퇴 확률: 나이 기본 확률 × 실력 배수 (× 계약이 남았으면 절반). 고정 컷이 없어 커리어마다 은퇴 시기가 달라진다.
    // 사용자: "매년 나이 + 종합으로 확률 넣고 은퇴" · 실제 NBA처럼 대개 계약이 끝나는 해에 은퇴하고 계약 중 은퇴는 드물게.
    // 판 17~33은 나이만 봤다 (35세 25% … 39세 100%, 실력과 계약은 보지 않았다)
    public static class RetirementOdds
    {
        public const int MinAge = 33;

        // 다음 시즌 나이 33 … 43세 이상
        private static readonly int[] AgeBp = { 800, 1200, 1800, 2600, 3600, 4800, 6000, 7200, 8200, 9000, Bp.Scale };

        // 화면 종합 90+ · 85~89 · 80~84 · 75~79 · 70~74 · 70 미만
        private static readonly (int minOvr, int pct)[] OvrPct = { (90, 30), (85, 50), (80, 70), (75, 100), (70, 140), (0, 200) };

        // 판 35 (2026-11-16 사용자: "종합 75 이상이면 선발 주전급이라 은퇴를 잘 안 했으면"): 75 이상만 낮춘다 (×퍼밀)
        private static readonly (int minOvr, int permille)[] StarOvrPermille = { (90, 100), (85, 150), (80, 250), (75, 400), (70, 1400), (0, 2000) };

        public const int UnderContractPct = 50;   // 다음 시즌 계약이 남았으면 (마지막 해가 선수 옵션이면 남지 않은 것으로 본다)

        public static int AgeChanceBp(int age) => age < MinAge ? 0 : AgeBp[Math.Min(age - MinAge, AgeBp.Length - 1)];

        public static int OvrPercent(int displayOvr)
        {
            foreach ((int minOvr, int pct) in OvrPct)
            {
                if (displayOvr >= minOvr) return pct;
            }
            return OvrPct[OvrPct.Length - 1].pct;
        }

        // 실력 배수 (퍼밀). starLongevity = 판 35
        public static int OvrPermille(int displayOvr, bool starLongevity)
        {
            if (!starLongevity) return OvrPercent(displayOvr) * 10;
            foreach ((int minOvr, int permille) in StarOvrPermille)
            {
                if (displayOvr >= minOvr) return permille;
            }
            return StarOvrPermille[StarOvrPermille.Length - 1].permille;
        }

        // age = 다음 시즌 나이, displayOvr = 화면 종합
        public static int ChanceBp(int age, int displayOvr, bool underContract, bool starLongevity = false)
        {
            int bp = AgeChanceBp(age);
            if (bp == 0) return 0;
            if (bp >= Bp.Scale) return Bp.Scale;   // 43세 이상은 실력과 상관없이 은퇴
            long scaled = (long)bp * OvrPermille(displayOvr, starLongevity) / 1000;
            if (underContract) scaled = scaled * UnderContractPct / 100;
            return (int)Math.Min(Bp.Scale, scaled);
        }

        // 오프시즌 시작(계약이 넘어가기 전): 이번 시즌으로 끝나는 계약이 아니고, 남은 마지막 해가 선수 옵션도 아니면 계약이 남은 것
        public static bool UnderContractNextSeason(Contract? c) =>
            c != null && c.YearsRemaining > 1 && !(c.YearsRemaining == 2 && c.FinalYearOption == ContractOption.Player);
    }
}
