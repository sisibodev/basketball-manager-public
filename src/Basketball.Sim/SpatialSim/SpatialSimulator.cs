using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    public sealed class SpatialOptions
    {
        // 틱마다 10명의 좌표를 GameResult.Trace에 남긴다 (재생 시험용, 기본은 끔)
        public bool RecordTrace { get; set; }
    }

    public sealed class SpatialRun
    {
        internal SpatialRun(GameResult result, SpatialDiagnostics diagnostics)
        {
            Result = result;
            Diagnostics = diagnostics;
        }

        public GameResult Result { get; }
        public SpatialDiagnostics Diagnostics { get; }
    }

    // 위치 기반 경기 시뮬 시험판. GameSimulator.Simulate와 같은 입력을 받아 같은 GameResult를 낸다.
    // 같은 GameSetup(시드 포함)이면 항상 같은 경기가 나온다. 게임 화면은 아직 이 엔진을 쓰지 않는다
    public static class SpatialSimulator
    {
        public static GameResult Simulate(GameSetup setup) => Run(setup).Result;

        // 점프볼 점수: 키(cm) + 점프 능력치. 양 팀에서 가장 큰 선수가 뛰고, 차이 1점마다 0.6% (재생도 같은 식으로 뛰는 선수를 고른다)
        public static int TipScore(Player p) => p.HeightCm + p.Ratings[RatingId.Jump];

        public static SpatialRun Run(GameSetup setup, SpatialOptions? options = null)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            return new SpatialSession(setup, options ?? new SpatialOptions()).Play();
        }
    }

    // 경기 흐름 (쿼터·공격권 교대·교체·부상·AI 감독). 기존 GameSession과 같은 순서로 진행한다
    internal sealed class SpatialSession
    {
        private readonly GameSetup _setup;
        private readonly GameState _g;
        private readonly SpatialWorld _w;
        private readonly SpatialDiagnostics _diag = new SpatialDiagnostics();
        private readonly SpatialTrace? _trace;
        private readonly int _jumpWinner;

        private readonly int[] _aiTimeouts = new int[2];
        private readonly int[] _aiPeriod = new int[2];
        private readonly int[] _aiPeriodTimeouts = new int[2];
        private readonly int[] _aiLatePeriod = new int[2];
        private Coaching.TeamProfile[]? _profiles;

        public SpatialSession(GameSetup setup, SpatialOptions options)
        {
            _setup = setup;
            _g = new GameState(setup);
            _trace = options.RecordTrace ? new SpatialTrace() : null;
            _w = new SpatialWorld(_g, _diag, _trace) { InboundPasses = setup.InboundPasses, Bal = setup.TacticBalance19 ? SpatialBalance.V19 : setup.SpatialBalance12 ? SpatialBalance.V12 : SpatialBalance.Initial,
                LastShotsAndDeepThrees = setup.LastShotsAndDeepThrees, QuarterSpread = setup.QuarterSpread,
                CatchFirst = setup.CatchFirst, PassTravel = setup.PassTravel, ReactiveDefense = setup.ReactiveDefense, ReboundCarom = setup.ReboundCarom, BodySpacing = setup.BodySpacing, Inertia = setup.Inertia, Matchups = setup.Matchups, ShotSense = setup.ShotSense, StoppageInbounds = setup.StoppageInbounds, DriveFinish = setup.DriveFinish, RimFinishRates = setup.RimFinishRates, PaintZones = setup.PaintZones, ThreeBalance = setup.ThreeBalance, PositionRoles = setup.PositionRoles, HeaveStats = setup.HeaveStats, FreeThrowLane = setup.FreeThrowLane, SkillMoves = setup.SkillMoves };
            // 팀 성향: 로스터에서 자동으로 (난수 없음)
            _w.Style[GameResult.HomeSide] = SpatialStyle.From(Coaching.AiCoach.Profile(setup.Home));
            _w.Style[GameResult.AwaySide] = SpatialStyle.From(Coaching.AiCoach.Profile(setup.Away));
            Rotation.SetStarters(_g, _g.Teams[GameResult.HomeSide], setup.StartersOf(GameResult.HomeSide), setup.StartersPlayFirstStint, setup.LineupFit);
            Rotation.SetStarters(_g, _g.Teams[GameResult.AwaySide], setup.StartersOf(GameResult.AwaySide), setup.StartersPlayFirstStint, setup.LineupFit);
            _jumpWinner = JumpBall();
        }

        // 점프볼: 양 팀 선발 중 키 + 점프가 가장 큰 선수끼리. 합의 차 1점에 0.6% (키가 작거나 점프가 낮아도 이길 수 있다)
        private int JumpBall()
        {
            int home = BestTip(_g.Teams[GameResult.HomeSide]), away = BestTip(_g.Teams[GameResult.AwaySide]);
            int bp = Bp.Scale / 2 + (home - away) * SpatialTuning.JumpBallPerPointBp;
            return _g.Rng.Chance(Math.Clamp(bp, 0, Bp.Scale)) ? GameResult.HomeSide : GameResult.AwaySide;
        }

        private static int BestTip(TeamState team)
        {
            int best = 0;
            foreach (PlayerState p in team.Court) best = Math.Max(best, SpatialSimulator.TipScore(p.Player));
            return best;
        }

        public SpatialRun Play()
        {
            do
            {
                PlayPeriod(_g.Period + 1);
            }
            while (!IsGameOver());

            TeamState home = _g.Teams[GameResult.HomeSide];
            TeamState away = _g.Teams[GameResult.AwaySide];
            var events = new GameEvent[_g.Events.Count];
            for (int i = 0; i < events.Length; i++) events[i] = _g.Events[i];
            var injuries = new InjuryReport[_g.InjuryReports.Count];
            for (int i = 0; i < injuries.Length; i++) injuries[i] = _g.InjuryReports[i];
            if (_w.HeaveStats) SpatialPlays.ChargeHeavesToTeams(events, home.Box, away.Box);   // 판 33
            var result = new GameResult(_g.Seed, home.Box, away.Box, Array.AsReadOnly(events), _g.Period, Array.AsReadOnly(injuries), _trace);
            return new SpatialRun(result, _diag);
        }

        private void PlayPeriod(int period)
        {
            _g.BeginPeriod(period);
            _w.AfterMadeBasket = false;   // 쿼터 사이에는 교체할 수 있다
            int side = FirstPossession(period);
            // AI 감독: 규칙 판 6부터는 2쿼터부터 쿼터마다 작전을 다시 정하고, 그 전에는 3·4쿼터 시작에 크게 지면 받아친다 (GameSession과 같다)
            if (_setup.QuarterlyCoaching)
            {
                if (period > 1) AiQuarterCards(period);
            }
            else if (period == 3 || period == 4) AiLiveCards(period);
            if (period == 1 || period > SimTuning.RegulationPeriods) side = _w.SetupTipOff(side);   // 점프볼: 쳐낸 공을 동료가(드물게 아무나) 받아 바로 시작
            else _w.SetupFormation(side);

            while (_g.RemainingDs > 0)
            {
                bool subWindow = _g.DeadBall && (!_setup.NbaSubs || !_w.AfterMadeBasket || LastTwoMinutes());
                foreach (TeamState t in _g.Teams)
                {
                    if (subWindow) Rotation.Check(_g, t);
                    else if (Rotation.HasOutPlayerOnCourt(t)) Rotation.Check(_g, t, forcedOnly: true);
                }
                _w.AfterMadeBasket = false;
                SpatialPossession.Run(_w, side);
                _w.RestoreMatchups();   // 바뀐 매치업은 그 공격까지만 (교체는 슬롯을 포지션으로 쓴다)
                Injuries.Roll(_g);
                side = 1 - side;
                AiTimeouts(side);
            }
            _diag.CloseOpen();
            _g.EndPeriod();
        }

        // NBA: 필드골이 들어가 시계가 멈추는 4쿼터·연장 마지막 2분에는 득점 뒤에도 교체할 수 있다
        private const int LateSubWindowDs = 1200;

        private bool LastTwoMinutes() => _g.Period >= SimTuning.RegulationPeriods && _g.RemainingDs <= LateSubWindowDs;

        private bool IsGameOver()
        {
            if (_g.Period >= SimTuning.MaxPeriods) return true;
            return _g.Period >= SimTuning.RegulationPeriods
                && _g.Teams[GameResult.HomeSide].Score != _g.Teams[GameResult.AwaySide].Score;
        }

        private int FirstPossession(int period)
        {
            if (period > SimTuning.RegulationPeriods) return _g.Rng.NextInt(2);
            return period == 1 || period == 4 ? _jumpWinner : 1 - _jumpWinner;
        }

        // ── AI 감독 (GameSession과 같은 조건) ──

        // nextOffense: 다음 공격 팀 (공이 살아 있으면 지금 공을 가진 팀)
        private void AiTimeouts(int nextOffense)
        {
            if (_g.RemainingDs <= 0) return;
            for (int side = 0; side < 2; side++)
            {
                if (!_setup.IsAiCoached(side)) continue;
                // 규칙 판 27: 공이 살아 있을 때(수비 리바운드·스틸 직후)는 공을 가진 팀만 부른다. 상대는 다음 데드볼까지 기다린다
                if (_setup.TimeoutInbounds && _w.NextStart == PossessionStart.Live && side != nextOffense) continue;
                TeamState t = _g.Teams[side];
                if (t.TimeoutsUsed >= GameSession.TimeoutsPerGame || _aiTimeouts[side] >= Coaching.AiCoach.MaxTimeoutsPerGame) continue;
                if (_aiPeriod[side] != _g.Period)
                {
                    _aiPeriod[side] = _g.Period;
                    _aiPeriodTimeouts[side] = 0;
                }
                if (_aiPeriodTimeouts[side] >= Coaching.AiCoach.TimeoutsPerPeriod(_g.Period)) continue;

                int margin = _g.Margin(t);
                bool late = _g.Period >= SimTuning.RegulationPeriods && _g.RemainingDs <= Coaching.AiCoach.LateTimeoutDs
                    && margin < 0 && margin >= -Coaching.AiCoach.LateDeficitMax && _aiLatePeriod[side] != _g.Period;
                if (!late && RunAgainst(side) < Coaching.AiCoach.RunMargin) continue;

                if (_setup.QuarterlyCoaching) _profiles = new[] { CurrentProfile(_g.Teams[0]), CurrentProfile(_g.Teams[1]) };
                else _profiles ??= new[] { Coaching.AiCoach.Profile(_setup.Home), Coaching.AiCoach.Profile(_setup.Away) };
                TacticCardId? card = Coaching.AiCoach.TimeoutCard(_profiles[side], _profiles[1 - side],
                    t.ActiveCards(_g.Period), _g.Teams[1 - side].ActiveCards(_g.Period), late, _setup.RoleBasedPlay);
                CallTimeout(t, card);
                _w.AfterMadeBasket = false;   // 작전 타임 뒤에는 교체할 수 있다
                if (_setup.TimeoutInbounds) RestartAfterLiveTimeout();
                _aiTimeouts[side]++;
                _aiPeriodTimeouts[side]++;
                if (late) _aiLatePeriod[side] = _g.Period;
            }
        }

        // 규칙 판 27: 라이브 볼 작전 타임 뒤에는 그 자리에서 이어 가지 않고, 공을 가진 팀이 공이 있던 자리에서 가까운 사이드라인에서 넣는다.
        // 공은 아직 지난 공격의 수비 팀(다음 공격 팀) 손에 있고, 좌표는 지난 공격 팀 기준이다 (데드볼 턴오버와 같은 뒤집기)
        private void RestartAfterLiveTimeout()
        {
            if (_w.NextStart != PossessionStart.Live) return;   // 데드볼이면 원래 인바운드(엔드라인 등) 그대로
            int holder = 1 - _w.OffSide;
            _w.InboundFromSideline(_w.X[holder][_w.NextHandler], _w.Y[holder][_w.NextHandler]);
            _w.NextStart = PossessionStart.Inbound;
            _w.Solo = null;
            _g.DeadBall = true;   // 작전 타임 동안 교체할 수 있다
        }

        private void CallTimeout(TeamState t, TacticCardId? card)
        {
            t.TimeoutsUsed++;
            t.OverrideCard = card;
            t.OverridePeriod = _g.Period;
            foreach (TeamState team in _g.Teams)
            {
                foreach (PlayerState p in team.Court) p.Energy = Math.Min(SimTuning.MaxEnergy, p.Energy + SimTuning.TimeoutRestEnergy);
            }
            _g.RefreshModifiers();
            _g.Record(new GameEvent(_g.NowDs, _g.Period, GameEventType.Timeout, t.Side, 0, card: card));
        }

        private int RunAgainst(int side)
        {
            IReadOnlyList<GameEvent> events = _g.Events;
            int from = _g.NowDs - Coaching.AiCoach.RunWindowDs, diff = 0;
            for (int i = events.Count - 1; i >= 0; i--)
            {
                GameEvent e = events[i];
                if (e.Period != _g.Period || e.TimeDs < from) break;
                if (e.Type == GameEventType.Timeout && e.Team == side) break;
                int points = e.Type == GameEventType.Shot && e.Made ? (e.Shot == ShotKind.Three ? 3 : 2)
                    : e.Type == GameEventType.FreeThrow && e.Made ? 1 : 0;
                diff += e.Team == side ? -points : points;
            }
            return diff;
        }

        // ── AI 감독 쿼터 판단 (규칙 판 6, GameSession과 같은 규칙·같은 난수 줄기) ──

        private const ulong QuarterCoachSalt = 2;
        private Rng? _quarterRng;

        private void AiQuarterCards(int period)
        {
            _quarterRng ??= Rng.Derive(_setup.Seed, QuarterCoachSalt);
            IReadOnlyList<TacticCardId>[] before = { _g.Teams[0].ActiveCards(period - 1), _g.Teams[1].ActiveCards(period - 1) };
            for (int side = 0; side < 2; side++)
            {
                if (!_setup.IsAiCoached(side)) continue;
                TeamState t = _g.Teams[side];
                bool counter = _quarterRng.NextInt(Bp.Scale) < Coaching.AiCoach.CounterChanceBp;
                TacticCardId? mine = before[side].Count > 0 ? before[side][0] : (TacticCardId?)null;
                TacticCardId? style = _setup.CoachStyleBonus && t.Plan.CardsFor(1).Count > 0 ? t.Plan.CardsFor(1)[0] : (TacticCardId?)null;
                TacticCardId? card = Coaching.AiCoach.QuarterCard(CurrentProfile(t), CurrentProfile(_g.Teams[1 - side]), mine, before[1 - side],
                    _g.Margin(t), counter, period >= 3, _setup.RoleBasedPlay, style);
                if (!card.HasValue) continue;
                bool changed = card != (t.QuarterCard ?? (t.Plan.CardsFor(period).Count > 0 ? t.Plan.CardsFor(period)[0] : (TacticCardId?)null));
                t.QuarterCard = card;
                if (changed || period == 3) _g.Record(new GameEvent(_g.NowDs, period, GameEventType.TacticCard, side, 0, card: card));
            }
            _g.RefreshModifiers();
        }

        // 지금 뛸 수 있는 선수 기준의 팀 성향 (결장·부상·퇴장 제외)
        private Coaching.TeamProfile CurrentProfile(TeamState t)
        {
            var outIds = new HashSet<int>();
            foreach (PlayerState p in t.Players)
            {
                if (p.IsOut || _setup.IsUnavailable(p.Player.Id)) outIds.Add(p.Player.Id);
            }
            return Coaching.AiCoach.Profile(t.Team, _setup.ConditionOf, id => !outIds.Contains(id));
        }

        private void AiLiveCards(int period)
        {
            for (int side = 0; side < 2; side++)
            {
                TeamState me = _g.Teams[side];
                if (!_setup.IsAiCoached(side) || me.LiveCard.HasValue) continue;
                if (!Coaching.AiCoach.ShouldPlayLiveCard(_g.Margin(me))) continue;
                TacticCardId? card = Coaching.AiCoach.LiveCounter(me.ActiveCards(period), _g.Teams[1 - side].ActiveCards(period));
                if (!card.HasValue || me.Plan.Contains(period, card.Value)) continue;
                me.LiveCard = card;
                me.LiveHalf = TacticPlan.HalfOf(period);
                _g.RefreshModifiers();
                _g.Record(new GameEvent(_g.NowDs, period, GameEventType.TacticCard, side, 0, card: card, isLive: true));
            }
        }
    }
}
