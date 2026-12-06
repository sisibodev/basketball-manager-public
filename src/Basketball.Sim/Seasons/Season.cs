using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.SpatialSim;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Seasons
{
    // 브리프 3절 시즌 캘린더 중 2단계 범위: 프리시즌 → 정규 시즌(트레이드 마감 포함) → 플레이오프 → 종료.
    // 드래프트·FA는 3단계에서 이어 붙인다
    public enum SeasonPhase
    {
        Preseason,
        RegularSeason,
        Playoffs,
        Completed,
    }

    // 시즌 하나. 하루 단위로 진행하며 같은 리그·옵션·시드면 항상 같은 결과를 낸다
    // 시즌 중 방출·영입을 막는 이유 (None = 가능)
    public enum RosterMoveBlock
    {
        None,
        NotNow,           // 플레이오프·시즌 종료 뒤, 또는 사람 팀·규정이 없다
        NotOnTeam,
        NotAFreeAgent,
        RosterAtMinimum,  // 방출하면 최소 인원 아래
        RosterFull,
    }

    public sealed partial class Season
    {
        private const ulong ScheduleSalt = 1;
        private const ulong GameSaltBase = 1000;

        private readonly ConditionTracker _condition;
        private readonly InjuryTracker _injuries = new InjuryTracker();
        private readonly PainTracker _pains = new PainTracker();   // 판 35 통증
        private readonly List<string> _transactions = new List<string>();
        private readonly List<LeagueNewsItem> _news = new List<LeagueNewsItem>();   // 화면에 보여 줄 이적 소식 (날짜 순)
        private readonly TrainingTracker _training = new TrainingTracker();
        private readonly Dictionary<int, TrainingPlan> _trainingPlans = new Dictionary<int, TrainingPlan>();
        private readonly Dictionary<int, TrainingFocus> _playerTraining = new Dictionary<int, TrainingFocus>();
        private const ulong AiTradeSalt = 5000;
        private const ulong AiPlanSalt = 20000;   // + day * 64 + teamId
        private const ulong TrainingSettleSalt = 1UL << 40;   // 판 21: 정규 시즌 끝 훈련 누적치 정리
        private readonly LeagueSave _startLeague;                                        // 저장용: 시즌 시작 때 리그
        private readonly List<SeasonActionSave> _journal = new List<SeasonActionSave>(); // 저장용: 사람의 결정 기록
        private readonly List<GameScore> _scores = new List<GameScore>();              // 치른 정규 시즌 경기 점수 (일정 순)
        private TacticPlan _humanPlan = TacticPlan.None;
        private (TacticCardId card, int period, int remainingDs)? _humanLiveCard;     // 오늘 사람 팀 경기의 경기 중 카드 (옛 세이브)
        private CoachCommand[]? _humanCommands;                                       // 오늘 사람 팀 경기의 감독 지시
        private int[]? _humanStarters;                                                // 사람 팀 선발 (null = 자동)
        private readonly TacticCardId[] _styles;                                       // 팀 기조 (시즌 시작 로스터로 정한다)
        private readonly GameGrowthTracker? _myGrowth;                                 // 육성 모드 내 선수 경기당 성장
        private List<RatingGain> _lastGrowth = new List<RatingGain>();
        private readonly Dictionary<RatingId, RatingGain> _sinceLastGame = new Dictionary<RatingId, RatingGain>();   // 새 규칙: 지난 내 경기 뒤 쌓인 경험치
        private bool _myGameToday;
        private HashSet<TrainingDrill> _myGear = new HashSet<TrainingDrill>();          // 집에 놓은 훈련 도구 (그 훈련 경험치 +25%)
        private OffenseStyle _myOffense;
        private DefenseStyle _myDefense;
        private TrainingDrill[] _myDrills = Array.Empty<TrainingDrill>();              // 육성 모드 내 선수 훈련 3칸 (바꿀 때까지 유지)
        private int _nextScheduled;
        private int _gameCounter;
        private int _nextPlayoffDay;
        private readonly List<PlayoffGame> _playoffGames = new List<PlayoffGame>();

        // 지난 시즌 팀 경기의 절반 이상 뛴 선수의 활약 점수 (기량발전상 비교 기준. 첫 시즌·옛 세이브는 비어 있다)
        public IReadOnlyDictionary<int, int> PriorImpact { get; private set; } = new Dictionary<int, int>();

        // state가 있으면 세이브의 저장 시점 상태로 만든다: league는 그때 리그, startLeague·styles는 저장된 값 (나머지는 LoadState)
        private Season(League league, SeasonOptions options, ulong seed,
            SeasonStateSave? state = null, LeagueSave? startLeague = null, TacticCardId[]? styles = null)
        {
            if (state == null) SkillCatalog.Refresh(league, options.MyPlayerId);   // 리그 선수 스킬: 시즌 시작 저장본에 함께 남는다
            League = league;
            Options = options;
            Rebirth = options.Rebirth;
            Seed = seed;
            Schedule = ScheduleGenerator.Generate(league.Teams.Count, options.GamesPerTeam, Rng.Derive(seed, ScheduleSalt),
                options.HasWinterBreak ? SeasonOptions.WinterBreakDays : 0);
            Standings = new Standings(league);
            RegularSeasonStats = new SeasonStats(league);
            PlayoffStats = new SeasonStats(league);
            _condition = new ConditionTracker(league);
            // 판 22: 감독이 없으면 시즌 시작 로스터로 감독을 정한다 (시즌 시작 저장본에 함께 남는다)
            if (state == null && options.UsesCoaches && league.Coaches.Count != league.Teams.Count) CoachAssignment.Assign(league);
            // 판 23: 팀 방향이 없으면 시즌 시작 로스터로 정한다 (다음부터는 오프시즌 시작에 다시 정한다)
            if (state == null && options.UsesFranchiseStars && league.Directions.Count != league.Teams.Count) TeamDirections.Refresh(league, options.MyPlayerId);
            _startLeague = startLeague ?? LeagueSnapshot.Capture(league);
            _styles = styles != null && styles.Length == league.Teams.Count ? styles.ToArray()
                : options.UsesCoaches && league.Coaches.Count == league.Teams.Count
                ? league.Teams.Select(t => league.CoachOf(t.Id)!.Style).ToArray()
                : options.TeamStyles != null && options.TeamStyles.Count == league.Teams.Count
                ? (options.UsesQuarterlyCoaching
                    ? league.Teams.Select(t => AiCoach.RefreshStyle(t, league.Teams, options.TeamStyles[t.Id], options.RoleBasedPlay)).ToArray()
                    : options.TeamStyles.ToArray())
                : league.Teams.Select(t => AiCoach.StyleFor(t, league.Teams, options.RoleBasedPlay)).ToArray();
            if (options.IsPlayerMode)
            {
                _myGrowth = new GameGrowthTracker(state?.MyExp ?? options.MyGrowthCarry);
                Position position = league.FindPlayer(options.MyPlayerId)?.Primary ?? Position.SF;
                _myDrills = TrainingDrills.Dedupe(state?.MyDrills ?? options.MyDrills ?? TrainingDrills.DefaultFor(options.MyBuild, position));
                _myGear = new HashSet<TrainingDrill>(state?.MyGear ?? options.MyGear);
                _myOffense = state?.MyOffense ?? options.MyOffense;
                _myDefense = state?.MyDefense ?? options.MyDefense;
            }

            int lastDay = Schedule.Count == 0 ? 0 : Schedule[Schedule.Count - 1].Day;
            TradeDeadlineDay = (int)Bp.Apply(lastDay, SeasonOptions.TradeDeadlineBp);
        }

        public static Season Create(League league, SeasonOptions options, ulong seed, IReadOnlyDictionary<int, int>? priorImpact = null)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (options == null) throw new ArgumentNullException(nameof(options));
            for (int i = 0; i < league.Teams.Count; i++)
            {
                if (league.Teams[i].Id != i) throw new ArgumentException("team ids must be 0..N-1 in league order", nameof(league));
            }
            if (options.IsPlayerMode && league.FindPlayer(options.MyPlayerId) == null)
            {
                throw new ArgumentException($"my player {options.MyPlayerId} is not in the league", nameof(options));
            }
            var season = new Season(league, options, seed);
            if (priorImpact != null) season.PriorImpact = new Dictionary<int, int>(priorImpact);
            return season;
        }

        public League League { get; }
        public SeasonOptions Options { get; }
        public ulong Seed { get; }
        public SeasonPhase Phase { get; private set; } = SeasonPhase.Preseason;
        public int Day { get; private set; }
        public IReadOnlyList<ScheduledGame> Schedule { get; }
        public Standings Standings { get; }
        public SeasonStats RegularSeasonStats { get; }
        public SeasonStats PlayoffStats { get; }
        public PlayoffBracket? Playoffs { get; private set; }
        public PlayInTournament? PlayIn { get; private set; }   // 플레이인 (없는 리그면 null). 끝나야 Playoffs가 생긴다
        public int? ChampionId => Playoffs?.ChampionId;
        public int TradeDeadlineDay { get; }

        // 이 시즌 뒤의 오프시즌이 이미 시작됐는지 (Offseason.Begin 중복 방지)
        public bool OffseasonStarted { get; internal set; }

        public bool IsPastTradeDeadline =>
            Phase == SeasonPhase.Playoffs || Phase == SeasonPhase.Completed
            || (Phase == SeasonPhase.RegularSeason && Day > TradeDeadlineDay);

        public int RegularSeasonGamesPlayed => _nextScheduled;

        // 치른 플레이오프 경기 (날짜 순)
        public IReadOnlyList<PlayoffGame> PlayoffGames => _playoffGames;

        // 다음 플레이오프 경기가 열리는 날 (플레이오프 중일 때만 뜻이 있다)
        public int NextPlayoffDay => _nextPlayoffDay;

        // 겨울 훈련 휴식기 [WinterBreakStart, WinterBreakEnd) (없으면 둘 다 -1). 앞 절반 라운드는 이틀에 한 라운드라 그 다음 날부터다
        // 홀수 팀(시작 연도 실제 리그 27·29팀)은 쉬는 라운드가 있어 라운드 수가 경기 수보다 많다: 일정에서 휴식기 앞 마지막 경기일로 구한다 (2026-11-15)
        public int WinterBreakStart => !Options.HasWinterBreak ? -1
            : League.Teams.Count % 2 == 0 ? Options.GamesPerTeam / 2 * 2
            : _oddBreakStart ??= OddBreakStart();
        private int? _oddBreakStart;

        // 경기일 사이 가장 큰 빈 구간(휴식기) 앞 마지막 경기일 다음 짝수 날 = 뒤쪽 절반 첫 라운드의 날
        private int OddBreakStart()
        {
            int[] days = Schedule.Select(g => g.Day).Distinct().OrderBy(d => d).ToArray();
            int best = 0;
            for (int i = 1; i < days.Length; i++)
            {
                if (days[i] - days[i - 1] > days[best + 1 < days.Length ? best + 1 : best] - days[best]) best = i - 1;
            }
            int last = days.Length > 1 ? days[best] : 0;
            return (last + 2) / 2 * 2;
        }
        public int WinterBreakEnd => Options.HasWinterBreak ? WinterBreakStart + SeasonOptions.WinterBreakDays : -1;

        // 이번 시즌 올스타 (휴식기 가운데 날이 끝날 때 뽑는다. 아직이거나 휴식기가 없으면 null)
        public AllStarSelection? AllStars { get; private set; }
        public bool IsWinterBreak(int day) => Options.HasWinterBreak && day >= WinterBreakStart && day < WinterBreakEnd;

        // i번째 정규 시즌 경기(Schedule[i])의 점수. 치른 경기까지만 있다
        public IReadOnlyList<GameScore> RegularSeasonScores => _scores;

        // 트레이드 가능 기간: 프리시즌, 정규 시즌 마감일까지, 시즌 종료 후(오프시즌). 마감일 이후·플레이오프 중에는 불가
        public bool TradesAllowed => !IsPastTradeDeadline || Phase == SeasonPhase.Completed;

        public TradeEvaluation EvaluateTrade(TradeProposal proposal) =>
            TradeEngine.Evaluate(League, proposal, pastDeadline: !TradesAllowed);

        public void ExecuteTrade(TradeProposal proposal)
        {
            LeagueNewsItem news = LeagueNews.Trade(League, proposal, Day);
            TradeEngine.Execute(League, proposal, pastDeadline: !TradesAllowed);
            _news.Add(news);
            _journal.Add(new SeasonActionSave
            {
                Day = Day,
                Kind = SeasonActionKind.Trade,
                TeamId = proposal.TeamA,
                Sends = ToArray(proposal.ASends),
                OtherTeamId = proposal.TeamB,
                Receives = ToArray(proposal.BSends),
            });
            _transactions.Add($"Day {Day}: trade between {League.Teams[proposal.TeamA].Identity.Abbr} and {League.Teams[proposal.TeamB].Identity.Abbr}");
        }

        // ── 시즌 중 사람 팀 방출·영입 (프리시즌·정규 시즌만) ──

        private bool RosterMovesOpen =>
            (Phase == SeasonPhase.Preseason || Phase == SeasonPhase.RegularSeason) && Options.HumanTeamId >= 0 && League.Rules != null;

        public RosterMoveBlock CheckWaive(int playerId)
        {
            if (!RosterMovesOpen) return RosterMoveBlock.NotNow;
            Team team = League.Teams[Options.HumanTeamId];
            if (!team.Roster.Any(p => p.Id == playerId)) return RosterMoveBlock.NotOnTeam;
            return team.Roster.Count <= League.Rules!.MinRoster ? RosterMoveBlock.RosterAtMinimum : RosterMoveBlock.None;
        }

        public RosterMoveBlock CheckSign(int playerId)
        {
            if (!RosterMovesOpen) return RosterMoveBlock.NotNow;
            if (!League.FreeAgents.Any(p => p.Id == playerId)) return RosterMoveBlock.NotAFreeAgent;
            return League.Teams[Options.HumanTeamId].Roster.Count >= League.Rules!.MaxRoster ? RosterMoveBlock.RosterFull : RosterMoveBlock.None;
        }

        // 방출: 선수는 FA 풀로, 남은 연봉은 데드 머니로 계속 나간다
        public void WaivePlayer(int playerId)
        {
            RequireMove(CheckWaive(playerId), playerId);
            var news = new List<string>();
            Team team = League.Teams[Options.HumanTeamId];
            _news.Add(LeagueNews.Release(team, team.Roster.First(p => p.Id == playerId), Day));
            RosterCuts.Waive(League, team, playerId, news);
            Record(SeasonActionKind.Waive, playerId, news);
        }

        // FA를 최저 연봉 1년 계약으로 영입
        public void SignFreeAgent(int playerId)
        {
            RequireMove(CheckSign(playerId), playerId);
            Team team = League.Teams[Options.HumanTeamId];
            Player signing = League.RemoveFreeAgent(playerId);
            team.Add(signing);
            long salary = CapMath.MinSalary(League.Rules!, signing.YearsPro);
            League.Contracts.Set(signing.Id, new Contract(new[] { salary }, ContractKind.Minimum), 0);
            _news.Add(LeagueNews.Signing(team, signing, -1, 1, salary, Day));
            Record(SeasonActionKind.Sign, playerId, new List<string> { $"{team.Identity.Abbr} signed {signing.Name} to a 1-year minimum" });
        }

        private static void RequireMove(RosterMoveBlock block, int playerId)
        {
            if (block != RosterMoveBlock.None) throw new InvalidOperationException($"roster move for player {playerId} is not allowed: {block}");
        }

        private void Record(SeasonActionKind kind, int playerId, List<string> news)
        {
            _journal.Add(new SeasonActionSave { Day = Day, Kind = kind, TeamId = Options.HumanTeamId, PlayerId = playerId });
            foreach (string n in news) _transactions.Add($"Day {Day}: {n}");
        }

        // 사람이 맡은 팀의 경기 전 작전 카드 (전·후반). 기본은 카드 없음
        public TacticPlan HumanPlan
        {
            get => _humanPlan;
            set
            {
                _humanPlan = value ?? throw new ArgumentNullException(nameof(value));
                _journal.Add(new SeasonActionSave
                {
                    Day = Day,
                    Kind = SeasonActionKind.Plan,
                    FirstHalf = ToArray(value.CardsFor(1)),
                    SecondHalf = ToArray(value.CardsFor(3)),
                });
            }
        }

        // 오늘 사람 팀 경기에서 period 쿼터 남은 시간 remainingDs(0.1초)에 경기 중 카드를 낸다 (그날 하루만 유효).
        // 관전 화면은 HumanGameToday로 같은 경기를 미리 보고, 고른 순간을 여기에 넘긴 뒤 SimulateDay를 부른다
        public void SetHumanLiveCard(TacticCardId card, int period, int remainingDs)
        {
            if (Options.HumanTeamId < 0) throw new InvalidOperationException("this season has no human team");
            if (period < 1) throw new ArgumentOutOfRangeException(nameof(period), period, "must be >= 1");
            if (remainingDs < 0) throw new ArgumentOutOfRangeException(nameof(remainingDs), remainingDs, "must be >= 0");
            TacticCatalog.Get(card);
            _humanLiveCard = (card, period, remainingDs);
            _journal.Add(new SeasonActionSave
            {
                Day = Day,
                Kind = SeasonActionKind.LiveCard,
                TeamId = Options.HumanTeamId,
                Card = card,
                Period = period,
                RemainingDs = remainingDs,
            });
        }

        // 사람 팀 선발 5명 (슬롯 0 PG ~ 4 C). null이면 자동. 바꿀 때까지 매 경기 쓰고, 뛸 수 없는 선수 자리는 자동으로 채운다
        public IReadOnlyList<int>? HumanStarters => _humanStarters;

        public void SetHumanStarters(IReadOnlyList<int>? lineup)
        {
            if (Options.HumanTeamId < 0) throw new InvalidOperationException("this season has no human team");
            if (lineup != null && lineup.Count != Positions.Count) throw new ArgumentException($"a lineup needs {Positions.Count} players", nameof(lineup));
            _humanStarters = lineup == null ? null : ToArray(lineup);
            _journal.Add(new SeasonActionSave
            {
                Day = Day,
                Kind = SeasonActionKind.Starters,
                TeamId = Options.HumanTeamId,
                Lineup = _humanStarters ?? Array.Empty<int>(),
            });
        }

        // 오늘 사람 팀 경기에서 낼 감독 지시 (그날 하루만 유효). 관전 화면이 본 경기와 같은 결과가 나온다
        public void SetHumanCommands(IReadOnlyList<CoachCommand> commands)
        {
            if (Options.HumanTeamId < 0) throw new InvalidOperationException("this season has no human team");
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            _humanCommands = ToArray(commands);
            var saved = new CoachCommandSave[commands.Count];
            for (int i = 0; i < saved.Length; i++)
            {
                CoachCommand c = commands[i];
                saved[i] = new CoachCommandSave { Kind = c.Kind, Period = c.Period, RemainingDs = c.RemainingDs, Card = c.Card, OutId = c.OutId, InId = c.InId, Auto = c.Auto };
            }
            _journal.Add(new SeasonActionSave { Day = Day, Kind = SeasonActionKind.Commands, TeamId = Options.HumanTeamId, Commands = saved });
        }

        private static CoachCommand FromSave(CoachCommandSave c)
        {
            switch (c.Kind)
            {
                case CoachCommandKind.Timeout: return CoachCommand.Timeout(c.Period, c.RemainingDs, c.Card);
                case CoachCommandKind.Substitution: return CoachCommand.Substitution(c.Period, c.RemainingDs, c.OutId, c.InId);
                case CoachCommandKind.AutoSubs: return CoachCommand.AutoSubs(c.Period, c.RemainingDs, c.Auto);
                default: throw new InvalidOperationException($"unknown coach command {c.Kind}");
            }
        }

        // 오늘 열릴 사람 팀 경기의 설정 (SimulateDay가 그 경기에 쓸 것과 같다). 오늘 경기가 없으면 null
        public GameSetup? HumanGameToday()
        {
            int human = Options.HumanTeamId;
            if (human < 0 || Phase == SeasonPhase.Completed) return null;
            int counter = _gameCounter;
            foreach ((int homeId, int awayId) in GamesToday())
            {
                if (homeId == human || awayId == human) return BuildSetup(homeId, awayId, counter).setup;
                counter++;
            }
            return null;
        }

        // 오늘 열릴 경기를 SimulateDay가 치르는 순서대로 (상태는 바꾸지 않는다)
        private IEnumerable<(int homeId, int awayId)> GamesToday()
        {
            if (Phase == SeasonPhase.Playoffs)
            {
                if (Day < _nextPlayoffDay) yield break;
                if (Playoffs == null && PlayIn != null)
                {
                    foreach (PlayInGame g in PlayIn.Pending) yield return (g.HomeId, g.AwayId);
                    yield break;
                }
                foreach (PlayoffSeries s in Playoffs!.CurrentRound)
                {
                    if (!s.IsOver) yield return (s.NextHomeId, s.NextAwayId);
                }
                yield break;
            }
            for (int i = _nextScheduled; i < Schedule.Count && Schedule[i].Day == Day; i++) yield return (Schedule[i].HomeId, Schedule[i].AwayId);
        }

        // 팀 훈련 계획 (정규 시즌 동안 매주 적용). 지정하지 않은 팀은 Balanced
        public void SetTraining(int teamId, TrainingPlan plan)
        {
            _trainingPlans[teamId] = plan ?? throw new ArgumentNullException(nameof(plan));
            _journal.Add(new SeasonActionSave
            {
                Day = Day,
                Kind = SeasonActionKind.Training,
                TeamId = teamId,
                Focus = plan.Focus,
                Intensity = plan.Intensity,
            });
        }

        // 지금 상태의 저장 모델. 시즌 중 리그 변경은 모두 이 클래스(트레이드·훈련)를 거쳐야 다시 불러올 때 같은 상태가 된다.
        // 오프시즌이 시작된 뒤에는 리그가 시즌 밖에서 바뀌므로 저장할 수 없다 (다음 시즌 프리시즌에 저장한다)
        public SeasonSave CreateSave()
        {
            if (OffseasonStarted) throw new InvalidOperationException("cannot save a season after its offseason has started");
            EnsureNoPendingDay();   // 나눠 치르는 하루 도중에는 저장하지 않는다 (그날 경기가 반영되기 전이다)
            return new SeasonSave
            {
                Seed = Seed,
                GamesPerTeam = Options.GamesPerTeam,
                PlayoffTeamsPerConference = Options.PlayoffTeamsPerConference,
                Injuries = Options.Injuries,
                HumanTeamId = Options.HumanTeamId,
                AiCoaches = Options.AiCoaches,
                MyPlayerId = Options.MyPlayerId,
                MyGrowthPct = Options.MyGrowthPct,
                Rebirth = Rebirth,
                MyExpCarry = ToArray(Options.MyGrowthCarry),
                MyBuild = Options.MyBuild,
                MyDrills = Options.MyDrills == null ? Array.Empty<TrainingDrill>() : ToArray(Options.MyDrills),
                MyGear = ToArray(Options.MyGear),
                MyOffense = Options.MyOffense,
                MyDefense = Options.MyDefense,
                PriorImpact = PriorImpact.OrderBy(kv => kv.Key).Select(kv => new PriorImpactSave { PlayerId = kv.Key, Impact = kv.Value }).ToArray(),
                RulesVersion = Options.RulesVersion,
                TeamStyles = _styles.ToArray(),
                StartLeague = _startLeague,
                Actions = _journal.ToArray(),
                Day = Day,
                Phase = Phase,
                State = CaptureState(),
            };
        }

        // 저장 시점 상태(State)가 있으면 그대로 불러온다. 없는 옛 세이브는 시즌 시작 리그에서 출발해 저장된 결정을 같은 날에 다시 내리며 저장 시점까지 진행한다
        public static Season Restore(SeasonSave save, LeagueRules? rules)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            if (rules == null && save.StartLeague.Contracts.Length > 0)
            {
                // 규정 없이 불러오면 AI 트레이드가 꺼져 원래와 다르게 진행된다
                throw new InvalidOperationException("this save has contracts; pass the league rules it was made with");
            }
            SeasonOptions options = OptionsOf(save);
            Dictionary<int, int> prior = save.PriorImpact.ToDictionary(p => p.PlayerId, p => p.Impact);
            if (save.State != null) return RestoreState(save, options, prior, rules);

            Season season = Create(LeagueSnapshot.Restore(save.StartLeague, rules), options, save.Seed, prior);
            int next = 0;
            season._restoring = true;
            while (true)
            {
                while (next < save.Actions.Length && save.Actions[next].Day == season.Day) season.Replay(save.Actions[next++]);
                if (season.Day >= save.Day || season.Phase == SeasonPhase.Completed) break;
                season.SimulateDay();
            }
            season._restoring = false;
            if (next != save.Actions.Length || season.Day != save.Day) throw new InvalidOperationException("save file does not replay to the saved day");
            if (save.Phase != SeasonPhase.Preseason) season.Start();
            if (season.Phase != save.Phase) throw new InvalidOperationException($"save file replays to {season.Phase}, expected {save.Phase}");
            return season;
        }

        private void Replay(SeasonActionSave a)
        {
            switch (a.Kind)
            {
                case SeasonActionKind.Plan: HumanPlan = TacticPlan.ByHalf(a.FirstHalf, a.SecondHalf); break;
                case SeasonActionKind.Training: SetTraining(a.TeamId, new TrainingPlan(a.Focus, a.Intensity)); break;
                case SeasonActionKind.Trade: ExecuteTrade(new TradeProposal(a.TeamId, a.Sends, a.OtherTeamId, a.Receives)); break;
                case SeasonActionKind.LiveCard: SetHumanLiveCard(a.Card, a.Period, a.RemainingDs); break;
                case SeasonActionKind.Waive: WaivePlayer(a.PlayerId); break;
                case SeasonActionKind.Sign: SignFreeAgent(a.PlayerId); break;
                case SeasonActionKind.PlayerTraining: SetPlayerTraining(a.PlayerId, a.Focus); break;
                case SeasonActionKind.MyDrill: SetMyDrills(TrainingDrills.FromLegacy(a.Drill)); break;
                case SeasonActionKind.MyDrills: SetMyDrills(a.Drills); break;
                case SeasonActionKind.MyPlayStyle: SetMyPlayStyle(a.Offense, a.Defense); break;
                case SeasonActionKind.MyGear: SetMyGear(a.Drills); break;
                case SeasonActionKind.MySkills: SetMySkills(a.Skills); break;
                case SeasonActionKind.Starters: SetHumanStarters(a.Lineup.Length == 0 ? null : a.Lineup); break;
                case SeasonActionKind.Commands:
                {
                    var commands = new CoachCommand[a.Commands.Length];
                    for (int i = 0; i < commands.Length; i++) commands[i] = FromSave(a.Commands[i]);
                    SetHumanCommands(commands);
                    break;
                }
                default: throw new InvalidOperationException($"unknown season action {a.Kind}");
            }
        }

        private static T[] ToArray<T>(IReadOnlyList<T> items)
        {
            var copy = new T[items.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = items[i];
            return copy;
        }

        // 선수 개인 훈련 분야 (Balanced = 팀 훈련 따름). 트레이드·방출 뒤에도 그 선수에게 남는다
        public TrainingFocus PlayerTrainingOf(int playerId) =>
            _playerTraining.TryGetValue(playerId, out TrainingFocus f) ? f : TrainingFocus.Balanced;

        public void SetPlayerTraining(int playerId, TrainingFocus focus)
        {
            if (focus == TrainingFocus.Balanced) _playerTraining.Remove(playerId);
            else _playerTraining[playerId] = focus;
            _journal.Add(new SeasonActionSave { Day = Day, Kind = SeasonActionKind.PlayerTraining, PlayerId = playerId, Focus = focus });
            if (Options.IsPlayerMode && playerId == Options.MyPlayerId)
            {
                // 옛 육성 모드 세이브: 내 선수 훈련 분야를 같은 성격의 종합 훈련으로 읽는다
                Position position = League.FindPlayer(playerId)?.Primary ?? Position.SF;
                _myDrills = TrainingDrills.FromFocus(focus, Options.MyBuild, position);
            }
        }

        public TrainingPlan TrainingOf(int teamId) =>
            _trainingPlans.TryGetValue(teamId, out TrainingPlan? p) ? p : TrainingPlan.Default;

        // 시즌 중 트레이드 기록 (AI끼리 포함)
        public IReadOnlyList<string> Transactions => _transactions.ToArray();
        public IReadOnlyList<LeagueNewsItem> News => _news;

        // 선수의 현재 누적 컨디션 (bp, 10000 = 100%)
        public int ConditionOf(int playerId) => _condition.Of(playerId);

        // 부상으로 앞으로 결장할 소속 팀 경기 수 (0 = 출전 가능)
        public int InjuryGamesRemaining(int playerId) => _injuries.GamesOut(playerId);

        // 육성 모드 부상 재활 (2026-11-19): 내 선수의 남은 결장 경기를 games만큼 줄인다 (적어도 한 경기는 남는다). 내 선수만
        public void ShortenInjury(int playerId, int games)
        {
            if (playerId != Options.MyPlayerId) throw new System.ArgumentException("only the player-mode player can take rehab", nameof(playerId));
            _injuries.Shorten(playerId, games);
        }

        public IReadOnlyList<int> InjuredPlayers(int teamId) => _injuries.OutPlayers(League.Teams[teamId]);

        // 판 35 통증: 남은 경기 수 (0 = 통증 없음). 결장 없이 뛰지만 능력치가 낮아진다
        public int PainGamesLeft(int playerId) => _pains.GamesLeft(playerId);

        public IReadOnlyList<int> HurtPlayers(int teamId) => League.Teams[teamId].Roster.Where(p => _pains.GamesLeft(p.Id) > 0).Select(p => p.Id).ToList();

        // 판 35 홈·원정 강세 (규칙이 꺼진 시즌은 늘 None). 정규 시즌 순위표 전적으로 판정한다
        public HomeAwayStrength StrengthOf(int teamId) => Options.UsesHomeAwayForm ? HomeAwayForm.Of(Standings.Of(teamId)) : HomeAwayStrength.None;

        // 그 팀이 홈(atHome) 또는 원정 경기에서 받는 컨디션 변화 (bp)
        public int FormConditionBp(int teamId, bool atHome) => HomeAwayForm.ConditionDeltaBp(StrengthOf(teamId), atHome);

        // 프리시즌 → 정규 시즌 전환만 한다 (경기는 치르지 않는다)
        public void Start()
        {
            if (Phase == SeasonPhase.Preseason) Phase = SeasonPhase.RegularSeason;
        }

        public void SimulateUntil(SeasonPhase phase, Action<GameResult>? onGame = null)
        {
            if (phase >= SeasonPhase.RegularSeason) Start();
            while (Phase < phase && Phase != SeasonPhase.Completed)
            {
                foreach (GameResult r in SimulateDay()) onGame?.Invoke(r);
            }
        }

        public void SimulateToEnd(Action<GameResult>? onGame = null) => SimulateUntil(SeasonPhase.Completed, onGame);

        // 내 선수 팀 경기만 좌표를 남긴다 (경기 화면이 재생한다). 세이브를 다시 진행하는 동안에는 남기지 않는다
        private bool RecordsTrace(int homeId, int awayId) =>
            !_restoring && Options.IsPlayerMode && (HasPlayer(League.Teams[homeId], Options.MyPlayerId) || HasPlayer(League.Teams[awayId], Options.MyPlayerId));

        private void AfterPlay(GameResult result, List<int> wereOut)
        {
            _condition.ApplyGame(result);
            _injuries.AfterGame(wereOut, result);
            if (Options.UsesPlayingHurt) _pains.AfterGame(result);
            if (_myGrowth != null) GrowMyPlayer(result);
        }

        private static bool HasPlayer(Team team, int playerId) => playerId >= 0 && team.Roster.Any(p => p.Id == playerId);

        private GameResult Play(int homeId, int awayId)
        {
            var (setup, wereOut) = BuildSetup(homeId, awayId, _gameCounter++);
            GameResult result;
            int human = Options.HumanTeamId;
            if (_humanCommands != null && (homeId == human || awayId == human))
            {
                int side = homeId == human ? GameResult.HomeSide : GameResult.AwaySide;
                result = GameSimulator.SimulateWithCommands(setup, side, _humanCommands);
                _humanCommands = null;
            }
            else if (_humanLiveCard.HasValue && (homeId == human || awayId == human))
            {
                var (card, period, remainingDs) = _humanLiveCard.Value;
                int side = homeId == human ? GameResult.HomeSide : GameResult.AwaySide;
                result = GameSimulator.SimulateWithLiveCard(setup, side, card, period, remainingDs);
                _humanLiveCard = null;
            }
            else if (Options.UsesSpatialSim && !_quickDay)
            {
                result = SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = RecordsTrace(homeId, awayId) }).Result;
            }
            else
            {
                result = GameSimulator.Simulate(setup);
            }
            AfterPlay(result, wereOut);
            return result;
        }

        // ── 육성 모드 ──

        public int MyPlayerId => Options.MyPlayerId;

        // 내 선수 (리그 어디에도 없으면 null: 은퇴 처리된 뒤 등)
        public Player? MyPlayer => Options.IsPlayerMode ? League.FindPlayer(Options.MyPlayerId) : null;

        // 내 선수의 마지막 소속 팀 경기에서 쌓인 경험치와 오른 능력치
        public IReadOnlyList<RatingGain> LastGameGrowth => _lastGrowth;

        // 능력치별 지금 쌓인 경험치 (0.01 단위). 다음 시즌 SeasonOptions에 넘긴다
        public IReadOnlyList<int> MyGrowthCarry => _myGrowth?.Carry ?? Array.Empty<int>();

        // 내 선수 훈련 3칸 (TrainingDrills). 언제든 바꿀 수 있고 다음 경기부터, 바꿀 때까지 매 경기 적용된다.
        // 다음 시즌에도 이어 가려면 SeasonOptions(myDrills: MyDrills)로 넘긴다
        public IReadOnlyList<TrainingDrill> MyDrills
        {
            get
            {
                if (!Options.IsPlayerMode) throw new InvalidOperationException("this season is not in player mode");
                return _myDrills.ToArray();
            }
        }

        // 내 선수 소속 팀의 기조 (팀이 없으면 null)
        public TacticCardId StyleOf(int teamId) => _styles[teamId];

        public TacticCardId? MyTeamStyle
        {
            get
            {
                if (!Options.IsPlayerMode) return null;
                Team? team = League.Teams.FirstOrDefault(t => t.Roster.Any(p => p.Id == Options.MyPlayerId));
                return team == null ? (TacticCardId?)null : _styles[team.Id];
            }
        }

        public OffenseStyle MyOffense => _myOffense;
        public DefenseStyle MyDefense => _myDefense;

        // 환생(황금 세대) 켜기/끄기. 시즌 중에 바꿔도 되고, 이 시즌 뒤 오프시즌부터 적용된다 (경기 시뮬에는 영향 없음)
        public bool Rebirth { get; private set; }

        public void SetRebirth(bool on) => Rebirth = on;

        // 내 선수 플레이 스타일을 바꾼다. 다음 경기부터 적용 (규칙 판 5부터)
        public void SetMyPlayStyle(OffenseStyle offense, DefenseStyle defense)
        {
            if (!Options.IsPlayerMode) throw new InvalidOperationException("this season is not in player mode");
            _myOffense = offense;
            _myDefense = defense;
            _journal.Add(new SeasonActionSave { Day = Day, Kind = SeasonActionKind.MyPlayStyle, Offense = offense, Defense = defense });
        }

        public void SetMyDrills(IReadOnlyList<TrainingDrill> drills)
        {
            if (!Options.IsPlayerMode) throw new InvalidOperationException("this season is not in player mode");
            _myDrills = TrainingDrills.Dedupe(TrainingDrills.Validate(drills, nameof(drills)));   // 같은 훈련은 한 칸에만 (옛 세이브도 여기서 정리된다)
            _journal.Add(new SeasonActionSave { Day = Day, Kind = SeasonActionKind.MyDrills, Drills = _myDrills.ToArray() });
        }

        // 내 선수 스킬 전체 목록을 바꾼다 (최대 8개, 중복 없음). 다음 경기부터 효과가 있다
        public void SetMySkills(IEnumerable<SkillId> skills)
        {
            if (Options.MyPlayerId < 0) throw new InvalidOperationException("not a player-mode season");
            SkillId[] list = skills.Distinct().ToArray();
            if (list.Length > SkillCatalog.MaxCount) throw new ArgumentException($"at most {SkillCatalog.MaxCount} skills", nameof(skills));
            Player me = League.FindPlayer(Options.MyPlayerId) ?? throw new InvalidOperationException("my player is not in the league");
            League.ReplacePlayer(me.WithSkills(list));
            _journal.Add(new SeasonActionSave { Day = Day, Kind = SeasonActionKind.MySkills, Skills = list });
        }

        // 집에 놓은 훈련 도구. 그 훈련의 경험치가 25% 늘어난다 (다음 시즌에도 이어 가려면 SeasonOptions(myGear: MyGear))
        public IReadOnlyList<TrainingDrill> MyGear => _myGear.OrderBy(d => d).ToArray();

        public void SetMyGear(IEnumerable<TrainingDrill> gear)
        {
            if (!Options.IsPlayerMode) throw new InvalidOperationException("this season is not in player mode");
            _myGear = new HashSet<TrainingDrill>(gear ?? throw new ArgumentNullException(nameof(gear)));
            _journal.Add(new SeasonActionSave { Day = Day, Kind = SeasonActionKind.MyGear, Drills = MyGear.ToArray() });
        }

        private void GrowMyPlayer(GameResult result)
        {
            int myId = Options.MyPlayerId;
            int side = result.Home.Lines.Any(l => l.Player.Id == myId) ? GameResult.HomeSide
                : result.Away.Lines.Any(l => l.Player.Id == myId) ? GameResult.AwaySide : -1;
            if (side < 0)
            {
                Team? team = League.TeamOf(myId);
                if (team == null || (team.Id != result.Home.Team.Id && team.Id != result.Away.Team.Id)) return;
                side = team.Id == result.Home.Team.Id ? GameResult.HomeSide : GameResult.AwaySide; // 부상 결장 등
            }
            Player me = League.FindPlayer(myId)!;
            PlayerLine? line = result.Box(side).Lines.FirstOrDefault(l => l.Player.Id == myId);
            TacticCardId style = TeamStyle(result.Box(side).Team.Id);
            bool played = line != null && line.Played;
            if (!Options.DailyTraining)
            {
                _lastGrowth = _myGrowth!.AfterGame(League, me, style, _myDrills, played, Options.MyGrowthPct);
                return;
            }
            Remember(_myGrowth!.Add(League, me, GameGrowth.StyleExpPerGame(me, style, played, Options.MyGrowthPct, Options.RulesVersion)));
            _myGameToday = true;
        }

        // 새 규칙: 하루가 끝날 때 훈련 3칸 경험치 (겨울 훈련 휴식기는 8배). 그날 내 경기가 있었으면 지난 경기 뒤 쌓인 것을 묶어 보여 준다
        private void TrainMyPlayerToday()
        {
            Player? me = MyPlayer;
            if (me != null)
            {
                int campPct = IsWinterBreak(Day) ? GameGrowth.WinterCampPct : 100;
                Remember(_myGrowth!.Add(League, me, GameGrowth.DrillExpPerDay(me, _myDrills, campPct, Options.MyGrowthPct, _myGear, Options.AgeCurve)));
            }
            if (!_myGameToday) return;
            _lastGrowth = _sinceLastGame.Values.OrderBy(g => g.Id).ToList();
            _sinceLastGame.Clear();
            _myGameToday = false;
        }

        private void Remember(IEnumerable<RatingGain> gains)
        {
            foreach (RatingGain g in gains)
            {
                _sinceLastGame[g.Id] = _sinceLastGame.TryGetValue(g.Id, out RatingGain old)
                    ? new RatingGain(g.Id, old.ExpUnits + g.ExpUnits, old.Points + g.Points)
                    : g;
            }
        }

        // gameCounter번째 경기의 설정과 그 경기 전에 이미 빠져 있던 선수
        private (GameSetup setup, List<int> wereOut) BuildSetup(int homeId, int awayId, int gameCounter)
        {
            ulong gameSeed = Rng.Derive(Seed, GameSaltBase + (ulong)gameCounter).NextUInt32();
            Team home = League.Teams[homeId];
            Team away = League.Teams[awayId];
            var wereOut = _injuries.SittingOut(home);
            wereOut.AddRange(_injuries.SittingOut(away));

            GameSetup setup = RulesSetup(home, away, gameSeed, PlanFor(home, away), PlanFor(away, home), FormConditions(home, away), wereOut, Options.Injuries,
                IsAiCoached(home), IsAiCoached(away),
                TrainingTracker.InjuryRiskBp(TrainingOf(homeId)), TrainingTracker.InjuryRiskBp(TrainingOf(awayId)),
                homeId == Options.HumanTeamId ? _humanStarters : null, awayId == Options.HumanTeamId ? _humanStarters : null,
                playingHurt: Options.UsesPlayingHurt ? _pains.Hurt.ToList() : null);
            return (setup, wereOut);
        }

        // 경기 전 컨디션: 판 35 홈·원정 강세면 그 경기에만 ±3%p (쌓인 컨디션은 바꾸지 않는다)
        private IReadOnlyDictionary<int, int> FormConditions(Team home, Team away)
        {
            if (!Options.UsesHomeAwayForm) return _condition.View;
            int homeBp = FormConditionBp(home.Id, true), awayBp = FormConditionBp(away.Id, false);
            if (homeBp == 0 && awayBp == 0) return _condition.View;
            var adjusted = new Dictionary<int, int>();
            foreach ((Team team, int bp) in new[] { (home, homeBp), (away, awayBp) })
            {
                foreach (Player p in team.Roster)
                {
                    int now = _condition.View.TryGetValue(p.Id, out int c) ? c : Condition.Full;
                    adjusted[p.Id] = Condition.Clamp(now + bp);
                }
            }
            return adjusted;
        }

        // 친선 경기(올스타전): 지금 시즌 규칙 그대로, 두 팀 모두 AI 감독, 부상 없음, 컨디션 100%, 정해 준 선발
        internal GameSetup ExhibitionSetup(Team home, Team away, ulong seed, IReadOnlyList<int> homeStarters, IReadOnlyList<int> awayStarters) =>
            RulesSetup(home, away, seed, null, null, null, null, false, true, true, Bp.Scale, Bp.Scale, homeStarters, awayStarters, startersFirstStint: true);

        // 친선 경기를 시즌 경기와 같은 시뮬로 돌린다 (순위 · 시즌 기록 · 컨디션 · 부상에 넣지 않는다). 위치 기반 시뮬이면 좌표를 남겨 경기 화면으로 본다
        internal GameResult RunExhibition(GameSetup setup) => Options.UsesSpatialSim
            ? SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result
            : GameSimulator.Simulate(setup);

        // 규칙 판에 따라 켜는 시뮬 옵션은 정규 시즌 경기와 친선 경기가 함께 쓴다
        private GameSetup RulesSetup(Team home, Team away, ulong seed, TacticPlan? homePlan, TacticPlan? awayPlan, IReadOnlyDictionary<int, int>? conditions,
            IEnumerable<int>? unavailable, bool injuries, bool homeAi, bool awayAi, int homeRiskBp, int awayRiskBp,
            IReadOnlyList<int>? homeStarters, IReadOnlyList<int>? awayStarters, bool startersFirstStint = false, IEnumerable<int>? playingHurt = null)
        {
            return new GameSetup(home, away, seed, homePlan, awayPlan,
                conditions: conditions, unavailable: unavailable, injuries: injuries,
                homeAiCoach: homeAi, awayAiCoach: awayAi,
                homeInjuryRiskBp: homeRiskBp,
                awayInjuryRiskBp: awayRiskBp,
                homeStarters: homeStarters,
                awayStarters: awayStarters,
                roleBasedPlay: Options.RoleBasedPlay,
                blockOutOfBounds: Options.UsesPlayStyles,
                quarterlyCoaching: Options.UsesQuarterlyCoaching,
                foulManagement: Options.UsesFoulManagement,
                slumpRelief: Options.UsesSlumpRelief,
                inboundPasses: Options.UsesInboundPasses,
                spatialBalance12: Options.UsesSpatialBalance,
                lastShotsAndDeepThrees: Options.UsesLastShots,
                quarterSpread: Options.UsesQuarterSpread,
                catchFirst: Options.UsesCatchFirst,
                nbaSubs: Options.UsesCatchFirst,
                passTravel: Options.UsesPassTravel,
                lowerInjuries: Options.UsesLowerInjuries,
                reactiveDefense: Options.UsesPassTravel,
                reboundCarom: Options.UsesPassTravel,
                bodySpacing: Options.UsesPassTravel,
                inertia: Options.UsesPassTravel,
                matchups: Options.UsesPassTravel,
                shotSense: Options.UsesPassTravel,
                staminaInjuryCare: Options.UsesStaminaInjuryCare,
                tacticBalance19: Options.UsesTacticBalance,
                stoppageInbounds: Options.UsesStoppageInbounds,
                coachStyleBonus: Options.UsesCoaches,
                timeoutInbounds: Options.UsesTimeoutInbounds,
                driveFinish: Options.UsesDriveFinish,
                rimFinishRates: Options.UsesRimFinishRates,
                paintZones: Options.UsesPaintZones,
                threeBalance: Options.UsesThreeBalance,
                positionRoles: Options.UsesPositionRoles,
                heaveStats: Options.UsesHeaveStats,
                freeThrowLane: Options.UsesFreeThrowLane,
                skillMoves: Options.UsesSkillMoves,
                startersPlayFirstStint: startersFirstStint,
                playingHurt: playingHurt,
                lineupFit: Options.UsesLineupFit,
                freeThrowTouch: Options.UsesFreeThrowTouch,
                styledPlayerId: Options.UsesPlayStyles ? Options.MyPlayerId : -1,
                styledOffense: _myOffense,
                styledDefense: _myDefense);
        }

        private bool IsAiCoached(Team t) => Options.AiCoaches && t.Id != Options.HumanTeamId;

        // 사람 팀을 상대하는 AI는 사람의 지금 작전을 보고 받아칠 수 있다 (그날·팀으로 정한 seed라 경기 준비 화면이 미리 같은 답을 낸다)
        private TacticPlan PlanFor(Team team, Team opponent)
        {
            if (team.Id == Options.HumanTeamId) return HumanPlan;
            if (!Options.AiCoaches) return TacticPlan.None;
            if (Options.UsesQuarterlyCoaching) return TacticPlan.WholeGame(_styles[team.Id]);   // 2쿼터부터는 경기 중에 쿼터마다 정한다
            TacticPlan? human = opponent.Id == Options.HumanTeamId ? HumanPlan : null;
            return AiCoach.PlanFor(team, opponent, _condition.Of, id => _injuries.GamesOut(id) == 0, human, AiPlanSeed(Day, team.Id), Options.RoleBasedPlay);
        }

        // day일에 teamId 팀 AI 감독이 쓰는 seed
        public ulong AiPlanSeed(int day, int teamId) => Rng.Derive(Seed, AiPlanSalt + (ulong)day * 64 + (ulong)teamId).NextUInt32();

        private void EndDay()
        {
            _humanLiveCard = null; // 그날 우리 경기가 없었어도 다음 날로 넘기지 않는다
            _humanCommands = null;
            if (_myGrowth != null && Options.DailyTraining) TrainMyPlayerToday();
            TryAiTrade();
            TrainingWeek();
            if (Options.HealsInCamp && IsWinterBreak(Day) && (Day - WinterBreakStart) % SeasonOptions.CampHealEveryDays == 1)
            {
                _injuries.HealOneGame();
                if (Options.UsesPlayingHurt) _pains.HealOneGame();
            }
            if (Phase == SeasonPhase.RegularSeason && Day == AllStarGame.Day(this) && AllStars == null) AllStars = AllStarGame.Select(this);   // 난수를 쓰지 않는다
            Day++;
            _condition.RecoverDay();
            if (Phase == SeasonPhase.RegularSeason && _nextScheduled >= Schedule.Count) StartPlayoffs();
        }

        // 팀 기조: 사람 팀은 고른 기조(없으면 정해 둔 값), AI 팀은 로스터로 정한 카드.
        // 다음 시즌에도 TeamStyles를 SeasonOptions(teamStyles:)로 넘긴다. 규칙 판 6부터는 새 로스터로 다시 보고 차이가 작으면 유지한다
        public IReadOnlyList<TacticCardId> TeamStyles => _styles;

        public TacticCardId TeamStyle(int teamId)
        {
            if (teamId == Options.HumanTeamId && HumanStyle.HasValue) return HumanStyle.Value;
            return _styles[teamId];
        }

        // 감독 팀 기조 = 전반 첫 카드 (없으면 null)
        private TacticCardId? HumanStyle
        {
            get
            {
                IReadOnlyList<TacticCardId> cards = HumanPlan.CardsFor(1);
                return cards.Count > 0 ? cards[0] : (TacticCardId?)null;
            }
        }

        // 정규 시즌 중 매주 마지막 날 훈련 반영 (팀 순서대로)
        private void TrainingWeek()
        {
            if (Phase != SeasonPhase.RegularSeason || Day % TrainingTracker.DaysPerWeek != TrainingTracker.DaysPerWeek - 1) return;
            foreach (Team team in League.Teams)
            {
                // 판 21부터 AI 팀도 자기 기조로 훈련한다 (육성 모드 내 선수는 경기 경험치로 따로 큰다)
                TacticCardId? style = team.Id == Options.HumanTeamId ? HumanStyle
                    : Options.UsesStyleGrowth ? _styles[team.Id]
                    : (TacticCardId?)null;
                int conditionDelta = _training.Week(League, team, TrainingOf(team.Id), WeeklyFocusOf, style, Options.RulesVersion, Options.MyPlayerId);
                if (conditionDelta != 0) _condition.AdjustTeam(team, conditionDelta);
            }
        }

        // 육성 모드 내 선수는 주간 훈련 대신 경기마다 성장한다
        private TrainingFocus WeeklyFocusOf(int playerId) =>
            playerId == Options.MyPlayerId ? TrainingFocus.Balanced : PlayerTrainingOf(playerId);

        // 마감일 전까지 2주마다 AI 팀끼리 트레이드를 한 번 시도한다
        private void TryAiTrade()
        {
            if (!Options.AiCoaches || League.Rules == null) return;
            if (Phase != SeasonPhase.RegularSeason || Day > TradeDeadlineDay) return;
            if (Day % SeasonOptions.AiTradeIntervalDays != SeasonOptions.AiTradeIntervalDays / 2) return;

            string? news = AiTrades.TryOne(League, Rng.Derive(Seed, AiTradeSalt + (ulong)Day), Options.HumanTeamId, Day, _news, Options.UsesTeamFit, Options.MyPlayerId);
            if (news != null) _transactions.Add($"Day {Day}: {news}");
        }

        // 컨퍼런스 7~10위가 있으면 플레이인부터 (그동안 Playoffs는 null), 아니면 바로 1라운드
        private void StartPlayoffs()
        {
            if (Options.UsesStyleGrowth) _training.Settle(League, Rng.Derive(Seed, TrainingSettleSalt));
            Phase = SeasonPhase.Playoffs;
            if (PlayInTournament.Applies(Standings, Options.PlayoffTeamsPerConference)) PlayIn = PlayInTournament.Create(Standings);
            else Playoffs = PlayoffBracket.Create(Standings, League, Options.PlayoffTeamsPerConference);
            _nextPlayoffDay = Day + 1; // 정규 시즌 뒤 하루 휴식
        }
    }
}
