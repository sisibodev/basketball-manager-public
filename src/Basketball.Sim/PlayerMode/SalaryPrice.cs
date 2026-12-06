using System;

namespace Basketball.Sim.PlayerMode
{
    // 육성 모드 유료 항목 값: 내 선수 연봉의 pct% 와 바닥값 중 큰 쪽 ($10K 단위로 반올림).
    // 연봉이 커져도 돈 쓰는 고민이 남도록 값이 연봉을 따라간다
    public static class SalaryPrice
    {
        private const long Step = 10_000;

        public static long Of(long salary, int pct, long floor)
        {
            if (pct < 0) throw new ArgumentOutOfRangeException(nameof(pct), pct, "must be 0 or more");
            long share = Math.Max(0, salary) / 100 * pct;
            share = (share + Step / 2) / Step * Step;
            return Math.Max(floor, share);
        }
    }
}
