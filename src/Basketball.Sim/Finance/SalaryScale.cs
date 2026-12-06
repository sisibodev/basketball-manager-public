using System;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Finance
{
    // OVR → "시장 가치 연봉" (캡 대비 비율 곡선). 계약 생성과 트레이드 가치 평가가 같은 기준을 쓴다
    public static class SalaryScale
    {
        // (OVR, 캡 대비 bp) 구간 선형 보간. 첫 점 아래는 최소 연봉, 마지막 점 위는 최대 연봉
        private static readonly int[] OvrPoints = { 47, 54, 58, 62, 66, 70, 74, 78, 82 };   // 주특기가 생긴 리그 기준 (OVR이 1~2 오름)
        private static readonly int[] CapShareBp = { 0, 180, 450, 900, 1400, 2000, 2600, 3200, 3500 };

        public static long FairSalary(Player player, LeagueRules r) => FairSalary(player.Ovr, player.YearsPro, r);

        public static long FairSalary(int ovr, int yearsPro, LeagueRules r)
        {
            long min = CapMath.MinSalary(r, yearsPro);
            long max = CapMath.MaxSalary(r, yearsPro);
            long value = Bp.Apply(r.SalaryCap, ShareBp(ovr));
            return Contract.RoundToThousand(Math.Min(max, Math.Max(min, value)));
        }

        internal static int ShareBp(int ovr)
        {
            if (ovr <= OvrPoints[0]) return CapShareBp[0];
            for (int i = 1; i < OvrPoints.Length; i++)
            {
                if (ovr <= OvrPoints[i])
                {
                    int span = OvrPoints[i] - OvrPoints[i - 1];
                    return CapShareBp[i - 1] + (CapShareBp[i] - CapShareBp[i - 1]) * (ovr - OvrPoints[i - 1]) / span;
                }
            }
            return CapShareBp[CapShareBp.Length - 1];
        }
    }
}
