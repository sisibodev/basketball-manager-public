using System.Collections.Generic;

namespace Basketball.Sim.Game
{
    // 스틸 뒤 속공: 뺏은 자리와 공보다 뒤에 있던 상대(복귀 수비수)로 정한다.
    // 공격 팀 기본 자리는 슬롯 순서대로 골대에 가까워지므로(PG가 가장 멀다), 공을 뺏기면 앞 슬롯 선수부터 수비로 먼저 돌아간다
    public static class FastBreakRules
    {
        public const int NoDefenderChanceBp = 10000;   // 복귀 수비 0명 (탑): 항상 속공
        public const int OneDefenderChanceBp = 7500;   // 1명 (윙): 2대1
        public const int ManyDefendersChanceBp = 2000; // 2명 이상: 대개 일반 공격
        public const int OutrunMargin = 0;             // 복귀 수비수보다 스피드가 이만큼 빠르면(같아도) 2대1을 혼자 끝낸다
        public const int ChaserMargin = 20;            // 공 뺏긴 선수가 이만큼 빠르면 뒤에서 따라붙어 원맨이 되지 않는다

        // 공보다 뒤에 있던 상대 수 (뺏긴 선수 제외)
        public static int DefendersBack(CourtZone zone)
        {
            switch (zone)
            {
                case CourtZone.TopOfKey:
                    return 0;
                case CourtZone.LeftWing:
                case CourtZone.RightWing:
                    return 1;
                case CourtZone.LeftElbow:
                case CourtZone.RightElbow:
                    return 3;
                default:
                    return 4;
            }
        }

        public static int ChanceBp(int defendersBack) =>
            defendersBack == 0 ? NoDefenderChanceBp : defendersBack == 1 ? OneDefenderChanceBp : ManyDefendersChanceBp;

        // 먼저 돌아가는 수비수의 슬롯 (앞 슬롯부터, 뺏긴 선수 제외)
        public static IReadOnlyList<int> BackSlots(CourtZone zone, int loserSlot, int players)
        {
            var slots = new List<int>();
            int count = DefendersBack(zone);
            for (int slot = 0; slot < players && slots.Count < count; slot++)
            {
                if (slot != loserSlot) slots.Add(slot);
            }
            return slots;
        }

        // 스틸한 선수가 혼자 마무리하나: 복귀 수비가 없고 뒤에서 빠르게 따라붙는 선수도 없거나, 복귀 수비수 하나를 스피드로 제친다
        public static bool IsOneManBreak(int defendersBack, int stealerSpeed, int loserSpeed, int backDefenderSpeed)
        {
            if (defendersBack == 0) return loserSpeed - stealerSpeed < ChaserMargin;
            return defendersBack == 1 && stealerSpeed - backDefenderSpeed >= OutrunMargin;
        }
    }
}
