using System;
using System.Collections.Generic;
using Basketball.Sim.Core;

namespace Basketball.Sim.Game
{
    public enum LiveCardResult
    {
        Played,
        AlreadyUsed,    // 이 팀은 이미 경기 중 카드를 썼다
        AlreadyActive,  // 같은 카드가 이번 하프 계획에 이미 있다
        GameOver,
    }

    // 한 경기를 한 단계(쿼터 시작 또는 포제션 1개)씩 진행한다.
    // 스킵 = RunToEnd() 한 번, 시뮬 관전 = Step()을 반복하며 원하는 때 PlayLiveCard().
    // 같은 GameSetup과 같은 시점의 같은 카드 입력이면 항상 같은 결과가 나온다
    public sealed class GameSession
    {
        private readonly GameSetup _setup;
        private readonly GameState _g;
        private readonly int _jumpWinner;
        private int _side;
        private bool _inPeriod;
        private GameResult? _result;

        public GameSession(GameSetup setup)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _g = new GameState(setup);
            Rotation.SetStarters(_g, _g.Teams[GameResult.HomeSide], setup.StartersOf(GameResult.HomeSide), setup.StartersPlayFirstStint, setup.LineupFit);
            Rotation.SetStarters(_g, _g.Teams[GameResult.AwaySide], setup.StartersOf(GameResult.AwaySide), setup.StartersPlayFirstStint, setup.LineupFit);
            _jumpWinner = _g.Rng.NextInt(2);
        }

        public bool IsFinished => _result != null;
        public int Period => _g.Period;           // 0 = 시작 전
        public int RemainingDs => _g.RemainingDs; // 현재 쿼터 남은 시간
        public int HomeScore => _g.Teams[GameResult.HomeSide].Score;
        public int AwayScore => _g.Teams[GameResult.AwaySide].Score;
        public IReadOnlyList<GameEvent> Events => _g.Events;
        public GameResult Result => _result ?? throw new InvalidOperationException("game is not finished");

        public const int TimeoutsPerGame = 7;

        public int TimeoutsLeft(int side) => TimeoutsPerGame - Team(side).TimeoutsUsed;
        public bool AutoSubs(int side) => Team(side).AutoSubs;

        // 지금 이 팀이 쓰는 작전 (작전 타임 작전 또는 팀 기조)
        public IReadOnlyList<TacticCardId> ActiveCards(int side) => Team(side).ActiveCards(Math.Max(1, _inPeriod ? _g.Period : _g.Period + 1));

        // 교체 화면용 선수 상태 (로스터 순서)
        public IReadOnlyList<CourtPlayerStatus> Players(int side)
        {
            TeamState t = Team(side);
            var list = new List<CourtPlayerStatus>(t.Players.Length);
            foreach (PlayerState p in t.Players)
            {
                list.Add(new CourtPlayerStatus(p.Player.Id, p.OnCourt, p.Slot, p.Energy * 100 / SimTuning.MaxEnergy, p.Fouls, p.IsOut,
                    p.Line.Points, p.Line.TimeDs / 600));
            }
            return list;
        }

        // 감독 지시. 못 하는 지시(타임아웃 소진, 벤치에 없는 선수 등)면 false
        public bool Apply(int side, CoachCommand command)
        {
            if (IsFinished) return false;
            TeamState t = Team(side);
            switch (command.Kind)
            {
                case CoachCommandKind.Timeout:
                    return CallTimeout(t, command.Card);
                case CoachCommandKind.Substitution:
                    return Rotation.Manual(_g, t, command.OutId, command.InId);
                case CoachCommandKind.AutoSubs:
                    t.AutoSubs = command.Auto;
                    return true;
                default:
                    return false;
            }
        }

        // 작전 타임: card를 이번(쿼터 사이면 다음) 쿼터 끝까지 쓴다. card가 없으면 팀 기조로 돌아간다
        private bool CallTimeout(TeamState t, TacticCardId? card)
        {
            if (t.TimeoutsUsed >= TimeoutsPerGame) return false;
            if (card.HasValue && !Enum.IsDefined(typeof(TacticCardId), card.Value)) return false; // 고쳐진 세이브라도 멈추지 않는다
            int period = _inPeriod ? _g.Period : _g.Period + 1;
            t.TimeoutsUsed++;
            t.OverrideCard = card;
            t.OverridePeriod = period;
            // 작전 타임 동안 양 팀 코트 위 선수가 숨을 고른다
            foreach (TeamState team in _g.Teams)
            {
                foreach (PlayerState p in team.Court) p.Energy = Math.Min(SimTuning.MaxEnergy, p.Energy + SimTuning.TimeoutRestEnergy);
            }
            if (_inPeriod) _g.RefreshModifiers();
            _g.Record(new GameEvent(_g.NowDs, period, GameEventType.Timeout, t.Side, 0, card: card));
            return true;
        }

        public bool CanPlayLiveCard(int side) => !IsFinished && !Team(side).LiveCard.HasValue;

        // 경기 시각이 period 쿼터 남은 시간 remainingDs에 왔거나 지났는지 (쿼터가 시작된 뒤 기준)
        public bool HasReached(int period, int remainingDs) =>
            _g.Period > period || (_g.Period == period && _inPeriod && _g.RemainingDs <= remainingDs);

        // 경기 중 1회 카드. 지금 진행 중인(또는 다음에 시작할) 하프가 끝날 때까지 적용된다
        public LiveCardResult PlayLiveCard(int side, TacticCardId card)
        {
            TacticCatalog.Get(card);
            TeamState t = Team(side);
            if (IsFinished) return LiveCardResult.GameOver;
            if (t.LiveCard.HasValue) return LiveCardResult.AlreadyUsed;

            int period = _inPeriod ? _g.Period : _g.Period + 1;
            if (t.Plan.Contains(period, card)) return LiveCardResult.AlreadyActive;

            t.LiveCard = card;
            t.LiveHalf = TacticPlan.HalfOf(period);
            if (_inPeriod) _g.RefreshModifiers(); // 상대 효과·상성까지 양 팀 모두 다시 계산
            _g.Record(new GameEvent(_g.NowDs, period, GameEventType.TacticCard, side, 0, card: card, isLive: true));
            return LiveCardResult.Played;
        }

        public void Step()
        {
            if (IsFinished) throw new InvalidOperationException("game is already finished");

            if (!_inPeriod)
            {
                int period = _g.Period + 1;
                _g.BeginPeriod(period);
                _side = FirstPossession(period);
                _inPeriod = true;
                if (_setup.QuarterlyCoaching)
                {
                    if (period > 1) AiQuarterCards(period);
                }
                else if (period == 3 || period == 4) AiLiveCards(period);
                return;
            }

            foreach (TeamState t in _g.Teams)
            {
                // 데드볼이면 일반 교체, 아니면 6반칙·부상으로 빠진 선수만 바로 교체한다
                if (_g.DeadBall) Rotation.Check(_g, t);
                else if (Rotation.HasOutPlayerOnCourt(t)) Rotation.Check(_g, t, forcedOnly: true);
            }
            PossessionResolver.Run(_g, _g.Teams[_side], _g.Teams[1 - _side]);
            Injuries.Roll(_g);
            _side = 1 - _side;
            AiTimeouts();

            if (_g.RemainingDs > 0) return;
            _g.EndPeriod();
            _inPeriod = false;
            if (IsGameOver()) Finish();
        }

        public GameResult RunToEnd()
        {
            while (!IsFinished) Step();
            return Result;
        }

        // ── AI 감독 작전 타임: 상대에게 연속으로 점수를 내주거나(최근 3분 8점 이상), 4쿼터·연장 막판 1~6점 지고 있을 때 ──

        private readonly int[] _aiTimeouts = new int[2];
        private readonly int[] _aiPeriod = new int[2];
        private readonly int[] _aiPeriodTimeouts = new int[2];
        private readonly int[] _aiLatePeriod = new int[2];
        private Coaching.TeamProfile[]? _profiles;

        private void AiTimeouts()
        {
            if (_g.RemainingDs <= 0) return;
            for (int side = 0; side < 2; side++)
            {
                if (!_setup.IsAiCoached(side)) continue;
                TeamState t = Team(side);
                if (t.TimeoutsUsed >= TimeoutsPerGame || _aiTimeouts[side] >= Coaching.AiCoach.MaxTimeoutsPerGame) continue;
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
                    t.ActiveCards(_g.Period), Team(1 - side).ActiveCards(_g.Period), late, _setup.RoleBasedPlay);
                if (!CallTimeout(t, card)) continue;
                _aiTimeouts[side]++;
                _aiPeriodTimeouts[side]++;
                if (late) _aiLatePeriod[side] = _g.Period;
            }
        }

        // 이 쿼터 최근 3분(우리 작전 타임 뒤만) 동안 상대가 우리보다 더 낸 점수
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

        // ── AI 감독 쿼터 판단 (규칙 판 6): 지난 쿼터 끝의 양 팀 작전과 지금 뛸 수 있는 선수를 보고 이번 쿼터 작전을 정한다 ──

        private const ulong QuarterCoachSalt = 2;   // 판정·연출 스트림(0·1)과 떼어 놓는다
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

        // AI 감독 쪽이 3·4쿼터 시작 때 크게 지고 있으면 상대 카드를 받아치는 카드를 낸다
        private void AiLiveCards(int period)
        {
            for (int side = 0; side < 2; side++)
            {
                if (!_setup.IsAiCoached(side) || !CanPlayLiveCard(side)) continue;
                TeamState me = _g.Teams[side];
                if (!Coaching.AiCoach.ShouldPlayLiveCard(_g.Margin(me))) continue;
                TacticCardId? card = Coaching.AiCoach.LiveCounter(me.ActiveCards(period), _g.Teams[1 - side].ActiveCards(period));
                if (card.HasValue) PlayLiveCard(side, card.Value);
            }
        }

        private bool IsGameOver()
        {
            if (_g.Period >= SimTuning.MaxPeriods) return true;
            return _g.Period >= SimTuning.RegulationPeriods && HomeScore != AwayScore;
        }

        private void Finish()
        {
            TeamState home = _g.Teams[GameResult.HomeSide];
            TeamState away = _g.Teams[GameResult.AwaySide];
            // 결과는 세션 내부 목록이 아니라 복사본을 갖는다 (외부에서 캐스팅해 바꿀 수 없게)
            var events = new GameEvent[_g.Events.Count];
            for (int i = 0; i < events.Length; i++) events[i] = _g.Events[i];
            var injuries = new InjuryReport[_g.InjuryReports.Count];
            for (int i = 0; i < injuries.Length; i++) injuries[i] = _g.InjuryReports[i];
            _result = new GameResult(_g.Seed, home.Box, away.Box, Array.AsReadOnly(events), _g.Period, Array.AsReadOnly(injuries))
            {
                StyledPlayerId = _setup.StyledPlayerId,
                StyledOffense = _setup.StyledOffense,
            };
        }

        // 1쿼터 점프볼 승자가 1·4쿼터, 상대가 2·3쿼터 첫 공격. 연장은 매번 점프볼
        private int FirstPossession(int period)
        {
            if (period > SimTuning.RegulationPeriods) return _g.Rng.NextInt(2);
            return period == 1 || period == 4 ? _jumpWinner : 1 - _jumpWinner;
        }

        private TeamState Team(int side)
        {
            if (side != GameResult.HomeSide && side != GameResult.AwaySide)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, "side must be 0 (home) or 1 (away)");
            }
            return _g.Teams[side];
        }
    }
}
