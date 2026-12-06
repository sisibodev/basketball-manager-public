using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 수비 선수의 움직임: 같은 슬롯의 상대를 맡아 그 선수와 골대 사이에 선다.
    // 공에서 멀수록 처지고, 돌파가 수비를 제치면 가장 좋은 림 프로텍터가 자기 선수를 버리고 도와준다
    internal static class DefenseAi
    {
        public static void PlanMoves(SpatialWorld w)
        {
            UpdateHelp(w);
            TrapAi.Update(w);
            int side = w.DefSide, off = w.OffSide;
            int bx = w.BallX, by = w.BallY;
            bool ballBack = by > Court.HalfY;
            int rotator = TrapAi.RotatorSlot(w);

            for (int i = 0; i < 5; i++)
            {
                PlayerState p = w.Def.Court[i];
                if (i == w.TrapSlot)
                {
                    TrapAi.PlanTrapper(w, p, i);
                    continue;
                }
                if (i == w.HelpSlot)
                {
                    int hd = Court.ToRim(bx, by);
                    int hx = hd == 0 ? 0 : bx - bx * SpatialTuning.HelpGap / hd;
                    int hy = hd == 0 ? 0 : by - by * SpatialTuning.HelpGap / hd;
                    w.SetTarget(side, i, hx, hy, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                    continue;
                }

                if (TrySealPaint(w, p, i)) continue;
                if (TryLeavePaint(w, p, i)) continue;

                int mx = w.X[off][i], my = w.Y[off][i];
                // 드리블로 탐색하는 공 가진 선수는 방향을 반쯤 읽고 따라간다 (한 박자 늦게 따라붙는 느낌). 돌파·스텝백과 공 없는 선수에게는 반응이 한 박자 늦다
                bool steppingBack = w.HandlerMove == SpatialTrace.MoveStepBack || w.HandlerMove == SpatialTrace.MoveSideStep || w.HandlerMove == SpatialTrace.MoveBurst;   // 치고 나가는 틱도 못 읽는다
                if (i == w.Handler && !w.DrivingNow && !ballBack && !steppingBack)
                {
                    // 규칙 판 16: 가려는 곳(속마음)이 아니라 방금 움직인 방향을 보고 읽는다
                    if (w.ReactiveDefense) w.ReadMove(off, i, SpatialTuning.DefenseReactPct, out mx, out my);
                    else w.PredictMove(off, i, SpatialTuning.DefenseReadPct, out mx, out my);
                }
                int gap = GapFor(w, i, mx, my, bx, by);
                int d = Court.ToRim(mx, my);
                int tx = d <= gap ? 0 : mx - mx * gap / d;
                int ty = d <= gap ? 0 : my - my * gap / d;
                if (ballBack && !w.Press && ty > SpatialTuning.TransitionHoldY) ty = SpatialTuning.TransitionHoldY;
                if (i == rotator)
                {
                    // 더블팀이 비운 선수 쪽으로 반쯤 옮겨 선다
                    TrapAi.PlanRotator(w, p, i, tx, ty);
                    continue;
                }

                int cur = Court.Dist(w.X[side][i], w.Y[side][i], tx, ty);
                int settled = w.ReactiveDefense && i == w.Handler ? SpatialTuning.BallSettledPctV16 : SpatialTuning.DefenseSettledPct;
                int pct = cur > 60 ? SpatialTuning.SprintPct : settled;
                int extra = (p[RatingId.PerimeterD] - p[RatingId.Speed]) / 4;
                w.SetTarget(side, i, tx, ty, SpatialWorld.SpeedUnits(p, pct, extra));
            }
        }

        // 수비 3초: 맡은 선수 없이 페인트에 2초 있으면 한 발 밖으로 나간다 (놓치면 테크니컬)
        private static bool TryLeavePaint(SpatialWorld w, PlayerState p, int slot)
        {
            if (w.DefPaintTicks[slot] < (w.Inertia ? SpatialTuning.PaintLeaveTicksV16 : SpatialTuning.DefPaintLeaveTicks) || !w.G.Rng.Chance(SpatialTuning.DefPaintLeaveBp)) return false;
            int side = w.DefSide;
            Court.LeavePaintSpot(w.X[side][slot], w.Y[side][slot], out int sx, out int sy);
            w.SetTarget(side, slot, sx, sy, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
            w.Diag.CountDefPaintExit();
            return true;
        }

        // 맡은 선수가 페인트에 오래 있으면 나가는 길목에 먼저 서서 3초를 유도한다
        private static bool TrySealPaint(SpatialWorld w, PlayerState p, int slot)
        {
            if (slot == w.Handler || w.PaintTicks[slot] < SpatialTuning.PaintSealTicks) return false;
            int side = w.DefSide, off = w.OffSide;
            int mx = w.X[off][slot], my = w.Y[off][slot];
            if (!Court.InPaint(mx, my) || Court.Dist(w.X[side][slot], w.Y[side][slot], mx, my) > SpatialTuning.PaintSealRange) return false;

            Court.LeavePaintSpot(mx, my, out int sx, out int sy);
            int d = Court.Dist(mx, my, sx, sy);
            w.SetTarget(side, slot, mx + (sx - mx) * SpatialTuning.PaintSealGap / d, my + (sy - my) * SpatialTuning.PaintSealGap / d, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
            return true;
        }

        private static int GapFor(SpatialWorld w, int slot, int mx, int my, int bx, int by)
        {
            if (slot == w.Handler)
            {
                int gap = (w.ReactiveDefense ? SpatialTuning.BallGapV16 : SpatialTuning.BallGap) + (w.ZoneDefense ? w.Bal.ZoneExtraGap / 2 : 0);
                // 3점이 약한 선수에게는 처져서 돌파를 막는다
                PlayerState man = w.Off.Court[slot];
                if (man[RatingId.Three] < SpatialTuning.LowThreeRating && Court.ToRim(mx, my) >= Court.ThreeArc - 30) gap += SpatialTuning.LowThreeSag;
                return gap;
            }
            int fromBall = Court.Dist(mx, my, bx, by);
            int offBall = SpatialTuning.OffBallGapBase + fromBall / SpatialTuning.BallDistanceDivisor + (w.ZoneDefense ? w.Bal.ZoneExtraGap : 0);
            return offBall > SpatialTuning.OffBallGapMax ? SpatialTuning.OffBallGapMax : offBall;
        }

        // 돌파가 대인 수비를 제치고 골대 쪽으로 들어오면 도움 수비를 정한다
        private static void UpdateHelp(SpatialWorld w)
        {
            int side = w.DefSide;
            int bx = w.BallX, by = w.BallY;
            int rim = Court.ToRim(bx, by);
            int previous = w.HelpSlot;
            w.HelpSlot = -1;
            if (rim > SpatialTuning.HelpRimDist) return;
            int mine = w.Handler;
            bool beaten = Court.ToRim(w.X[side][mine], w.Y[side][mine]) > rim + 5;
            if (!beaten) return;

            int best = -1, bestValue = int.MinValue;
            for (int i = 0; i < 5; i++)
            {
                if (i == mine || i == w.TrapSlot || w.Stun[side][i] > 0) continue;
                PlayerState p = w.Def.Court[i];
                // 멀리 있는 수비는 못 온다: 거리만큼 가치를 깎는다
                int value = ShotModel.RimDefense(p) * 4 - Court.Dist(w.X[side][i], w.Y[side][i], bx, by);
                if (value > bestValue)
                {
                    best = i;
                    bestValue = value;
                }
            }
            w.HelpSlot = best;
            if (best >= 0 && best != previous) w.Diag.CountHelp();
        }
    }
}
