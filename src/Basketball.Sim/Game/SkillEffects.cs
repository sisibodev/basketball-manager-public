using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 들어간 골밑 슛이 덩크인가: 키와 점프로 정한다. 결과에는 영향이 없고 난수도 쓰지 않아 경기 결과가 바뀌지 않는다
    internal static class Dunks
    {
        private const int HeightBase = 190;
        private const int FastBreakBonusPct = 25;

        public static int ChancePct(int heightCm, int jump, bool fastBreak)
        {
            int reach = jump + heightCm - HeightBase;
            int pct = reach < 65 ? 0 : reach < 75 ? 15 : reach < 85 ? 35 : reach < 95 ? 60 : 80;
            return pct > 0 && fastBreak ? System.Math.Min(100, pct + FastBreakBonusPct) : pct;
        }

        public static bool Is(PlayerState shooter, int nowDs, bool fastBreak) =>
            unchecked((uint)(nowDs * 31 + shooter.Player.Id * 17)) % 100 < ChancePct(shooter.Player.HeightCm, shooter[RatingId.Jump], fastBreak);
    }

    // 스킬이 경기 확률에 주는 효과 (수치표 승인값). 스킬이 없으면 모두 그대로다
    internal static class SkillEffects
    {
        // 슛 성공률 (만분율)
        private const int InsideFinisherBp = 300, MidRangeMasterBp = 300, FireThreeBp = 300, CatchAndShootBp = 400, CornerSniperBp = 500, HotHandBp = 400;
        private const int PickAndRollBp = 300, NoLookBp = 200, IsolationBp = 200, ClutchShooterBp = 300, CompetitorBp = 200, LeadershipBp = 50;
        private const int LockdownBp = 300, RimProtectorBp = 200, PostDefenseBp = 300, SwitchDefenseBp = 200;
        private const int HotHandStreak = 2;
        private const int CompetitorMargin = -10;

        public const int FreeThrowMasterBp = 500, IceVeinsBp = 600, PassingLaneBp = 30, PutbackBp = 6000, StaminaKingBp = 8500;
        public const int PostMoveDefense = 5, BreakRunnerSpeed = 10;

        public static long Times(long weight, PlayerState p, SkillId skill, int pct) => p.Has(skill) ? weight * pct / 100 : weight;

        public static bool Any(TeamState team, SkillId skill)
        {
            foreach (PlayerState p in team.Court)
            {
                if (p.Has(skill)) return true;
            }
            return false;
        }

        private static bool AnyTeammate(TeamState team, PlayerState me, SkillId skill)
        {
            foreach (PlayerState p in team.Court)
            {
                if (p != me && p.Has(skill)) return true;
            }
            return false;
        }

        // 이번 슛에 더하고 빼는 성공률
        public static int MakeBp(GameState g, TeamState off, TeamState def, PlayerState shooter, PlayerState? passer, PlayerState defender, ShotKind kind, CourtZone zone)
        {
            int bp = 0;
            if (kind == ShotKind.Rim)
            {
                if (shooter.Has(SkillId.InsideFinisher)) bp += InsideFinisherBp;
                if (passer != null && passer.Has(SkillId.PickAndRollMaestro) && (shooter.Player.Primary == Position.C || shooter.Player.Primary == Position.PF)) bp += PickAndRollBp;
                if (Any(def, SkillId.RimProtector)) bp -= RimProtectorBp;
                if (defender.Has(SkillId.PostDefense)) bp -= PostDefenseBp;
            }
            else
            {
                if (defender.Has(SkillId.Lockdown)) bp -= LockdownBp;
            }
            if (kind == ShotKind.Mid)
            {
                if (shooter.Has(SkillId.MidRangeMaster)) bp += MidRangeMasterBp;
                if (Any(def, SkillId.SwitchDefense)) bp -= SwitchDefenseBp;
            }
            if (kind == ShotKind.Three)
            {
                if (shooter.Has(SkillId.FireThree)) bp += FireThreeBp;
                if (passer != null && shooter.Has(SkillId.CatchAndShoot)) bp += CatchAndShootBp;
                if ((zone == CourtZone.LeftCorner || zone == CourtZone.RightCorner) && shooter.Has(SkillId.CornerSniper)) bp += CornerSniperBp;
            }
            if (shooter.Has(SkillId.HotHand) && shooter.MadeInARow >= HotHandStreak) bp += HotHandBp;
            if (passer != null && passer.Has(SkillId.NoLookPasser)) bp += NoLookBp;
            if (passer == null && shooter.Has(SkillId.Isolation)) bp += IsolationBp;
            if (shooter.Has(SkillId.ClutchShooter) && ShotModel.IsClutch(g, off)) bp += ClutchShooterBp;
            if (shooter.Has(SkillId.Competitor) && g.Margin(off) <= CompetitorMargin) bp += CompetitorBp;
            if (AnyTeammate(off, shooter, SkillId.Leadership)) bp += LeadershipBp;
            return bp;
        }

        // 블록 확률 배율 (%)
        public static int BlockPct(ShotKind kind, PlayerState blocker, PlayerState shooter)
        {
            int pct = blocker.Has(SkillId.BlockGod) ? 130 : 100;
            if (kind == ShotKind.Rim && shooter.Has(SkillId.Floater)) pct = pct * 70 / 100;
            if (kind != ShotKind.Rim && shooter.Has(SkillId.OffArmJumper) && !blocker.Has(SkillId.OffArmCounter)) pct = pct * 60 / 100;
            if (blocker.Has(SkillId.OffArmCounter)) pct = pct * 110 / 100;
            return pct;
        }

        public static int AlleyOopBp(PlayerState finisher, PlayerState passer)
        {
            int bp = SimTuning.AlleyOopBp;
            if (passer.Has(SkillId.AlleyOopPasser)) bp = bp * 14 / 10;
            if (finisher.Has(SkillId.AlleyOopFinisher)) bp = bp * 14 / 10;
            return bp;
        }
    }
}
