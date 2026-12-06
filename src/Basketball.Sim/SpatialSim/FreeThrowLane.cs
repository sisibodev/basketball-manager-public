using Basketball.Sim.Game;

namespace Basketball.Sim.SpatialSim
{
    // 규칙 판 36: NBA 자유투 대형 (규칙 9). 골대에 가장 가까운 칸 양쪽은 수비, 그다음 칸 양쪽은 슈터 팀, 셋째 칸은 수비 한 명.
    // 나머지(슈터 팀 둘, 수비 둘)는 3점선 밖에서 기다리고 슈터는 자유투 라인에 선다.
    // 누가 어디에: 수비는 수비 리바운드 가중치 순으로 첫 칸 둘·셋째 칸 하나, 약한 둘이 밖. 공격은 슈터를 빼고 공격 리바운드 순으로 둘째 칸 둘, 나머지 둘이 밖.
    // 레인 칸 선수는 공이 손을 떠나면 움직이고, 슈터와 밖의 선수는 공이 림에 닿은 뒤(둘째 틱)부터 조깅으로만 움직인다
    internal static class FreeThrowLane
    {
        public static void LineUp(SpatialWorld w, PlayerState shooter)
        {
            int o = w.OffSide, d = w.DefSide;
            int shooterSlot = System.Array.IndexOf(w.Off.Court, shooter);
            for (int i = 0; i < 5; i++)
            {
                w.Stun[0][i] = w.Stun[1][i] = 0;
                w.FtLane[0][i] = w.FtLane[1][i] = false;
            }
            int[] def = ByRebound(w.Def.Court, offensive: false, skip: -1);
            int[] off = ByRebound(w.Off.Court, offensive: true, skip: shooterSlot);

            Place(w, d, def[0], -SpatialTuning.LaneSpaceX, SpatialTuning.LaneLowY, lane: true);
            Place(w, d, def[1], SpatialTuning.LaneSpaceX, SpatialTuning.LaneLowY, lane: true);
            Place(w, d, def[2], -SpatialTuning.LaneSpaceX, SpatialTuning.LaneThirdY, lane: true);
            Place(w, d, def[3], SpatialTuning.FtOutDefX, SpatialTuning.FtOutDefY, lane: false);
            Place(w, d, def[4], 0, SpatialTuning.FtTopDefY, lane: false);   // 가장 약한 리바운더가 슈터 앞 꼭대기

            Place(w, o, off[0], -SpatialTuning.LaneSpaceX, SpatialTuning.LaneSecondY, lane: true);
            Place(w, o, off[1], SpatialTuning.LaneSpaceX, SpatialTuning.LaneSecondY, lane: true);
            Place(w, o, off[2], -SpatialTuning.FtOutOffX, SpatialTuning.FtOutOffY, lane: false);
            Place(w, o, off[3], SpatialTuning.FtOutOffX, SpatialTuning.FtOutOffY, lane: false);
            // 슈터는 FreeThrows가 라인에 세운다 (슈터를 못 찾았으면 다섯째도 꼭대기 옆 밖에서 기다린다)
            if (off.Length > 4) Place(w, o, off[4], -SpatialTuning.FtOutDefX, SpatialTuning.FtOutDefY, lane: false);
            w.FtShooterSlot = shooterSlot;
        }

        private static void Place(SpatialWorld w, int side, int slot, int x, int y, bool lane)
        {
            w.X[side][slot] = x;
            w.Y[side][slot] = y;
            w.FtLane[side][slot] = lane;
        }

        // 리바운드 가중치가 큰 순서의 슬롯 (같으면 앞 슬롯). skip 슬롯은 뺀다
        private static int[] ByRebound(PlayerState[] court, bool offensive, int skip)
        {
            int n = skip >= 0 ? 4 : 5;
            int[] order = new int[n];
            long[] weight = new long[n];
            int k = 0;
            for (int i = 0; i < 5; i++)
            {
                if (i == skip) continue;
                long wgt = ShotModel.ReboundWeight(court[i], offensive);
                int j = k++;
                while (j > 0 && weight[j - 1] < wgt)
                {
                    order[j] = order[j - 1];
                    weight[j] = weight[j - 1];
                    j--;
                }
                order[j] = i;
                weight[j] = wgt;
            }
            return order;
        }

        // 공이 (lx, ly)로 떨어지는 동안 tick번째 틱의 목표. 0틱은 공이 림으로 가는 중: 레인 선수만 움직인다
        public static void PlanCrash(SpatialWorld w, int lx, int ly, int tick)
        {
            int o = w.OffSide, d = w.DefSide;
            for (int i = 0; i < 5; i++)
            {
                PlayerState dp = w.Def.Court[i];
                int dx = w.X[d][i], dy = w.Y[d][i];
                if (w.FtLane[d][i])
                {
                    // 레인 수비: 공 떨어질 곳과 자기 사이 2.5ft에 몸을 넣는다 (바깥 칸 공격수를 등진다)
                    Toward(lx, ly, dx, dy, SpatialTuning.BoxOutGap, out int sx, out int sy);
                    w.SetTarget(d, i, sx, sy, SpatialWorld.SpeedUnits(dp, SpatialTuning.SprintPct));
                }
                else if (tick == 0) w.SetTarget(d, i, dx, dy, 0);
                else w.SetTarget(d, i, lx, ly, SpatialWorld.SpeedUnits(dp, SpatialTuning.JogPct));

                PlayerState op = w.Off.Court[i];
                int ox = w.X[o][i], oy = w.Y[o][i];
                if (w.FtLane[o][i])
                {
                    int k = BoxedBy(w, i, lx, ly);
                    if (k < 0) w.SetTarget(o, i, lx, ly, SpatialWorld.SpeedUnits(op, SpatialTuning.SprintPct));
                    else
                    {
                        // 막혔다: 그 수비 등 뒤 2.5ft에서 자리를 다툰다
                        int kx = w.X[d][k], ky = w.Y[d][k];
                        Toward(kx, ky, ox, oy, SpatialTuning.BoxOutGap, out int bx, out int by);
                        w.SetTarget(o, i, bx, by, SpatialWorld.SpeedUnits(op, SpatialTuning.SprintPct));
                    }
                }
                else if (tick == 0) w.SetTarget(o, i, ox, oy, 0);
                else if (i == w.FtShooterSlot) w.SetTarget(o, i, lx, ly, SpatialWorld.SpeedUnits(op, SpatialTuning.JogPct));   // 슈터는 림에 닿은 뒤 따라 들어온다
                else w.SetTarget(o, i, ox / 2, Court.HalfY + 50, SpatialWorld.SpeedUnits(op, SpatialTuning.JogPct));   // 밖의 둘은 속공 대비로 물러선다
            }
        }

        // 공격 슬롯 i를 막고 있는 레인 수비 슬롯 (공 쪽에 더 가깝고 6ft 안에서 등을 댄 가장 가까운 수비). 없으면 -1
        public static int BoxedBy(SpatialWorld w, int i, int lx, int ly)
        {
            int o = w.OffSide, d = w.DefSide;
            int ox = w.X[o][i], oy = w.Y[o][i];
            int toBall = Court.Dist(ox, oy, lx, ly);
            int best = -1, bestDist = SpatialTuning.BoxOutHold + 1;
            for (int k = 0; k < 5; k++)
            {
                if (!w.FtLane[d][k]) continue;
                int kx = w.X[d][k], ky = w.Y[d][k];
                if (Court.Dist(kx, ky, lx, ly) >= toBall) continue;
                int gap = Court.Dist(kx, ky, ox, oy);
                if (gap < bestDist)
                {
                    bestDist = gap;
                    best = k;
                }
            }
            return best;
        }

        // (ax, ay)에서 (bx, by) 쪽으로 gap만큼 간 자리 (겹쳐 있으면 그대로)
        private static void Toward(int ax, int ay, int bx, int by, int gap, out int x, out int y)
        {
            int dist = Court.Dist(ax, ay, bx, by);
            if (dist == 0)
            {
                x = ax;
                y = ay;
                return;
            }
            x = ax + (bx - ax) * gap / dist;
            y = ay + (by - ay) * gap / dist;
        }
    }
}
