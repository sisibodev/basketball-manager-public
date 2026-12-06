using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    internal readonly struct HandlerDecision
    {
        public HandlerDecision(HandlerAction action, int passTo = -1, int toX = 0, int toY = 0, bool lead = false, bool handoff = false)
        {
            Action = action;
            PassTo = passTo;
            ToX = toX;
            ToY = toY;
            Lead = lead;
            Handoff = handoff;
        }

        public HandlerAction Action { get; }
        public int PassTo { get; }
        public int ToX { get; }
        public int ToY { get; }
        public bool Lead { get; }
        public bool Handoff { get; }   // 판 36: 손에서 손으로 건넨다 (날아가는 공이 없다)
    }

    // 공격 선수의 판단과 움직임
    internal static class OffenseAi
    {
        // 슬롯별 기본 자리 (x는 공격마다 좌우가 뒤집힐 수 있다)
        private static readonly int[,] Spots =
        {
            { 0, 265 },     // PG 탑
            { 190, 195 },   // SG 윙
            { -228, 20 },   // SF 코너
            { -95, 150 },   // PF 엘보
            { 75, 70 },     // C 로우 포스트 (안으로 들어오려면 컷·롤을 해야 한다)
        };

        // 3점이 약한 외곽 선수는 선 안쪽에 선다
        private static readonly int[,] InsideSpots =
        {
            { 0, 215 },
            { 150, 130 },
            { -150, 70 },
            { -95, 150 },
            { 75, 70 },
        };

        // 3점 쏘는 빅맨은 밖으로 벌린다
        private static readonly int[,] StretchSpots =
        {
            { 0, 265 },
            { 190, 195 },
            { -228, 20 },
            { -190, 195 },
            { 228, 20 },
        };

        public const int StretchRating = 68;
        public const int ShooterRating = 45;

        // 드리블 탐색 방향: 골대를 중심으로 돌기 (cos, sin ×100)
        private static readonly int[,] ProbeTurns = { { 91, 42 }, { 91, -42 }, { 64, 77 }, { 64, -77 } };

        private static void SpotOf(SpatialWorld w, int slot, out int x, out int y)
        {
            int three = w.Off.Court[slot][RatingId.Three];
            int[,] table = slot >= 3 ? (three >= StretchRating ? StretchSpots : Spots) : (three >= ShooterRating ? Spots : InsideSpots);
            x = table[slot, 0] * w.Mirror;
            y = table[slot, 1];
            // 규칙 판 13: 딥 쓰리 스킬은 3점 자리에서 골대 반대쪽으로 더 물러선다 (코너는 사이드라인 안쪽까지만)
            if (!w.LastShotsAndDeepThrees || !w.Off.Court[slot].Has(SkillId.DeepThree)) return;
            int d = Court.ToRim(x, y);
            if (d < Court.ThreeArc - 10 || d == 0) return;
            x += x * SpatialTuning.DeepThreeStep / d;
            y += y * SpatialTuning.DeepThreeStep / d;
            int edge = Court.SideX - 10;
            x = x < -edge ? -edge : x > edge ? edge : x;
        }

        // 공격 시작: 좌우, 주 공격수 (사용률 비례), 픽앤롤 여부를 정한다
        public static void Prepare(SpatialWorld w)
        {
            Rng rng = w.G.Rng;
            w.Mirror = rng.NextInt(2) == 0 ? 1 : -1;
            PlayerState[] court = w.Off.Court;
            int ace = 0;
            for (int i = 1; i < court.Length; i++)
            {
                if (court[i].RosterRank < court[ace].RosterRank) ace = i;
            }
            for (int i = 0; i < court.Length; i++)
            {
                long u = ShotModel.UsageWeight(court[i]);
                u = i == ace ? Bp.Apply(u, Bp.Scale + w.Off.Mods.AceUsageBp) : u;
                w.G.Weights[i] = w.PositionRoles ? u * RolePrimaryPct(court[i]) / 100 : u;   // 판 32: 포인트가드가 공을 더 쥔다
            }
            w.Primary = rng.PickWeighted(w.G.Weights, court.Length);
            if (rng.Chance(SpatialTuning.ScreenBp + w.OffStyle.ScreenBp))
            {
                // 판 32: 슬롯이 아니라 포지션으로 빅맨 둘을 고른다 (교체로 자리가 바뀌어도 센터·파워포워드가 스크린을 건다)
                int pick = rng.NextInt(2);
                if (w.PositionRoles)
                {
                    Bigs(w, out int first, out int second);
                    w.Screener = pick == 0 ? first : second;
                }
                else w.Screener = pick == 0 ? 4 : 3;
            }
            else w.Screener = -1;
            w.Screened = false;
            SetPlayAi.Choose(w);   // 세트 플레이가 주 공격수·스크리너를 바꿀 수 있다
        }

        // 공 가진 선수의 판단: 쏘기·패스·돌파·기다리기
        public static HandlerDecision Decide(SpatialWorld w, int effectiveClock, bool mustHold)
        {
            PlayerState me = w.HandlerState;
            int x = w.BallX, y = w.BallY;
            bool frontcourt = y <= Court.HalfY;
            int rimDist = Court.ToRim(x, y);

            int bar = Bar(w, effectiveClock);
            int shotEv = w.ShotSense
                ? SpatialShotEval.SensedPoints(w, me, x, y, RecentPasser(w), out ShotKind kind, out int contest, out int rawPoints)
                : SpatialShotEval.ExpectedPoints(w, me, x, y, RecentPasser(w), out kind, out contest, out rawPoints);
            bool goodShot = rawPoints >= SpatialTuning.GoodShotPoints;
            if (w.PutbackChance && kind == ShotKind.Rim)
            {
                shotEv += me.Has(SkillId.Putback) ? SpatialTuning.PutbackBonus * 2 : SpatialTuning.PutbackBonus;
            }
            w.PutbackNow = w.DriveFinish && w.PutbackChance && kind == ShotKind.Rim;   // 규칙 판 28: 이 판단에서 쏘면 풋백
            w.PutbackChance = false;

            bool inRange = frontcourt && rimDist <= SpatialTuning.MaxShotRange;
            bool wideOpen = inRange && contest >= SpatialTuning.WideOpenDist;
            // 골밑에서 앞에 수비가 없으면 (제친 수비가 뒤에 바짝 있어도) 공격 초반의 인내를 두지 않는다: 밖으로 돌리지 않고 올라간다
            bool openRim = inRange && kind == ShotKind.Rim && w.DefendersAhead(x, y) == 0;
            // 규칙 판 28: 나와 골대 사이 길목에 수비가 없다. 12ft 안이면 망설이지 않고 마무리한다 (2옵션이어도)
            bool laneOpen = w.DriveFinish && frontcourt && LaneClear(w, me, x, y);
            bool clearFinish = laneOpen && inRange && rimDist <= SpatialTuning.OpenLaneFinishDist;
            int shoot = inRange ? shotEv + UsageBonus(w, w.Handler) : 0;
            if (wideOpen && goodShot) shoot += SpatialTuning.WideOpenGoodShotBonus;
            else if (wideOpen) shoot += SpatialTuning.WideOpenBonus;
            else if (w.Handler != w.Primary && !clearFinish) shoot -= SpatialTuning.NonPrimaryShotPenalty;
            if (w.DriveTicks > 0 && kind != ShotKind.Rim) shoot -= SpatialTuning.DrivePullUpPenalty; // 돌파를 시작했으면 웬만하면 골대까지 간다
            // 둘러싸이면 슛·돌파는 접고 패스로 빠져나온다 (트랩을 온 수비가 비운 동료가 열려 있다)
            bool doubled = frontcourt && TrapAi.Trapped(w);
            if (doubled)
            {
                // 빠지는 사이 더블팀이 왔으면 그 공간은 없다: 스텝백을 접고 빼내는 패스를 본다
                w.StepBackShot = false;
                w.StepBackTicks = 0;
            }
            if (w.StepBackShot && kind != ShotKind.Rim) shoot += SpatialTuning.StepBackShotBonus;      // 방금 뒤로 빠져 공간을 만들었다

            BestPass(w, bar, out int passScore, out int passTo, out int toX, out int toY, out bool lead);
            int drive = frontcourt && w.DriveTicks == 0 ? DriveScore(w, me, x, y, laneOpen) : 0;
            // 골대까지 비어 있으면 (속공, 수비를 다 제침) 서서 쏘기보다 들어간다. 판 28부터는 코트 전체가 아니라 길목만 본다
            if (drive > 0 && kind != ShotKind.Rim && (w.DriveFinish ? laneOpen : w.DefendersAhead(x, y) == 0)) drive += SpatialTuning.OpenLaneDriveBonus;

            w.Diag.CountHandlerTick(doubled);
            if (doubled)
            {
                shoot -= SpatialTuning.DoubledShotPenalty;
                drive -= SpatialTuning.DoubledDrivePenalty;
                if (passTo >= 0) passScore += SpatialTuning.DoubledPassBonus;
            }

            HandlerDecision decision;
            if (mustHold) decision = new HandlerDecision(HandlerAction.Hold);
            else if (effectiveClock <= SpatialTuning.ForceShotDs) decision = new HandlerDecision(HandlerAction.Shoot);
            else if (w.PaintTicks[w.Handler] >= SpatialTuning.ThreeSecondTicks) decision = new HandlerDecision(PinnedByDefender(w, contest) ? HandlerAction.Hold : HandlerAction.Shoot);
            else if (DriveAi.Committed(w) || w.StepBackTicks > 0) decision = new HandlerDecision(HandlerAction.Hold);   // 치고 들어간 틱에는 빠지는 틱이 남아 있다
            else if (w.SideStepShot && inRange && kind != ShotKind.Rim) decision = new HandlerDecision(HandlerAction.Shoot);   // 판 36: 옆으로 뛴 사이드스텝은 바로 쏜다 (스텝을 보여 주고 접지 않는다)
            else if (w.HandoffTo >= 0) decision = HandoffAi.Ready(w) ? HandoffAi.Decision(w) : new HandlerDecision(HandlerAction.Hold);   // 판 36: 받으러 오는 동료를 기다린다
            else if (clearFinish && kind != ShotKind.Rim && w.DriveTicks > 0) decision = new HandlerDecision(HandlerAction.Hold);   // 판 28: 길이 비었으면 골대 앞까지 계속 몬다
            else if (inRange && !doubled && StepBackAi.Consider(w, me, x, y, kind, contest, shotEv)) decision = new HandlerDecision(HandlerAction.StepBack);
            else if (!doubled && HandoffAi.Consider(w, me, x, y)) decision = new HandlerDecision(HandlerAction.Hold);   // 판 36: 밖에서 공을 쥔 빅맨이 가드를 부른다
            else
            {
                // 판 32 클러치: 지는 팀은 슛 기준을 내리고, 이기는 팀은 공격 시간을 쓴다 (속공·빈 골밑은 예외)
                ClutchBars(w, TransitionAi.Running(w) || openRim || clearFinish, out int shotAdj, out int driveAdj);
                decision = Pick(w, bar, wideOpen || openRim || clearFinish || w.StepBackShot ? 0 : Patience(w), shoot, passScore, drive, passTo, toX, toY, lead, shotAdj, driveAdj);   // 스텝백으로 만든 공간은 바로 쓴다
            }

            // 돌파 중인 틱은 이미 내린 판단을 실행하는 중이라 "기다림"으로 세지 않는다
            w.Diag.OnDecision(wideOpen && !mustHold && w.DriveTicks == 0, goodShot, decision.Action);
            if (doubled && decision.Action == HandlerAction.Pass) w.Diag.CountDoubledPass();
            if (openRim && !mustHold) w.Diag.CountOpenRim(decision.Action == HandlerAction.Pass);
            return decision;
        }

        // 페인트에서 공을 쥔 채 수비가 바짝 붙어 슛 타이밍을 놓친다: 그대로 3초에 걸린다
        private static bool PinnedByDefender(SpatialWorld w, int contest)
        {
            if (contest > SpatialTuning.PinnedContestDist || !w.G.Rng.Chance(SpatialTuning.PinnedHesitateBp)) return false;
            w.PaintJammed[w.Handler] = true;
            w.Diag.CountPaintJam();
            return true;
        }

        // 지금 쏠 만한 기대 득점 기준. 공격 시간이 줄수록 낮아진다
        private static int Bar(SpatialWorld w, int clock)
        {
            int bar = (w.ReactiveDefense ? SpatialTuning.ShotBarV16 : SpatialTuning.ShotBar) + w.Off.Mods.PaceBp / SpatialTuning.PaceBarDivisor;
            if (clock < SpatialTuning.PressureStartDs) bar -= (SpatialTuning.PressureStartDs - clock) * SpatialTuning.PressurePerDs;
            return bar;
        }

        // 공격 초반에는 정말 좋은 슛만 쏜다 (속공은 예외). 패스로 공을 돌리는 데는 적용하지 않는다
        private static int Patience(SpatialWorld w)
        {
            if (w.Push || w.AgeDs >= w.Bal.PatienceDs || ClutchChase(w)) return 0;   // 판 32: 막판에 지는 팀은 기다리지 않는다
            return (w.Bal.PatienceDs - w.AgeDs) * SpatialTuning.PatiencePerDs;
        }

        // ── 규칙 판 32: 클러치 (4쿼터·연장) ──

        // 지는 팀이 서두를 때: 마지막 3분 4점 이상 지거나, 마지막 1분 지고 있다
        public static bool ClutchChase(SpatialWorld w)
        {
            if (!w.PositionRoles || w.G.Period < SimTuning.RegulationPeriods) return false;
            int left = w.G.RemainingDs, margin = w.G.Margin(w.Off);
            return (left <= SpatialTuning.ClutchWindowDs && margin <= -SpatialTuning.ClutchChaseMargin)
                || (left <= SpatialTuning.ClutchLastMinuteDs && margin < 0);
        }

        // 이기는 팀이 시간을 쓸 때: 마지막 3분 이기고 있다
        public static bool ClutchMilk(SpatialWorld w) =>
            w.PositionRoles && w.G.Period >= SimTuning.RegulationPeriods && w.G.RemainingDs <= SpatialTuning.ClutchWindowDs && w.G.Margin(w.Off) > 0;

        // 마지막 30초 정확히 3점 지고 있다: 3점을 더 고른다
        public static bool ClutchNeedThree(SpatialWorld w) =>
            w.PositionRoles && w.G.Period >= SimTuning.RegulationPeriods && w.G.RemainingDs <= SpatialTuning.ClutchThreeLastDs && w.G.Margin(w.Off) == -SpatialTuning.ClutchThreeDown;

        // 슛·돌파 기준 가감. 지는 팀은 슛 기준을 내리고, 이기는 팀은 공격 시간 6초 전까지 슛·돌파 기준을 올린다 (exempt = 속공·빈 골밑)
        private static void ClutchBars(SpatialWorld w, bool exempt, out int shotAdj, out int driveAdj)
        {
            shotAdj = driveAdj = 0;
            if (!w.PositionRoles) return;
            if (ClutchChase(w))
            {
                int down = -w.G.Margin(w.Off);
                shotAdj = -System.Math.Min(SpatialTuning.ClutchBarMax, SpatialTuning.ClutchBarBase + SpatialTuning.ClutchBarPerPoint * down);
                return;
            }
            if (exempt || !ClutchMilk(w) || w.ShotClock <= SpatialTuning.ClutchMilkUntilDs) return;
            shotAdj = SpatialTuning.ClutchMilkShotBar;
            driveAdj = SpatialTuning.ClutchMilkDriveBar;
        }

        // ── 규칙 판 32: 포지션 역할 ──

        private static int RoleIndex(PlayerState p) => (int)p.Player.Primary;

        // 공격 중심 가중 (%): 포지션대로, 핸들링이 좋으면 100% 밑으로 내리지 않는다
        private static int RolePrimaryPct(PlayerState p)
        {
            int pct = SpatialTuning.RolePrimaryPct[RoleIndex(p)];
            return ShotModel.Handling(p) >= SpatialTuning.RoleHandlerRating && pct < 100 ? 100 : pct;
        }

        internal static bool IsGuard(PlayerState p) => p.Player.Primary == Position.PG || p.Player.Primary == Position.SG;

        internal static bool IsBig(PlayerState p) => p.Player.Primary == Position.PF || p.Player.Primary == Position.C;

        // 스크린을 걸 빅맨 둘: 포지션이 큰 순서 (C → PF → SF …), 같으면 뒤 슬롯 먼저 (예전 슬롯 4·3 순서와 같다)
        public static void Bigs(SpatialWorld w, out int first, out int second)
        {
            first = second = -1;
            PlayerState[] court = w.Off.Court;
            for (int i = court.Length - 1; i >= 0; i--)
            {
                if (first < 0 || court[i].Player.Primary > court[first].Player.Primary)
                {
                    second = first;
                    first = i;
                }
                else if (second < 0 || court[i].Player.Primary > court[second].Player.Primary) second = i;
            }
        }

        // 기준보다 좋은 선택지일수록 자주 고른다. 좋은 선택지가 없으면 기다린다
        private static HandlerDecision Pick(SpatialWorld w, int bar, int patience, int shoot, int pass, int drive, int passTo, int toX, int toY, bool lead, int shotAdj = 0, int driveAdj = 0)
        {
            // 공을 오래 쥘수록 패스·돌파를 서두르고, 그냥 들고 있을 마음이 줄어든다
            int late = w.TouchTicks > SpatialTuning.TouchGraceTicks ? w.TouchTicks - SpatialTuning.TouchGraceTicks : 0;
            // 페인트에서 3초가 다가오면 슛이든 패스든 빨리 끝낸다
            bool paintLate = w.PaintTicks[w.Handler] >= (w.Inertia ? SpatialTuning.PaintLeaveTicksV16 : SpatialTuning.PaintLeaveTicks);
            if (paintLate) late += SpatialTuning.PaintLateTicks;
            int urgency = late * SpatialTuning.TouchUrgencyPerTick;
            long[] weights = w.G.Weights;
            weights[0] = Margin(shoot, bar + patience - (paintLate ? SpatialTuning.PaintShotUrgency : 0) + shotAdj);
            weights[1] = passTo >= 0 ? Margin(pass, bar - urgency) : 0;
            weights[2] = Margin(drive, bar + patience / 2 - urgency + driveAdj);
            weights[3] = (long)SpatialTuning.DecisionSpread * SpatialTuning.DecisionSpread * 100 / (100 + late * SpatialTuning.HoldDecayPct);
            if (w.PositionRoles) weights[3] = weights[3] * SpatialTuning.RoleHoldPct[RoleIndex(w.HandlerState)] / 100;   // 판 32: 빅맨은 공을 오래 끌지 않는다
            switch (w.G.Rng.PickWeighted(weights, 4))
            {
                case 0: return new HandlerDecision(HandlerAction.Shoot);
                case 1: return new HandlerDecision(HandlerAction.Pass, passTo, toX, toY, lead);
                case 2: return new HandlerDecision(HandlerAction.Drive);
                default: return new HandlerDecision(HandlerAction.Hold);
            }
        }

        private static long Margin(int score, int bar)
        {
            int m = score - bar + SpatialTuning.DecisionSpread;
            return m <= 0 ? 0 : (long)m * m;
        }

        private static PlayerState? RecentPasser(SpatialWorld w) =>
            w.LastPasser != null && w.G.NowDs - w.LastPassDs <= SpatialTuning.AssistWindowDs ? w.LastPasser : null;

        // 공을 많이 쥐는 선수는 슛도 패스 받기도 더 적극적이다 (에이스 카드 포함)
        private static int UsageBonus(SpatialWorld w, int slot)
        {
            PlayerState p = w.Off.Court[slot];
            int bonus = (int)((ShotModel.UsageWeight(p) - SpatialTuning.UsageReference) / w.Bal.UsageDivisor);
            if (slot == w.Primary) bonus += SpatialTuning.PrimaryBonus;
            int aceBp = w.Off.Mods.AceUsageBp + w.OffStyle.AceUsageBp;
            if (aceBp != 0 && IsAce(w, p)) bonus += aceBp / w.Bal.AceCardDivisor;
            if (w.Bal.ShotSharePenalty > 0)
            {
                // 이번 경기 슛 분배 (규칙 판 12): 코트 위 동료 평균보다 많이 쏜 만큼 덜 고른다 (기대 득점이 높은 스타가 매번 이기지 않게)
                int total = 0;
                foreach (PlayerState o in w.Off.Court) total += o.Line.Fga;
                int over = p.Line.Fga - total / w.Off.Court.Length - w.Bal.ShotShareAllowance;
                if (over > 0) bonus -= over * w.Bal.ShotSharePenalty;
            }
            return bonus;
        }

        private static bool IsAce(SpatialWorld w, PlayerState p)
        {
            foreach (PlayerState o in w.Off.Court)
            {
                if (o.RosterRank < p.RosterRank) return false;
            }
            return true;
        }

        private static void BestPass(SpatialWorld w, int bar, out int score, out int passTo, out int toX, out int toY, out bool lead)
        {
            score = 0;
            passTo = -1;
            toX = toY = 0;
            lead = false;
            int side = w.OffSide;
            int bx = w.BallX, by = w.BallY;
            bool inBackcourt = by > Court.HalfY;
            PlayerState me = w.HandlerState;
            int cost = SpatialTuning.PassCost - w.Off.Mods.AssistedBp / 40;

            for (int i = 0; i < 5; i++)
            {
                if (i == w.Handler || w.Off.Court[i].IsOut) continue;
                int x = w.X[side][i], y = w.Y[side][i];
                // 찔러 넣는 패스는 패스 감각(패스 + 농구 IQ)이 있어야 한다. 없으면 뛰는 동료라도 지금 자리로 준다
                bool cutting = w.Cut[i] > 0 && me[RatingId.Pass] + me[RatingId.IQ] >= SpatialTuning.LeadPassMinSense;
                if (cutting && w.SkillMoves)
                {
                    // 판 36: 실제로 달리는 동료에게만, 달리는 방향 앞 8ft 빈 공간으로 (서 있거나 느린 동료는 지금 자리로 준다)
                    cutting = LeadSpot(w, i, ref x, ref y);
                }
                else if (cutting)
                {
                    // 찔러 넣는 패스: 지금 자리가 아니라 뛰어갈 앞쪽 공간으로 준다
                    int d = Court.ToRim(x, y);
                    if (d > SpatialTuning.LeadPassDist)
                    {
                        x -= x * SpatialTuning.LeadPassDist / d;
                        y -= y * SpatialTuning.LeadPassDist / d;
                    }
                }
                if (!inBackcourt && y > Court.HalfY) continue; // 하프라인 뒤로는 못 돌린다

                int length = Court.Dist(bx, by, x, y);   // 패스 길이 (아웃렛·길목·긴 패스 감점이 같이 쓴다)
                int s;
                if (y > Court.HalfY)
                {
                    // 공이 백코트에 있으면 슛이 아니라 공을 앞으로 보내는 패스다: 빅맨은 가드에게 아웃렛
                    bool outlet = ShotModel.Handling(w.Off.Court[i]) > ShotModel.Handling(me) && length >= 60;
                    s = outlet ? bar + SpatialTuning.OutletBonus : 0;
                    if (w.PositionRoles && BigOutlet(me, w.Off.Court[i], length)) s = bar + SpatialTuning.OutletBonus + SpatialTuning.RoleBigOutletBonus;
                    // 속공: 앞서 달리는 동료에게는 핸들링과 상관없이 던져 준다
                    if (s == 0 && TransitionAi.Running(w) && TransitionAi.IsAhead(w, i)) s = bar;
                }
                else
                {
                    // 동료를 고를 때는 능력치 차이를 절반만 본다 (안 그러면 스타 한 명에게만 공이 간다)
                    int ev = SpatialShotEval.ExpectedPoints(w, w.Off.Court[i], x, y, me, out _, out _);
                    s = SpatialTuning.ShotBar + (ev - SpatialTuning.ShotBar) / 2 + UsageBonus(w, i) - cost;
                }
                if (i == w.LastPasserSlot) s -= SpatialTuning.PassBackPenalty;
                s += TransitionAi.PassBonus(w, i, x, y);
                s += SetPlayAi.EntryBonus(w, i, x, y);
                s -= LaneRisk(w, bx, by, x, y, length);
                if (w.PassTravel && !inBackcourt && !TransitionAi.Running(w)) s -= SpatialPassRisk.ChoiceCost(length);   // 하프코트의 긴 패스는 꺼린다
                if (s > score)
                {
                    score = s;
                    passTo = i;
                    toX = x;
                    toY = y;
                    lead = cutting;
                }
            }
        }

        // 판 36 리드 패스 자리: 직전 틱에 5ft 넘게 달린 동료의 달리는 방향 앞 8ft. 코트 밖·골대 밑이면 골대 쪽 8ft
        private static bool LeadSpot(SpatialWorld w, int slot, ref int x, ref int y)
        {
            int side = w.OffSide;
            int mx = w.LastDx(side, slot), my = w.LastDy(side, slot);
            int run = Court.Isqrt(mx * mx + my * my);
            if (run < SkillMoveTuning.LeadMinRun) return false;
            int ax = x + mx * SkillMoveTuning.LeadDist / run, ay = y + my * SkillMoveTuning.LeadDist / run;
            if (!StepBackAi.InCourt(ax, ay) || Court.ToRim(ax, ay) < SpatialTuning.LeadPassDist / 3)
            {
                int d = Court.ToRim(x, y);
                if (d <= SkillMoveTuning.LeadDist) return false;
                ax = x - x * SkillMoveTuning.LeadDist / d;
                ay = y - y * SkillMoveTuning.LeadDist / d;
            }
            x = ax;
            y = ay;
            return true;
        }

        // 판 32: 백코트의 PF·C는 가드에게 먼저 아웃렛한다 (PF는 자기보다 핸들링이 좋은 가드, C는 어느 가드든). 3ft만 떨어져 있어도 준다
        private static bool BigOutlet(PlayerState me, PlayerState mate, int length)
        {
            if (!IsBig(me) || !IsGuard(mate) || length < SpatialTuning.RoleBigOutletMinDist) return false;
            return me.Player.Primary == Position.C || ShotModel.Handling(mate) > ShotModel.Handling(me);
        }

        // 패스 길목에 수비가 있을수록 꺼린다
        // length = 패스 길이 (Court.Dist(a, b)). 반지름 밖 수비는 제곱으로만 걸러 제곱근을 구하지 않는다 (Isqrt(v) < r ⇔ v < r²)
        private static int LaneRisk(SpatialWorld w, int ax, int ay, int bx, int by, int length)
        {
            int side = w.DefSide, risk = 0;
            int radius = SpatialTuning.LaneRadius + (w.PassTravel ? SpatialPassRisk.ExtraRadius(length) : 0);
            int radiusSq = radius * radius;
            for (int i = 0; i < 5; i++)
            {
                int sq = Court.ToSegmentSq(ax, ay, bx, by, w.X[side][i], w.Y[side][i]);
                if (sq < radiusSq) risk += (radius - Court.Isqrt(sq)) * 4;
            }
            return risk;
        }

        private static int DriveScore(SpatialWorld w, PlayerState me, int x, int y, bool laneOpen)
        {
            // 판 28: 길이 비었으면 골밑 바로 밖(6ft)에서도 치고 들어간다 (6~8ft에서 돌파도 슛도 못 하던 사각지대)
            if (Court.ToRim(x, y) < (laneOpen ? w.RimRangeNow : SpatialTuning.DriveMinRimDist)) return 0;
            int defSlot = w.Handler;
            int gap = Court.Dist(w.X[w.DefSide][defSlot], w.Y[w.DefSide][defSlot], x, y);
            int edge = DriveEdge(w, me);
            // 골대 앞 자리의 기대 득점으로 마무리가 얼마나 좋을지 어림한다
            int rimEv = SpatialShotEval.ExpectedPoints(w, me, 0, 30, null, out _, out _);
            // 판 32: 15ft 밖에서 치고 들어가는 건 가드의 일이다 (포스트·롤 돌파는 그대로)
            int role = w.PositionRoles && Court.ToRim(x, y) > SpatialTuning.RoleDriveBiasMinDist ? SpatialTuning.RoleDriveBias[RoleIndex(me)] : 0;
            return rimEv + edge * SpatialTuning.DriveEdgeWeight + (gap > 40 ? 60 : 0) + UsageBonus(w, w.Handler) + role
                - (w.ReactiveDefense ? SpatialTuning.DriveCostV16 : SpatialTuning.DriveCost) - LaneCrowd(w, x, y) * SpatialTuning.DriveCrowdPenalty;
        }

        // 규칙 판 28: 나와 골대 사이 길목에 수비가 없는가. 내 앞쪽(골대 쪽)에 있으면서 길목 폭 안에 든 수비만 막는다
        // (이미 제친 뒤쪽 수비, 길목 밖 수비, 비틀거리는 수비는 세지 않는다). 드리블·스피드가 좋을수록 길목을 좁게 본다
        public static bool LaneClear(SpatialWorld w, PlayerState me, int x, int y)
        {
            int width = OpenLaneWidth(me);
            long widthSq = (long)width * width;
            int side = w.DefSide;
            for (int i = 0; i < 5; i++)
            {
                if (w.Stun[side][i] > 0) continue;
                int dx = w.X[side][i], dy = w.Y[side][i];
                long ahead = (long)(dx - x) * -x + (long)(dy - y) * -y;   // 골대(0,0) 쪽 방향 성분
                if (ahead <= 0) continue;
                if (Court.ToSegmentSq(x, y, 0, 0, dx, dy) < widthSq) return false;
            }
            return true;
        }

        // 길목 폭 (0.1ft): 드리블·스피드 평균 50이면 4ft, 10점마다 0.4ft씩 좁거나 넓게 (2~6ft)
        public static int OpenLaneWidth(PlayerState me)
        {
            int handle = (me[RatingId.Dribble] + me[RatingId.Speed]) / 2;
            int width = SpatialTuning.OpenLaneWidthBase - (handle - SpatialTuning.OpenLaneRatingBase) * SpatialTuning.OpenLaneWidthPer10 / 10;
            return width < SpatialTuning.OpenLaneWidthMin ? SpatialTuning.OpenLaneWidthMin : width > SpatialTuning.OpenLaneWidthMax ? SpatialTuning.OpenLaneWidthMax : width;
        }

        // 골대까지 가는 길목에 서 있는 수비 수 (내 수비수 포함)
        private static int LaneCrowd(SpatialWorld w, int x, int y)
        {
            int side = w.DefSide, count = 0;
            const int widthSq = SpatialTuning.DriveLaneWidth * SpatialTuning.DriveLaneWidth;
            for (int i = 0; i < 5; i++)
            {
                if (Court.ToSegmentSq(x, y, 0, 0, w.X[side][i], w.Y[side][i]) < widthSq) count++;
            }
            return count;
        }

        // 돌파 우위: 드리블·스피드(골밑 가까이면 인사이드·힘) 대 대인 수비
        public static int DriveEdge(SpatialWorld w, PlayerState me)
        {
            PlayerState d = w.Def.Court[w.Handler];
            int offense = (me[RatingId.Dribble] + me[RatingId.Speed]) / 2;
            int inside = (me[RatingId.Inside] + me[RatingId.Strength]) / 2;
            if (Court.ToRim(w.BallX, w.BallY) < 150 && inside > offense) offense = inside;
            if (me.Has(SkillId.FirstStep)) offense += 6;
            return offense - (d[RatingId.PerimeterD] + d[RatingId.Speed]) / 2;
        }

        // 이번 틱의 공격 선수 목표
        public static void PlanMoves(SpatialWorld w)
        {
            int side = w.OffSide;
            bool ballBack = w.BallY > Court.HalfY;
            for (int i = 0; i < 5; i++)
            {
                PlayerState p = w.Off.Court[i];
                if (i == w.Handler)
                {
                    PlanHandler(w, p, i);
                    continue;
                }
                if (i == w.HandoffTo)
                {
                    HandoffAi.PlanTaker(w, p, i);   // 판 36: 공 쥔 빅맨을 스쳐 지나가며 받으러 간다
                    continue;
                }
                if (TransitionAi.PlanRunner(w, p, i)) continue;
                if (!ballBack) OffBallAi.LeavePaintIfLate(w, i);
                if (w.Screener == i && !w.Screened && !ballBack)
                {
                    PlanScreen(w, p, i);
                    continue;
                }
                // 세트 플레이 대본의 자리 (3초가 임박해 나가는 중이면 그쪽이 먼저)
                if (!ballBack && w.Cut[i] == 0 && w.Move[i] != OffBallMove.LeavePaint && SetPlayAi.Spot(w, i, out int px, out int py))
                {
                    w.SetTarget(side, i, px, py, SpatialWorld.SpeedUnits(p, SpatialTuning.RelocatePct));
                    continue;
                }
                if (!ballBack && w.Cut[i] == 0) OffBallAi.Update(w, i);
                if (w.Cut[i] > 0)
                {
                    w.Cut[i]--;
                    int cx = w.X[side][i] < 0 ? -25 : 25;
                    w.SetTarget(side, i, cx, 15, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                    continue;
                }
                if (!ballBack)
                {
                    OffBallAi.Aim(w, i);
                    continue;
                }
                SpotOf(w, i, out int sx, out int sy);
                int pct = ballBack ? (w.Push ? SpatialTuning.SprintPct : SpatialTuning.WalkUpPct + 15) : SpatialTuning.JogPct;
                w.SetTarget(side, i, sx, sy, SpatialWorld.SpeedUnits(p, pct, w.Push && p.Has(SkillId.BreakRunner) ? SkillEffects.BreakRunnerSpeed : 0));
            }
        }

        private static void PlanHandler(SpatialWorld w, PlayerState p, int slot)
        {
            int side = w.OffSide;
            int x = w.X[side][slot], y = w.Y[side][slot];
            w.DrivingNow = w.DriveTicks > 0;
            if (w.LeadRunTicks > 0)
            {
                // 리드 패스를 받으러 찔러 넣은 공간으로 전력으로 뛰어 들어간다
                w.LeadRunTicks--;
                w.SetTarget(side, slot, w.LeadX, w.LeadY, SpatialWorld.SpeedUnits(p, SpatialTuning.SprintPct));
                return;
            }
            if (w.HandoffTo >= 0 && HandoffAi.PlanHolder(w, slot)) return;   // 판 36: 제자리에서 공을 지키며 기다린다
            if (w.DriveTicks > 0)
            {
                DriveAi.Plan(w, p, slot);
                return;
            }
            if (w.StepBackTicks > 0)
            {
                StepBackAi.Plan(w, p, slot);
                return;
            }
            SpotOf(w, slot, out int sx, out int sy);
            int pct;
            if (y > Court.HalfY)
            {
                // 공을 몰고 넘어온다. 페이스 카드가 속도를 바꾼다
                pct = w.Push ? SpatialTuning.DribblePct : SpatialTuning.WalkUpPct;
                pct = pct * (Bp.Scale - w.Off.Mods.PaceBp) / Bp.Scale;
                if (w.Push)
                {
                    sx = x / 2;
                    sy = 40;
                }
            }
            else if (TransitionAi.Running(w))
            {
                // 속공: 그대로 골대까지 달린다
                pct = SpatialTuning.DribblePct;
                sx = x / 2;
                sy = 20;
            }
            else
            {
                PlanProbe(w, p, slot, x, y);
                return;
            }
            w.SetTarget(side, slot, sx, sy, SpatialWorld.SpeedUnits(p, pct, w.Push && p.Has(SkillId.BreakRunner) ? SkillEffects.BreakRunnerSpeed : 0));
        }

        // 공을 들고 서 있지 않는다: 수비와 먼 쪽, 동료와 겹치지 않는 쪽으로 드리블하며 틈을 본다
        private static void PlanProbe(SpatialWorld w, PlayerState p, int slot, int x, int y)
        {
            int units = SpatialWorld.SpeedUnits(p, SpatialTuning.ProbePct);
            TryBackOff(w, p, x, y);
            if (w.ProbeTicks <= 0) PickProbe(w, p, slot, x, y, units);
            w.ProbeTicks--;
            w.SetTarget(w.OffSide, slot, w.ProbeX, w.ProbeY, units);
        }

        // 하프라인 앞에서 수비가 바짝 붙으면 뒷걸음질 친다. 라인을 못 보면 넘어가서 백코트 바이올레이션이 된다
        private static void TryBackOff(SpatialWorld w, PlayerState p, int x, int y)
        {
            if (y < Court.HalfY - SpatialTuning.BackOffZone) return;
            w.Nearest(w.DefSide, x, y, out int pressure);
            if (pressure > SpatialTuning.BackOffPressure) return;
            long chance = (long)SpatialTuning.BackOffBp * (SpatialTuning.HandlingReference * 2 - ShotModel.Handling(p)) / SpatialTuning.HandlingReference;
            if (!w.G.Rng.Chance((int)chance)) return;

            int toY = y + SpatialTuning.BackOffStep;
            if (toY > Court.HalfY && w.G.Rng.Chance(SpatialTuning.LineAwareBp)) toY = Court.HalfY - SpatialTuning.LineStopGap;
            w.ProbeX = x;
            w.ProbeY = toY;
            w.ProbeTicks = 1;
            w.Diag.CountBackOff();
        }

        private static void PickProbe(SpatialWorld w, PlayerState p, int slot, int x, int y, int units)
        {
            if (y > SpatialTuning.ProbeMaxY)
            {
                // 하프라인 쪽에서 맴돌지 않고 슛 거리까지 올라온다
                SetProbe(w, x * SpatialTuning.ProbeAdvanceY / y, SpatialTuning.ProbeAdvanceY, x, y, units);
                return;
            }

            bool keepThree = Court.KindAt(x, y) == ShotKind.Three;
            int best = int.MinValue, bestX = x, bestY = y;
            for (int i = 0; i < SpatialTuning.ProbeCandidates; i++)
            {
                ProbeCandidate(i, x, y, out int cx, out int cy);
                if (cy < SpatialTuning.ProbeMinY || cy > SpatialTuning.ProbeMaxY || cx < -Court.SideX + 10 || cx > Court.SideX - 10) continue;
                if (keepThree && Court.KindAt(cx, cy) != ShotKind.Three) continue;
                w.Nearest(w.DefSide, cx, cy, out int defender);
                int spacing = TeammateDistance(w, slot, cx, cy);
                int score = System.Math.Min(defender, SpatialTuning.ProbeDefenderCap) * 2 + System.Math.Min(spacing, SpatialTuning.SpotSpacingCap)
                    + w.G.Rng.NextInt(SpatialTuning.SpotNoise);
                if (score <= best) continue;
                best = score;
                bestX = cx;
                bestY = cy;
            }

            SetProbe(w, bestX, bestY, x, y, units);
            TryJab(w, p, slot);
        }

        private static void SetProbe(SpatialWorld w, int toX, int toY, int x, int y, int units)
        {
            w.ProbeX = toX;
            w.ProbeY = toY;
            w.ProbeTicks = System.Math.Max(1, Court.Dist(x, y, toX, toY) / System.Math.Max(1, units));
            w.Diag.CountProbe();
        }

        private static void ProbeCandidate(int index, int x, int y, out int cx, out int cy)
        {
            if (index < ProbeTurns.GetLength(0))
            {
                int c = ProbeTurns[index, 0], s = ProbeTurns[index, 1];
                cx = (x * c - y * s) / 100;
                cy = (x * s + y * c) / 100;
                return;
            }
            switch (index - ProbeTurns.GetLength(0))
            {
                case 0: cx = x; cy = y + SpatialTuning.ProbeSideStep; break;
                case 1: cx = x; cy = y - SpatialTuning.ProbeSideStep; break;
                case 2: cx = x * 112 / 100; cy = y * 112 / 100; break;
                default: cx = x * 88 / 100; cy = y * 88 / 100; break;
            }
        }

        // 수비가 붙어 있으면 잽 스텝으로 흔든다: 돌파 우위만큼 수비가 한 박자 늦는다
        private static void TryJab(SpatialWorld w, PlayerState p, int slot)
        {
            int ds = w.DefSide;
            if (Court.Dist(w.X[w.OffSide][slot], w.Y[w.OffSide][slot], w.X[ds][slot], w.Y[ds][slot]) > SpatialTuning.JabRange) return;
            w.Diag.CountJab();
            if (!w.G.Rng.Chance(SpatialTuning.JabStunBp + DriveEdge(w, p) * SpatialTuning.JabPerPointBp)) return;
            w.Stun[ds][slot] = 1;
            w.SelfCreated = true;   // 판 32: 잽으로 수비를 흔들었다 (스스로 만든 슛)
        }

        // 가장 가까운 동료까지 거리: 내림 제곱근은 순서를 지키므로 제곱이 가장 작은 쪽의 제곱근과 같다 (제곱근은 한 번만)
        private static int TeammateDistance(SpatialWorld w, int slot, int x, int y)
        {
            int side = w.OffSide, best = int.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                if (i == slot) continue;
                int sq = Court.DistSq(w.X[side][i], w.Y[side][i], x, y);
                if (sq < best) best = sq;
            }
            return best == int.MaxValue ? best : Court.Isqrt(best);
        }

        // 스크린에 바꿔 막나: 공을 막던 수비가 스위치 수비 스킬이 있거나, 팀이 스위치 디펜스 작전이거나, 두 수비의 포지션이 한 칸 안이면 (비슷한 체격).
        // 규칙 판 19부터 스위치 디펜스 작전도 카드 없을 때처럼 포지션 한 칸 안만 바꿔 막는다 (미스매치를 만들지 않고, 작전 효과는 카드 배율로만)
        private static bool SwitchesOnScreen(SpatialWorld w, int screenerSlot)
        {
            PlayerState onBall = w.Def.Court[w.Handler], other = w.Def.Court[screenerSlot];
            if (onBall.Has(SkillId.SwitchDefense)) return true;
            int gap = Positions.Distance(onBall.Player.Primary, other.Player.Primary);
            foreach (TacticCardId c in w.Def.ActiveCards(w.G.Period))
            {
                if (c == TacticCardId.SwitchDefense && gap <= w.Bal.SwitchCardPositionGap) return true;
            }
            return gap <= SpatialTuning.SwitchPositionGap;
        }

        private static void PlanScreen(SpatialWorld w, PlayerState p, int slot)
        {
            int side = w.OffSide, ds = w.DefSide;
            int dx = w.X[ds][w.Handler], dy = w.Y[ds][w.Handler];
            if (Court.Dist(w.X[side][slot], w.Y[side][slot], dx, dy) <= SpatialTuning.ScreenRange) SetScreen(w, p, slot);
            w.SetTarget(side, slot, dx, dy, SpatialWorld.SpeedUnits(p, SpatialTuning.JogPct + 15));
        }

        // 공 가진 동료의 수비를 몸으로 막는다: 바꿔 막거나(스위치) 수비를 잠깐 묶고, 스크리너는 골대로 구르거나 밖으로 빠진다.
        // 판 36 핸드오프는 건네는 순간 바로 건다 (HandoffAi)
        public static void SetScreen(SpatialWorld w, PlayerState p, int slot)
        {
            int side = w.OffSide, ds = w.DefSide;
            int dx = w.X[ds][w.Handler], dy = w.Y[ds][w.Handler];
            w.Screened = true;
            // 연출 기록: 공 가진 동료와 그 수비 사이 길목에 섰을 때만 재생이 "스크린!" 글자를 띄운다 (뒤에서 닿은 건 벽이 아니다)
            if (ScreenWall.Blocks(w.X[side][slot], w.Y[side][slot], dx, dy, w.X[side][w.Handler], w.Y[side][w.Handler])) w.ScreenerId = p.Player.Id;
            w.Diag.CountScreen();
            bool switching = w.Def.Court[w.Handler].Has(SkillId.SwitchDefense);
            if (w.Matchups && SwitchesOnScreen(w, slot))
            {
                // 규칙 판 16: 바꿔 막는다. 스크리너를 맡던 수비가 공을 맡고, 공을 맡던 수비가 스크리너를 따라간다 (덩치 차이는 미스매치가 된다)
                w.SwapDefenders(w.Handler, slot);
                w.Diag.CountSwitch();
                if (w.SkillMoves) w.SwitchId = w.Def.Court[w.Handler].Player.Id;   // 판 36 연출: 공 가진 선수를 새로 맡은 수비에 "스위치" 글자
            }
            else if (!switching) w.Stun[ds][w.Handler] = p[RatingId.Strength] >= SpatialTuning.ScreenStrengthStun ? 2 : 1;
            OffBallAi.PopOrRoll(w, slot); // 스크린 뒤 골대로 구르거나 밖으로 빠진다
        }
    }
}
