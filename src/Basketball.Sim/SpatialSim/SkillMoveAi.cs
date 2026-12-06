using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 규칙 판 36: 이미 일어난 마무리·돌파·점퍼에 기술 이름을 붙인다 (유로스텝·드롭스텝·스핀 무브·턴어라운드). 결과 계산은 그대로이고 난수를 쓰지 않는다:
    // 같은 조건의 몇 번에 한 번은 시각·선수로 정한다 (재생이 그 경로를 그린다)
    internal static class SkillMoveAi
    {
        // 시각과 선수로 정하는 몫 (0~99)
        public static bool Share(int nowDs, int playerId, int pct) => (ulong)((long)nowDs * 7919 + (long)playerId * 104729) % 100 < (ulong)pct;

        // 골밑 마무리의 이름: 길목에 수비가 있는 레이업은 유로스텝, 포스트업으로 받아 올린 골밑 슛은 드롭스텝
        // 2026-11-17 사용자: 유로스텝은 수비를 뚫는 동작이다. 속공이나 앞에 아무도 없을 때는 쓰지 않는다
        public static PlayStyle FinishStyle(SpatialWorld w, PlayerState shooter, PlayStyle style, int x, int y, bool fastBreak)
        {
            int now = w.G.NowDs, id = shooter.Player.Id;
            if (style == PlayStyle.Layup && !fastBreak && !w.Push && !TransitionAi.Running(w) && shooter[RatingId.Dribble] >= SkillMoveTuning.EuroMinDribble
                && DriveFromOutside(w, x, y, out int px, out int py) && DefenderInLane(w, px, py, SkillMoveTuning.EuroDefReach)
                && DefenderAhead(w, px, py, SkillMoveTuning.EuroAheadReach, SkillMoveTuning.EuroAheadCosPct) && Share(now, id, SkillMoveTuning.EuroSharePct))
            {
                w.Diag.CountEuroStep();
                return PlayStyle.EuroStep;
            }
            if ((style == PlayStyle.Layup || style == PlayStyle.CloseShot) && PostEntry(w, shooter))
            {
                w.Diag.CountDropStep();
                return PlayStyle.DropStep;
            }
            return style;
        }

        // 포스트업 플레이의 주인공이 포스트(12ft 안)에서 패스를 받아 올린 슛
        private static bool PostEntry(SpatialWorld w, PlayerState shooter) =>
            w.Play == SetPlay.PostUp && w.Off.Court[w.Star] == shooter && w.LastPasser != null && w.LastPasser != shooter
            && Court.ToRim(w.LastCatchX, w.LastCatchY) <= SpatialTuning.PostEntryRimDist;

        // 유로스텝은 밖에서 몰고 들어온 돌파의 끝이다: 한 틱(0.5초) 전 자리 (px, py)가 12ft 밖이고, 그 틱에 공을 쥔 채 골대 쪽으로 3ft 넘게 나아갔다
        private static bool DriveFromOutside(SpatialWorld w, int x, int y, out int px, out int py)
        {
            int side = w.OffSide, slot = w.Handler;
            px = x - w.LastDx(side, slot);
            py = y - w.LastDy(side, slot);
            if (w.TouchTicks < 2) return false;   // 한 틱 전에도 공을 쥐고 몰았다 (그 틱에 받은 공은 아니다)
            int start = Court.ToRim(px, py);
            return start >= SkillMoveTuning.EuroMinStartDist && start - Court.ToRim(x, y) >= SkillMoveTuning.EuroMinProgress;
        }

        // (x, y)와 골대 사이 길목(4ft 폭)에 reach 안으로 선 수비가 있다 (비틀거리는 수비는 빼고)
        private static bool DefenderInLane(SpatialWorld w, int x, int y, int reach)
        {
            int side = w.DefSide;
            long widthSq = (long)SkillMoveTuning.EuroLaneWidth * SkillMoveTuning.EuroLaneWidth;
            for (int i = 0; i < 5; i++)
            {
                if (w.Stun[side][i] > 0) continue;
                int dx = w.X[side][i], dy = w.Y[side][i];
                if ((long)(dx - x) * -x + (long)(dy - y) * -y <= 0) continue;   // 이미 지나친 수비
                if (Court.Dist(x, y, dx, dy) > reach) continue;
                if (Court.ToSegmentSq(x, y, 0, 0, dx, dy) < widthSq) return true;
            }
            return false;
        }

        // (x, y) 바로 앞 reach 안, 골대로 가는 선에서 cosPct(cos × 100) 안쪽, 나보다 골대에 가까운 수비가 있다 (비틀거리는 수비는 빼고)
        private static bool DefenderAhead(SpatialWorld w, int x, int y, int reach, int cosPct)
        {
            int side = w.DefSide, rim = System.Math.Max(1, Court.ToRim(x, y));
            for (int i = 0; i < 5; i++)
            {
                if (w.Stun[side][i] > 0) continue;
                int dx = w.X[side][i] - x, dy = w.Y[side][i] - y;
                int d = Court.Isqrt(dx * dx + dy * dy);
                if (d == 0 || d > reach || Court.ToRim(w.X[side][i], w.Y[side][i]) >= rim) continue;
                if (((long)dx * -x + (long)dy * -y) * 100 / ((long)d * rim) >= cosPct) return true;
            }
            return false;
        }

        // 판 36 턴어라운드 (연출 표시): 포스트·엘보(골대 6~18ft)에서 패스를 받아 3초 안에 그 근처(5ft)에서 쏜 중거리 점퍼인데,
        // 수비가 골대 쪽에 6ft 안으로 붙어 있다 (골대를 등지고 받았다)
        public static bool Turnaround(SpatialWorld w, PlayerState shooter, int x, int y)
        {
            if (w.LastPasser == null || w.LastPasser == shooter || w.G.NowDs - w.LastPassDs > SkillMoveTuning.TurnMaxDs) return false;
            int catchRim = Court.ToRim(w.LastCatchX, w.LastCatchY);
            if (catchRim < SkillMoveTuning.TurnMinCatchDist || catchRim > SkillMoveTuning.TurnMaxCatchDist) return false;
            if (Court.Dist(x, y, w.LastCatchX, w.LastCatchY) > SkillMoveTuning.TurnMaxDrift) return false;
            int ds = w.DefSide, rim = System.Math.Max(1, Court.ToRim(x, y));
            int slot = w.Nearest(ds, x, y, out int d);
            if (d == 0 || d > SkillMoveTuning.TurnDefReach) return false;
            int dx = w.X[ds][slot] - x, dy = w.Y[ds][slot] - y;
            long behind = ((long)dx * -x + (long)dy * -y) * 100 / ((long)d * rim);   // 수비가 골대 쪽일수록 100
            if (behind < SkillMoveTuning.TurnBehindCosPct || !Share(w.G.NowDs, shooter.Player.Id, SkillMoveTuning.TurnSharePct)) return false;
            w.Diag.CountTurnaround();
            return true;
        }

        // 2026-11-17 사용자: 골대 쪽으로 가다가 도는 건 괜찮고, 옆·뒤로 가다가 도는 건 이상하다. 직전 틱에 2ft 넘게 움직였으면 그 방향이 골대 쪽(±45도)이고,
        // 이번에 가는 쪽(WayX, WayY)도 골대 쪽 ±45도 안이다
        private static bool HeadingToRim(SpatialWorld w, int slot, int x, int y, int rim)
        {
            int mx = w.LastDx(w.OffSide, slot), my = w.LastDy(w.OffSide, slot);
            int run = Court.Isqrt(mx * mx + my * my);
            if (run >= SkillMoveTuning.SpinMinRun && ((long)mx * -x + (long)my * -y) * 100 / ((long)run * rim) < SkillMoveTuning.SpinHeadingCosPct) return false;   // 서 있다 치고 나가면 가려는 쪽만 본다
            int wx = w.WayX - x, wy = w.WayY - y, way = Court.Isqrt(wx * wx + wy * wy);
            return way > 0 && ((long)wx * -x + (long)wy * -y) * 100 / ((long)way * rim) >= SkillMoveTuning.SpinHeadingCosPct;
        }

        // 제친 수비가 정면(골대 쪽)에 있었고 드리블이 좋으면 몸을 돌려 지나간다 (스핀 무브)
        public static bool Spin(SpatialWorld w, PlayerState p, int slot)
        {
            if (p[RatingId.Dribble] < SkillMoveTuning.SpinMinDribble) return false;
            int x = w.X[w.OffSide][slot], y = w.Y[w.OffSide][slot];
            int dx = w.X[w.DefSide][slot] - x, dy = w.Y[w.DefSide][slot] - y;
            int d = Court.Isqrt(dx * dx + dy * dy), rim = Court.ToRim(x, y);
            if (d == 0 || rim == 0 || d > SkillMoveTuning.SpinMaxDefDist) return false;   // 바로 앞에 붙은 수비를 돌아 제친다
            long front = ((long)dx * -x + (long)dy * -y) * 100 / ((long)d * rim);
            if (front < SkillMoveTuning.SpinFrontCosPct || !HeadingToRim(w, slot, x, y, rim) || !Share(w.G.NowDs, p.Player.Id, SkillMoveTuning.SpinSharePct)) return false;
            w.Diag.CountSpin();
            return true;
        }
    }
}
