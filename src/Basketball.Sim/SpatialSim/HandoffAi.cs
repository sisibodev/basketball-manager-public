using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 규칙 판 36 핸드오프: 3점 선 근처·윙에서 공을 쥔 빅맨(PF·C)이 가까운 가드를 부른다. 가드가 빅맨을 스쳐 지나가며 손에서 손으로 받고(날아가는 공 없음),
    // 빅맨은 곧바로 그 가드의 수비에 스크린을 건다 (픽앤롤 스크린과 같다). 가드의 패스 길목이 막혔을수록 자주 부른다
    internal static class HandoffAi
    {
        // 부를까. 부르면 true (이번 틱은 공을 쥐고 기다린다)
        public static bool Consider(SpatialWorld w, PlayerState me, int x, int y)
        {
            if (!w.SkillMoves || w.HandoffTo >= 0 || !OffenseAi.IsBig(me)) return false;
            if (w.Push || TransitionAi.Running(w) || w.DriveTicks > 0 || w.StepBackTicks > 0 || w.LeadRunTicks > 0) return false;
            if (y > Court.HalfY || w.TouchTicks < 1 || w.ShotClock <= SkillMoveTuning.HandoffMinClockDs || w.G.RemainingDs <= SkillMoveTuning.HandoffMinClockDs) return false;
            if (Court.ToRim(x, y) < SkillMoveTuning.HandoffMinRimDist) return false;

            int side = w.OffSide, guard = -1, best = int.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                PlayerState mate = w.Off.Court[i];
                if (i == w.Handler || mate.IsOut || !OffenseAi.IsGuard(mate) || w.Cut[i] > 0) continue;
                int d = Court.Dist(x, y, w.X[side][i], w.Y[side][i]);
                if (d < SkillMoveTuning.HandoffMinGuardDist || d > SkillMoveTuning.HandoffMaxGuardDist || d >= best) continue;
                best = d;
                guard = i;
            }
            if (guard < 0) return false;
            bool denied = Court.Dist(w.X[side][guard], w.Y[side][guard], w.X[w.DefSide][guard], w.Y[w.DefSide][guard]) <= SpatialTuning.DenyGap;
            if (!w.G.Rng.Chance(denied ? SkillMoveTuning.HandoffDeniedBp : SkillMoveTuning.HandoffBp)) return false;

            w.HandoffTo = guard;
            w.HandoffTicks = SkillMoveTuning.HandoffWaitTicks;
            w.Diag.CountHandoffCall();
            return true;
        }

        // 받으러 온 동료가 손 닿는 거리에 왔다
        public static bool Ready(SpatialWorld w)
        {
            int side = w.OffSide, to = w.HandoffTo;
            return to >= 0 && Court.Dist(w.X[side][w.Handler], w.Y[side][w.Handler], w.X[side][to], w.Y[side][to]) <= SkillMoveTuning.HandoffReach;
        }

        // 건네는 판단: 받는 동료가 지금 선 자리에서 받는다
        public static HandlerDecision Decision(SpatialWorld w)
        {
            int to = w.HandoffTo;
            return new HandlerDecision(HandlerAction.Pass, to, w.X[w.OffSide][to], w.Y[w.OffSide][to], handoff: true);
        }

        // 건넨 빅맨이 받은 동료의 수비에 스크린을 건다: 몸 가까이(6ft) 따라온 수비는 건네는 그 자리에서 막고, 멀면 쫓아가 건다
        public static void Screen(SpatialWorld w, int bigSlot)
        {
            int side = w.OffSide, ds = w.DefSide;
            w.Screener = bigSlot;
            w.Screened = false;
            if (Court.Dist(w.X[side][bigSlot], w.Y[side][bigSlot], w.X[ds][w.Handler], w.Y[ds][w.Handler]) <= SkillMoveTuning.HandoffScreenReach)
                OffenseAi.SetScreen(w, w.Off.Court[bigSlot], bigSlot);
        }

        // 공 쥔 빅맨: 제자리에서 공을 지킨다. 기다리는 틱이 다 가면 접는다 (false)
        public static bool PlanHolder(SpatialWorld w, int slot)
        {
            if (--w.HandoffTicks < 0)
            {
                w.HandoffTo = -1;
                w.HandoffTicks = 0;
                return false;
            }
            w.SetTarget(w.OffSide, slot, w.X[w.OffSide][slot], w.Y[w.OffSide][slot], 0);
            return true;
        }

        // 받으러 가는 동료: 빅맨을 2ft 지나치는 자리로 전력으로 (빅맨 옆을 스쳐 간다)
        public static void PlanTaker(SpatialWorld w, PlayerState p, int slot)
        {
            int side = w.OffSide;
            int bx = w.X[side][w.Handler], by = w.Y[side][w.Handler];
            int dx = bx - w.X[side][slot], dy = by - w.Y[side][slot];
            int d = System.Math.Max(1, Court.Isqrt(dx * dx + dy * dy));
            w.SetTarget(side, slot, bx + dx * SkillMoveTuning.HandoffPast / d, by + dy * SkillMoveTuning.HandoffPast / d, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
        }
    }
}
