using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    internal enum ShotOutcome
    {
        Made,
        Missed,
        FreeThrowsLastMade,
        FreeThrowsLastMissed,
        BlockedLoose,   // 블록된 공이 코트 안에 떨어져 양 팀이 다툰다
        BlockedOut,     // 블록된 공이 라인 밖으로 나갔다
    }

    // 슛·자유투·파울·리바운드 판정. 기록 규칙은 기존 PossessionResolver와 같다 (파울당한 실패 슛은 야투 시도에 안 센다 등)
    internal static class SpatialPlays
    {
        public static ShotOutcome Shoot(SpatialWorld w, bool buzzer)
        {
            GameState g = w.G;
            TeamState off = w.Off, def = w.Def;
            PlayerState shooter = w.HandlerState;
            int x = w.BallX, y = w.BallY;
            PlayerState? passer = w.LastPasser != null && g.NowDs - w.LastPassDs <= SpatialTuning.AssistWindowDs ? w.LastPasser : null;

            int make = SpatialShotEval.MakeBp(w, shooter, x, y, passer, out ShotKind kind, out CourtZone zone, out int contest, out PlayerState defender, out bool fastBreak);
            // 규칙 판 28: 골밑 슛을 레이업(골대 쪽으로 움직이며)·골밑슛(제자리)·풋백으로 나눈다. 레이업 +4%p, 골밑슛 -4%p
            PlayStyle finish = w.DriveFinish && kind == ShotKind.Rim ? RimFinishOf(w, x, y) : PlayStyle.None;
            if (finish != PlayStyle.None) make = FinishMake(w, finish, make);
            w.PutbackNow = false;
            if (buzzer) make = System.Math.Max(SimTuning.MinMakeBp, make - SimTuning.BuzzerMakePenaltyBp);
            // 페이더어웨이: 정면에 붙은 수비를 뒤로 뛰어 피한다. 콘테스트는 열리지만 균형을 잃는 만큼 깎인다
            bool fade = !buzzer && !fastBreak && !w.StepBackShot && kind != ShotKind.Rim
                && contest >= SpatialTuning.FadeMinContest && contest <= SpatialTuning.FadeMaxContest
                && DefenderInFront(w, x, y) && g.Rng.Chance(FadeBp(w, shooter, defender, kind));
            if (fade)
            {
                make = System.Math.Max(SimTuning.MinMakeBp, make + SpatialShotEval.ContestBp(kind, contest + SpatialTuning.FadeGap) - SpatialShotEval.ContestBp(kind, contest) - SpatialTuning.FadeCostBp);
                w.Diag.CountFadeaway();
            }

            bool fouled = g.Rng.Chance(ShootingFoulBp(g, shooter, defender, kind, contest));
            if (fouled) make = (int)Bp.Apply(make, shooter.Has(SkillId.AndOneMaker) ? (SimTuning.AndOneMakeFactorBp + Bp.Scale) / 2 : SimTuning.AndOneMakeFactorBp);
            bool made = g.Rng.Chance(make);

            bool solo = w.Solo == shooter && !w.HasPassed && w.AgeDs <= SpatialTuning.BreakWindowDs && kind == ShotKind.Rim;
            bool stepBack = w.StepBackShot && kind != ShotKind.Rim;
            bool sideStep = w.SideStepShot && kind != ShotKind.Rim;   // 판 36: 옆으로 빠진 스텝 (그사이 더블팀이 와도 그대로 쏜다)
            w.StepBackShot = false;   // 이 슛에서 쓴다. 공격 리바운드 뒤의 다음 슛까지 넘기지 않는다
            w.SideStepShot = false;
            PlayStyle style = buzzer ? PlayStyle.BuzzerBeater : solo ? PlayStyle.OneManBreak : sideStep ? PlayStyle.SideStep : stepBack ? PlayStyle.StepBack : fade ? PlayStyle.Fadeaway : PlayStyle.None;
            if (sideStep) w.Diag.CountSideStepShot();
            if (style == PlayStyle.None && w.LastShotsAndDeepThrees && kind == ShotKind.Three && Court.ToRim(x, y) >= SpatialTuning.DeepThreeDist) style = PlayStyle.DeepThree;
            if (stepBack) w.Diag.CountStepBackShot();
            // 앨리웁: 바로 앞 틱의 패스를 골대 가까이서 받아 그대로 꽂은 것만 (받아서 몰고 들어간 덩크는 아니다)
            bool caughtAtRim = g.NowDs - w.LastPassDs <= SpatialTuning.TickDs && Court.ToRim(w.LastCatchX, w.LastCatchY) <= SpatialTuning.AlleyOopCatchDist;
            if (made && style == PlayStyle.None && passer != null && kind == ShotKind.Rim && caughtAtRim
                && shooter[RatingId.Jump] >= SimTuning.AlleyOopMinJump && passer[RatingId.Pass] >= SimTuning.AlleyOopMinPass
                && g.Rng.Chance(SkillEffects.AlleyOopBp(shooter, passer)))
            {
                style = PlayStyle.AlleyOop;
            }
            // 판 29: 림 가까이에서 패스를 받자마자 꽂은 덩크는 확률 없이 앨리웁 (재생도 로브 패스·공중 캐치로 그린다)
            if (w.RimFinishRates && made && style == PlayStyle.None && passer != null && kind == ShotKind.Rim && caughtAtRim && Dunks.Is(shooter, g.NowDs, fastBreak))
            {
                style = PlayStyle.AlleyOop;
            }
            if (style == PlayStyle.None) style = finish;   // 판 28: 특별한 플레이가 아닌 골밑 슛은 마무리 종류를 남긴다
            // 판 30: 골밑(4ft) 밖 페인트 슛은 골대 쪽으로 움직이며 띄우면 플로터, 제자리면 훅슛 (계산은 미드레인지 그대로)
            if (style == PlayStyle.None && w.PaintZones && kind == ShotKind.Mid && zone == CourtZone.Paint)
            {
                style = MovingToRim(w, x, y) ? PlayStyle.Floater : PlayStyle.Hook;
            }
            bool dunk = made && kind == ShotKind.Rim && (style == PlayStyle.AlleyOop || Dunks.Is(shooter, g.NowDs, fastBreak));
            if (w.SkillMoves && !dunk) style = SkillMoveAi.FinishStyle(w, shooter, style, x, y, fastBreak);   // 판 36: 유로스텝·드롭스텝 (계산은 그대로)
            if (w.SkillMoves && style == PlayStyle.None && kind == ShotKind.Mid && SkillMoveAi.Turnaround(w, shooter, x, y)) style = PlayStyle.Turnaround;   // 판 36 연출: 등지고 받아 돌며 쏜 점퍼
            if (w.SkillMoves && w.BackdoorCatchId == shooter.Player.Id && g.NowDs - w.BackdoorCatchDs <= SpatialTuning.AssistWindowDs)
            {
                w.BackdoorId = shooter.Player.Id;   // 판 36 연출: 백도어 컷으로 받아 바로 쏜 슛
                w.Diag.CountBackdoorShot();
            }
            w.BackdoorCatchId = 0;
            // 판 32: 어시스트는 NBA처럼 의도로 본다 (패스 뒤 스스로 수비를 제치지 않았으면 몇 번 드리블해도). 성공 슛 이벤트에 어시스트한 선수를 남긴다
            PlayerState? assister = w.PositionRoles ? NbaAssister(w, shooter) : passer;
            int assistId = w.PositionRoles && made ? assister?.Player.Id ?? SpatialTuning.UnassistedShotId : 0;
            // 판 33: 빗나간 장거리 버저 헤이브는 슈터가 아닌 팀 야투 시도 (파울당한 실패 슛은 원래 야투 시도가 아니다)
            bool teamShot = !made && !fouled && IsHeave(w, x, y);
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Shot, off.Side, shooter.Player.Id, assistId,
                zone: zone, shot: kind, made: made, fastBreak: fastBreak, style: style, dunk: dunk, teamShot: teamShot));
            if (fastBreak) w.Diag.CountFastBreakShot();

            if (made || !fouled)
            {
                CountFieldGoal(shooter, kind, made);   // 경기 중 판단(슛 분배)은 판 32와 같게 둔다. 헤이브는 경기 끝에 팀 기록으로 옮긴다 (ChargeHeavesToTeams)
                w.Diag.CountShot(kind, contest, made);
            }
            shooter.MadeInARow = made ? shooter.MadeInARow + 1 : 0;
            if (made)
            {
                g.AddPoints(off, kind == ShotKind.Three ? 3 : 2);
                if (assister != null) assister.Line.Ast++;
            }

            if (fouled)
            {
                CommitFoul(g, def, defender, shooter, shooting: true);
                int count = made ? 1 : kind == ShotKind.Three ? 3 : 2;
                return FreeThrows(w, off, shooter, count, lineUp: true) ? ShotOutcome.FreeThrowsLastMade : ShotOutcome.FreeThrowsLastMissed;
            }

            if (!made && TryBlock(w, shooter, kind, x, y, finish == PlayStyle.Layup, out ShotOutcome blocked)) return blocked;
            return made ? ShotOutcome.Made : ShotOutcome.Missed;
        }

        // 규칙 판 32 어시스트: 같은 팀의 마지막 패스를 받은 뒤 스스로 수비를 제치지 않고(돌파·페이크·페이스 체인지·스텝백·잽) 8초 안에 넣었다.
        // 그 사이 다른 패스·공격 리바운드·턴오버가 있으면 LastPasser가 바뀌거나 지워진다
        private static PlayerState? NbaAssister(SpatialWorld w, PlayerState shooter)
        {
            PlayerState? p = w.LastPasser;
            if (p == null || p == shooter || w.SelfCreated) return null;
            return w.G.NowDs - w.LastPassDs <= SpatialTuning.AssistCapDs ? p : null;
        }

        // 페이더어웨이를 쓰는 비율: 수비보다 키·점프가 낮을수록(막힐 것 같을수록) 피해서 쏘고, 그 거리의 슛 능력치가 좋을수록. 3점은 드물다.
        // 포스트업의 주인공이 등지고 돌아 쏠 때와 공격 시간이 다 돼 정면이 막혔을 때는 더 자주
        private static int FadeBp(SpatialWorld w, PlayerState shooter, PlayerState defender, ShotKind kind)
        {
            int shot = shooter[kind == ShotKind.Three ? RatingId.Three : RatingId.MidRange];
            int edge = Reach(defender) - Reach(shooter);
            int bp = (kind == ShotKind.Three ? SpatialTuning.FadeBpThree : SpatialTuning.FadeBpMid)
                + (shot - SpatialTuning.FadeReferenceRating) * SpatialTuning.FadePerShotPointBp + edge * SpatialTuning.FadePerEdgeBp;
            if (w.Play == SetPlay.PostUp && w.Handler == w.Star) bp += SpatialTuning.FadePostUpBp;
            if (w.ShotClock <= SpatialTuning.FadeLateClockDs) bp += SpatialTuning.FadeLateClockBp;
            if (kind == ShotKind.Three) bp = bp * SpatialTuning.FadeThreePct / 100;   // 3점 페이더어웨이는 드물다
            return bp < 0 ? 0 : bp;
        }

        // 가장 가까운 수비가 슈터와 골대 사이(골대 방향 ±45도)에 서 있나: 피해서 쏠 이유가 있는 수비만 센다
        private static bool DefenderInFront(SpatialWorld w, int x, int y)
        {
            int slot = w.Nearest(w.DefSide, x, y, out _);
            long dx = w.X[w.DefSide][slot] - x, dy = w.Y[w.DefSide][slot] - y;
            long rx = -x, ry = -y;
            long dot = dx * rx + dy * ry;
            if (dot <= 0) return false;
            long d2 = dx * dx + dy * dy, r2 = rx * rx + ry * ry;
            return dot * dot * 10000 >= d2 * r2 * SpatialTuning.FadeFrontCosPct * SpatialTuning.FadeFrontCosPct;
        }

        // 손이 닿는 높이의 척도: 키(cm) + 점프/2
        private static int Reach(PlayerState p) => p.Player.HeightCm + p[RatingId.Jump] / 2;

        // 슈팅 파울은 수비가 붙어 있을 때 난다. 활짝 빈 슛에는 없다
        private static int ShootingFoulBp(GameState g, PlayerState shooter, PlayerState defender, ShotKind kind, int contest)
        {
            if (contest >= SpatialTuning.WideOpenDist) return 0;
            int pct = contest < 20 ? SpatialTuning.FoulTightPct : contest < 40 ? SpatialTuning.FoulNearPct : SpatialTuning.FoulOpenPct;
            int bp = ShotModel.ShootingFoulChance(kind) * pct / 100;
            if (g.RoleBasedPlay)
            {
                // 규칙 판 4: 수비를 잘하는 선수는 파울 없이 막는다 (기존 시뮬과 같은 규칙)
                int defense = kind == ShotKind.Rim ? ShotModel.RimDefense(defender) : ShotModel.PerimeterDefense(defender);
                bp = ShotModel.ShootingFoulVs(bp, defense, kind == ShotKind.Rim ? SimTuning.FoulRimDefenseBaseline : SimTuning.FoulDefenseBaseline);
            }
            return shooter.Has(SkillId.DrawFoul) ? bp * 13 / 10 : bp;
        }

        // 빗나간 슛 중, 손이 닿는 거리에 있던 수비만 블록할 수 있다
        // 블록되면 true. 공은 블록한 손의 방향으로 튀어, 라인을 넘으면 나가고 안에 떨어지면 양 팀이 다툰다
        // 마무리 종류에 따른 성공률 가감. 판 28: 레이업 +4%p, 골밑슛 -4%p. 판 29: 레이업 +11%p, 골밑슛 +1.5%p, 풋백 +7%p
        private static int FinishMake(SpatialWorld w, PlayStyle finish, int make)
        {
            int delta = finish switch
            {
                PlayStyle.Layup => w.RimFinishRates ? SpatialTuning.LayupMakeBpV29 : SpatialTuning.LayupMakeBp,
                PlayStyle.CloseShot => w.PositionRoles ? SpatialTuning.CloseShotMakeBpV32 : w.RimFinishRates ? SpatialTuning.CloseShotMakeBpV29 : -SpatialTuning.CloseShotMakeBp,
                PlayStyle.Putback => w.RimFinishRates ? SpatialTuning.PutbackMakeBpV29 : 0,
                _ => 0,
            };
            if (delta >= 0) return System.Math.Max(make, System.Math.Min(SimTuning.MaxMakeBp, make + delta));
            return System.Math.Max(SimTuning.MinMakeBp, make + delta);
        }

        // 규칙 판 28: 골밑 슛의 마무리 종류. 공격 리바운드 바로 뒤면 풋백, 돌파 중이거나 직전 틱에 골대 쪽으로 2ft 넘게 움직였으면 레이업, 아니면 제자리 골밑슛
        private static PlayStyle RimFinishOf(SpatialWorld w, int x, int y)
        {
            if (w.PutbackNow) return PlayStyle.Putback;
            return MovingToRim(w, x, y) ? PlayStyle.Layup : PlayStyle.CloseShot;
        }

        // 돌파 중이거나 직전 틱에 골대 쪽으로 2ft 넘게 움직였다 (레이업·플로터)
        private static bool MovingToRim(SpatialWorld w, int x, int y)
        {
            if (w.DrivingNow) return true;
            int dist = Court.ToRim(x, y);
            if (dist == 0) return false;
            int side = w.OffSide, slot = w.Handler;
            long toward = ((long)w.LastDx(side, slot) * -x + (long)w.LastDy(side, slot) * -y) / dist;
            return toward >= SpatialTuning.LayupMoveUnits;
        }

        // 규칙 판 28: 레이업은 공이 올라가는 0.3초 동안 슈터 쪽으로 달려오는 수비가 더 다가온다 (반대편에서 오는 도움 블록)
        private static int HelpReach(SpatialWorld w, int side, int slot, int x, int y)
        {
            int dx = x - w.X[side][slot], dy = y - w.Y[side][slot];
            int d = Court.Isqrt(dx * dx + dy * dy);
            if (d == 0) return 0;
            long toward = ((long)w.LastDx(side, slot) * dx + (long)w.LastDy(side, slot) * dy) / d;
            if (toward <= 0) return 0;
            long reach = toward * SpatialTuning.HelpBlockReachPct / 100;
            return reach > SpatialTuning.HelpBlockReachMax ? SpatialTuning.HelpBlockReachMax : (int)reach;
        }

        private static bool TryBlock(SpatialWorld w, PlayerState shooter, ShotKind kind, int x, int y, bool layup, out ShotOutcome outcome)
        {
            outcome = ShotOutcome.Missed;
            int range = kind == ShotKind.Rim ? SpatialTuning.BlockRangeRim : kind == ShotKind.Mid ? SpatialTuning.BlockRangeMid : SpatialTuning.BlockRangeThree;
            int side = w.DefSide;
            int behindLimit = Court.ToRim(x, y) + SpatialTuning.BehindMargin;
            PlayerState? blocker = null;
            int blockerSlot = 0, bp = 0;
            bool chase = false;
            for (int i = 0; i < 5; i++)
            {
                int dx = w.X[side][i], dy = w.Y[side][i];
                int d = Court.Dist(dx, dy, x, y);
                // 제쳐진 수비는 골밑 슛만, 뒤에서 따라와 쳐낼 수 있다 (체이스 블록). 가장 막을 확률이 높은 수비가 손을 뻗는다
                bool behind = Court.ToRim(dx, dy) > behindLimit;
                int reach = behind ? (kind == ShotKind.Rim ? SpatialTuning.ChaseBlockRange : -1) : range;
                if (layup && !behind) reach += HelpReach(w, side, i, x, y);
                if (d > reach) continue;
                PlayerState p = w.Def.Court[i];
                int chance = ShotModel.BlockChance(kind, p, shooter) * (d < 20 ? SpatialTuning.BlockTightPct : SpatialTuning.BlockNearPct) / 100;
                if (behind) chance = chance * ChasePct(p) / 100;
                if (chance <= bp) continue;
                bp = chance;
                blocker = p;
                blockerSlot = i;
                chase = behind;
            }
            if (blocker == null || !w.G.Rng.Chance(bp)) return false;

            BlockLanding(w, w.X[side][blockerSlot], w.Y[side][blockerSlot], x, y, out int lx, out int ly);
            bool isOut = !Court.InBounds(lx, ly);
            blocker.Line.Blk++;
            if (chase) w.Diag.CountChaseBlock();
            w.G.Record(new GameEvent(w.G.NowDs, w.G.Period, GameEventType.Block, side, blocker.Player.Id, shooter.Player.Id,
                style: isOut ? PlayStyle.BlockedOut : chase ? PlayStyle.ChaseBlock : PlayStyle.None));
            w.BlockX = lx;
            w.BlockY = ly;
            if (isOut) w.Diag.CountBlockOut();
            else w.Diag.CountBlockLoose();
            outcome = isOut ? ShotOutcome.BlockedOut : ShotOutcome.BlockedLoose;
            return true;
        }

        // 뒤에서 따라와 쳐내는 힘: 스피드와 점프가 좋을수록 (평균 60이면 보통 블록의 70%)
        private static int ChasePct(PlayerState p)
        {
            int pct = SpatialTuning.ChaseBlockPct + (p[RatingId.Speed] + p[RatingId.Jump]) / 2 - SimTuning.ReferenceRating;
            return pct < SpatialTuning.ChaseBlockMinPct ? SpatialTuning.ChaseBlockMinPct : pct > SpatialTuning.ChaseBlockMaxPct ? SpatialTuning.ChaseBlockMaxPct : pct;
        }

        // 블록한 손에서 공 쪽으로 방향을 잡고 조금 틀어 날린다 (cos, sin ×100)
        private static readonly int[,] BlockTurns =
        {
            { 100, 0 }, { 87, 50 }, { 87, -50 }, { 50, 87 }, { 50, -87 }, { 0, 100 }, { 0, -100 }, { -50, 87 }, { -50, -87 },
        };

        private static void BlockLanding(SpatialWorld w, int blockerX, int blockerY, int x, int y, out int lx, out int ly)
        {
            int dx = x - blockerX, dy = y - blockerY;
            int d = Court.Isqrt(dx * dx + dy * dy);
            if (d == 0)
            {
                // 같은 자리면 골대 반대쪽으로 튄다
                dx = x;
                dy = y;
                d = Court.ToRim(x, y);
            }
            if (d == 0)
            {
                dy = 1;
                d = 1;
            }
            int turn = w.G.Rng.NextInt(BlockTurns.GetLength(0));
            int c = BlockTurns[turn, 0], s = BlockTurns[turn, 1];
            int fly = w.G.Rng.NextInclusive(SpatialTuning.BlockFlyMin, SpatialTuning.BlockFlyMax);
            lx = x + (dx * c - dy * s) * fly / (100 * d);   // 곱하고 나서 나눈다 (붙어 있을 때 d가 작아도 방향이 뭉개지지 않게)
            ly = y + (dx * s + dy * c) * fly / (100 * d);
        }

        // 나간 공을 가까운 공격 선수가 쫓아가 라인에 선다. 공은 라인 조금 밖에 떨어져 있다
        public static void ChaseBlockedOut(SpatialWorld w)
        {
            GameState g = w.G;
            int m = SpatialTuning.BlockOutMargin;
            int ballX = Clamp(w.BlockX, -Court.SideX - m, Court.SideX + m);
            int ballY = Clamp(w.BlockY, Court.BaselineY - m, Court.FarBaselineY + m);
            int lineX = Clamp(w.BlockX, -Court.SideX, Court.SideX);
            int lineY = Clamp(w.BlockY, Court.BaselineY, Court.FarBaselineY);

            w.ClearCuts();
            w.ClearHandlerMoves();
            w.LastPasser = null;
            w.LastPasserSlot = -1;
            w.PutbackChance = false;
            w.Handler = w.Nearest(w.OffSide, lineX, lineY, out _);
            PlayerState chaser = w.HandlerState;
            for (int t = 0; t < SpatialTuning.ReboundAirTicks; t++)
            {
                OffenseAi.PlanMoves(w);
                DefenseAi.PlanMoves(w);
                w.SetTarget(w.OffSide, w.Handler, lineX, lineY, SpatialWorld.SpeedUnits(chaser, SpatialTuning.SprintPct));
                w.ApplyMoves();
                g.Advance(SpatialTuning.TickDs);
                w.RecordAirFrame(ballX, ballY);
            }
            w.X[w.OffSide][w.Handler] = lineX;
            w.Y[w.OffSide][w.Handler] = lineY;
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        // 자유투. 슈팅 파울·보너스(lineUp)면 모두 레인에 서고, 테크니컬·플래그런트면 슈터만 자기 골대 라인으로 간다.
        // 던질 때마다 슈터가 라인에서 공을 쥔 장면을 한 프레임 남긴다 (시계는 멈춰 있다)
        public static bool FreeThrows(SpatialWorld w, TeamState team, PlayerState shooter, int count, bool lineUp)
        {
            if (lineUp) LineUpForFreeThrow(w, shooter);
            int side = team.Side, slot = System.Array.IndexOf(team.Court, shooter);
            if (slot < 0) slot = 0;
            // 공격 팀 기준 좌표: 상대 팀(테크니컬)의 라인은 반대쪽 골대 앞이다
            int lineY = side == w.OffSide ? Court.PaintTopY : Court.HoopGap - Court.PaintTopY;
            w.X[side][slot] = 0;
            w.Y[side][slot] = lineY;
            bool made = false;
            for (int i = 0; i < count; i++)
            {
                w.RecordFreeThrowFrame(shooter, 0, lineY);
                made = ShootFreeThrow(w.G, team, shooter);
            }
            return made;
        }

        private static bool ShootFreeThrow(GameState g, TeamState off, PlayerState shooter)
        {
            bool made = g.Rng.Chance(ShotModel.FreeThrowChance(g, off, shooter));
            shooter.Line.Fta++;
            if (made)
            {
                shooter.Line.Ftm++;
                g.AddPoints(off, 1);
            }
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.FreeThrow, off.Side, shooter.Player.Id, made: made));
            return made;
        }

        public static void CommitFoul(GameState g, TeamState def, PlayerState fouler, PlayerState fouled, bool shooting, PlayStyle style = PlayStyle.None)
        {
            fouler.Fouls++;
            fouler.Line.Pf++;
            def.TeamFouls++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, def.Side, fouler.Player.Id, fouled.Player.Id,
                offensive: shooting, style: style));
            if (fouler.FouledOut) Rotation.Check(g, def, forcedOnly: true);
        }

        // 규칙 판 33 (NBA 2025-26 헤이브 기록 규칙): 1~3쿼터 남은 3초 안에, 백코트에서 시작한 플레이에서 림 36ft 밖에서 던진 슛.
        // 4쿼터·연장은 해당하지 않는다
        internal static bool IsHeave(SpatialWorld w, int x, int y) =>
            w.HeaveStats && w.G.Period < SimTuning.RegulationPeriods && w.G.RemainingDs <= SpatialTuning.HeaveLastDs
            && w.FromBackcourt && Court.ToRim(x, y) >= SpatialTuning.HeaveMinDist;

        // 경기가 끝나면 팀 헤이브(TeamShot)를 슈터의 야투·3점 시도에서 빼 팀 기록으로 옮긴다. 경기 진행·득점·난수는 판 32와 똑같다
        internal static void ChargeHeavesToTeams(System.Collections.Generic.IReadOnlyList<GameEvent> events, TeamBox home, TeamBox away)
        {
            foreach (GameEvent e in events)
            {
                if (e.Type != GameEventType.Shot || !e.TeamShot) continue;
                TeamBox box = e.Team == GameResult.HomeSide ? home : away;
                foreach (PlayerLine line in box.Lines)
                {
                    if (line.Player.Id != e.PlayerId) continue;
                    line.Fga--;
                    box.TeamFga++;
                    if (e.Shot == ShotKind.Three)
                    {
                        line.Tpa--;
                        box.TeamTpa++;
                    }
                    break;
                }
            }
        }

        private static void CountFieldGoal(PlayerState shooter, ShotKind kind, bool made)
        {
            shooter.Line.Fga++;
            if (made) shooter.Line.Fgm++;
            if (kind != ShotKind.Three) return;
            shooter.Line.Tpa++;
            if (made) shooter.Line.Tpm++;
        }

        // ── 리바운드: 공이 떨어질 곳을 정하고, 그 사이 양 팀이 움직인 뒤 가까운 선수끼리 다툰다 ──

        private static readonly int[,] Directions =
        {
            { 100, 0 }, { 87, 50 }, { 71, 71 }, { 50, 87 }, { 26, 97 }, { 0, 100 },
            { -26, 97 }, { -50, 87 }, { -71, 71 }, { -87, 50 }, { -100, 0 }, { 0, 60 },
        };

        // 돌려주는 값: 공격 리바운드면 true (rebounderSlot은 그 팀의 슬롯)
        public static bool Rebound(SpatialWorld w, ShotKind kind, bool afterFreeThrow, out int rebounderSlot)
        {
            GameState g = w.G;
            int minR, maxR;
            if (afterFreeThrow)
            {
                // 자유투 대형은 던지기 전에 이미 섰다
                minR = 20;
                maxR = 70;
            }
            else
            {
                minR = kind == ShotKind.Three ? 70 : kind == ShotKind.Mid ? 40 : 20;
                maxR = kind == ShotKind.Three ? 170 : kind == ShotKind.Mid ? 120 : 80;
            }
            int dir = w.ReboundCarom && !afterFreeThrow ? CaromDirection(w, w.BallX, w.BallY) : g.Rng.NextInt(Directions.GetLength(0));
            int r = g.Rng.NextInclusive(minR, maxR);
            int lx = Directions[dir, 0] * r / 100, ly = Directions[dir, 1] * r / 100;
            return LooseBall(w, lx, ly, out rebounderSlot, ftLane: afterFreeThrow && w.FreeThrowLane);
        }

        // 규칙 판 16: 빗나간 공은 림을 맞고 쏜 쪽의 반대편(약한 쪽)으로 가장 많이 튀고, 그다음 쏜 쪽으로 되돌아온다. 정면에서 쏘면 양쪽이 비슷하다
        private static int CaromDirection(SpatialWorld w, int sx, int sy)
        {
            long[] weights = w.G.Weights;
            int n = Directions.GetLength(0);
            int len = System.Math.Max(1, Court.ToRim(sx, sy));
            for (int i = 0; i < n; i++)
            {
                int dx = Directions[i, 0], dy = Directions[i, 1];
                int dl = System.Math.Max(1, Court.Isqrt(dx * dx + dy * dy));
                long cosWeak = (long)(-sx * dx + sy * dy) * 100 / ((long)len * dl);   // 반대편 (x를 뒤집은 쪽)
                long cosSame = (long)(sx * dx + sy * dy) * 100 / ((long)len * dl);    // 쏜 쪽
                weights[i] = SpatialTuning.CaromBase
                    + (cosWeak > 0 ? cosWeak * cosWeak * SpatialTuning.CaromWeak / 10000 : 0)
                    + (cosSame > 0 ? cosSame * cosSame * SpatialTuning.CaromSame / 10000 : 0);
            }
            return w.G.Rng.PickWeighted(weights, n);
        }

        // 공이 (lx, ly)에 떨어지는 동안 양 팀이 움직이고, 가까운 선수끼리 다툰다. 공격 쪽이 잡으면 true.
        // ftLane: 규칙 판 36 자유투 대형에서 빗나간 마지막 자유투 (FreeThrowLane이 틱마다 누가 움직일지 정한다)
        public static bool LooseBall(SpatialWorld w, int lx, int ly, out int rebounderSlot, bool ftLane = false)
        {
            GameState g = w.G;
            for (int t = 0; t < SpatialTuning.ReboundAirTicks; t++)
            {
                Crash(w, lx, ly, ftLane, t);
                w.ApplyMoves();
                g.Advance(SpatialTuning.TickDs);
                w.RecordAirFrame(lx, ly);
            }

            int picked = PickRebounder(w, lx, ly, ftLane);
            bool offensive = picked < 5;
            int slot = offensive ? picked : picked - 5;
            TeamState team = offensive ? w.Off : w.Def;
            PlayerState p = team.Court[slot];
            int side = offensive ? w.OffSide : w.DefSide;
            if (w.FreeThrowLane) FetchBall(w, side, slot, p, lx, ly, ftLane);   // 판 36: 떨어질 곳으로 옮기지 않고 뛰어가 잡는다
            if (offensive) p.Line.Orb++;
            else p.Line.Drb++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Rebound, team.Side, p.Player.Id, zone: Court.ZoneAt(lx, ly), offensive: offensive));
            if (!w.FreeThrowLane)
            {
                w.X[side][slot] = lx;
                w.Y[side][slot] = ly;
            }
            rebounderSlot = slot;
            return offensive;
        }

        private static void Crash(SpatialWorld w, int lx, int ly, bool ftLane, int tick)
        {
            if (ftLane) FreeThrowLane.PlanCrash(w, lx, ly, tick);
            else PlanCrash(w, lx, ly);
        }

        // 규칙 판 36: 이긴 선수가 떨어질 곳 4ft 밖이면 그동안 공은 바닥에 있고, 자기 전력 속도로 뛰어가 잡는다 (최대 ReboundFetchTicks).
        // 다른 선수들은 하던 대로 움직인다. 잡는 자리는 그 선수가 선 자리다 (순간 이동 없음)
        private static void FetchBall(SpatialWorld w, int side, int slot, PlayerState p, int lx, int ly, bool ftLane)
        {
            GameState g = w.G;
            for (int t = 0; t < SpatialTuning.ReboundFetchTicks; t++)
            {
                if (Court.Dist(w.X[side][slot], w.Y[side][slot], lx, ly) <= SpatialTuning.ReboundReach) return;
                Crash(w, lx, ly, ftLane, SpatialTuning.ReboundAirTicks + t);
                w.SetTarget(side, slot, lx, ly, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                w.ApplyMoves();
                g.Advance(SpatialTuning.TickDs);
                w.RecordAirFrame(lx, ly);
            }
        }

        private static void PlanCrash(SpatialWorld w, int lx, int ly)
        {
            for (int i = 0; i < 5; i++)
            {
                PlayerState o = w.Off.Court[i];
                int ox = w.X[w.OffSide][i], oy = w.Y[w.OffSide][i];
                // 먼 외곽 선수는 복귀, 가까운 선수는 리바운드로 뛰어든다. 박스아웃당했으면 수비 등 뒤에서 멈춘다
                bool crash = Court.Dist(ox, oy, lx, ly) <= SpatialTuning.CrashRange + w.OffStyle.CrashRange || i >= 3;
                if (!crash) w.SetTarget(w.OffSide, i, ox / 2, Court.HalfY + 50, SpatialWorld.SpeedUnits(o, SpatialTuning.JogPct));
                else if (BoxedOut(w, i, lx, ly)) BehindDefender(w, i, out int hx, out int hy);
                else w.SetTarget(w.OffSide, i, lx, ly, SpatialWorld.SpeedUnits(o, SpatialTuning.SprintPct));

                PlayerState d = w.Def.Court[i];
                BoxOutSpot(i, ox, oy, lx, ly, out int bx, out int by);
                w.SetTarget(w.DefSide, i, bx, by, SpatialWorld.SpeedUnits(d, SpatialTuning.SprintPct));
            }
        }

        // 공격수 slot이 박스아웃당했나: 맡은 수비가 공과 자기 사이 가까이에 등을 대고 있다
        private static bool BoxedOut(SpatialWorld w, int slot, int lx, int ly)
        {
            int ox = w.X[w.OffSide][slot], oy = w.Y[w.OffSide][slot];
            int dx = w.X[w.DefSide][slot], dy = w.Y[w.DefSide][slot];
            return Court.Dist(dx, dy, lx, ly) < Court.Dist(ox, oy, lx, ly) && Court.Dist(dx, dy, ox, oy) <= SpatialTuning.BoxOutHold;
        }

        // 박스아웃당한 공격수는 수비 등 뒤 2.5ft에서 자리를 다툰다 (몸을 뚫고 가지 않는다)
        private static void BehindDefender(SpatialWorld w, int slot, out int x, out int y)
        {
            int ox = w.X[w.OffSide][slot], oy = w.Y[w.OffSide][slot];
            int dx = w.X[w.DefSide][slot], dy = w.Y[w.DefSide][slot];
            int d = System.Math.Max(1, Court.Dist(dx, dy, ox, oy));
            x = dx + (ox - dx) * SpatialTuning.BoxOutGap / d;
            y = dy + (oy - dy) * SpatialTuning.BoxOutGap / d;
            w.SetTarget(w.OffSide, slot, x, y, SpatialWorld.SpeedUnits(w.Off.Court[slot], SpatialTuning.SprintPct));
        }

        // 박스아웃: 맡은 선수와 공이 떨어질 곳 사이, 공 쪽 2.5ft에 등을 대고 선다. 맡은 선수가 멀면 골대 쪽 자리에 슬롯마다 옆으로 벌려 선다
        private static void BoxOutSpot(int slot, int manX, int manY, int lx, int ly, out int x, out int y)
        {
            int dx = manX - lx, dy = manY - ly;
            int d = Court.Isqrt(dx * dx + dy * dy);
            if (d > SpatialTuning.BoxOutRange)
            {
                x = lx * 3 / 4 + (slot - 2) * SpatialTuning.BoxOutSpread;
                y = ly * 3 / 4;
                return;
            }
            if (d == 0)
            {
                // 맡은 선수가 떨어질 곳에 서 있다: 슬롯마다 다른 쪽에서 등을 댄다
                dx = (slot - 2) * 10 + 1;
                dy = 10;
                d = Court.Isqrt(dx * dx + dy * dy);
            }
            // 같은 쪽에서 둘이 등을 대도 한 점에 겹치지 않게 슬롯마다 조금 비킨다
            x = lx + dx * SpatialTuning.BoxOutGap / d + (slot - 2) * SpatialTuning.BoxOutSpread / 3;
            y = ly + dy * SpatialTuning.BoxOutGap / d;
        }

        private static int PickRebounder(SpatialWorld w, int lx, int ly, bool ftLane)
        {
            long[] weights = w.G.Weights;
            int offFactor = System.Math.Max(1000, SpatialTuning.OffTeamWeightBp + (int)((long)w.Off.Mods.OffRebBp * Bp.Scale / w.Bal.OffRebScaleBase));
            for (int i = 0; i < 5; i++)
            {
                weights[i] = RebWeight(w.Off.Court[i], w.X[w.OffSide][i], w.Y[w.OffSide][i], lx, ly, true) * offFactor / Bp.Scale;
                if (ftLane ? FreeThrowLane.BoxedBy(w, i, lx, ly) >= 0 : BoxedOut(w, i, lx, ly)) weights[i] = weights[i] * SpatialTuning.BoxedOutPct / 100;   // 등 뒤에서는 손이 잘 안 닿는다
                weights[i + 5] = RebWeight(w.Def.Court[i], w.X[w.DefSide][i], w.Y[w.DefSide][i], lx, ly, false);
            }
            return w.G.Rng.PickWeighted(weights, 10);
        }

        private static long RebWeight(PlayerState p, int x, int y, int lx, int ly, bool offensive)
        {
            int d = Court.Dist(x, y, lx, ly);
            long proximity = System.Math.Max(4, SpatialTuning.RebRadius - d);
            return System.Math.Max(1, ShotModel.ReboundWeight(p, offensive)) * proximity * proximity / 100;
        }

        // 자유투: 수비가 안쪽 레인, 공격이 그 바깥, 슈터는 라인에 선다
        private static void LineUpForFreeThrow(SpatialWorld w, PlayerState shooter)
        {
            if (w.FreeThrowLane)
            {
                FreeThrowLane.LineUp(w, shooter);   // 규칙 판 36: NBA 규칙 9 대형
                return;
            }
            int o = w.OffSide, d = w.DefSide;
            for (int i = 0; i < 5; i++)
            {
                w.Stun[0][i] = w.Stun[1][i] = 0;
                w.X[d][i] = i < 2 ? (i == 0 ? -70 : 70) : i == 2 ? -70 : i == 3 ? 70 : 0;
                w.Y[d][i] = i < 2 ? 20 : i < 4 ? 90 : 220;
                w.X[o][i] = i == 3 ? -70 : i == 4 ? 70 : (i - 1) * 110;
                w.Y[o][i] = i >= 3 ? 55 : 240;
            }
        }
    }
}
