using System.Collections.Generic;
﻿using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 포제션 하나 (브리프 5.1): 일반 파울 → 턴오버 → 슛 → 리바운드 → (공격 리바운드면 다시 슛)
    internal static class PossessionResolver
    {
        // 메서드 그룹을 매번 넘기면 호출마다 델리게이트가 할당되므로 (Unity GC 부담) 한 번만 만든다
        private static readonly System.Func<PlayerState, long> Usage = ShotModel.UsageWeight;
        private static readonly System.Func<PlayerState, long> Steal = ShotModel.StealWeight;
        private static readonly System.Func<PlayerState, long> Block = ShotModel.BlockWeight;
        private static readonly System.Func<PlayerState, long> FoulProne = ShotModel.FoulWeight;
        private static readonly System.Func<PlayerState, long> CautiousFoulProne = ShotModel.CautiousFoulWeight;

        private enum ShotResult
        {
            Made,
            Missed,
            FreeThrowsLastMade,
            FreeThrowsLastMissed,
        }

        public static void Run(GameState g, TeamState off, TeamState def)
        {
            bool fastBreak = g.FastBreakSide == off.Side;
            PlayerState? solo = fastBreak && g.FastBreakShooter != null && System.Array.IndexOf(off.Court, g.FastBreakShooter) >= 0 ? g.FastBreakShooter : null;
            g.FastBreakSide = -1;
            g.FastBreakShooter = null;
            off.Box.Possessions++;

            // 드문 파울: 테크니컬은 자유투 1개 뒤 그대로, 플래그런트는 자유투 2개 뒤 같은 팀이 다시 공격한다
            if (g.Rng.Chance(SimTuning.TechnicalBp)) Technical(g, off, def);
            if (g.Rng.Chance(SimTuning.FlagrantBp)) Flagrant(g, off, def);

            int duration = DrawDuration(g, off, fastBreak);
            if (!fastBreak)
            {
                int consumed = g.Advance(duration / 3);
                duration -= consumed;
                int foulBp = (int)Bp.Apply(SimTuning.CommonFoulBp, Bp.Scale + def.Mods.FoulRateBp);
                if (g.Rng.Chance(foulBp) && CommonFoul(g, off, def)) return;
            }

            if (g.Rng.Chance(ShotModel.TurnoverChance(off, def)))
            {
                g.Advance(duration * g.Rng.NextInclusive(30, 100) / 100);
                Turnover(g, off, def);
                return;
            }

            if (!LastShotClock(g, off, duration, out bool buzzer)) return;
            ShotSequence(g, off, def, fastBreak, null, afterFreeThrow: false, ShotResult.Missed, SimTuning.MaxShotsPerPossession, solo, buzzer);
        }

        // 슛까지 시계를 돌린다. 쿼터가 공격 시간보다 먼저 끝나면: 1~3쿼터는 대개 남은 0.5~2.5초에 쏘고 가끔 버저와 함께,
        // 4쿼터·연장은 한 골로 동점·역전이 되면 버저와 함께, 이기고 있으면 공을 돌리며 슛 없이 끝낸다 (false)
        private static bool LastShotClock(GameState g, TeamState off, int duration, out bool buzzer)
        {
            buzzer = false;
            int left = g.RemainingDs;
            if (left > 0 && duration < left)
            {
                g.Advance(duration);
                return true;
            }
            bool late = g.Period >= SimTuning.RegulationPeriods;
            int margin = g.Margin(off);
            if (late && margin > 0)
            {
                g.Advance(left);
                g.DeadBall = true;
                return false;
            }
            buzzer = late ? margin >= -SimTuning.BuzzerTieMargin : g.Rng.Chance(SimTuning.BuzzerShotBp);
            if (left == 0 && !buzzer)
            {
                // 공을 몰고 넘어오는 사이 시계가 다 갔다: 슛 없이 쿼터가 끝난다
                g.DeadBall = true;
                return false;
            }
            int keep = buzzer ? 0 : g.Rng.NextInclusive(SimTuning.LastShotMinLeftDs, SimTuning.LastShotMaxLeftDs);
            g.Advance(System.Math.Max(0, left - keep));
            return true;
        }

        // 테크니컬: 어느 팀이든 (IQ가 낮은 선수일수록) 받고, 상대 최고 자유투 슈터가 1개를 던진다. 개인·팀 파울에는 안 센다
        private static void Technical(GameState g, TeamState off, TeamState def)
        {
            TeamState guilty = g.Rng.Chance(Bp.Scale / 2) ? off : def;
            TeamState awarded = guilty == off ? def : off;
            PlayerState fouler = Pick(g, guilty.Court, FoulProne);
            PlayerState shooter = BestFreeThrowShooter(awarded);
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, guilty.Side, fouler.Player.Id, shooter.Player.Id, style: PlayStyle.Technical));
            FreeThrows(g, awarded, shooter, 1);
        }

        // 플래그런트: 수비가 거칠게 막아 자유투 2개, 공격권은 그대로 (이 포제션을 이어 간다)
        private static void Flagrant(GameState g, TeamState off, TeamState def)
        {
            PlayerState fouler = Pick(g, def.Court, FoulProne);
            PlayerState fouled = PickByUsage(g, off);
            CommitFoul(g, def, fouler, fouled, shooting: false, PlayStyle.Flagrant);
            FreeThrows(g, off, fouled, SimTuning.FlagrantFreeThrows);
        }

        private static PlayerState BestFreeThrowShooter(TeamState t)
        {
            PlayerState best = t.Court[0];
            foreach (PlayerState p in t.Court)
            {
                if (p[RatingId.FreeThrow] > best[RatingId.FreeThrow]) best = p;
            }
            return best;
        }

        // 일반 파울. 보너스 상황이면 자유투 2개로 포제션이 끝나고 true를 돌려준다
        private static bool CommonFoul(GameState g, TeamState off, TeamState def)
        {
            PlayerState fouler = Pick(g, def.Court, g.FoulManagement ? CautiousFoulProne : FoulProne);
            PlayerState fouled = PickByUsage(g, off);
            CommitFoul(g, def, fouler, fouled, shooting: false);

            int bonusAt = g.Period > SimTuning.RegulationPeriods ? SimTuning.OvertimeBonusFoulCount : SimTuning.BonusFoulCount;
            if (def.TeamFouls < bonusAt)
            {
                Rotation.Check(g, off);
                Rotation.Check(g, def);
                return false;
            }

            // 자유투가 끝나기 전에는 교체하지 않는다 (파울당한 선수가 벤치로 가면 안 된다)
            bool lastMade = FreeThrows(g, off, fouled, 2);
            ShotResult r = lastMade ? ShotResult.FreeThrowsLastMade : ShotResult.FreeThrowsLastMissed;
            ShotSequence(g, off, def, false, null, afterFreeThrow: true, r, SimTuning.MaxShotsPerPossession);
            return true;
        }

        private static void Turnover(GameState g, TeamState off, TeamState def)
        {
            PlayerState loser = PickLoser(g, off);
            loser.Line.Tov++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Turnover, off.Side, loser.Player.Id));

            if (!g.Rng.Chance(ShotModel.StealShare(def)))
            {
                g.DeadBall = true;
                if (g.Rng.Chance(SkillEffects.Any(def, SkillId.DrawCharge) ? SimTuning.ChargeShareBp * 3 / 2 : SimTuning.ChargeShareBp)) Charge(g, off, def, loser);
                return;
            }

            PlayerState stealer = Pick(g, def.Court, Steal);
            stealer.Line.Stl++;
            CourtZone zone = Zones.Perimeter(g.Cosmetic, loser.Slot);
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Steal, def.Side, stealer.Player.Id, loser.Player.Id, zone: zone));
            g.DeadBall = false;
            // 뺏은 자리에서 공보다 뒤에 있던 상대 수로 속공을 정한다 (작전 카드 가산은 그대로)
            int back = FastBreakRules.DefendersBack(zone);
            if (g.Rng.Chance(FastBreakRules.ChanceBp(back) + def.Mods.FastBreakBp))
            {
                g.FastBreakSide = def.Side;
                IReadOnlyList<int> backSlots = FastBreakRules.BackSlots(zone, loser.Slot, off.Court.Length);
                int backSpeed = backSlots.Count > 0 ? off.Court[backSlots[0]][RatingId.Speed] : 0;
                int runSpeed = stealer[RatingId.Speed] + (stealer.Has(SkillId.BreakRunner) ? SkillEffects.BreakRunnerSpeed : 0);
                if (FastBreakRules.IsOneManBreak(back, runSpeed, loser[RatingId.Speed], backSpeed)) g.FastBreakShooter = stealer;
            }
        }

        // 턴오버하는 선수. 막판에는 침착함 스킬이 있으면 덜 뺏긴다
        private static PlayerState PickLoser(GameState g, TeamState off)
        {
            bool clutch = ShotModel.IsClutch(g, off);
            for (int i = 0; i < off.Court.Length; i++)
            {
                long w = ShotModel.TurnoverWeight(off.Court[i]);
                g.Weights[i] = clutch ? SkillEffects.Times(w, off.Court[i], SkillId.Composure, 60) : w;
            }
            return off.Court[g.Rng.PickWeighted(g.Weights, off.Court.Length)];
        }

        // 공격자 파울 (차징): 턴오버한 선수의 개인 파울. 팀 파울에는 안 센다 (NBA)
        private static void Charge(GameState g, TeamState off, TeamState def, PlayerState loser)
        {
            loser.Fouls++;
            loser.Line.Pf++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, off.Side, loser.Player.Id, def.Court[loser.Slot].Player.Id,
                style: PlayStyle.Charge));
            if (loser.FouledOut) Rotation.Check(g, off, forcedOnly: true);
        }

        // 슛 → 리바운드 반복. first가 자유투 결과면 슛 없이 리바운드부터 시작한다
        private static void ShotSequence(GameState g, TeamState off, TeamState def, bool fastBreak,
            PlayerState? putbackShooter, bool afterFreeThrow, ShotResult first, int shotsLeft, PlayerState? solo = null, bool buzzer = false)
        {
            bool needShot = first == ShotResult.Missed && !afterFreeThrow;
            while (shotsLeft-- > 0)
            {
                ShotResult r = needShot ? Shoot(g, off, def, fastBreak, putbackShooter, solo, buzzer) : first;
                needShot = true;
                fastBreak = false;
                solo = null;
                buzzer = false;

                if (r == ShotResult.Made || r == ShotResult.FreeThrowsLastMade)
                {
                    g.DeadBall = true;
                    return;
                }

                bool ftMiss = r == ShotResult.FreeThrowsLastMissed;
                bool lineOut = g.BlockOutOfBounds && !ftMiss && g.ShotBlocked && g.Rng.Chance(SimTuning.BlockOutOfBoundsBp);
                bool offensive = true;
                PlayerState? rebounder = null;
                if (lineOut) g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.BlockedOut, off.Side, 0));
                else rebounder = Rebound(g, off, def, ftMiss, out offensive);
                if (!offensive)
                {
                    g.DeadBall = false;
                    if (g.Rng.Chance(SimTuning.FastBreakAfterDrebBp + def.Mods.FastBreakBp / 2)) g.FastBreakSide = def.Side;
                    return;
                }
                if (g.RemainingDs == 0) return;

                // 공격 리바운드 뒤 다시 쏘기 전에 쿼터가 끝나면 막판 슛 규칙을 따른다 (못 쏘면 그대로 끝)
                int reset = g.Rng.NextInclusive(SimTuning.PutbackMinDs, SimTuning.PutbackMaxDs);
                if (reset >= g.RemainingDs)
                {
                    bool late = g.Period >= SimTuning.RegulationPeriods;
                    int margin = g.Margin(off);
                    bool shoot = late ? margin <= 0 && margin >= -SimTuning.BuzzerTieMargin : g.Rng.Chance(SimTuning.BuzzerShotBp);
                    g.Advance(g.RemainingDs);
                    if (!shoot)
                    {
                        g.DeadBall = true;
                        return;
                    }
                    buzzer = true;
                }
                else g.Advance(reset);
                putbackShooter = rebounder != null && g.Rng.Chance(rebounder.Has(SkillId.Putback) ? SkillEffects.PutbackBp : SimTuning.PutbackBp) ? rebounder : null;
            }
            g.DeadBall = false;
        }

        // solo = 원맨 속공(스틸한 선수가 혼자 골밑으로), buzzer = 쿼터 종료 버저와 함께 쏘는 슛
        private static ShotResult Shoot(GameState g, TeamState off, TeamState def, bool fastBreak, PlayerState? putbackShooter,
            PlayerState? solo, bool buzzer)
        {
            g.ShotBlocked = false;
            PlayerState shooter = putbackShooter ?? solo ?? PickByUsage(g, off);
            bool alone = putbackShooter != null || solo != null;
            ShotKind kind = alone ? ShotKind.Rim : PickKind(g, off, shooter, fastBreak);
            CourtZone zone = Zones.ForShot(g.Cosmetic, kind);

            PlayerState? passer = null;
            if (!alone && g.Rng.Chance(ShotModel.AssistedChance(kind) + off.Mods.AssistedBp + shooter.Style.AssistedBp))
            {
                passer = PickPasser(g, off, shooter);
                g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Pass, off.Side, passer.Player.Id, shooter.Player.Id,
                    zone: Zones.Perimeter(g.Cosmetic, passer.Slot), zoneTo: zone, fastBreak: fastBreak));
            }

            PlayerState defender = kind == ShotKind.Rim ? ShotModel.RimProtector(def) : def.Court[shooter.Slot];
            int defense = kind == ShotKind.Rim ? ShotModel.RimDefense(defender) : ShotModel.PerimeterDefense(defender);
            if (kind == ShotKind.Rim && shooter.Has(SkillId.PostMove)) defense -= SkillEffects.PostMoveDefense;
            defense += kind == ShotKind.Rim ? defender.Style.RimDefense : defender.Style.MatchupDefense;
            if (g.FoulManagement) defense -= ShotModel.FoulCautionDefense(defender.Fouls);
            int relief = g.SlumpRelief ? ShotModel.SlumpReliefBp(shooter.Line.Fga, shooter.Line.Fgm, shooter.Player.Ratings[RatingId.Mental]) : 0;
            int make = ShotModel.MakeChance(g, off, shooter, kind, defense, fastBreak, SkillEffects.MakeBp(g, off, def, shooter, passer, defender, kind, zone) + StyleMakeBp(def, shooter, kind) + relief);
            if (buzzer) make = System.Math.Max(SimTuning.MinMakeBp, make - SimTuning.BuzzerMakePenaltyBp);
            int foulBp = ShotModel.ShootingFoulChance(kind);
            if (g.RoleBasedPlay) foulBp = ShotModel.ShootingFoulVs(foulBp, defense, kind == ShotKind.Rim ? SimTuning.FoulRimDefenseBaseline : SimTuning.FoulDefenseBaseline);
            foulBp = foulBp * shooter.Style.DrawFoulPct / 100 * defender.Style.ShootingFoulPct / 100;
            if (g.FoulManagement) foulBp = foulBp * ShotModel.FoulCautionPct(defender.Fouls) / 100;
            bool fouled = g.Rng.Chance(shooter.Has(SkillId.DrawFoul) ? foulBp * 13 / 10 : foulBp);
            if (fouled) make = (int)Bp.Apply(make, shooter.Has(SkillId.AndOneMaker) ? (SimTuning.AndOneMakeFactorBp + Bp.Scale) / 2 : SimTuning.AndOneMakeFactorBp);
            bool made = g.Rng.Chance(make);

            PlayStyle style = buzzer ? PlayStyle.BuzzerBeater : solo != null ? PlayStyle.OneManBreak : PlayStyle.None;
            if (made && style == PlayStyle.None && passer != null && kind == ShotKind.Rim
                && shooter[RatingId.Jump] >= SimTuning.AlleyOopMinJump && passer[RatingId.Pass] >= SimTuning.AlleyOopMinPass
                && g.Rng.Chance(SkillEffects.AlleyOopBp(shooter, passer)))
            {
                style = PlayStyle.AlleyOop;
            }
            bool dunk = made && kind == ShotKind.Rim && (style == PlayStyle.AlleyOop || Dunks.Is(shooter, g.NowDs, fastBreak || solo != null));
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Shot, off.Side, shooter.Player.Id,
                zone: zone, shot: kind, made: made, fastBreak: fastBreak || solo != null, style: style, dunk: dunk));
            if (made || !fouled) CountFieldGoal(shooter, kind, made);
            shooter.MadeInARow = made ? shooter.MadeInARow + 1 : 0;
            if (made)
            {
                g.AddPoints(off, kind == ShotKind.Three ? 3 : 2);
                if (passer != null) passer.Line.Ast++;
            }

            if (fouled)
            {
                CommitFoul(g, def, defender, shooter, shooting: true);
                int count = made ? 1 : kind == ShotKind.Three ? 3 : 2;
                bool lastMade = FreeThrows(g, off, shooter, count);
                return lastMade ? ShotResult.FreeThrowsLastMade : ShotResult.FreeThrowsLastMissed;
            }

            if (!made) TryBlock(g, def, shooter, kind);
            return made ? ShotResult.Made : ShotResult.Missed;
        }

        // 플레이 스타일: 헬프 수비는 상대 골밑 성공률을 낮추고, 맡은 상대의 3점 성공률을 조금 올린다
        private static int StyleMakeBp(TeamState def, PlayerState shooter, ShotKind kind)
        {
            if (kind == ShotKind.Three) return def.Court[shooter.Slot].Style.MatchupThreeMakeBp;
            if (kind != ShotKind.Rim) return 0;
            int bp = 0;
            foreach (PlayerState p in def.Court) bp += p.Style.HelpRimMakeBp;
            return bp;
        }

        private static ShotKind PickKind(GameState g, TeamState off, PlayerState shooter, bool fastBreak)
        {
            PlayStyleEffect style = shooter.Style;
            g.Weights[0] = ShotModel.KindWeight(shooter, ShotKind.Rim, off.Mods, fastBreak, g.RoleBasedPlay) * style.RimPct / 100;
            g.Weights[1] = ShotModel.KindWeight(shooter, ShotKind.Mid, off.Mods, fastBreak, g.RoleBasedPlay) * style.MidPct / 100;
            g.Weights[2] = ShotModel.KindWeight(shooter, ShotKind.Three, off.Mods, fastBreak, g.RoleBasedPlay) * style.ThreePct / 100;
            int i = g.Rng.PickWeighted(g.Weights, 3);
            return i == 0 ? ShotKind.Rim : i == 1 ? ShotKind.Mid : ShotKind.Three;
        }

        private static PlayerState PickPasser(GameState g, TeamState off, PlayerState shooter)
        {
            for (int i = 0; i < off.Court.Length; i++)
            {
                g.Weights[i] = off.Court[i] == shooter ? 0 : ShotModel.PassWeight(off.Court[i]);
            }
            return off.Court[g.Rng.PickWeighted(g.Weights, off.Court.Length)];
        }

        private static void TryBlock(GameState g, TeamState def, PlayerState shooter, ShotKind kind)
        {
            PlayerState best = kind == ShotKind.Three ? def.Court[shooter.Slot] : ShotModel.BestBlocker(def);
            if (!g.Rng.Chance(ShotModel.BlockChance(kind, best, shooter))) return;

            PlayerState blocker = kind == ShotKind.Three ? best : Pick(g, def.Court, Block);
            blocker.Line.Blk++;
            g.ShotBlocked = true;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Block, def.Side, blocker.Player.Id, shooter.Player.Id));
        }

        private static PlayerState Rebound(GameState g, TeamState off, TeamState def, bool afterFreeThrow, out bool offensive)
        {
            offensive = g.Rng.Chance(ShotModel.OffRebChance(off, def, afterFreeThrow));
            TeamState team = offensive ? off : def;
            bool isOff = offensive;
            (int shooterId, int shooterPct) = isOff && !afterFreeThrow ? ShooterRebound(g) : (0, 100);
            for (int i = 0; i < team.Court.Length; i++)
            {
                long w = ShotModel.ReboundWeight(team.Court[i], isOff);
                g.Weights[i] = team.Court[i].Player.Id == shooterId ? w * shooterPct / 100 : w;
            }
            PlayerState rebounder = team.Court[g.Rng.PickWeighted(g.Weights, team.Court.Length)];
            if (offensive) rebounder.Line.Orb++;
            else rebounder.Line.Drb++;

            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Rebound, team.Side, rebounder.Player.Id,
                zone: CourtZone.Paint, offensive: offensive));
            return rebounder;
        }

        // 방금 놓친 슛의 슈터와 그 슈터의 공격 리바운드 가중치 배율 (%)
        private static (int shooterId, int pct) ShooterRebound(GameState g)
        {
            IReadOnlyList<GameEvent> events = g.Events;
            for (int i = events.Count - 1; i >= 0; i--)
            {
                GameEvent e = events[i];
                if (e.Type == GameEventType.Block) continue;
                if (e.Type != GameEventType.Shot) break;
                int pct = e.Shot == ShotKind.Three ? SimTuning.ShooterReboundThreePct
                    : e.Shot == ShotKind.Mid ? SimTuning.ShooterReboundMidPct : SimTuning.ShooterReboundRimPct;
                return (e.PlayerId, pct);
            }
            return (0, 100);
        }

        private static bool FreeThrows(GameState g, TeamState off, PlayerState shooter, int count)
        {
            bool made = false;
            for (int i = 0; i < count; i++)
            {
                made = g.Rng.Chance(ShotModel.FreeThrowChance(g, off, shooter));
                shooter.Line.Fta++;
                if (made)
                {
                    shooter.Line.Ftm++;
                    g.AddPoints(off, 1);
                }
                g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.FreeThrow, off.Side, shooter.Player.Id, made: made));
            }
            return made;
        }

        private static void CommitFoul(GameState g, TeamState def, PlayerState fouler, PlayerState fouled, bool shooting,
            PlayStyle style = PlayStyle.None)
        {
            fouler.Fouls++;
            fouler.Line.Pf++;
            def.TeamFouls++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, def.Side, fouler.Player.Id, fouled.Player.Id,
                offensive: shooting, style: style));
            // 파울은 데드볼이므로 6반칙 퇴장자는 같은 포제션의 다음 플레이 전에 바로 교체한다
            if (fouler.FouledOut) Rotation.Check(g, def, forcedOnly: true);
        }

        private static void CountFieldGoal(PlayerState shooter, ShotKind kind, bool made)
        {
            shooter.Line.Fga++;
            if (made) shooter.Line.Fgm++;
            if (kind != ShotKind.Three) return;
            shooter.Line.Tpa++;
            if (made) shooter.Line.Tpm++;
        }

        private static int DrawDuration(GameState g, TeamState off, bool fastBreak)
        {
            if (fastBreak) return g.Rng.NextInclusive(SimTuning.FastBreakMinDs, SimTuning.FastBreakMaxDs);
            int d = g.Rng.NextInclusive(SimTuning.PossessionMinDs, SimTuning.PossessionMaxDs);
            return (int)Bp.Apply(d, Bp.Scale + off.Mods.PaceBp);
        }

        // 공격 점유율 비례 추첨. 에이스 아이소면 코트 위 최고 선수(로스터 순위가 가장 높은 선수)의 비중이 커진다
        private static PlayerState PickByUsage(GameState g, TeamState off)
        {
            PlayerState[] court = off.Court;
            int ace = 0;
            for (int i = 1; i < court.Length; i++)
            {
                if (court[i].RosterRank < court[ace].RosterRank) ace = i;
            }
            int second = -1; // 투맨 게임: 에이스 다음 선수
            for (int i = 0; i < court.Length; i++)
            {
                if (i != ace && (second < 0 || court[i].RosterRank < court[second].RosterRank)) second = i;
            }
            for (int i = 0; i < court.Length; i++)
            {
                long w = ShotModel.UsageWeight(court[i]) * court[i].Style.UsagePct / 100;
                int bonus = (i == ace ? off.Mods.AceUsageBp : 0) + (i == ace || i == second ? off.Mods.DuoUsageBp : 0);
                g.Weights[i] = bonus != 0 ? Bp.Apply(w, Bp.Scale + bonus) : w;
            }
            return court[g.Rng.PickWeighted(g.Weights, court.Length)];
        }

        private static PlayerState Pick(GameState g, PlayerState[] court, System.Func<PlayerState, long> weight)
        {
            for (int i = 0; i < court.Length; i++)
            {
                g.Weights[i] = weight(court[i]);
            }
            return court[g.Rng.PickWeighted(g.Weights, court.Length)];
        }
    }
}
