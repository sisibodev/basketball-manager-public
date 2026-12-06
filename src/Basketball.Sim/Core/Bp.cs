namespace Basketball.Sim.Core
{
    // basis point (1/10000) 정수 연산. 확률과 배율은 모두 이 단위로 다룬다 (TeamDefence.Sim.Core.Fixed와 같은 원칙)
    public static class Bp
    {
        public const int Scale = 10000;

        public static long Apply(long value, int bp) => value * bp / Scale;

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
