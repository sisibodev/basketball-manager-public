using System;

namespace Basketball.Sim.Model
{
    // 불변 능력치 묶음. 값 변경은 With()로 새 인스턴스를 만든다
    public sealed class Ratings
    {
        private readonly int[] _values;

        public Ratings(int[] values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (values.Length != RatingIds.Count)
            {
                throw new ArgumentException($"expected {RatingIds.Count} ratings, got {values.Length}", nameof(values));
            }

            _values = new int[RatingIds.Count];
            for (int i = 0; i < values.Length; i++)
            {
                _values[i] = Clamp(values[i]);
            }
        }

        public int this[RatingId id] => _values[(int)id];

        public Ratings With(RatingId id, int value)
        {
            var copy = (int[])_values.Clone();
            copy[(int)id] = value;
            return new Ratings(copy);
        }

        public int[] ToArray() => (int[])_values.Clone();

        private static int Clamp(int v)
        {
            if (v < RatingIds.Min) return RatingIds.Min;
            if (v > RatingIds.Max) return RatingIds.Max;
            return v;
        }
    }
}
