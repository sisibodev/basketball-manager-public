using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    internal enum OffBallMove
    {
        None,
        Settle,     // 잠깐 자리 잡기
        VCutIn,     // 골대 쪽으로 파고드는 척
        VCutOut,    // 빠르게 빈 자리로 빠져나온다
        Relocate,   // 빈 공간으로 옮긴다
        ScreenAway, // 동료의 수비수를 막아 준다
        LeavePaint, // 3초가 되기 전에 페인트 밖으로 나간다
    }

    // 공 없는 공격수의 판단: 자기 수비와 동료 위치를 보고 다음 움직임을 고른다.
    // 수비가 붙어 있으면 백도어·V컷, 떨어졌으면 뛰어들기, 동료와 겹치면 빈 공간으로
    internal static class OffBallAi
    {
        private static readonly int[,] PerimeterSpots =
        {
            { 0, 265 }, { 130, 235 }, { -130, 235 }, { 190, 195 }, { -190, 195 }, { 228, 60 }, { -228, 60 }, { 228, 20 }, { -228, 20 },
        };

        private static readonly int[,] InsideSpots =
        {
            { 0, 215 }, { 150, 130 }, { -150, 130 }, { 150, 70 }, { -150, 70 }, { 95, 150 }, { -95, 150 },
        };

        private static readonly int[,] PostSpots =
        {
            { 75, 70 }, { -75, 70 }, { 95, 150 }, { -95, 150 }, { 120, 40 }, { -120, 40 }, { 0, 150 },
        };

        // 페인트에 2초 넘게 있으면 하던 일을 그만두고 나간다. 시간을 놓치면 3초 바이올레이션이 된다
        public static void LeavePaintIfLate(SpatialWorld w, int slot)
        {
            if (w.PaintTicks[slot] < (w.Inertia ? SpatialTuning.PaintLeaveTicksV16 : SpatialTuning.PaintLeaveTicks)) return;
            if (w.Move[slot] == OffBallMove.LeavePaint && w.MoveTicks[slot] > 0) return;
            if (!w.G.Rng.Chance(SpatialTuning.PaintLeaveBp)) return;

            int side = w.OffSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            Court.LeavePaintSpot(x, y, out int sx, out int sy);
            int units = System.Math.Max(1, SpatialWorld.SpeedUnits(w.Off.Court[slot], SpatialTuning.SprintPct));
            w.Cut[slot] = 0;
            if (w.Screener == slot) w.Screened = true;
            w.Move[slot] = OffBallMove.LeavePaint;
            w.MoveX[slot] = sx;
            w.MoveY[slot] = sy;
            w.MoveTicks[slot] = Court.Dist(x, y, sx, sy) / units + 1;
            w.Diag.CountPaintExit();
        }

        // 나가는 길목에 수비가 몸을 대고 있으면 힘겨루기: 지면 이번 틱은 거의 못 나간다
        private static bool ExitJammed(SpatialWorld w, PlayerState p, int slot)
        {
            int side = w.OffSide, ds = w.DefSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            int exitDist = Court.Dist(x, y, w.MoveX[slot], w.MoveY[slot]);
            for (int i = 0; i < 5; i++)
            {
                int dx = w.X[ds][i], dy = w.Y[ds][i];
                if (w.Stun[ds][i] > 0 || Court.Dist(x, y, dx, dy) > SpatialTuning.PaintJamRange) continue;
                if (Court.Dist(dx, dy, w.MoveX[slot], w.MoveY[slot]) >= exitDist) continue;
                int bp = SpatialTuning.PaintJamBp + (w.Def.Court[i][RatingId.Strength] - p[RatingId.Strength]) * SpatialTuning.PaintJamPerPointBp;
                if (!w.G.Rng.Chance(bp)) continue;
                w.PaintJammed[slot] = true;
                w.Diag.CountPaintJam();
                return true;
            }
            return false;
        }

        // 이번 틱의 움직임을 정한다 (자기 차례가 끝났으면 다음 움직임을 고른다)
        public static void Update(SpatialWorld w, int slot)
        {
            if (w.Move[slot] == OffBallMove.ScreenAway && TrySetScreen(w, slot)) return;
            if (w.MoveTicks[slot] > 0) return;
            if (w.Move[slot] == OffBallMove.VCutIn)
            {
                RunToSpot(w, slot, OffBallMove.VCutOut);
                return;
            }
            Choose(w, slot);
        }

        public static void Aim(SpatialWorld w, int slot)
        {
            w.MoveTicks[slot]--;
            PlayerState p = w.Off.Court[slot];
            int side = w.OffSide;
            switch (w.Move[slot])
            {
                case OffBallMove.Settle:
                    w.SetTarget(side, slot, w.X[side][slot], w.Y[side][slot], 0);
                    break;
                case OffBallMove.ScreenAway:
                    int mate = w.MoveMate[slot];
                    w.SetTarget(side, slot, w.X[w.DefSide][mate], w.Y[w.DefSide][mate], SpatialWorld.SpeedUnits(p, SpatialTuning.RelocatePct));
                    break;
                case OffBallMove.VCutIn:
                    w.SetTarget(side, slot, w.MoveX[slot], w.MoveY[slot], SpatialWorld.SpeedUnits(p, SpatialTuning.VCutInPct));
                    break;
                case OffBallMove.VCutOut:
                    w.SetTarget(side, slot, w.MoveX[slot], w.MoveY[slot], SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                    break;
                case OffBallMove.LeavePaint:
                    int pct = ExitJammed(w, p, slot) ? SpatialTuning.PaintJammedPct : SpatialTuning.SprintPct;
                    w.SetTarget(side, slot, w.MoveX[slot], w.MoveY[slot], SpatialWorld.SpeedUnits(p, pct));
                    break;
                default:
                    w.SetTarget(side, slot, w.MoveX[slot], w.MoveY[slot], SpatialWorld.SpeedUnits(p, SpatialTuning.RelocatePct));
                    break;
            }
        }

        // 스크린이 끝난 뒤 빠져나간다: 슛이 되는 선수는 밖으로, 아니면 골대로
        public static void PopOrRoll(SpatialWorld w, int slot)
        {
            if (IsPerimeter(w, slot))
            {
                RunToSpot(w, slot, OffBallMove.Relocate);
                return;
            }
            StartCut(w, slot, SpatialTuning.RollTicks);
        }

        private static void Choose(SpatialWorld w, int slot)
        {
            int side = w.OffSide, ds = w.DefSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            int rim = Court.ToRim(x, y);
            int gap = Court.Dist(x, y, w.X[ds][slot], w.Y[ds][slot]);
            bool perimeter = IsPerimeter(w, slot);

            // 골대 밑에 남아 있으면 안쪽을 막으니 빠져나온다 (빅맨은 예외)
            if (rim < SpatialTuning.ClearRimDist && perimeter)
            {
                RunToSpot(w, slot, OffBallMove.Relocate);
                return;
            }

            bool crowded = NearestTeammate(w, slot, x, y) < SpatialTuning.SpacingDist;
            int mate = ScreenMate(w, slot);
            long[] weights = w.G.Weights;
            weights[0] = SpatialTuning.SettleWeight;
            weights[1] = crowded ? SpatialTuning.RelocateCrowdedWeight : SpatialTuning.RelocateWeight;
            weights[2] = perimeter && rim >= SpatialTuning.CutMinRimDist ? SpatialTuning.VCutWeight : 0;
            weights[3] = gap <= SpatialTuning.DenyGap && rim >= SpatialTuning.CutMinRimDist ? SpatialTuning.BackdoorWeight : 0;
            weights[4] = gap >= SpatialTuning.CutOpenGap && rim >= SpatialTuning.CutMinRimDist ? SpatialTuning.OpenCutWeight : 0;
            weights[5] = mate >= 0 ? SpatialTuning.ScreenAwayWeight : 0;

            switch (w.G.Rng.PickWeighted(weights, 6))
            {
                case 0:
                    w.Move[slot] = OffBallMove.Settle;
                    w.MoveTicks[slot] = 1 + w.G.Rng.NextInt(SpatialTuning.SettleMaxTicks);
                    break;
                case 1:
                    w.Diag.CountRelocate();
                    RunToSpot(w, slot, OffBallMove.Relocate);
                    break;
                case 2:
                    w.Diag.CountVCut();
                    w.Move[slot] = OffBallMove.VCutIn;
                    w.MoveTicks[slot] = SpatialTuning.VCutInTicks;
                    w.MoveX[slot] = x - x * SpatialTuning.VCutDepth / rim;
                    w.MoveY[slot] = y - y * SpatialTuning.VCutDepth / rim;
                    break;
                case 3:
                    w.Diag.CountBackdoor();
                    StartCut(w, slot, SpatialTuning.CutTicks);
                    w.BackdoorUntilDs[slot] = w.G.NowDs + SpatialTuning.CutTicks * SpatialTuning.TickDs;   // 연출: 이 컷 동안 받으면 백도어 캐치
                    break;
                case 4:
                    StartCut(w, slot, SpatialTuning.CutTicks);
                    break;
                default:
                    w.Diag.CountOffBallScreen();
                    w.Move[slot] = OffBallMove.ScreenAway;
                    w.MoveMate[slot] = mate;
                    w.MoveTicks[slot] = SpatialTuning.ScreenAwayTicks;
                    break;
            }
        }

        private static void StartCut(SpatialWorld w, int slot, int ticks)
        {
            w.Move[slot] = OffBallMove.None;
            w.MoveTicks[slot] = 0;
            w.Cut[slot] = ticks;
            w.BackdoorUntilDs[slot] = 0;
            w.Diag.CountCut();
        }

        // 빈 자리를 골라 그리로 뛴다
        private static void RunToSpot(SpatialWorld w, int slot, OffBallMove move)
        {
            PickSpot(w, slot, out int sx, out int sy);
            PlayerState p = w.Off.Court[slot];
            int pct = move == OffBallMove.VCutOut ? SpatialTuning.SprintPct : SpatialTuning.RelocatePct;
            int units = System.Math.Max(1, SpatialWorld.SpeedUnits(p, pct));
            int dist = Court.Dist(w.X[w.OffSide][slot], w.Y[w.OffSide][slot], sx, sy);
            int ticks = dist / units + 1;
            w.Move[slot] = move;
            w.MoveX[slot] = sx;
            w.MoveY[slot] = sy;
            w.MoveTicks[slot] = ticks > SpatialTuning.RunMaxTicks ? SpatialTuning.RunMaxTicks : ticks;
        }

        private static void PickSpot(SpatialWorld w, int slot, out int bestX, out int bestY)
        {
            int side = w.OffSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            int[,] table = IsPerimeter(w, slot) ? PerimeterSpots : slot >= 3 ? PostSpots : InsideSpots;
            int best = int.MinValue;
            bestX = x;
            bestY = y;
            for (int i = 0; i < table.GetLength(0); i++)
            {
                int sx = table[i, 0], sy = table[i, 1];
                int travel = Court.Dist(x, y, sx, sy);
                if (travel < SpatialTuning.SpotMinTravel) continue;
                int spacing = NearestTeammate(w, slot, sx, sy);
                w.Nearest(w.DefSide, sx, sy, out int defender);
                int score = Min(spacing, SpatialTuning.SpotSpacingCap) * 2 + Min(defender, SpatialTuning.SpotDefenderCap) - travel / 3
                    + w.G.Rng.NextInt(SpatialTuning.SpotNoise);
                if (score <= best) continue;
                best = score;
                bestX = sx;
                bestY = sy;
            }
        }

        // 동료까지 가장 가까운 거리. 움직이는 동료는 가는 곳을 기준으로 잰다 (같은 자리로 몰리지 않게)
        private static int NearestTeammate(SpatialWorld w, int slot, int x, int y)
        {
            // 내림 제곱근은 순서를 지키므로 제곱이 가장 작은 쪽의 제곱근과 같다 (제곱근은 한 번만)
            int side = w.OffSide, best = int.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                if (i == slot) continue;
                bool running = i != w.Handler && w.MoveTicks[i] > 0 && (w.Move[i] == OffBallMove.Relocate || w.Move[i] == OffBallMove.VCutOut);
                int sq = running ? Court.DistSq(w.MoveX[i], w.MoveY[i], x, y) : Court.DistSq(w.X[side][i], w.Y[side][i], x, y);
                if (sq < best) best = sq;
            }
            return best == int.MaxValue ? best : Court.Isqrt(best);
        }

        // 스크린을 걸어 줄 동료: 가까운 쪽 동료 중 공을 안 가졌고 뛰고 있지 않은 선수
        private static int ScreenMate(SpatialWorld w, int slot)
        {
            int side = w.OffSide, best = -1, bestDist = SpatialTuning.ScreenAwayRange;
            for (int i = 0; i < 5; i++)
            {
                if (i == slot || i == w.Handler || w.Cut[i] > 0 || i == w.Screener) continue;
                int d = Court.Dist(w.X[side][slot], w.Y[side][slot], w.X[side][i], w.Y[side][i]);
                if (d >= bestDist) continue;
                bestDist = d;
                best = i;
            }
            return best;
        }

        // 동료의 수비수에 닿으면 그 수비를 잠깐 묶고, 동료는 빠져나가고, 나도 다음 움직임으로
        private static bool TrySetScreen(SpatialWorld w, int slot)
        {
            int mate = w.MoveMate[slot], ds = w.DefSide, side = w.OffSide;
            if (mate == w.Handler || w.MoveTicks[slot] <= 0)
            {
                w.Move[slot] = OffBallMove.None;
                w.MoveTicks[slot] = 0;
                return false;
            }
            if (Court.Dist(w.X[side][slot], w.Y[side][slot], w.X[ds][mate], w.Y[ds][mate]) > SpatialTuning.ScreenRange) return false;

            if (!w.Def.Court[mate].Has(SkillId.SwitchDefense)) w.Stun[ds][mate] = 1;
            w.Diag.CountScreen();
            int sx = w.X[side][slot], sy = w.Y[side][slot];
            RunToSpot(w, mate, OffBallMove.VCutOut);
            RunToSpot(w, slot, OffBallMove.Relocate);
            // 연출 기록: 동료의 수비가 동료가 빠져나갈 자리로 쫓아가는 길목에 섰을 때만 재생이 "스크린!" 글자를 띄운다
            if (ScreenWall.Blocks(sx, sy, w.X[ds][mate], w.Y[ds][mate], w.MoveX[mate], w.MoveY[mate])) w.ScreenerId = w.Off.Court[slot].Player.Id;
            return true;
        }

        private static bool IsPerimeter(SpatialWorld w, int slot)
        {
            int three = w.Off.Court[slot][RatingId.Three];
            return slot >= 3 ? three >= OffenseAi.StretchRating : three >= OffenseAi.ShooterRating;
        }

        private static int Min(int a, int b) => a < b ? a : b;
    }
}
