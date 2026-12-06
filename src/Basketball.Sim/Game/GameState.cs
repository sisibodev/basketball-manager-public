using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 경기 진행 중 선수 상태 (체력·파울·코트 위치)
    internal sealed class PlayerState
    {
        private readonly int[] _effective;
        private readonly ulong _skills;

        public PlayerState(Player player, int rosterRank, int conditionBp, bool hurt = false)
        {
            Player = player;
            foreach (SkillId skill in player.Skills) _skills |= 1UL << (int)skill;
            RosterRank = rosterRank;
            Line = new PlayerLine(player);
            ConditionBp = Condition.Clamp(conditionBp);
            _effective = Condition.EffectiveRatings(player.Ratings, ConditionBp, hurt);
            Energy = Condition.StartEnergy(ConditionBp);
        }

        public Player Player { get; }
        public int RosterRank { get; }  // 로스터 OVR 순위 (0 = 최고)
        public PlayStyleEffect Style { get; set; } = PlayStyleEffect.None;   // 플레이 스타일 효과 (내 선수만)
        public PlayerLine Line { get; }
        public int ConditionBp { get; } // 경기 전 누적 컨디션
        public int Energy { get; set; }
        public int Fouls { get; set; }
        public bool OnCourt { get; set; }
        public int Slot { get; set; } = -1;
        public int LastSubDs { get; set; } = NeverSubbed; // 마지막으로 코트에 들어가거나 나온 시각
        public int MadeInARow { get; set; }   // 핫핸드: 연속 성공 슛

        public bool Has(SkillId skill) => (_skills & (1UL << (int)skill)) != 0;

        public const int NeverSubbed = -1_000_000;

        public bool Injured { get; set; }     // 이번 경기 중 부상
        public bool Unavailable { get; set; } // 경기 전부터 결장 (시즌 부상자 명단)

        public bool FouledOut => Fouls >= SimTuning.FoulOutLimit;
        public bool IsOut => FouledOut || Injured || Unavailable;

        // 시뮬이 읽는 능력치는 모두 컨디션이 반영된 값이다
        public int this[RatingId id] => _effective[(int)id];
    }

    internal sealed class TeamState
    {
        public TeamState(int side, Team team, TacticPlan plan, GameSetup setup)
        {
            Side = side;
            Team = team;
            Plan = plan;
            InjuryRiskBp = setup.InjuryRiskBp(side);

            Players = new PlayerState[team.Roster.Count];
            var lines = new PlayerLine[team.Roster.Count];
            for (int i = 0; i < Players.Length; i++)
            {
                Player p = team.Roster[i];
                Players[i] = new PlayerState(p, RankOf(team, i), setup.ConditionOf(p.Id), setup.IsHurt(p.Id))
                {
                    Unavailable = setup.IsUnavailable(p.Id),
                    Style = setup.StyleEffectOf(p.Id),
                };
                Players[i].Line.OutInjured = Players[i].Unavailable;
                lines[i] = Players[i].Line;
            }
            Box = new TeamBox(team, lines);
        }

        public int Side { get; }
        public Team Team { get; }
        public TacticPlan Plan { get; }
        public int InjuryRiskBp { get; }
        public PlayerState[] Players { get; }
        public PlayerState[] Court { get; } = new PlayerState[Positions.Count];
        public TeamBox Box { get; }
        public TacticModifiers Mods { get; set; }
        public int TeamFouls { get; set; }
        public int Score { get; set; }

        // 경기 중 1회 카드와 적용 하프 (0 = 전반, 1 = 후반·연장)
        public TacticCardId? LiveCard { get; set; }
        public int LiveHalf { get; set; }

        // 작전 타임으로 바꾼 작전: OverridePeriod 쿼터 동안 계획(팀 기조) 대신 쓴다
        public TacticCardId? OverrideCard { get; set; }
        public int OverridePeriod { get; set; }
        public int TimeoutsUsed { get; set; }

        // AI 감독이 쿼터 시작 때 정한 작전 (규칙 판 6). 없으면 계획 카드
        public TacticCardId? QuarterCard { get; set; }
        public bool AutoSubs { get; set; } = true;

        // 이 쿼터에 켜져 있는 카드: 작전 타임 작전(없으면 그 하프의 계획 카드) + (같은 하프면) 경기 중 카드
        public IReadOnlyList<TacticCardId> ActiveCards(int period)
        {
            var cards = OverrideCard.HasValue && OverridePeriod == period ? new List<TacticCardId> { OverrideCard.Value }
                : QuarterCard.HasValue ? new List<TacticCardId> { QuarterCard.Value }
                : new List<TacticCardId>(Plan.CardsFor(period));
            if (LiveCard.HasValue && LiveHalf == TacticPlan.HalfOf(period) && !cards.Contains(LiveCard.Value)) cards.Add(LiveCard.Value);
            return cards;
        }

        // 로스터가 OVR 순으로 정렬돼 있지 않아도 순위를 구한다 (동점은 로스터 순서)
        private static int RankOf(Team team, int index)
        {
            int ovr = team.Roster[index].Ovr;
            int rank = 0;
            for (int i = 0; i < team.Roster.Count; i++)
            {
                int other = team.Roster[i].Ovr;
                if (other > ovr || (other == ovr && i < index)) rank++;
            }
            return rank;
        }
    }

    internal sealed class GameState
    {
        private readonly List<GameEvent> _events = new List<GameEvent>();
        private readonly List<InjuryReport> _injuries = new List<InjuryReport>();
        private readonly bool[] _quarterlySide;

        public GameState(GameSetup setup)
        {
            Seed = setup.Seed;
            RoleBasedPlay = setup.RoleBasedPlay;
            FoulManagement = setup.FoulManagement;
            SlumpRelief = setup.SlumpRelief;
            FreeThrowTouch = setup.FreeThrowTouch;
            BlockOutOfBounds = setup.BlockOutOfBounds;
            _quarterlySide = new[] { setup.QuarterlyCoaching && setup.HomeAiCoach, setup.QuarterlyCoaching && setup.AwayAiCoach };
            InjuriesEnabled = setup.InjuriesEnabled;
            InjuryPpm = setup.LowerInjuries ? Injuries.LowerPerPossessionPpm : Injuries.PerPossessionPpm;
            StaminaInjuryCare = setup.StaminaInjuryCare;
            Rng = Rng.Derive(setup.Seed, 0);
            // 이벤트 위치(존) 같은 연출용 난수는 별도 스트림으로 분리해 결과 판정에 영향을 주지 않게 한다
            Cosmetic = Rng.Derive(setup.Seed, 1);
            Teams = new[]
            {
                new TeamState(GameResult.HomeSide, setup.Home, setup.HomePlan, setup),
                new TeamState(GameResult.AwaySide, setup.Away, setup.AwayPlan, setup),
            };
        }

        public ulong Seed { get; }
        public Rng Rng { get; }
        public Rng Cosmetic { get; }
        public bool SlumpRelief { get; }
        public bool FreeThrowTouch { get; }   // 규칙 판 41

        // 가중치 추첨용 재사용 버퍼. 경기마다 따로 두어 병렬 시뮬에서도 안전하다
        public long[] Weights { get; } = new long[Team.MaxRoster];
        public TeamState[] Teams { get; }
        public IReadOnlyList<GameEvent> Events => _events;
        public bool InjuriesEnabled { get; }
        public int InjuryPpm { get; }   // 선수 1명·공격 1회당 부상 기본 확률 (100만분율, 규칙 판 16부터 낮다)
        public bool StaminaInjuryCare { get; }   // 규칙 판 17: 부상 위험에 체력 반영
        public bool RoleBasedPlay { get; }
        public bool FoulManagement { get; }
        public bool BlockOutOfBounds { get; }
        public bool ShotBlocked { get; set; }   // 방금 슛이 블록됐다
        public IReadOnlyList<InjuryReport> InjuryReports => _injuries;

        public void AddInjury(InjuryReport report) => _injuries.Add(report);

        public int Period { get; private set; }
        public int PeriodLengthDs { get; private set; }
        public int RemainingDs { get; private set; }
        public int PeriodStartDs { get; private set; }
        public int NowDs => PeriodStartDs + PeriodLengthDs - RemainingDs;

        public int FastBreakSide { get; set; } = -1;
        public PlayerState? FastBreakShooter { get; set; }   // 원맨 속공이면 공을 뺏은 선수 (아니면 null)
        public bool DeadBall { get; set; } = true;

        public int Margin(TeamState team) => team.Score - Teams[1 - team.Side].Score;

        public void BeginPeriod(int period)
        {
            PeriodStartDs += PeriodLengthDs;
            Period = period;
            PeriodLengthDs = SimTuning.PeriodLengthDs(period);
            RemainingDs = PeriodLengthDs;
            FastBreakSide = -1;
            FastBreakShooter = null;
            DeadBall = true;

            int recovery = period == 3 ? SimTuning.HalftimeRecovery : SimTuning.QuarterBreakRecovery;
            foreach (TeamState t in Teams)
            {
                t.TeamFouls = 0;
                t.Box.StartPeriod();
                if (period > 1)
                {
                    foreach (PlayerState p in t.Players) p.Energy = System.Math.Min(SimTuning.MaxEnergy, p.Energy + recovery);
                }
            }
            RefreshModifiers();
            Record(new GameEvent(NowDs, period, GameEventType.PeriodStart, -1, 0));
            if (period == 1 || period == 3) RecordPlanCards(period);
        }

        // 두 팀의 최종 카드 효과 (자기 카드 + 상대 카드 + 상성). 쿼터 시작과 경기 중 카드 사용 때 다시 계산한다
        public void RefreshModifiers()
        {
            var home = Teams[0].ActiveCards(Period);
            var away = Teams[1].ActiveCards(Period);
            Teams[0].Mods = TacticCatalog.Effective(home, away);
            Teams[1].Mods = TacticCatalog.Effective(away, home);
        }

        // 전·후반 시작 때 계획 카드를 이벤트로 남겨 시각화에서 보여 줄 수 있게 한다
        private void RecordPlanCards(int period)
        {
            foreach (TeamState t in Teams)
            {
                if (period > 1 && _quarterlySide[t.Side]) continue;   // GameSession이 쿼터 시작 판단과 함께 남긴다
                foreach (TacticCardId card in t.Plan.CardsFor(period))
                {
                    Record(new GameEvent(NowDs, period, GameEventType.TacticCard, t.Side, 0, card: card));
                }
            }
        }

        public void EndPeriod() => Record(new GameEvent(NowDs, Period, GameEventType.PeriodEnd, -1, 0));

        public void Record(GameEvent e) => _events.Add(e);

        // 시계를 진행하고 출전 시간·체력을 갱신한다. 실제로 흐른 시간을 돌려준다
        public int Advance(int ds)
        {
            int step = ds < RemainingDs ? ds : RemainingDs;
            if (step <= 0) return 0;

            foreach (TeamState t in Teams)
            {
                int drainMul = Bp.Scale + t.Mods.StaminaDrainBp;
                foreach (PlayerState p in t.Players)
                {
                    if (p.OnCourt)
                    {
                        p.Line.TimeDs += step;
                        int drain = SimTuning.DrainPerDsAtStamina60 * (140 - p[RatingId.Stamina]) / 80;
                        long used = Bp.Apply((long)drain * step, drainMul) * p.Style.DrainPct / 100;
                        if (p.Has(SkillId.StaminaKing)) used = Bp.Apply(used, SkillEffects.StaminaKingBp);
                        p.Energy = System.Math.Max(0, p.Energy - (int)used);
                    }
                    else
                    {
                        p.Energy = System.Math.Min(SimTuning.MaxEnergy, p.Energy + SimTuning.RecoverPerDs * step);
                    }
                }
            }
            RemainingDs -= step;
            return step;
        }

        public void AddPoints(TeamState team, int points)
        {
            team.Score += points;
            team.Box.AddPeriodPoints(points);
            foreach (PlayerState p in team.Court) p.Line.PlusMinus += points;
            foreach (PlayerState p in Teams[1 - team.Side].Court) p.Line.PlusMinus -= points;
        }
    }
}
