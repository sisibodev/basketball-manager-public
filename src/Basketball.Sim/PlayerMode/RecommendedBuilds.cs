using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.PlayerMode
{
    // 선수 만들기의 포지션별 추천 분배 (2026-11-15). 처음 하는 사람이 한 번 눌러 바로 시작할 수 있게
    // 포지션 종합에 크게 반영되는 능력치를 먼저 채우고, 체력(출전 시간)·멘탈(성장 속도)에도 조금 넣는다. 합계는 늘 StartPoints
    public static class RecommendedBuilds
    {
        public sealed class Build
        {
            public Build(Position position, int heightCm, IReadOnlyList<int> points)
            {
                Position = position;
                HeightCm = heightCm;
                Points = points;
            }

            public Position Position { get; }
            public int HeightCm { get; }
            public IReadOnlyList<int> Points { get; }   // RatingId 순서
        }

        private static readonly Build[] Builds =
        {
            Make(Position.PG, 188, (RatingId.Pass, 20), (RatingId.Dribble, 20), (RatingId.Three, 20), (RatingId.PerimeterD, 14),
                (RatingId.Speed, 14), (RatingId.MidRange, 12), (RatingId.Steal, 10), (RatingId.Inside, 10), (RatingId.IQ, 10),
                (RatingId.Stamina, 10), (RatingId.Mental, 10)),
            Make(Position.SG, 196, (RatingId.Three, 20), (RatingId.MidRange, 18), (RatingId.PerimeterD, 16), (RatingId.Dribble, 14),
                (RatingId.Speed, 12), (RatingId.Inside, 10), (RatingId.Pass, 10), (RatingId.Steal, 10), (RatingId.Jump, 10),
                (RatingId.Stamina, 10), (RatingId.Mental, 10), (RatingId.Clutch, 10)),
            Make(Position.SF, 203, (RatingId.PerimeterD, 18), (RatingId.Inside, 18), (RatingId.MidRange, 16), (RatingId.Three, 14),
                (RatingId.InsideD, 12), (RatingId.DefReb, 12), (RatingId.Jump, 12), (RatingId.Dribble, 8), (RatingId.Pass, 8),
                (RatingId.Speed, 8), (RatingId.Strength, 6), (RatingId.Stamina, 10), (RatingId.Mental, 8)),
            Make(Position.PF, 206, (RatingId.Three, 20), (RatingId.MidRange, 16), (RatingId.DefReb, 16), (RatingId.Inside, 14),
                (RatingId.InsideD, 14), (RatingId.Strength, 12), (RatingId.Jump, 12), (RatingId.PerimeterD, 12), (RatingId.Block, 8),
                (RatingId.OffReb, 6), (RatingId.Stamina, 10), (RatingId.Mental, 10)),
            Make(Position.C, 211, (RatingId.Inside, 20), (RatingId.InsideD, 20), (RatingId.DefReb, 20), (RatingId.Block, 20),
                (RatingId.Strength, 18), (RatingId.OffReb, 16), (RatingId.Jump, 12), (RatingId.Stamina, 12), (RatingId.Mental, 12)),
        };

        public static Build For(Position position) => Builds[(int)position];

        private static Build Make(Position position, int heightCm, params (RatingId Id, int Points)[] picks)
        {
            var points = new int[RatingIds.Count];
            foreach ((RatingId id, int p) in picks) points[(int)id] = p;
            int total = 0;
            foreach (int p in points) total += p;
            if (total != PlayerCareer.StartPoints) throw new InvalidOperationException($"{position} recommended total {total} != {PlayerCareer.StartPoints}");
            return new Build(position, heightCm, Array.AsReadOnly(points));
        }
    }
}
