using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 규칙 판 35 통증 (2026-11-16 사용자: "부상인데도 경기를 뛰는 부상 · 3경기 · 실력 5% 하락 · 1경기 결장보다 덜한 부상").
    // 결장하지 않고 소속 팀 3경기 동안 모든 능력치가 5% 낮아진다. 경기 뒤 뛴 시간에 비례해 굴린다 (주전 한 시즌 약 1번)
    public static class PlayingHurt
    {
        public const int Games = 3;
        public const int PenaltyBp = 500;                       // −5%
        public const int RatingBp = Bp.Scale - PenaltyBp;
        public const int PerMinutePpm = 450;                    // 1분에 0.045% (32분이면 약 1.4%, 70경기면 약 1번)
        public const int Ppm = 1_000_000;

        // 이번 경기에 뛴 시간(0.1초)으로 통증이 생길 확률 (ppm)
        public static int ChancePpm(int timeDs) => timeDs <= 0 ? 0 : (int)System.Math.Min(Ppm, (long)timeDs * PerMinutePpm / 600);

        // 통증으로 낮아진 화면 종합 (능력치를 모두 5% 낮춰 다시 잰다)
        public static int DisplayOvr(Player p) =>
            Ovr.Scale(Ovr.At(new Ratings(Enumerable.Range(0, RatingIds.Count).Select(i => (int)Bp.Apply(p.Ratings[(RatingId)i], RatingBp)).ToArray()), p.Primary));
    }
}
