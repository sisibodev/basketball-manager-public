using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    // 공격 한 번을 0.5초 틱으로 진행한다: 판단 → 모두 이동 → 시계 → 접촉(파울·스트립) 판정
    internal static class SpatialPossession
    {
        public static void Run(SpatialWorld w, int side)
        {
            GameState g = w.G;
            w.FlipTo(side);
            TeamState off = w.Off, def = w.Def;
            off.Box.Possessions++;
            Begin(w, off, def);

            bool restart = false;   // 규칙 판 19: 자유투 뒤 인바운드로 다시 시작한다
            if (g.Rng.Chance(SimTuning.TechnicalBp)) restart |= Technical(w, off, def);
            if (g.Rng.Chance(SimTuning.FlagrantBp)) restart |= Flagrant(w, off, def);

            bool inbound = w.NextStart == PossessionStart.Inbound || restart;
            w.NextStart = PossessionStart.Inbound;
            if (inbound && !RunInbound(w))
            {
                EndAtBuzzer(w);
                return;
            }

            while (g.RemainingDs > 0)
            {
                int left = g.RemainingDs;
                int clock = left < w.ShotClock ? left : w.ShotClock;
                bool late = g.Period >= SimTuning.RegulationPeriods;
                bool mustHold = late && left <= w.ShotClock && g.Margin(off) > 0;
                bool lastShot = false;
                if (w.LastShotsAndDeepThrees && left <= w.ShotClock)
                {
                    // 규칙 판 13: 쿼터가 공격 시간보다 먼저 끝난다. 정해 둔 남은 시간까지 공을 돌리고 그때 쏜다 (기존 시뮬 LastShotClock과 같은 규칙)
                    if (w.LastShotKeep == SpatialWorld.LastShotUnset) w.LastShotKeep = LastShotKeep(w, late, g.Margin(off));
                    if (w.LastShotKeep >= 0)
                    {
                        // 규칙 판 15: 방금 잡은 공(리바운드·스틸·패스 그 순간)은 한 틱 잡고 쏜다. 그사이 시간이 다 가면 못 쏜다
                        bool caught = !w.CatchFirst || w.TouchTicks > 0;
                        if (left > System.Math.Max(w.LastShotKeep, SpatialTuning.TickDs) || !caught) mustHold = true;
                        else lastShot = true;
                    }
                }

                TransitionAi.Reconsider(w);
                HandlerDecision decision = lastShot ? new HandlerDecision(HandlerAction.Shoot) : OffenseAi.Decide(w, clock, mustHold);
                if (decision.Action == HandlerAction.Shoot)
                {
                    bool buzzer = left <= SpatialTuning.TickDs;
                    if (TakeShot(w, buzzer)) return;
                    continue;
                }
                if (decision.Action == HandlerAction.Pass && ThrowPass(w, decision)) return;
                if (decision.Action == HandlerAction.Drive) DriveAi.Begin(w);
                if (decision.Action != HandlerAction.StepBack)
                {
                    w.StepBackShot = false;   // 스텝백 뒤 슛 가산은 그다음 판단 한 번뿐
                    w.SideStepShot = false;
                }

                w.TouchTicks++;
                if (w.PlayTicks > 0 && w.BallY <= Court.HalfY) w.PlayTicks--;   // 대본은 프런트코트에서 5초
                OffenseAi.PlanMoves(w);
                DefenseAi.PlanMoves(w);
                w.ApplyMoves();
                int step = g.Advance(SpatialTuning.TickDs);
                w.ShotClock -= step;
                w.AgeDs += step;
                w.CountPaintTime();
                w.RecordFrame();

                bool wasCrossed = w.Crossed;
                if (w.BackcourtViolation())
                {
                    w.Diag.CountBackcourt();
                    DeadTurnover(w, w.HandlerState, PlayStyle.Backcourt);
                    return;
                }
                if (w.Matchups && w.Push && !wasCrossed && w.Crossed) PickUpNearest(w);
                int violator = w.ThreeSecondViolator();
                if (violator >= 0)
                {
                    w.Diag.CountThreeSeconds();
                    bool jammed = w.JammedByDefender(violator);
                    if (jammed) w.Diag.CountThreeSecondsJammed();
                    DeadTurnover(w, off.Court[violator], jammed ? PlayStyle.ThreeSecondsJammed : PlayStyle.ThreeSeconds);
                    return;
                }
                int idle = w.DefensiveThreeSecondViolator();
                if (idle >= 0 && DefensiveThreeSeconds(w, def.Court[idle])) return;
                if (Contact(w)) return;
            }
            EndAtBuzzer(w);
        }

        private static void Begin(SpatialWorld w, TeamState off, TeamState def)
        {
            bool live = w.NextStart == PossessionStart.Live;
            w.Handler = live ? w.NextHandler : FirstHandler(off);
            w.InboundTo = -1;
            w.LastShotKeep = SpatialWorld.LastShotUnset;
            w.BackdoorCatchId = 0;
            if (!live) SetUpInbound(w, off, w.Handler);
            w.FromBackcourt = w.BallY > Court.HalfY;   // 판 33 헤이브: 플레이가 백코트에서 시작했나
            w.ResetDefPaintTime();
            w.ShotClock = SpatialTuning.ShotClockDs;
            w.AgeDs = 0;
            w.ClearHandlerMoves();
            // 공을 잡은 자리에서 코트를 읽고 뛸지 정한다 (스틸이면 Solo가 그 선수다)
            w.BreakOff = false;
            w.Push = live && TransitionAi.DecidePush(w, afterSteal: w.Solo != null);
            w.Crossed = false;
            w.LastPasser = null;
            w.LastPasserSlot = -1;
            w.HasPassed = false;
            w.PutbackChance = false;
            w.HelpSlot = -1;
            TrapAi.Reset(w);
            if (!live) w.Solo = null;
            w.ClearCuts();
            w.ZoneDefense = HasCard(def, w.G.Period, TacticCardId.ZoneDefense);
            w.Press = HasCard(def, w.G.Period, TacticCardId.FullCourtPress);
            OffenseAi.Prepare(w);
        }

        private static bool HasCard(TeamState t, int period, TacticCardId card)
        {
            foreach (TacticCardId c in t.ActiveCards(period))
            {
                if (c == card) return true;
            }
            return false;
        }

        private static int FirstHandler(TeamState off)
        {
            for (int i = 0; i < off.Court.Length; i++)
            {
                if (!off.Court[i].IsOut) return i;
            }
            return 0;
        }

        // 쿼터 막판 마지막 슛 시점 (남은 0.1초). 1~3쿼터: 8%는 버저와 함께(0), 나머지는 1~2.5초 남기고. 4쿼터·연장: 한 골로 동점·역전이면 버저와 함께,
        // 더 지고 있으면 평소처럼 (-1), 이기고 있으면 시간을 끈다 (mustHold가 맡는다, -1)
        private static int LastShotKeep(SpatialWorld w, bool late, int margin)
        {
            if (late) return margin <= 0 && margin >= -SimTuning.BuzzerTieMargin ? 0 : SpatialWorld.LastShotNormal;
            return w.G.Rng.Chance(SimTuning.BuzzerShotBp) ? 0 : w.G.Rng.NextInclusive(SpatialTuning.LastShotKeepMinDs, SimTuning.LastShotMaxLeftDs);
        }

        // 인바운드 자리에 넣을 선수를 세운다. 규칙 판 11: 받을 선수(receiver, 보통 첫 볼 핸들러)가 아닌 선수 중 그 자리에 가장 가까운 선수가 라인 밖에 서고,
        // 인바운드가 끝나면 receiver에게 패스한다. 아니면 receiver가 직접 서서 몰고 들어온다
        private static void SetUpInbound(SpatialWorld w, TeamState off, int receiver)
        {
            if (!w.InboundPasses || !w.InboundSpot(out int x, out int y))
            {
                w.PlaceInbounder(receiver);
                return;
            }
            int inbounder = -1, best = int.MaxValue;
            for (int i = 0; i < off.Court.Length; i++)
            {
                if (i == receiver || off.Court[i].IsOut) continue;
                int d = Court.Dist(w.X[w.OffSide][i], w.Y[w.OffSide][i], x, y);
                if (d >= best) continue;
                best = d;
                inbounder = i;
            }
            if (inbounder < 0)
            {
                w.PlaceInbounder(receiver);
                return;
            }
            w.PlaceInbounder(inbounder);
            w.Handler = inbounder;
            w.InboundTo = receiver;
        }

        // 인바운드 동안 경기 시계는 흐르고 공격 시간은 안 흐른다. 규칙 판 11이면 끝에 받을 선수에게 패스한다. 쿼터가 끝나면 false
        private static bool RunInbound(SpatialWorld w)
        {
            for (int t = 0; t < SpatialTuning.InboundTicks && w.G.RemainingDs > 0; t++)
            {
                OffenseAi.PlanMoves(w);
                DefenseAi.PlanMoves(w);
                // 인바운드 받는 선수는 아직 공을 몰지 않는다
                w.SetTarget(w.OffSide, w.Handler, w.BallX, w.BallY, 0);
                w.ApplyMoves();
                w.G.Advance(SpatialTuning.TickDs);
                if (w.InboundTo >= 0) w.HandlerMove = SpatialTrace.MoveInbound;
                w.RecordFrame();
            }
            if (w.G.RemainingDs <= 0) return false;
            if (w.InboundTo >= 0) InboundPass(w);
            return true;
        }

        private const int InboundStepIn = 20;   // 패스를 넣은 선수가 코트 안으로 들어서는 거리 (2ft)

        // 라인 밖 선수가 받을 선수에게 넣는다 (가로채기 없음: 넣는 것만 연출한다). 받을 선수가 빠졌으면 비어 있는 동료에게
        private static void InboundPass(SpatialWorld w)
        {
            GameState g = w.G;
            TeamState off = w.Off;
            int to = w.InboundTo;
            w.InboundTo = -1;
            if (to < 0 || to == w.Handler || off.Court[to].IsOut) to = InboundReceiver(w);
            if (to < 0) return;
            int from = w.Handler;
            PlayerState passer = off.Court[from], receiver = off.Court[to];
            int fx = w.X[w.OffSide][from], fy = w.Y[w.OffSide][from], tx = w.X[w.OffSide][to], ty = w.Y[w.OffSide][to];
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Pass, off.Side, passer.Player.Id, receiver.Player.Id,
                zone: Court.ZoneAt(fx, fy), zoneTo: Court.ZoneAt(tx, ty)));
            w.LastPasser = passer;
            w.LastPasserSlot = from;
            w.LastPassDs = g.NowDs;
            w.LastCatchX = tx;
            w.LastCatchY = ty;
            w.Handler = to;
            w.ClearHandlerMoves();
            w.OnCatch(to);
            // 넣은 선수는 코트 안으로 들어선다
            w.X[w.OffSide][from] = fx > 0 ? System.Math.Min(fx, Court.SideX - InboundStepIn) : System.Math.Max(fx, -Court.SideX + InboundStepIn);
        }

        private static void EndAtBuzzer(SpatialWorld w)
        {
            w.Diag.CloseOpen();
            w.G.DeadBall = true;
            w.NextStart = PossessionStart.Inbound;
        }

        // ── 슛 ──

        // 공격이 끝나면 true, 공격 리바운드로 이어지면 false
        private static bool TakeShot(SpatialWorld w, bool buzzer)
        {
            ShotKind kind = Court.KindAt(w.BallX, w.BallY, Court.ToRim(w.BallX, w.BallY), w.RimRangeNow);
            w.Diag.CountPlayShot((int)w.Play, w.Handler == w.Star);
            w.PlayTicks = 0;   // 슛이 뜨면 대본은 끝: 공격 리바운드 뒤에는 자리 다툼이 먼저다
            ShotOutcome outcome = SpatialPlays.Shoot(w, buzzer);
            return AfterShot(w, kind, outcome);
        }

        private static bool AfterShot(SpatialWorld w, ShotKind kind, ShotOutcome outcome)
        {
            GameState g = w.G;
            w.AfterMadeBasket = outcome == ShotOutcome.Made;
            if (outcome == ShotOutcome.Made || outcome == ShotOutcome.FreeThrowsLastMade)
            {
                g.DeadBall = true;
                w.NextStart = PossessionStart.Inbound;
                w.NextInbound = InboundKind.Endline;   // 득점 뒤에는 상대가 자기 엔드라인에서 넣는다
                return true;
            }

            if (outcome == ShotOutcome.BlockedOut) return AfterBlockedOut(w);

            bool blocked = outcome == ShotOutcome.BlockedLoose;
            int slot;
            bool offensive = blocked
                ? SpatialPlays.LooseBall(w, w.BlockX, w.BlockY, out slot)
                : SpatialPlays.Rebound(w, kind, outcome == ShotOutcome.FreeThrowsLastMissed, out slot);
            if (!offensive)
            {
                g.DeadBall = false;
                w.NextStart = PossessionStart.Live;
                w.NextHandler = slot;
                w.Solo = null;
                return true;
            }
            if (g.RemainingDs == 0)
            {
                g.DeadBall = true;
                w.NextStart = PossessionStart.Inbound;
                return true;
            }

            w.Handler = slot;
            w.FromBackcourt = w.BallY > Court.HalfY;   // 공격 리바운드를 잡은 자리에서 새 플레이가 시작한다
            // 블록된 공은 림에 닿지 않아 공격 시간이 돌아가지 않고, 멀리 튄 공이라 풋백도 아니다
            w.ShotClock = blocked ? System.Math.Max(w.ShotClock, SpatialTuning.BlockMinClockDs) : SpatialTuning.OffRebClockDs;
            if (blocked) w.Crossed = false;   // 수비가 건드려 하프라인 뒤로 튄 공은 주워도 위반이 아니다
            w.ClearHandlerMoves();
            w.LastPasser = null;
            w.LastPasserSlot = -1;
            w.PutbackChance = !blocked;
            w.Solo = null;
            w.Push = false;
            w.ClearCuts();
            w.ResetDefPaintTime();   // 리바운드 다툼으로 자리가 섞였다
            return false;
        }

        // 블록된 공이 라인 밖으로: 수비가 마지막에 건드렸으니 공격 팀이 라인에서 패스해 넣는다. 공격이 끝나면 true
        private static bool AfterBlockedOut(SpatialWorld w)
        {
            GameState g = w.G;
            SpatialPlays.ChaseBlockedOut(w);
            if (g.RemainingDs == 0)
            {
                g.DeadBall = true;
                w.NextStart = PossessionStart.Inbound;
                return true;
            }
            w.ShotClock = System.Math.Max(w.ShotClock, SpatialTuning.BlockMinClockDs);
            w.Crossed = false;
            w.FromBackcourt = w.BallY > Court.HalfY;   // 라인에서 다시 넣는 새 플레이
            w.Push = false;
            w.Solo = null;
            int receiver = InboundReceiver(w);
            return ThrowPass(w, new HandlerDecision(HandlerAction.Pass, receiver, w.X[w.OffSide][receiver], w.Y[w.OffSide][receiver]));
        }

        // 인바운드 받을 선수: 자기 수비와 떨어져 있고 라인에서 가까운 동료
        private static int InboundReceiver(SpatialWorld w)
        {
            int side = w.OffSide, ds = w.DefSide, best = -1, bestScore = int.MinValue;
            for (int i = 0; i < 5; i++)
            {
                if (i == w.Handler) continue;
                int x = w.X[side][i], y = w.Y[side][i];
                int score = Court.Dist(x, y, w.X[ds][i], w.Y[ds][i]) - Court.Dist(x, y, w.BallX, w.BallY) / 4;
                if (score <= bestScore) continue;
                bestScore = score;
                best = i;
            }
            return best;
        }

        // ── 패스 ──

        // 공격이 끝나면(가로채기·실책) true
        private static bool ThrowPass(SpatialWorld w, HandlerDecision d)
        {
            GameState g = w.G;
            TeamState off = w.Off;
            PlayerState passer = w.HandlerState;
            int fromX = w.BallX, fromY = w.BallY;
            int length = Court.Dist(fromX, fromY, d.ToX, d.ToY);

            // 판 36 핸드오프는 손에서 손으로 건네 길목도 날아가는 공도 없다
            if (!d.Handoff && TryIntercept(w, passer, fromX, fromY, d.ToX, d.ToY, length)) return true;

            int mul = TurnoverMultiplier(w, passer);
            int badBp = (int)((long)SpatialTuning.BadPassBp * (SimTuning.TurnoverProneCeiling - passer[RatingId.Pass]) / 65 * mul / Bp.Scale);
            if (length > SpatialTuning.LongPassDist) badBp *= 2;
            if (TrapAi.Trapped(w)) badBp = badBp * SpatialTuning.DoubledBadPassPct / 100;
            if (!d.Handoff && g.Rng.Chance(badBp))
            {
                DeadTurnover(w, passer);
                return true;
            }

            PlayerState receiver = off.Court[d.PassTo];
            PlayStyle passStyle = d.Handoff ? PlayStyle.Handoff : d.Lead ? PlayStyle.LeadPass : PlayStyle.None;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Pass, off.Side, passer.Player.Id, receiver.Player.Id,
                zone: Court.ZoneAt(fromX, fromY), zoneTo: Court.ZoneAt(d.ToX, d.ToY), fastBreak: w.Push, style: passStyle));
            w.Diag.CountPass(d.Lead);
            if (d.Handoff) w.Diag.CountHandoff();
            // 판 36 연출: 백도어 컷 중에 받은 공 (2초 안에 쏘면 "백도어" 글자)
            bool backdoor = w.SkillMoves && w.Cut[d.PassTo] > 0 && g.NowDs <= w.BackdoorUntilDs[d.PassTo];
            w.BackdoorCatchId = backdoor ? receiver.Player.Id : 0;
            w.BackdoorCatchDs = g.NowDs;
            if (TransitionAi.Running(w) && TransitionAi.IsAhead(w, d.PassTo)) w.Diag.CountBreakPass();

            int passerSlot = w.Handler;
            w.LastPasser = passer;
            w.LastPasserSlot = passerSlot;
            w.LastPassDs = g.NowDs;
            w.LastCatchX = d.ToX;
            w.LastCatchY = d.ToY;
            w.HasPassed = true;
            w.Handler = d.PassTo;
            w.ClearHandlerMoves();
            TrapAi.End(w);   // 공이 떠나면 트랩은 풀린다
            if (d.Lead && w.PassTravel)
            {
                // 규칙 판 16: 받는 선수가 찔러 넣은 공간으로 이 틱 동안 뛰어 들어가고, 공은 그 틱 끝에 닿는다
                w.LeadRunTicks = 1;
                w.LeadX = d.ToX;
                w.LeadY = d.ToY;
            }
            else if (d.Lead)
            {
                // 찔러 넣은 공간에서 받는다
                w.X[w.OffSide][d.PassTo] = d.ToX;
                w.Y[w.OffSide][d.PassTo] = d.ToY;
            }
            w.OnCatch(d.PassTo);
            if (d.Handoff)
            {
                // 건넨 빅맨은 곧바로 받은 선수의 수비에 스크린을 건다 (픽앤롤 스크린과 같다). 수비가 멀면 쫓아가 건다
                HandoffAi.Screen(w, passerSlot);
                return false;
            }
            // 기브앤고: 패스한 선수가 뛰어든다
            if (g.Rng.Chance(SpatialTuning.GiveAndGoBp))
            {
                w.Cut[passerSlot] = SpatialTuning.CutTicks;
                w.Diag.CountCut();
            }
            return false;
        }

        // 패스 길목에 있는 수비가 가로채기를 노린다
        private static bool TryIntercept(SpatialWorld w, PlayerState passer, int ax, int ay, int bx, int by, int length)
        {
            GameState g = w.G;
            int side = w.DefSide;
            int mul = TurnoverMultiplier(w, passer);
            for (int i = 0; i < 5; i++)
            {
                PlayerState p = w.Def.Court[i];
                // 실제 가로채기는 패스 길목에 수비가 얼마나 가까이 있나로만 정한다 (규칙 판 16부터 길이 배율 없음: 긴 패스는 길목에 걸리는 수비가 많아 저절로 위험하다)
                int radius = p.Has(SkillId.PassingLane) ? SpatialTuning.LaneRadiusPassingSkill : SpatialTuning.LaneRadius;
                int d = Court.ToSegment(ax, ay, bx, by, w.X[side][i], w.Y[side][i]);
                if (d >= radius || w.Stun[side][i] > 0) continue;

                long chance = (long)(w.PassTravel ? SpatialTuning.InterceptBpV16 : SpatialTuning.InterceptBp) * ShotModel.StealWeight(p) / SpatialTuning.ReferenceSteal * (radius - d) / radius;
                if (!w.PassTravel && length > SpatialTuning.LongPassDist) chance = chance * 3 / 2;
                chance = chance * (SpatialTuning.HandlingReference * 2 - passer[RatingId.Pass]) / SpatialTuning.HandlingReference;
                chance = chance * mul / Bp.Scale;
                if (!g.Rng.Chance((int)chance)) continue;

                int cx = (ax + bx) / 2, cy = (ay + by) / 2;
                w.X[side][i] = cx;
                w.Y[side][i] = cy;
                StealFrom(w, passer, i, cx, cy);
                return true;
            }
            return false;
        }

        // 턴오버 배율: 작전 카드 + 공 다루는 스킬 + 막판 침착함 + 작은 선수의 핸들링 (기존 규칙을 확률로 옮긴 것)
        private static int TurnoverMultiplier(SpatialWorld w, PlayerState p)
        {
            long mul = Bp.Scale + w.Off.Mods.TurnoverBp;
            if (w.Press && w.Bal.PressCardTurnoverPct != 100)   // 규칙 판 19: 프레스 카드의 턴오버 가산은 일부만 (상성 보너스는 그대로)
                mul -= (long)PressCardTurnoverBp * (100 - w.Bal.PressCardTurnoverPct) / 100;
            if (p.Has(SkillId.BallHandler)) mul = mul * 75 / 100;
            if (p.Has(SkillId.Composure) && ShotModel.IsClutch(w.G, w.Off)) mul = mul * 60 / 100;
            int shortCm = System.Math.Max(0, 190 - p.Player.HeightCm);
            mul = mul * (100 - shortCm) / 100;
            return (int)System.Math.Max(0, mul);
        }

        private static readonly int PressCardTurnoverBp = TacticCatalog.Get(TacticCardId.FullCourtPress).Opponent.TurnoverBp;

        private static void StealFrom(SpatialWorld w, PlayerState loser, int stealerSlot, int x, int y)
        {
            GameState g = w.G;
            w.Diag.CloseOpen();
            if (w.TrapSlot >= 0) w.Diag.CountTrapTurnover();
            loser.Line.Tov++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Turnover, w.OffSide, loser.Player.Id));
            PlayerState stealer = w.Def.Court[stealerSlot];
            stealer.Line.Stl++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Steal, w.DefSide, stealer.Player.Id, loser.Player.Id, zone: Court.ZoneAt(x, y)));
            g.DeadBall = false;
            w.NextStart = PossessionStart.Live;
            w.NextHandler = stealerSlot;
            w.Solo = stealer;
        }

        private static void DeadTurnover(SpatialWorld w, PlayerState loser, PlayStyle style = PlayStyle.None)
        {
            GameState g = w.G;
            w.Diag.CloseOpen();
            if (w.TrapSlot >= 0) w.Diag.CountTrapTurnover();
            loser.Line.Tov++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Turnover, w.OffSide, loser.Player.Id, style: style));
            g.DeadBall = true;
            w.NextStart = PossessionStart.Inbound;
            w.InboundFromSideline(w.BallX, w.BallY);
        }

        // 수비 3초: 테크니컬 — 공격 팀의 최고 자유투 슈터가 1개를 던지고 공격이 이어진다. 쿼터가 끝났으면 true
        private static bool DefensiveThreeSeconds(SpatialWorld w, PlayerState violator)
        {
            GameState g = w.G;
            TeamState off = w.Off;
            w.Diag.CountDefensiveThreeSeconds();
            PlayerState shooter = off.Court[0];
            foreach (PlayerState p in off.Court)
            {
                if (p[RatingId.FreeThrow] > shooter[RatingId.FreeThrow]) shooter = p;
            }
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, w.DefSide, violator.Player.Id, shooter.Player.Id, style: PlayStyle.DefensiveThreeSeconds));
            int slot = System.Array.IndexOf(off.Court, shooter);
            int sx = w.X[w.OffSide][slot], sy = w.Y[w.OffSide][slot];
            int bx = w.BallX, by = w.BallY;
            SpatialPlays.FreeThrows(w, off, shooter, 1, lineUp: false);
            if (w.StoppageInbounds)
            {
                // 규칙 판 19: 공이 있던 자리에서 가까운 사이드라인에서 같은 팀이 넣는다 (공격 시간은 14초 이상)
                if (w.ShotClock < SpatialTuning.TechnicalClockDs) w.ShotClock = SpatialTuning.TechnicalClockDs;
                StoppageInbound(w, bx, by, w.Handler);
                if (RunInbound(w)) return false;
                EndAtBuzzer(w);
                return true;
            }
            // 던진 선수는 제자리로 돌아오고 공격은 그대로 이어진다 (공격 시간은 14초 이상)
            w.X[w.OffSide][slot] = sx;
            w.Y[w.OffSide][slot] = sy;
            w.ResetDefPaintTime();
            if (w.ShotClock < SpatialTuning.TechnicalClockDs) w.ShotClock = SpatialTuning.TechnicalClockDs;
            return g.RemainingDs <= 0;
        }

        // 규칙 판 16: 속공을 막으며 하프라인을 넘어온 순간, 수비는 원래 맡던 선수 대신 가까운 선수부터 잡는다 (골대에 가까운 공격수부터)
        private static void PickUpNearest(SpatialWorld w)
        {
            int os = w.OffSide, ds = w.DefSide;
            var order = new System.Collections.Generic.List<int> { 0, 1, 2, 3, 4 };
            order.Sort((a, b) => Court.ToRim(w.X[os][a], w.Y[os][a]).CompareTo(Court.ToRim(w.X[os][b], w.Y[os][b])));
            var taken = new bool[5];
            var want = new PlayerState[5];
            foreach (int o in order)
            {
                int best = -1, bestDist = int.MaxValue;
                for (int d = 0; d < 5; d++)
                {
                    if (taken[d]) continue;
                    int dist = Court.Dist(w.X[os][o], w.Y[os][o], w.X[ds][d], w.Y[ds][d]);
                    if (dist >= bestDist) continue;
                    bestDist = dist;
                    best = d;
                }
                taken[best] = true;
                want[o] = w.Def.Court[best];
            }
            int before = w.SwitchCount;
            for (int o = 0; o < 5; o++)
            {
                int at = System.Array.IndexOf(w.Def.Court, want[o]);
                w.SwapDefenders(o, at);
            }
            if (w.SwitchCount > before) w.Diag.CountCrossMatch();
        }

        // ── 틱 끝 접촉 판정 ──

        // 공격이 끝나면 true
        private static bool Contact(SpatialWorld w)
        {
            GameState g = w.G;
            int x = w.BallX, y = w.BallY;
            int slot = w.Nearest(w.DefSide, x, y, out int dist);
            PlayerState handler = w.HandlerState;
            PlayerState defender = w.Def.Court[slot];
            int mul = TurnoverMultiplier(w, handler);

            if (dist <= SpatialTuning.ReachRange && TryReachFoul(w, defender, handler, out bool ended)) return ended;

            // 돌파 중 자리 잡은 수비와 부딪히면 공격자 파울. 노 차지 존 안의 수비는 차징을 못 얻고 수비자 파울이 된다
            int chargeDist = w.BodySpacing ? SpatialTuning.BodyGap + SpatialTuning.ChargeContactMargin : 15;   // 몸이 겹치지 않으니 맞닿은 거리로 본다
            if (w.DrivingNow && w.DriveTicks > 0 && dist < chargeDist && w.Stun[w.DefSide][slot] == 0 && Court.ToRim(w.X[w.DefSide][slot], w.Y[w.DefSide][slot]) < Court.ToRim(x, y))
            {
                bool noCharge = Court.InNoChargeZone(w.X[w.DefSide][slot], w.Y[w.DefSide][slot]);
                int chargeBp = !noCharge && SkillEffects.Any(w.Def, SkillId.DrawCharge) ? SpatialTuning.ChargeBp * 3 / 2 : SpatialTuning.ChargeBp;
                if (g.Rng.Chance(chargeBp))
                {
                    if (noCharge)
                    {
                        w.Diag.CountNoChargeFoul();
                        // 골대 앞에서 올라가는 중이면 슈팅 파울: 자유투 2개
                        if (Court.ToRim(x, y) <= SpatialTuning.NoChargeShootingDist)
                        {
                            w.Diag.CountNoChargeShooting();
                            SpatialPlays.CommitFoul(g, w.Def, defender, handler, shooting: true, PlayStyle.NoCharge);
                            w.Diag.CloseOpen();
                            bool lastMade = SpatialPlays.FreeThrows(w, w.Off, handler, 2, lineUp: true);
                            return AfterShot(w, ShotKind.Rim, lastMade ? ShotOutcome.FreeThrowsLastMade : ShotOutcome.FreeThrowsLastMissed);
                        }
                        return AfterDefensiveFoul(w, defender, handler, PlayStyle.NoCharge);
                    }
                    w.Diag.CountCharge();
                    Charge(w, handler, defender);
                    return true;
                }
            }

            // 공을 몰고 있을 때 빼앗기는 스트립
            if (dist <= SpatialTuning.ReachRange)
            {
                int handling = ShotModel.Handling(handler);
                long chance = (long)(w.ReactiveDefense ? SpatialTuning.StripBpV16 : SpatialTuning.StripBp) * ShotModel.StealWeight(defender) / SpatialTuning.ReferenceSteal
                    * (SpatialTuning.HandlingReference * 2 - handling) / SpatialTuning.HandlingReference * mul / Bp.Scale;
                if (TrapAi.Trapped(w)) chance = chance * SpatialTuning.DoubledStripPct / 100;
                if (g.Rng.Chance((int)chance))
                {
                    w.X[w.DefSide][slot] = x;
                    w.Y[w.DefSide][slot] = y;
                    StealFrom(w, handler, slot, x, y);
                    return true;
                }
            }

            // 드리블 실수·트래블링 등
            int looseBp = (int)((long)SpatialTuning.LooseBallBp * (SimTuning.TurnoverProneCeiling - ShotModel.Handling(handler)) / 65 * mul / Bp.Scale);
            if (g.Rng.Chance(looseBp))
            {
                DeadTurnover(w, handler);
                return true;
            }
            return false;
        }

        // 파울이 나면 true. ended는 공격이 끝났는지 (보너스 전이면 같은 공격을 이어 간다)
        private static bool TryReachFoul(SpatialWorld w, PlayerState defender, PlayerState handler, out bool ended)
        {
            ended = false;
            GameState g = w.G;
            long chance = (long)SpatialTuning.ReachFoulBp * ShotModel.FoulWeight(defender) / SpatialTuning.FoulWeightReference;
            chance = chance * (Bp.Scale + w.Def.Mods.FoulRateBp) / Bp.Scale;
            if (!g.Rng.Chance((int)chance)) return false;

            ended = AfterDefensiveFoul(w, defender, handler, PlayStyle.None);
            return true;
        }

        // 슛 동작이 아닌 수비자 파울: 보너스 전이면 같은 공격을 이어 가고, 보너스면 자유투. 공격이 끝나면 true
        private static bool AfterDefensiveFoul(SpatialWorld w, PlayerState defender, PlayerState handler, PlayStyle style)
        {
            GameState g = w.G;
            TeamState off = w.Off, def = w.Def;
            SpatialPlays.CommitFoul(g, def, defender, handler, shooting: false, style);
            w.Diag.CloseOpen();

            int bonusAt = g.Period > SimTuning.RegulationPeriods ? SimTuning.OvertimeBonusFoulCount : SimTuning.BonusFoulCount;
            w.RestoreMatchups();   // 경기가 멈췄다: 수비는 원래 맡던 선수로 돌아가고, 교체는 슬롯을 포지션으로 본다
            if (def.TeamFouls < bonusAt && w.InboundPasses)
            {
                // 규칙 판 11: 경기를 멈추고 같은 팀이 가까운 사이드라인에서 넣는다 (파울당한 선수가 받는다)
                Rotation.Check(g, off);
                Rotation.Check(g, def);
                if (w.ShotClock < SpatialTuning.OffRebClockDs) w.ShotClock = SpatialTuning.OffRebClockDs;
                w.ClearHandlerMoves();
                w.ClearCuts();
                TrapAi.Reset(w);
                w.ResetDefPaintTime();
                int receiver = w.Handler;
                w.InboundKeepingTheBall(w.BallX, w.BallY);
                SetUpInbound(w, off, receiver);
                if (RunInbound(w)) return false;
                EndAtBuzzer(w);
                return true;
            }
            if (def.TeamFouls < bonusAt)
            {
                // 사이드라인 인바운드: 시계가 멈춰 교체할 수 있고, 공격 시간은 14초까지 채운다
                Rotation.Check(g, off);
                Rotation.Check(g, def);
                if (w.ShotClock < SpatialTuning.OffRebClockDs) w.ShotClock = SpatialTuning.OffRebClockDs;
                w.ClearHandlerMoves();
                w.ClearCuts();
                TrapAi.Reset(w);   // 교체가 있을 수 있고, 인바운드부터 다시 본다
                w.ResetDefPaintTime();
                return false;
            }

            bool lastMade = SpatialPlays.FreeThrows(w, off, handler, 2, lineUp: true);
            return AfterShot(w, ShotKind.Mid, lastMade ? ShotOutcome.FreeThrowsLastMade : ShotOutcome.FreeThrowsLastMissed);
        }

        private static void Charge(SpatialWorld w, PlayerState loser, PlayerState defender)
        {
            GameState g = w.G;
            w.Diag.CloseOpen();
            loser.Line.Tov++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Turnover, w.OffSide, loser.Player.Id));
            loser.Fouls++;
            loser.Line.Pf++;
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, w.OffSide, loser.Player.Id, defender.Player.Id, style: PlayStyle.Charge));
            if (loser.FouledOut) Rotation.Check(g, w.Off, forcedOnly: true);
            g.DeadBall = true;
            w.NextStart = PossessionStart.Inbound;
            w.InboundFromSideline(w.BallX, w.BallY);
        }

        // ── 드문 파울 (기존 규칙과 같은 확률) ──

        // 테크니컬: 반칙한 팀의 상대가 자유투 1개. 돌려주는 값: 규칙 판 19면 인바운드로 시작한다
        private static bool Technical(SpatialWorld w, TeamState off, TeamState def)
        {
            GameState g = w.G;
            TeamState guilty = g.Rng.Chance(Bp.Scale / 2) ? off : def;
            TeamState awarded = guilty == off ? def : off;
            PlayerState fouler = PickFouler(g, guilty.Court);
            PlayerState shooter = awarded.Court[0];
            foreach (PlayerState p in awarded.Court)
            {
                if (p[RatingId.FreeThrow] > shooter[RatingId.FreeThrow]) shooter = p;
            }
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Foul, guilty.Side, fouler.Player.Id, shooter.Player.Id, style: PlayStyle.Technical));
            int slot = System.Array.IndexOf(awarded.Court, shooter);
            int sx = w.X[awarded.Side][slot], sy = w.Y[awarded.Side][slot];
            int bx = w.BallX, by = w.BallY;
            SpatialPlays.FreeThrows(w, awarded, shooter, 1, lineUp: false);
            if (!w.StoppageInbounds) return false;
            if (w.NextStart == PossessionStart.Inbound)
            {
                // 인바운드를 하려던 참이었다: 던진 선수가 제자리로 돌아오고 그 인바운드를 그대로 한다
                w.X[awarded.Side][slot] = sx;
                w.Y[awarded.Side][slot] = sy;
                return false;
            }
            StoppageInbound(w, bx, by, w.Handler);   // 규칙 판 19: 공을 갖고 있던 팀이 공 자리에서 가까운 사이드라인에서 넣는다
            return true;
        }

        // 자유투 2개 뒤 공은 파울당한 팀. 규칙 판 19면 프런트코트 자유투 라인 연장선의 사이드라인에서 넣는다 (돌려주는 값: 인바운드로 시작)
        private static bool Flagrant(SpatialWorld w, TeamState off, TeamState def)
        {
            GameState g = w.G;
            PlayerState fouler = PickFouler(g, def.Court);
            PlayerState fouled = w.HandlerState;
            int bx = w.BallX;
            SpatialPlays.CommitFoul(g, def, fouler, fouled, shooting: false, PlayStyle.Flagrant);
            SpatialPlays.FreeThrows(w, off, fouled, SimTuning.FlagrantFreeThrows, lineUp: false);
            if (!w.StoppageInbounds) return false;
            int receiver = w.InboundTo >= 0 ? w.InboundTo : w.Handler;
            StoppageInbound(w, bx >= 0 ? 1 : -1, Court.PaintTopY, receiver);
            return true;
        }

        // ── 규칙 판 19: 자유투 뒤 인바운드 재개 ──

        // 경기가 멈췄다: 교체할 수 있고, 매치업·진행 중인 동작을 접고, (x, y)(공격 좌표)에서 가까운 사이드라인에 넣는 선수를 세운 뒤 나머지는 인바운드 대형으로
        private static void StoppageInbound(SpatialWorld w, int x, int y, int receiver)
        {
            GameState g = w.G;
            w.RestoreMatchups();
            Rotation.Check(g, w.Off);
            Rotation.Check(g, w.Def);
            w.ClearHandlerMoves();
            w.ClearCuts();
            TrapAi.Reset(w);
            w.ResetDefPaintTime();
            w.Push = false;
            w.BreakOff = false;
            w.Solo = null;
            w.Handler = receiver;
            w.InboundTo = -1;
            w.InboundKeepingTheBall(x, y);
            SetUpInbound(w, w.Off, receiver);
            PlaceInboundFormation(w);
        }

        private const int ReceiverGap = 120;     // 받을 선수는 넣는 선수에게서 코트 안쪽으로 12ft
        private const int MarkGap = 40;          // 수비는 맡은 선수보다 골대 쪽으로 4ft
        private const int InbounderMarkGap = 40; // 넣는 선수를 맡은 수비는 라인 안쪽 4ft 앞에서 막는다
        private const int CourtMargin = 30;

        // 인바운드 대형 (공격 좌표): 받을 선수는 넣는 선수 앞 코트 안쪽, 나머지 셋은 프런트코트 자리(넣는 쪽 반대 윙·탑·넣는 쪽 코너,
        // 백코트 인바운드면 반대편 백코트 하나·양 윙)에 가까운 선수부터. 수비는 맡은 선수와 골대 사이
        private static void PlaceInboundFormation(SpatialWorld w)
        {
            int os = w.OffSide, ds = w.DefSide, inb = w.Handler, rec = w.InboundTo;
            if (rec < 0) return;
            int ix = w.X[os][inb], iy = w.Y[os][inb];
            int sign = ix >= 0 ? 1 : -1;
            int ry = System.Math.Clamp(iy, Court.BaselineY + CourtMargin, Court.FarBaselineY - CourtMargin);
            w.X[os][rec] = ix - sign * ReceiverGap;
            w.Y[os][rec] = ry;
            bool front = iy <= Court.HalfY;
            int[] sx = front ? new[] { -sign * 200, 0, sign * 210 } : new[] { -sign * 130, sign * 200, -sign * 200 };
            int[] sy = front ? new[] { Court.PaintTopY + 20, Court.PaintTopY + 110, 40 }
                : new[] { System.Math.Clamp(ry - 60, Court.HalfY + CourtMargin, Court.FarBaselineY - CourtMargin), Court.HalfY - 120, Court.HalfY - 150 };
            var placed = new bool[5];
            placed[inb] = placed[rec] = true;
            for (int k = 0; k < sx.Length; k++)
            {
                int best = -1, bestDist = int.MaxValue;
                for (int i = 0; i < 5; i++)
                {
                    if (placed[i]) continue;
                    int d = Court.Dist(w.X[os][i], w.Y[os][i], sx[k], sy[k]);
                    if (d >= bestDist) continue;
                    bestDist = d;
                    best = i;
                }
                if (best < 0) break;
                placed[best] = true;
                w.X[os][best] = sx[k];
                w.Y[os][best] = sy[k];
            }
            for (int i = 0; i < 5; i++)
            {
                w.Stun[os][i] = w.Stun[ds][i] = 0;
                if (i == inb)
                {
                    w.X[ds][i] = ix - sign * InbounderMarkGap;
                    w.Y[ds][i] = iy;
                    continue;
                }
                int ox = w.X[os][i], oy = w.Y[os][i], d = Court.ToRim(ox, oy);
                w.X[ds][i] = d > MarkGap ? ox - ox * MarkGap / d : ox;
                w.Y[ds][i] = d > MarkGap ? oy - oy * MarkGap / d : oy;
            }
        }

        private static PlayerState PickFouler(GameState g, PlayerState[] court)
        {
            for (int i = 0; i < court.Length; i++) g.Weights[i] = ShotModel.FoulWeight(court[i]);
            return court[g.Rng.PickWeighted(g.Weights, court.Length)];
        }
    }
}
