using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;

namespace Basketball.Unity.Career
{
    // Unity 화면이 보는 커리어 한 시즌: 리그·시즌·구단주 평가와 우리 팀 경기 기록.
    // 화면 코드는 이 클래스만 바꾸고, 시뮬 결과는 같은 시드면 CLI와 같다
    public sealed class CareerSession
    {
        public const int RecentGamesKept = 10;

        private readonly List<GameResult> _ourGames = new List<GameResult>();
        private readonly DataPack _pack;   // 드래프트 신인 이름
        private readonly ulong _seed;

        private CareerSession(Season season, OwnerReview owner, int teamId, DataPack pack, ulong seed)
        {
            Season = season;
            Owner = owner;
            TeamId = teamId;
            _pack = pack;
            _seed = seed;
        }

        public Season Season { get; private set; }
        public OwnerReview Owner { get; }
        public int TeamId { get; }
        public int Year { get; private set; } = 1;
        public Offseason Offseason { get; private set; }   // 시즌이 끝나고 오프시즌을 시작한 뒤에만 있다
        public League League => Season.League;
        public Team Team => League.Teams[TeamId];
        public TeamRecord Record => Season.Standings.Of(TeamId);
        public OwnerVerdict Verdict { get; private set; }

        // 최근 경기부터
        public IReadOnlyList<GameResult> RecentGames => Enumerable.Reverse(_ourGames).Take(RecentGamesKept).ToList();

        // 세션이 정해지면 그 리그의 구단 그림을 쓴다
        public string PackId
        {
            get => _packId;
            private set
            {
                _packId = value;
                LeagueArt.UseLeague(value, () => Season?.League);
            }
        }
        private string _packId = "fictional";
        public string RulesId { get; private set; } = "nba-2025-26";

        // teamAbbr가 비어 있으면 리그 첫 팀. packId·rulesId는 세이브에 남겨 불러올 때 같은 데이터를 쓰게 한다
        public static CareerSession NewCareer(DataPack pack, LeagueRules rules, string teamAbbr, ulong seed, int gamesPerTeam = 82,
            string packId = "fictional", string rulesId = "nba-2025-26")
        {
            League league = LeagueGenerator.Generate(pack, new LeagueOptions(0, rules), seed);
            UnityHistory.Attach(league, packId);   // 실제 리그: 오프시즌 실제 신인·연고 이전·확장팀
            HallOfFame.SeedLegends(league, pack);   // 실제 리그만 구단 전설이 있다
            Team mine = string.IsNullOrEmpty(teamAbbr) ? league.Teams[0] : league.Find(teamAbbr);
            Season season = Season.Create(league, new SeasonOptions(gamesPerTeam, humanTeamId: mine.Id), seed);
            var owner = new OwnerReview(mine.Id);
            owner.SetGoal(league);
            return new CareerSession(season, owner, mine.Id, pack, seed) { PackId = packId, RulesId = rulesId };
        }

        // 육성 모드에서 소속 팀 기준으로 보는 읽기 전용 화면(일정·순위)용. 이 세션으로 시즌을 진행하지 않는다
        public static CareerSession ViewOf(Season season, int teamId, DataPack pack, ulong seed, int year, string packId, string rulesId) =>
            new CareerSession(season, new OwnerReview(teamId), teamId, pack, seed) { PackId = packId, RulesId = rulesId, Year = year };

        // ── 저장·불러오기 (CLI career 세이브와 같은 모양) ──

        // 오프시즌을 시작하면 리그가 시즌 밖에서 바뀌어 저장할 수 없다 (다음 시즌 프리시즌에 저장)
        public bool CanSave => Offseason == null;

        public SaveGame ToSave()
        {
            if (!CanSave) throw new InvalidOperationException("cannot save during the offseason");
            return new SaveGame
            {
                Version = SaveGame.CurrentVersion,
                PackId = PackId,
                RulesId = RulesId,
                Season = Season.CreateSave(),
                Career = new CareerSave { HumanTeamId = TeamId, Year = Year, Seed = _seed, Owner = Owner.ToSave() },
            };
        }

        // 저장 시점 상태로 시즌을 바로 이어 간다 (상태가 없는 옛 세이브는 저장된 날까지 다시 진행한다). 최근 경기 목록은 저장하지 않아 비어 있다
        public static CareerSession FromSave(SaveGame save, DataPack pack, LeagueRules rules)
        {
            CareerSave career = save.Career ?? throw new System.IO.InvalidDataException("this save has no career");
            Season season = Season.Restore(save.Season, rules);
            UnityHistory.Attach(season.League, save.PackId);
            HallOfFame.SeedLegends(season.League, pack);   // 전설이 생기기 전의 실제 리그 세이브
            OwnerReview owner = OwnerReview.FromSave(career.Owner);
            var session = new CareerSession(season, owner, career.HumanTeamId, pack, career.Seed)
            {
                PackId = save.PackId,
                RulesId = save.RulesId,
                Year = career.Year,
            };
            if (session.IsFinished && owner.History.Count > 0) session.Verdict = owner.History[owner.History.Count - 1];
            return session;
        }

        // ── 시즌 사이 (CLI career와 같은 시드 규칙) ──

        public bool CanBeginOffseason => IsFinished && Offseason == null && !Owner.Fired;

        public void BeginOffseason()
        {
            if (!CanBeginOffseason) throw new InvalidOperationException("the season is not over, the offseason already began, or the coach was fired");
            Offseason = Offseason.Begin(Season, _pack, TeamId, _seed * 1000 + (ulong)Year);
        }

        // 오프시즌이 끝나면 다음 시즌. 작전·훈련 계획은 이어 가고 구단주 목표는 새로 정한다
        public void StartNextSeason()
        {
            if (Offseason == null || Offseason.Phase != OffseasonPhase.Complete) throw new InvalidOperationException("the offseason is not complete");
            TacticPlan plan = Season.HumanPlan;
            TrainingPlan training = Season.TrainingOf(TeamId);
            IReadOnlyList<int> starters = Season.HumanStarters;
            var playerTraining = Team.Roster.Select(p => (p.Id, Focus: Season.PlayerTrainingOf(p.Id)))
                .Where(x => x.Focus != TrainingFocus.Balanced).ToList();
            Season = Offseason.StartNextSeason(Season.Options);
            Offseason = null;
            Year++;
            Verdict = null;
            _ourGames.Clear();
            Season.HumanPlan = plan;
            Season.SetTraining(TeamId, training);
            if (starters != null) Season.SetHumanStarters(starters);
            foreach ((int id, TrainingFocus focus) in playerTraining) Season.SetPlayerTraining(id, focus);
            Owner.SetGoal(League);
        }

        public bool IsFinished => Season.Phase == SeasonPhase.Completed;

        // 정규 시즌의 다음 우리 경기 (플레이오프·시즌 종료면 null)
        public ScheduledGame? NextScheduledGame()
        {
            IReadOnlyList<ScheduledGame> schedule = Season.Schedule;
            for (int i = Season.RegularSeasonGamesPlayed; i < schedule.Count; i++)
            {
                ScheduledGame g = schedule[i];
                if (g.HomeId == TeamId || g.AwayId == TeamId) return g;
            }
            return null;
        }

        // 하루 진행. 그날 열린 우리 경기 결과(없으면 null)
        public GameResult SimulateDay()
        {
            if (IsFinished) return null;
            GameResult ours = null;
            foreach (GameResult r in Season.SimulateDay())
            {
                if (r.Home.Team.Id != TeamId && r.Away.Team.Id != TeamId) continue;
                _ourGames.Add(r);
                ours = r;
            }
            if (IsFinished && Verdict == null) Verdict = Owner.Evaluate(Season);
            return ours;
        }

        // 우리 경기가 열릴 때까지 진행 (시즌이 끝나면 null).
        // 플레이오프에서는 우리 경기가 없어도 하루만 진행한다 (탈락 뒤에도 남은 플레이오프를 한 번에 넘기지 않게)
        public GameResult PlayNextGame()
        {
            while (!IsFinished)
            {
                bool playoffs = Season.Phase == SeasonPhase.Playoffs;
                GameResult r = SimulateDay();
                if (r != null || playoffs) return r;
            }
            return null;
        }

        // 경기 보기: 정규 시즌이면 다음 경기, 플레이오프면 오늘 우리 경기가 있을 때
        public bool CanWatchNextGame =>
            !IsFinished && (Season.Phase == SeasonPhase.Playoffs ? Season.HumanGameToday() != null : NextScheduledGame() != null);

        // 우리 경기가 있는 날까지 다른 날을 진행하고, 오늘 우리 경기의 설정을 돌려준다 (경기는 아직 치르지 않는다)
        public GameSetup AdvanceToGameDay()
        {
            if (!CanWatchNextGame) throw new InvalidOperationException("there is no game to watch");
            GameSetup setup;
            while ((setup = Season.HumanGameToday()) == null) SimulateDay();
            return setup;
        }

        // 관전한 경기를 시즌에 반영한다. 관전 중 내린 지시(작전 타임·교체)를 그대로 넘겨 본 경기와 같은 결과가 나온다
        public GameResult CommitWatchedGame(IReadOnlyList<CoachCommand> commands)
        {
            if (Season.HumanGameToday() == null) throw new InvalidOperationException("no human game today");
            if (commands.Count > 0) Season.SetHumanCommands(commands);
            return SimulateDay();
        }

        public int HumanSide(GameSetup setup) => setup.Home.Id == TeamId ? GameResult.HomeSide : GameResult.AwaySide;

        public int ConferenceRank()
        {
            IReadOnlyList<TeamRecord> conf = Season.Standings.Ranked(Team.Identity.Conference);
            for (int i = 0; i < conf.Count; i++)
            {
                if (conf[i].TeamId == TeamId) return i + 1;
            }
            throw new InvalidOperationException($"team {TeamId} is not in its conference standings");
        }

        public long Payroll => CapMath.TeamSalary(League.Contracts, Team);

        // 다음 정규 시즌 상대 (없으면 null)
        public Team NextOpponent()
        {
            ScheduledGame? next = NextScheduledGame();
            if (next == null) return null;
            return League.Teams[next.Value.HomeId == TeamId ? next.Value.AwayId : next.Value.HomeId];
        }

        // 팀 기조: 매 쿼터 기본으로 쓰는 작전 카드 1장 (null = 기조 없음). 바꿀 때까지 매 경기 쓴다
        public TacticCardId? Style
        {
            get
            {
                IReadOnlyList<TacticCardId> cards = Season.HumanPlan.CardsFor(1);
                return cards.Count == 0 ? (TacticCardId?)null : cards[0];
            }
        }

        public void SetStyle(TacticCardId? card)
        {
            Season.HumanPlan = card.HasValue ? TacticPlan.WholeGame(card.Value) : TacticPlan.None;
        }

        // 선발 5명 (슬롯 0 PG ~ 4 C). 감독이 고른 선수 중 뛸 수 없는 자리는 자동으로 채운 실제 선발
        public int[] Lineup() => StartingLineup.Pick(Team.Roster, IsAvailable, Season.HumanStarters);

        public bool HasChosenStarters => Season.HumanStarters != null;

        // slot 자리에 playerId를 세운다. 다른 자리에 있던 선수면 두 자리를 맞바꾼다
        public void SetStarter(int slot, int playerId)
        {
            int[] lineup = Lineup();
            int other = Array.IndexOf(lineup, playerId);
            if (other >= 0) lineup[other] = lineup[slot];
            lineup[slot] = playerId;
            Season.SetHumanStarters(lineup);
        }

        public void AutoStarters() => Season.SetHumanStarters(null);

        // 스카우팅: 부상자를 뺀 로테이션 기준 팀 성향 (AI 감독이 카드를 고를 때 쓰는 값과 같다)
        public TeamProfile Profile(Team team) => AiCoach.Profile(team, Season.ConditionOf, IsAvailable);

        // 그 팀 AI 감독이 오늘 상태와 우리의 지금 작전으로 다음 경기에 낼 작전.
        // AI는 경기 날 우리 작전을 보고 받아치므로, 우리가 작전을 바꾸거나 경기 날 컨디션이 달라지면 바뀔 수 있다
        public TacticPlan ExpectedPlanOf(Team opponent)
        {
            if (Season.Options.UsesQuarterlyCoaching) return TacticPlan.WholeGame(Season.TeamStyle(opponent.Id));   // 팀 기조로 시작하고 2쿼터부터 경기 중에 정한다
            int day = NextScheduledGame()?.Day ?? Season.Day;
            return AiCoach.PlanFor(opponent, Team, Season.ConditionOf, IsAvailable, Season.HumanPlan, Season.AiPlanSeed(day, opponent.Id), Season.Options.RoleBasedPlay);
        }

        public bool IsAvailable(int playerId) => Season.InjuryGamesRemaining(playerId) == 0;

        private static TacticCardId[] One(TacticCardId? card) => card.HasValue ? new[] { card.Value } : Array.Empty<TacticCardId>();

        public static bool Won(GameResult r, int teamId) =>
            r.Home.Team.Id == teamId ? r.HomeScore > r.AwayScore : r.AwayScore > r.HomeScore;
    }
}
