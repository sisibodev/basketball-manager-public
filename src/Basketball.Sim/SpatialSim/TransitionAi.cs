using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 속공 전개. 공을 잡은 순간 코트를 읽는다: 앞선 동료가 돌아온 수비보다 많으면 뛴다.
    // 뛰는 동안 공 없는 선수는 양쪽 레인을 달리고, 앞이 빈 선수는 골대로 뛰어든다. 수비가 먼저 돌아와 있으면 접고 세트 오펜스로 간다
    internal static class TransitionAi
    {
        // 앞선 동료 수 + 1(공 가진 선수) − 공과 골대 사이의 수비 수. 양수면 수적 우위다.
        // backMargin: 수비가 공보다 이만큼은 골대 쪽이어야 "돌아온" 것으로 센다 (공을 잡는 순간 리바운드 다툼에서 등 뒤에 선 선수는 아니다)
        public static int Numbers(SpatialWorld w, int backMargin)
        {
            int by = w.BallY, ahead = 0, back = 0;
            for (int i = 0; i < 5; i++)
            {
                if (i != w.Handler && IsAhead(w, i)) ahead++;
                if (w.Y[w.DefSide][i] < by - backMargin) back++;
            }
            return ahead + 1 - back;
        }

        // 공보다 골대 쪽으로 3ft 넘게 앞서 있다
        public static bool IsAhead(SpatialWorld w, int slot) => w.Y[w.OffSide][slot] < w.BallY - SpatialTuning.AheadMargin;

        // 공격 시작(리바운드·스틸 직후): 수적 우위일수록 뛴다. 작전 카드가 성향을 더한다
        public static bool DecidePush(SpatialWorld w, bool afterSteal)
        {
            int numbers = Numbers(w, SpatialTuning.AheadMargin);
            // 프런트코트에서 잡았는데 이미 수비가 더 많으면 뛸 것도 없다
            if (w.BallY <= Court.HalfY && numbers <= SpatialTuning.PushCallOffNumbers) return false;
            int bp = (afterSteal ? SpatialTuning.PushStealBaseBp : SpatialTuning.PushDrebBaseBp)
                + numbers * SpatialTuning.PushPerNumberBp + w.Off.Mods.FastBreakBp + w.OffStyle.PushBp;
            if (OffenseAi.ClutchChase(w)) bp += SpatialTuning.ClutchPushBp;   // 판 32: 막판에 지는 팀은 뛴다
            bp = bp < SpatialTuning.PushMinBp ? SpatialTuning.PushMinBp : bp > SpatialTuning.PushMaxBp ? SpatialTuning.PushMaxBp : bp;
            if (OffenseAi.ClutchMilk(w)) bp = 0;   // 판 32: 막판에 이기는 팀은 뛰지 않는다
            bool push = w.G.Rng.Chance(bp);
            w.Diag.CountPushChance(numbers, push);
            if (afterSteal && w.DefendersAhead(w.BallX, w.BallY) == 0) w.Diag.CountSoloChance();
            return push;
        }

        // 틱마다: 프런트코트에 들어왔는데 수비가 먼저 돌아와 있으면 속공 전개를 접는다 (서두르는 템포는 그대로)
        public static void Reconsider(SpatialWorld w)
        {
            if (!Running(w) || w.BallY > Court.HalfY) return;
            if (Numbers(w, 0) > SpatialTuning.PushCallOffNumbers) return;   // 프런트코트에서는 공 앞의 수비는 모두 센다
            w.BreakOff = true;
            w.Diag.CountPushCallOff();
        }

        // 아직 뛰는 중인가 (접었거나 시간이 지나면 세트 오펜스)
        public static bool Running(SpatialWorld w) => w.Push && !w.BreakOff && w.AgeDs <= SpatialTuning.BreakWindowDs;

        // 공 없는 선수의 이번 틱. 앞선 선수 중 골대까지 비면 뛰어들고(컷), 아니면 자기 쪽 레인을 달린다.
        // 뒤처진 선수는 맡지 않는다 (기본 자리로 따라온다). 목표를 정했으면 true
        public static bool PlanRunner(SpatialWorld w, PlayerState p, int slot)
        {
            if (!Running(w)) return false;
            int side = w.OffSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            if (y > w.BallY + SpatialTuning.AheadMargin || w.Cut[slot] > 0) return false;   // 뒤처졌거나 이미 골대로 뛰는 중
            if (IsAhead(w, slot) && w.DefendersAhead(x, y) == 0)
            {
                w.Cut[slot] = SpatialTuning.CutTicks;
                w.Diag.CountBreakRun();
                return false;   // 컷은 호출 쪽이 골대로 보낸다
            }
            // 같은 쪽에 먼저 달리는 동료가 있으면 그 뒤 엘보 쪽으로 (한 자리에 겹치지 않게)
            int lane = x < 0 ? -1 : 1;
            int rank = SameLaneRank(w, slot, lane);
            int lx = lane * (SpatialTuning.LaneX - rank * SpatialTuning.LaneTrailIn);
            int ly = SpatialTuning.LaneY + rank * SpatialTuning.LaneTrailBack;
            int extra = p.Has(SkillId.BreakRunner) ? SkillEffects.BreakRunnerSpeed : 0;
            w.SetTarget(side, slot, lx, ly, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct, extra));
            return true;
        }

        // 같은 쪽 레인을 달리는 앞 번호 동료 수
        private static int SameLaneRank(SpatialWorld w, int slot, int lane)
        {
            int rank = 0;
            for (int i = 0; i < slot; i++)
            {
                if (i == w.Handler || w.Cut[i] > 0) continue;
                int ix = w.X[w.OffSide][i];
                if ((ix < 0 ? -1 : 1) == lane && w.Y[w.OffSide][i] <= w.BallY + SpatialTuning.AheadMargin) rank++;
            }
            return rank;
        }

        // 속공 중 패스 점수 가감: 앞선 동료에게는 더 주고, 뒤로 돌리는 패스는 꺼린다.
        // 내 앞이 비었으면 앞서지 않은 동료에게 줄 이유가 없다 (원맨 속공)
        public static int PassBonus(SpatialWorld w, int slot, int x, int y)
        {
            if (!Running(w)) return 0;
            if (IsAhead(w, slot)) return SpatialTuning.BreakAheadBonus + (w.DefendersAhead(x, y) == 0 ? SpatialTuning.BreakOpenBonus : 0);
            bool clearPath = w.DefendersAhead(w.BallX, w.BallY) == 0;
            return clearPath || y > w.BallY + SpatialTuning.AheadMargin ? -SpatialTuning.BreakBackPassPenalty : 0;
        }
    }
}
