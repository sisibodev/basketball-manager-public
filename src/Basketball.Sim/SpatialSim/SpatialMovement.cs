using System;

namespace Basketball.Sim.SpatialSim
{
    // 좌표 기록에서 "서 있는 시간"을 잰다. 하프코트 공격(공이 프런트코트에 있고 누가 가지고 있는 프레임)만 본다.
    // 서 있다 = 한 프레임(0.5초)에 1ft 미만으로 움직였다. 경기 결과에는 영향이 없다
    public sealed class SpatialMovement
    {
        public const int StandingUnits = 10;
        public const int LongStandFrames = 6;   // 3초 이상 연속으로 서 있으면 "오래 서 있다"
        private const int MaxRun = 512;

        private readonly long[] _offBallRuns = new long[MaxRun];
        private readonly long[] _holdRuns = new long[MaxRun];
        private readonly long[] _touchRuns = new long[MaxRun];
        private long _longestSum;

        public int Games { get; private set; }
        public long OffBallFrames { get; private set; }
        public long OffBallStanding { get; private set; }
        public long OffBallLongStanding { get; private set; }
        public long OffBallFeet { get; private set; }
        public int LongestOffBallFrames { get; private set; }
        public long HandlerFrames { get; private set; }
        public long HandlerStanding { get; private set; }

        public double AverageLongestOffBallSeconds => Games == 0 ? 0 : _longestSum * 0.5 / Games;
        public double LongestOffBallSeconds => LongestOffBallFrames * 0.5;
        public double OffBallFeetPerSecond => OffBallFrames == 0 ? 0 : OffBallFeet * 2.0 / OffBallFrames;

        public double OffBallStandSeconds(int percentile) => Percentile(_offBallRuns, percentile) * 0.5;
        public double HoldSeconds(int percentile) => Percentile(_holdRuns, percentile) * 0.5;
        public double TouchSeconds(int percentile) => Percentile(_touchRuns, percentile) * 0.5;
        public double MeanHoldSeconds => Mean(_holdRuns) * 0.5;
        public double MeanTouchSeconds => Mean(_touchRuns) * 0.5;

        public void Add(SpatialTrace trace)
        {
            if (trace == null) throw new ArgumentNullException(nameof(trace));
            Games++;
            var standing = new int[5];
            var ids = new int[5];
            int holder = 0, hold = 0, touch = 0, longest = 0;

            for (int f = 1; f < trace.FrameCount; f++)
            {
                int side = trace.OffenseSide(f);
                bool eligible = trace.OffenseSide(f - 1) == side && trace.BallHolderId(f) != 0 && trace.BallY(f) <= Court.HalfY;
                if (!eligible)
                {
                    for (int i = 0; i < 5; i++) CloseOffBall(standing, i);
                    Close(_holdRuns, ref hold);
                    Close(_touchRuns, ref touch);
                    holder = 0;
                    continue;
                }

                int now = trace.BallHolderId(f);
                if (now != holder)
                {
                    Close(_holdRuns, ref hold);
                    Close(_touchRuns, ref touch);
                    holder = now;
                }
                for (int i = 0; i < 5; i++)
                {
                    int id = trace.PlayerId(f, side, i);
                    if (id != ids[i] || trace.PlayerId(f - 1, side, i) != id)
                    {
                        CloseOffBall(standing, i);
                        ids[i] = id;
                    }
                    if (trace.PlayerId(f - 1, side, i) != id) continue;

                    int moved = Court.Dist(trace.X(f - 1, side, i), trace.Y(f - 1, side, i), trace.X(f, side, i), trace.Y(f, side, i));
                    bool still = moved < StandingUnits;
                    if (id == now)
                    {
                        CloseOffBall(standing, i);
                        HandlerFrames++;
                        touch++;
                        if (still)
                        {
                            HandlerStanding++;
                            hold++;
                        }
                        else
                        {
                            Close(_holdRuns, ref hold);
                        }
                        continue;
                    }

                    OffBallFrames++;
                    OffBallFeet += moved / 10;
                    if (still)
                    {
                        OffBallStanding++;
                        standing[i]++;
                        if (standing[i] > longest) longest = standing[i];
                    }
                    else
                    {
                        CloseOffBall(standing, i);
                    }
                }
            }
            for (int i = 0; i < 5; i++) CloseOffBall(standing, i);
            Close(_holdRuns, ref hold);
            Close(_touchRuns, ref touch);
            _longestSum += longest;
            if (longest > LongestOffBallFrames) LongestOffBallFrames = longest;
        }

        private void CloseOffBall(int[] standing, int slot)
        {
            if (standing[slot] >= LongStandFrames) OffBallLongStanding += standing[slot];
            Close(_offBallRuns, ref standing[slot]);
        }

        private static void Close(long[] runs, ref int run)
        {
            if (run > 0) runs[Math.Min(run, MaxRun - 1)]++;
            run = 0;
        }

        private static double Mean(long[] runs)
        {
            long count = 0, sum = 0;
            for (int i = 1; i < runs.Length; i++)
            {
                count += runs[i];
                sum += runs[i] * i;
            }
            return count == 0 ? 0 : (double)sum / count;
        }

        private static int Percentile(long[] runs, int percentile)
        {
            long total = 0;
            for (int i = 1; i < runs.Length; i++) total += runs[i];
            long need = (total * percentile + 99) / 100, seen = 0;
            for (int i = 1; i < runs.Length; i++)
            {
                seen += runs[i];
                if (seen >= need && total > 0) return i;
            }
            return 0;
        }
    }
}
