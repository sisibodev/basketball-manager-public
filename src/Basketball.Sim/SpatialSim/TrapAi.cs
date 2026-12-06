using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 더블팀. 수비는 포스트·사이드라인·에이스에게 공 없는 수비 하나를 더 보내 2초 동안 둘러싼다.
    // 공 가진 선수는 둘에게 둘러싸이면 슛·돌파를 접고 패스로 빠져나온다 (트랩을 간 수비가 비운 동료가 열린다)
    internal static class TrapAi
    {
        public static bool IsDoubled(SpatialWorld w) => DefendersNear(w, w.BallX, w.BallY) >= 2;

        // 트랩을 간 수비가 실제로 붙었다. 페인트에서 도움 수비와 겹친 것은 슛 수비 감점이 이미 다루므로 여기 안 넣는다
        public static bool Trapped(SpatialWorld w) => w.TrapSlot >= 0 && IsDoubled(w);

        public static int DefendersNear(SpatialWorld w, int x, int y)
        {
            int ds = w.DefSide, n = 0;
            for (int i = 0; i < 5; i++)
            {
                if (Court.Dist(x, y, w.X[ds][i], w.Y[ds][i]) <= SpatialTuning.DoubleRange) n++;
            }
            return n;
        }

        // 틱마다: 트랩 중이면 시간을 줄이고, 아니면 갈지 정한다
        public static void Update(SpatialWorld w)
        {
            bool noTrapHere = w.BallY > Court.HalfY || w.DrivingNow;   // 돌파는 도움 수비 몫, 백코트에서는 안 간다
            if (w.TrapSlot >= 0)
            {
                if (noTrapHere)
                {
                    End(w);
                    return;
                }
                w.Diag.CountTrapTick();
                if (--w.TrapTicks <= 0) End(w);
                return;
            }
            if (w.TrapCooldown > 0)
            {
                w.TrapCooldown--;
                return;
            }
            if (noTrapHere || w.ZoneDefense || w.TouchTicks < SpatialTuning.TrapMinTouchTicks) return;
            int bp = ChanceBp(w);
            if (bp <= 0 || !w.G.Rng.Chance(bp)) return;
            int trapper = PickTrapper(w);
            if (trapper < 0) return;
            w.TrapSlot = trapper;
            w.TrapTicks = SpatialTuning.TrapTicks;
            w.Diag.CountTrap();
            if (RotatorSlot(w) >= 0) w.Diag.CountTrapRotation();
        }

        // 공이 떠나거나 시간이 다 되면 트랩을 푼다. 바로 다시 가지는 않는다
        public static void End(SpatialWorld w)
        {
            if (w.TrapSlot < 0) return;
            w.TrapSlot = -1;
            w.TrapTicks = 0;
            w.TrapCooldown = SpatialTuning.TrapCooldownTicks;
        }

        // 공격이 새로 시작되거나 데드볼 뒤 이어질 때: 트랩도 쉬는 시간도 없던 일로
        public static void Reset(SpatialWorld w)
        {
            w.TrapSlot = -1;
            w.TrapTicks = 0;
            w.TrapCooldown = 0;
        }

        // 어디서 트랩을 가나 (틱마다 확률): 포스트, 사이드라인·코너, 에이스
        private static int ChanceBp(SpatialWorld w)
        {
            int x = w.BallX, y = w.BallY, bp = 0;
            if (Court.ToRim(x, y) <= SpatialTuning.PostTrapRimDist) bp += SpatialTuning.PostTrapBp;
            if ((x <= -SpatialTuning.SidelineTrapX || x >= SpatialTuning.SidelineTrapX) && y <= SpatialTuning.SidelineTrapY) bp += SpatialTuning.SidelineTrapBp;
            if (IsAce(w)) bp += SpatialTuning.AceTrapBp;
            return bp * w.DefStyle.TrapPct / 100;
        }

        private static bool IsAce(SpatialWorld w)
        {
            PlayerState me = w.HandlerState;
            foreach (PlayerState o in w.Off.Court)
            {
                if (o.RosterRank < me.RosterRank) return false;
            }
            return true;
        }

        // 트랩을 갈 수비: 공에서 가깝고, 맡은 선수가 공에서 멀거나 3점이 약한 쪽
        private static int PickTrapper(SpatialWorld w)
        {
            int ds = w.DefSide, off = w.OffSide, bx = w.BallX, by = w.BallY;
            int best = -1, bestValue = int.MinValue;
            for (int i = 0; i < 5; i++)
            {
                if (i == w.Handler || w.Stun[ds][i] > 0) continue;
                int dist = Court.Dist(bx, by, w.X[ds][i], w.Y[ds][i]);
                if (dist > SpatialTuning.TrapRange) continue;
                int value = Court.Dist(bx, by, w.X[off][i], w.Y[off][i]) - dist * 2;
                if (w.Off.Court[i][RatingId.Three] < SpatialTuning.LowThreeRating) value += SpatialTuning.TrapWeakShooterBonus;
                if (value <= bestValue) continue;
                bestValue = value;
                best = i;
            }
            return best;
        }

        // 로테이션: 트랩을 간 수비가 비운 선수를, 공 가진 선수·트랩 수비가 아닌 수비 중 맡은 선수가 공에서 가장 먼 쪽이 맡아
        // 자기 선수와 비운 선수 사이로 옮겨 선다. 돌려주는 값은 그 수비 슬롯, 없으면 -1
        public static int RotatorSlot(SpatialWorld w)
        {
            if (w.TrapSlot < 0) return -1;
            int ds = w.DefSide, off = w.OffSide, bx = w.BallX, by = w.BallY;
            int best = -1, farthest = int.MinValue;
            for (int i = 0; i < 5; i++)
            {
                if (i == w.Handler || i == w.TrapSlot || w.Stun[ds][i] > 0) continue;
                int d = Court.Dist(bx, by, w.X[off][i], w.Y[off][i]);
                if (d <= farthest) continue;
                farthest = d;
                best = i;
            }
            return best;
        }

        public static void PlanRotator(SpatialWorld w, PlayerState p, int slot, int ownX, int ownY)
        {
            int off = w.OffSide, open = w.TrapSlot;
            int tx = ownX + (w.X[off][open] - ownX) * SpatialTuning.TrapRotateShare / 100;
            int ty = ownY + (w.Y[off][open] - ownY) * SpatialTuning.TrapRotateShare / 100;
            w.SetTarget(w.DefSide, slot, tx, ty, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
        }

        // 트랩 수비의 목표: 지금 있는 쪽에서 공으로 붙는다 (맡은 수비의 반대편이 된다)
        public static void PlanTrapper(SpatialWorld w, PlayerState p, int slot)
        {
            int ds = w.DefSide;
            int x = w.X[ds][slot], y = w.Y[ds][slot], bx = w.BallX, by = w.BallY;
            int d = Court.Dist(x, y, bx, by), gap = SpatialTuning.BallGap;
            int tx = d <= gap ? x : bx + (x - bx) * gap / d;
            int ty = d <= gap ? y : by + (y - by) * gap / d;
            w.SetTarget(ds, slot, tx, ty, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
        }
    }
}
