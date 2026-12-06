using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 스텝백 점퍼: 수비가 2~5ft에 붙어 있고 뒤로 빠지면 좋은 슛이 될 때, 먼저 수비 쪽으로 치고 들어가(0.5초, 수비는 읽고 물러선다)
    // 원래 자리보다 뒤로 빠졌다가(0.5초, 수비는 못 읽는다) 바로 쏜다. 중거리·3점 모두.
    // 규칙 판 36: 빠지는 방향이 옆이면 사이드스텝 (SideStepAi가 고른다)
    internal static class StepBackAi
    {
        // 이번 틱에 스텝백을 할까. 하면 목표 자리를 정하고 true
        public static bool Consider(SpatialWorld w, PlayerState me, int x, int y, ShotKind kind, int contest, int shotEv)
        {
            if (w.StepBackTicks > 0 || w.StepBackShot || w.DriveTicks > 0 || kind == ShotKind.Rim) return false;
            if ((w.Push && w.AgeDs <= SpatialTuning.BreakWindowDs) || w.Solo != null) return false;   // 속공 창 안에서는 멈춰서 빠지지 않는다 (속공을 접었어도)
            if (System.Math.Min(w.ShotClock, w.G.RemainingDs) <= SpatialTuning.ForceShotDs + SpatialTuning.TickDs * 2) return false;   // 들어갔다 빠진 다음 틱에 쏠 시간이 있어야 한다 (쿼터 끝도)
            if (contest < SpatialTuning.StepBackMinContest || contest > SpatialTuning.StepBackMaxContest) return false;
            if (w.TouchTicks < 1 || Court.ToRim(x, y) > SpatialTuning.MaxShotRange - SpatialTuning.StepBackDist) return false;
            int bp = SpatialTuning.StepBackBp + (me[RatingId.Dribble] - SpatialTuning.StepBackReferenceDribble) * SpatialTuning.StepBackPerPointBp;
            if (bp <= 0 || !w.G.Rng.Chance(bp)) return false;

            // 가장 가까운 수비에서 멀어지는 쪽으로 한 걸음
            int ds = w.DefSide;
            int slot = w.Nearest(ds, x, y, out _);
            int dx = x - w.X[ds][slot], dy = y - w.Y[ds][slot];
            int d = System.Math.Max(1, Court.Isqrt(dx * dx + dy * dy));
            int tx = x + dx * SpatialTuning.StepBackDist / d, ty = y + dy * SpatialTuning.StepBackDist / d;

            // 뒤로 빠진 자리의 슛이 지금보다 충분히 좋아야 한다 (수비가 제자리라고 보고 잰다). 3점은 이득이 커야 하고 중거리는 조금이면 된다
            bool backGood = InCourt(tx, ty) && GoodSpot(w, me, tx, ty, shotEv, out _);
            // 규칙 판 36: 수비가 비스듬히 붙었거나 뒤로 빠질 자리가 없으면 옆으로 빠진다 (사이드스텝)
            int sx = 0, sy = 0;
            bool side = w.SkillMoves && SideStepAi.Pick(w, me, x, y, dx, dy, d, slot, shotEv, backGood, out sx, out sy);
            if (!backGood && !side) return false;
            if (side)
            {
                tx = sx;
                ty = sy;
                w.Diag.CountSideStep();
            }
            w.SideStepNow = side;

            w.StepBackTicks = 2;
            w.SelfCreated = true;   // 판 32 어시스트: 스텝백으로 스스로 공간을 만들었다
            w.StepBackX = tx;
            w.StepBackY = ty;
            w.StepInX = x - dx * SpatialTuning.StepBackInStep / d;
            w.StepInY = y - dy * SpatialTuning.StepBackInStep / d;
            w.Diag.CountStepBack();
            return true;
        }

        public static bool InCourt(int x, int y) =>
            x >= -Court.SideX + 10 && x <= Court.SideX - 10 && y >= SpatialTuning.ProbeMinY && y <= Court.HalfY - 10;

        // 빠진 자리의 슛이 지금보다 충분히 좋은가 (3점은 이득이 커야 하고 중거리는 조금이면 된다. 골밑으로 들어가는 자리는 아니다)
        public static bool GoodSpot(SpatialWorld w, PlayerState me, int x, int y, int shotEv, out int after)
        {
            after = SpatialShotEval.ExpectedPoints(w, me, x, y, null, out ShotKind afterKind, out _);
            int minGain = afterKind == ShotKind.Three ? SpatialTuning.StepBackMinGain : SpatialTuning.StepBackMinGainMid;
            return afterKind != ShotKind.Rim && after >= shotEv + minGain;
        }

        // 스텝 틱: 먼저 수비 쪽으로 치고 들어가고, 다음 틱에 뒤로 빠진다. 빠진 다음 판단에서 슛 가산을 받는다
        public static void Plan(SpatialWorld w, PlayerState p, int slot)
        {
            w.StepBackTicks--;
            if (w.StepBackTicks > 0)
            {
                w.HandlerMove = SpatialTrace.MoveStepIn;
                w.SetTarget(w.OffSide, slot, w.StepInX, w.StepInY, SpatialWorld.SpeedUnits(p, SpatialTuning.DribblePct));
                return;
            }
            w.StepBackShot = true;
            w.SideStepShot = w.SideStepNow;
            if (w.SideStepNow) SideStepAi.Aim(w, slot);   // 판 36: 옆은 지금(치고 들어간 뒤) 수비를 잇는 선 기준
            w.HandlerMove = w.SideStepNow ? SpatialTrace.MoveSideStep : SpatialTrace.MoveStepBack;
            w.SetTarget(w.OffSide, slot, w.StepBackX, w.StepBackY, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
        }
    }
}
