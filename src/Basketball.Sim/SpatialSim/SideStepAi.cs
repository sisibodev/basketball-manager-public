using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 규칙 판 36 사이드스텝: 스텝백과 같은 동작(치고 들어갔다 빠지기)인데 빠지는 방향이 옆이다. 옆은 공 가진 선수가 보는 쪽(골대 쪽, 공을 드는 쪽)의
    // 왼쪽·오른쪽이다 (2026-11-17 사용자: 수비 선 기준 옆은 화면에서 뒤로 빠지는 것처럼 보였다). 수비가 정면(골대 쪽)에 붙었으면 스텝백이 자연스럽다.
    // 비스듬히 붙었거나 뒤로 빠질 자리가 없을 때(사이드라인·하프라인) 옆으로 빠진다
    internal static class SideStepAi
    {
        // dx, dy = 공 가진 선수 − 가장 가까운 수비 (길이 d). backGood = 뒤로 빠진 자리도 좋은 슛이다
        public static bool Pick(SpatialWorld w, PlayerState me, int x, int y, int dx, int dy, int d, int defSlot, int shotEv, bool backGood, out int sx, out int sy)
        {
            sx = sy = 0;
            int rim = System.Math.Max(1, Court.ToRim(x, y));
            long front = ((long)dx * x + (long)dy * y) * 100 / ((long)d * rim);   // 수비가 골대 쪽에 있을수록 100에 가깝다 (cos × 100)
            if (backGood && front >= SkillMoveTuning.SideStepFrontCosPct) return false;

            int backAfter = 0;
            if (backGood) StepBackAi.GoodSpot(w, me, x + dx * SpatialTuning.StepBackDist / d, y + dy * SpatialTuning.StepBackDist / d, shotEv, out backAfter);
            int bestRoom = -1;
            // 스텝백과 같은 박자로 먼저 수비 쪽으로 치고 들어간 자리에서, 골대를 보는 방향의 옆으로 뛴다 (골대에서 멀어지지 않는다)
            int inX = x - dx * SpatialTuning.StepBackInStep / d, inY = y - dy * SpatialTuning.StepBackInStep / d;
            for (int s = 1; s >= -1; s -= 2)
            {
                Side(inX, inY, s, out int px, out int py);
                if (!StepBackAi.InCourt(px, py) || Court.ToRim(px, py) > SpatialTuning.MaxShotRange - SkillMoveTuning.SideStepRangeMargin) continue;   // 뛴 자리에서 바로 쏠 수 있어야 한다
                if (!StepBackAi.GoodSpot(w, me, px, py, shotEv, out int after)) continue;
                if (backGood && after < backAfter) continue;   // 둘 다 되면 옆이 더 나을 때만 (스텝백이 기본)
                w.Nearest(w.DefSide, px, py, out int room);
                if (room <= bestRoom) continue;
                bestRoom = room;
                sx = px;
                sy = py;
            }
            return bestRoom >= 0;
        }

        // (x, y)에서 골대를 보는 방향의 옆 4ft (s = 1 왼쪽, −1 오른쪽: 골대 둘레를 따라 옆으로)
        private static void Side(int x, int y, int s, out int px, out int py)
        {
            int rim = System.Math.Max(1, Court.ToRim(x, y));
            px = x + s * y * SkillMoveTuning.SideStepDist / rim;
            py = y - s * x * SkillMoveTuning.SideStepDist / rim;
        }

        // 옆으로 뛰는 틱: 치고 들어간 지금 자리에서 다시 잡는다 (처음 정한 쪽. 코트 밖·슛 거리 밖이면 처음 자리 그대로)
        public static void Aim(SpatialWorld w, int slot)
        {
            int side = w.OffSide, x = w.X[side][slot], y = w.Y[side][slot];
            long best = long.MaxValue;
            int bx = w.StepBackX, by = w.StepBackY;
            for (int s = 1; s >= -1; s -= 2)
            {
                Side(x, y, s, out int px, out int py);
                if (!StepBackAi.InCourt(px, py) || Court.ToRim(px, py) > SpatialTuning.MaxShotRange - SkillMoveTuning.SideStepRangeMargin) continue;
                long miss = Court.DistSq(px, py, w.StepBackX, w.StepBackY);
                if (miss >= best) continue;
                best = miss;
                bx = px;
                by = py;
            }
            w.StepBackX = bx;
            w.StepBackY = by;
        }
    }
}
