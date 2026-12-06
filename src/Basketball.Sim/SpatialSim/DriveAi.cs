using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 드리블 돌파의 경로.
    // 곧장 돌파: 우위가 있으면 수비를 스쳐 지나간다.
    // 페이크 돌파: 0.5초 한쪽으로 치고 나가 수비를 끌고, 반대쪽으로 꺾어 들어간다. 수비가 속으면 페이크 쪽에 남는다
    internal static class DriveAi
    {
        private const int Scale = 100;

        // 드리블이 좋을수록 페이크를 자주 쓴다
        public static int FeintChanceBp(int dribble)
        {
            int bp = SpatialTuning.FeintBaseBp + (dribble - SpatialTuning.FeintReferenceDribble) * SpatialTuning.FeintPerPointBp;
            return bp < SpatialTuning.FeintMinBp ? SpatialTuning.FeintMinBp : bp > SpatialTuning.FeintMaxBp ? SpatialTuning.FeintMaxBp : bp;
        }

        public static int HesitateChanceBp(int dribble)
        {
            int bp = SpatialTuning.HesitateBaseBp + (dribble - SpatialTuning.FeintReferenceDribble) * SpatialTuning.HesitatePerPointBp;
            return bp < SpatialTuning.HesitateMinBp ? SpatialTuning.HesitateMinBp : bp > SpatialTuning.HesitateMaxBp ? SpatialTuning.HesitateMaxBp : bp;
        }

        // 페이크로 흔들고 꺾어 들어가는 동안, 끌다 치고 나가는 동안은 슛·패스로 바꾸지 않는다 (0.5초 단위 동작이 끊기면 그렇게 안 보인다)
        public static bool Committed(SpatialWorld w) => w.DriveTicks > 0 && (w.CrossPending || w.BurstPending);

        public static void Begin(SpatialWorld w)
        {
            PlayerState me = w.HandlerState;
            int x = w.BallX, y = w.BallY;
            w.DriveTicks = SpatialTuning.DriveTicks;
            w.DriveExtraTicks = 0;
            w.FeintTicks = 0;
            w.CrossPending = false;
            w.AroundPending = false;
            w.HesitateTicks = 0;
            w.BurstPending = false;
            w.ProbeTicks = 0;   // 돌파가 끝나면 그 자리에서 다시 틈을 본다
            w.Diag.CountDrive();

            int rim = System.Math.Max(1, Court.ToRim(x, y));
            int fx = -x * Scale / rim, fy = -y * Scale / rim;     // 골대 쪽
            int side = OpenSide(w, x, y, fx, fy);
            int sx = -fy * side, sy = fx * side;                  // 파고들 옆쪽

            // 속일 수비가 가까이 있을 때만 페이크를 쓴다 (속공처럼 앞이 비면 그냥 간다)
            bool guarded = Court.Dist(x, y, w.X[w.DefSide][w.Handler], w.Y[w.DefSide][w.Handler]) <= SpatialTuning.FeintReach;
            if (guarded && w.G.Rng.Chance(FeintChanceBp(me[RatingId.Dribble])))
            {
                w.Diag.CountFeint();
                w.SelfCreated = true;   // 판 32 어시스트: 페이크·크로스오버로 스스로 만든 슛
                w.FeintTicks = 1;
                w.CrossPending = true;
                w.DriveTicks++;
                SetFake(w, x - sx * SpatialTuning.FeintStep / Scale, y - sy * SpatialTuning.FeintStep / Scale);
                SetWay(w, x + (sx * SpatialTuning.CrossSide + fx * SpatialTuning.CrossForward) / Scale, y + (sy * SpatialTuning.CrossSide + fy * SpatialTuning.CrossForward) / Scale);
                return;
            }

            // 페이스 체인지: 느리게 끌다 치고 나간다 (드리블이 좋을수록 자주). 페이크처럼 제치기(blow-by) 판정 대신 쓴다: 그만큼 제치기가 준다
            if (guarded && w.G.Rng.Chance(HesitateChanceBp(me[RatingId.Dribble])))
            {
                w.Diag.CountHesitation();
                w.SelfCreated = true;   // 판 32 어시스트: 페이스 체인지로 스스로 만든 슛
                w.HesitateTicks = 1;
                w.BurstPending = true;
                w.DriveTicks++;
                SetFake(w, x + fx * SpatialTuning.HesitateStep / Scale, y + fy * SpatialTuning.HesitateStep / Scale);
                SetWay(w, x + (sx * SpatialTuning.AroundSide + fx * SpatialTuning.BurstForward) / Scale, y + (sy * SpatialTuning.AroundSide + fy * SpatialTuning.BurstForward) / Scale);
                return;
            }

            int edge = OffenseAi.DriveEdge(w, me);
            if (!w.G.Rng.Chance(SpatialTuning.BlowByBaseBp + edge * SpatialTuning.BlowByPerPointBp)) return;
            w.Stun[w.DefSide][w.Handler] = SpatialTuning.BlowByStunTicks;
            w.SelfCreated = true;   // 판 32 어시스트: 붙은 수비를 제치고 지나갔다 (그냥 치고 들어간 돌파·빈 길 속공은 어시스트로 남는다)
            // 제친 수비의 몸을 뚫고 가지 않고 옆으로 스쳐 지나간다
            w.AroundPending = true;
            int awaySide = SideAwayFromDefender(w, x, y, fx, fy);
            SetWay(w, x + (-fy * awaySide * SpatialTuning.AroundSide + fx * SpatialTuning.AroundForward) / Scale, y + (fx * awaySide * SpatialTuning.AroundSide + fy * SpatialTuning.AroundForward) / Scale);
        }

        // 돌파 중인 공 가진 선수의 이번 틱 목표
        public static void Plan(SpatialWorld w, PlayerState p, int slot)
        {
            int side = w.OffSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            w.DriveTicks--;
            // 규칙 판 28: 돌파가 끝나는 틱인데 길이 비어 있고 아직 골밑 밖이면 골대 앞까지 이어 간다 (최대 DriveExtraTicksMax틱)
            if (w.DriveTicks == 0 && w.DriveFinish && w.DriveExtraTicks < SpatialTuning.DriveExtraTicksMax
                && w.FeintTicks == 0 && w.HesitateTicks == 0 && Court.ToRim(x, y) > w.RimRangeNow && OffenseAi.LaneClear(w, p, x, y))
            {
                w.DriveTicks = 1;
                w.DriveExtraTicks++;
            }

            w.HandlerMove = SpatialTrace.MoveDrive;
            if (w.FeintTicks > 0)
            {
                // 페이크: 수비는 드리블 방향을 읽고 따라온다
                w.FeintTicks--;
                w.DrivingNow = false;
                w.HandlerMove = SpatialTrace.MoveFeint;
                w.SetTarget(side, slot, w.FakeX, w.FakeY, SpatialWorld.SpeedUnits(p, SpatialTuning.DribblePct));
                return;
            }
            if (w.HesitateTicks > 0)
            {
                // 끄는 틱: 느리게 한 걸음. 수비는 드리블 방향을 읽고 같이 선다
                w.HesitateTicks--;
                w.DrivingNow = false;
                w.HandlerMove = SpatialTrace.MoveHesitate;
                w.SetTarget(side, slot, w.FakeX, w.FakeY, SpatialWorld.SpeedUnits(p, SpatialTuning.HesitatePct));
                return;
            }
            if (w.BurstPending)
            {
                // 치고 나가는 틱: 수비는 선 채로 한 박자 늦는다 (스피드 차가 클수록)
                w.BurstPending = false;
                w.HandlerMove = SpatialTrace.MoveBurst;
                TryShake(w, p, slot);
                w.SetTarget(side, slot, w.WayX, w.WayY, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                return;
            }
            if (w.CrossPending)
            {
                w.CrossPending = false;
                w.HandlerMove = SpatialTrace.MoveCross;   // 크로스오버: 공이 반대쪽 손으로 넘어가며 꺾는다
                TryBite(w, p, slot);
                w.SetTarget(side, slot, w.WayX, w.WayY, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                return;
            }
            if (w.AroundPending)
            {
                w.AroundPending = false;
                if (w.SkillMoves && SkillMoveAi.Spin(w, p, slot)) w.HandlerMove = SpatialTrace.MoveSpin;   // 판 36 연출: 정면 수비를 몸을 돌려 지나간다
                w.SetTarget(side, slot, w.WayX, w.WayY, SpatialWorld.SpeedUnits(p, SpatialTuning.DribblePct));
                return;
            }

            // 앞을 막은 수비가 있으면 멈칫한다
            int front = w.Nearest(w.DefSide, x, y, out int dist);
            bool blocked = dist < 20 && Court.ToRim(w.X[w.DefSide][front], w.Y[w.DefSide][front]) < Court.ToRim(x, y);
            w.SetTarget(side, slot, x / 4, 12, SpatialWorld.SpeedUnits(p, blocked ? SpatialTuning.StalledPct : SpatialTuning.DribblePct));
        }

        // 꺾는 순간: 수비가 페이크에 속았나. 대인 수비만 속고, 속으면 페이크 쪽에 남는다
        private static void TryBite(SpatialWorld w, PlayerState p, int slot)
        {
            int ds = w.DefSide;
            if (w.Stun[ds][slot] > 0) return;
            if (Court.Dist(w.X[w.OffSide][slot], w.Y[w.OffSide][slot], w.X[ds][slot], w.Y[ds][slot]) > SpatialTuning.FeintReach) return;
            if (!w.G.Rng.Chance(SpatialTuning.FeintBiteBp + OffenseAi.DriveEdge(w, p) * SpatialTuning.FeintBitePerPointBp)) return;
            w.Stun[ds][slot] = SpatialTuning.FeintStunTicks;
            w.Diag.CountFeintBite();
        }

        // 치고 나가는 순간: 수비가 느린 걸음에 맞춰 섰다가 늦나. 대인 수비만, 스피드 차로 정한다
        private static void TryShake(SpatialWorld w, PlayerState p, int slot)
        {
            int ds = w.DefSide;
            if (w.Stun[ds][slot] > 0) return;
            if (Court.Dist(w.X[w.OffSide][slot], w.Y[w.OffSide][slot], w.X[ds][slot], w.Y[ds][slot]) > SpatialTuning.FeintReach) return;
            int edge = p[RatingId.Speed] - w.Def.Court[slot][RatingId.Speed];
            if (!w.G.Rng.Chance(SpatialTuning.ShakeBp + edge * SpatialTuning.ShakePerSpeedPointBp)) return;
            w.Stun[ds][slot] = SpatialTuning.ShakeStunTicks;
            w.Diag.CountShake();
        }

        // 수비가 더 먼 옆쪽 (1 또는 -1). 사이드라인에 막힌 쪽은 고르지 않는다
        private static int OpenSide(SpatialWorld w, int x, int y, int fx, int fy)
        {
            int plus = SideRoom(w, x - fy * SpatialTuning.CrossSide / Scale, y + fx * SpatialTuning.CrossSide / Scale);
            int minus = SideRoom(w, x + fy * SpatialTuning.CrossSide / Scale, y - fx * SpatialTuning.CrossSide / Scale);
            return plus >= minus ? 1 : -1;
        }

        private static int SideRoom(SpatialWorld w, int x, int y)
        {
            if (!InPlay(x, y)) return -1;
            w.Nearest(w.DefSide, x, y, out int dist);
            return dist;
        }

        private static int SideAwayFromDefender(SpatialWorld w, int x, int y, int fx, int fy)
        {
            int dx = w.X[w.DefSide][w.Handler] - x, dy = w.Y[w.DefSide][w.Handler] - y;
            int across = -fy * dx + fx * dy;   // 수비가 +옆쪽에 있으면 양수
            int side = across > 0 ? -1 : 1;
            return InPlay(x - fy * side * SpatialTuning.AroundSide / Scale, y + fx * side * SpatialTuning.AroundSide / Scale) ? side : -side;
        }

        private static bool InPlay(int x, int y) =>
            x >= -Court.SideX + SpatialTuning.DriveSideMargin && x <= Court.SideX - SpatialTuning.DriveSideMargin && y >= SpatialTuning.ProbeMinY && y <= Court.HalfY;

        private static void SetFake(SpatialWorld w, int x, int y)
        {
            w.FakeX = ClampX(x);
            w.FakeY = ClampY(y);
        }

        private static void SetWay(SpatialWorld w, int x, int y)
        {
            w.WayX = ClampX(x);
            w.WayY = ClampY(y);
        }

        private static int ClampX(int x)
        {
            int limit = Court.SideX - SpatialTuning.DriveSideMargin;
            return x < -limit ? -limit : x > limit ? limit : x;
        }

        private static int ClampY(int y) => y < SpatialTuning.ProbeMinY ? SpatialTuning.ProbeMinY : y > Court.HalfY ? Court.HalfY : y;
    }
}
