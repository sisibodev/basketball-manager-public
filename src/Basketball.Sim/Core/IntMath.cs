using System;
using System.Collections.Generic;

namespace Basketball.Sim.Core
{
    // 판단 로직에서 double을 피하기 위한 정수 평균 (소수점 버림)
    public static class IntMath
    {
        public static int Mean<T>(IEnumerable<T> items, Func<T, int> selector)
        {
            long sum = 0;
            int count = 0;
            foreach (T item in items)
            {
                sum += selector(item);
                count++;
            }
            if (count == 0) throw new InvalidOperationException("mean of an empty sequence");
            return (int)(sum / count);
        }
    }
}
