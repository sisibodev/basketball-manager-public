using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Data;
using Basketball.Sim.Development;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Records;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;

namespace Basketball.Unity.PlayerMode
{
    // 육성 모드 한 커리어: 내 선수가 뛰는 시즌(사람 팀 없음), 지명 정보, 지난 시즌 기록, 이번 시즌 성장 추이.
    // 시즌 진행은 이 클래스만 하고, 일정·순위 같은 읽기 전용 화면에는 소속 팀 기준 TeamView를 넘긴다
    public sealed partial class PlayerCareerSession
    {
        public const int RecentGamesKept = 10;

        private readonly List<GameResult> _games = new List<GameResult>();
        private readonly DataPack _pack;
        private CareerSession _view;
        private (Season season, int team) _viewKey;

        private PlayerCareerSession(Season season, DataPack pack, ulong seed, PlayerSaveData data)
        {
            Season = season;
            _pack = pack;
            Seed = seed;
            Data = data;
            JerseyNumbers.ClearPins();
            JerseyNumbers.UseLeague(season.League);
            JerseyNumbers.Pin(season.MyPlayerId, data.Jersey);
        }

        public Season Season { get; private set; }
        public ulong Seed { get; }
        public int Year { get; private set; } = 1;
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
        public PlayerSaveData Data { get; private set; }   // 세이브 옆 파일로 남기는 화면 쪽 기록 (시즌을 처음부터 다시 하면 시즌 시작 때 모습으로 바뀐다)
        public League League => Season.League;
        public int MyId => Season.MyPlayerId;
        public Player Me => Season.MyPlayer;
        public PlayerBuild Build => Season.Options.MyBuild;
        public int Jersey => Data.Jersey;
        public bool Retired => Data.Retired;
        public CareerRecord Record => new CareerRecord { Seasons = Data.Seasons.ToList(), Retired = Data.Retired };

        // 지금 소속 팀 (-1 = 없음)
        public int TeamId => League.TeamOf(MyId)?.Id ?? -1;
        public Team Team => TeamId < 0 ? null : League.Teams[TeamId];

        public GameResult LastResult { get; private set; }
        public IReadOnlyList<RatingGain> LastGrowth { get; private set; } = Array.Empty<RatingGain>();

        // 최근 경기부터 (불러온 뒤에는 비어 있다)
        public IReadOnlyList<GameResult> RecentGames => Enumerable.Reverse(_games).Take(RecentGamesKept).ToList();

        // 일정·순위 화면용: 소속 팀 기준 읽기 전용 세션 (팀이나 시즌이 바뀌면 새로 만든다)
        public CareerSession TeamView
        {
            get
            {
                int team = Math.Max(0, TeamId);
                if (_view == null || _viewKey.season != Season || _viewKey.team != team)
                {
                    _view = CareerSession.ViewOf(Season, team, _pack, Seed, Year, PackId, RulesId);
                    _viewKey = (Season, team);
                }
                return _view;
            }
        }

        // ── 새 커리어 ──

        // 리그를 만들고 내 선수를 넣은 뒤(지명) 시즌을 만든다. 훈련은 빌드에 맞는 분야로 시작한다.
        // draftSeed: 내 선수 능력치·지명 순번·팀을 정하는 시드 (커리어마다 새로 뽑는다). 없으면 리그 시드
        public static PlayerCareerSession NewCareer(DataPack pack, LeagueRules rules, MyPlayerSpec spec, int jersey, ulong seed, int gamesPerTeam = 82,
            string packId = "fictional", string rulesId = "nba-2025-26", ulong? draftSeed = null, bool rebirth = true)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            League league = LeagueGenerator.Generate(pack, new LeagueOptions(0, rules), seed);
            UnityHistory.Attach(league, packId);   // 실제 리그: 오프시즌 실제 신인·연고 이전·확장팀
            HallOfFame.SeedLegends(league, pack);   // 실제 리그만: 구단 전설이 첫 오프시즌부터 환생 후보 (가상 리그 팩은 전설이 없어 그대로)
            // 리그(로스터)는 리그 시드로, 경기·AI·오프시즌은 커리어마다 새로 뽑은 시드로 (같은 리그 시드로 시작해도 커리어마다 다른 시즌이 펼쳐진다)
            ulong careerSeed = draftSeed ?? seed;
            PlayerEntry entry = PlayerCareer.Enter(league, spec, careerSeed);
            Season season = Season.Create(league, new SeasonOptions(gamesPerTeam: gamesPerTeam, myPlayerId: entry.Player.Id, myBuild: spec.Build,
                rulesVersion: SeasonRules.PlayerModeCurrent, rebirth: rebirth), careerSeed);
            Team team = league.Teams[entry.TeamId];
            var data = new PlayerSaveData
            {
                MyPlayerId = entry.Player.Id,
                Jersey = jersey,
                PickNumber = entry.PickNumber,
                Round = entry.Round,
                DraftTeamId = entry.TeamId,
                DraftTeamName = team.Identity.KoreanName,
                Money = MyHouse.RookieSigningBonus,
                FirstRunGuidePending = true,   // 새 커리어만: 내 선수 홈에 처음 들어오면 처음 시작 안내
            };
            var session = new PlayerCareerSession(season, pack, careerSeed, data) { PackId = packId, RulesId = rulesId };
            session.StartSeasonTracking();
            session.KeepSeasonStart();
            return session;
        }

        // ── 훈련 (바꿀 때까지 유지. 다음 시즌에도 이어 간다. 새 선수는 빌드에 맞는 종합 훈련으로 시작한다) ──

        public IReadOnlyList<TrainingDrill> Drills => Season.MyDrills;

        public void SetDrills(IReadOnlyList<TrainingDrill> drills) => Season.SetMyDrills(drills);

        // ── 환생 켜기/끄기 (다음 오프시즌부터 적용. 시즌 저장본에 남고 다음 시즌으로 이어 간다) ──

        public bool Rebirth => Season.Rebirth;

        public void SetRebirth(bool on) => Season.SetRebirth(on);

        // ── 내 스킬 (시작 3칸은 무료, 4~8번째는 돈. 돈은 옆 파일, 스킬은 시즌 기록에 남는다) ──

        public IReadOnlyList<SkillId> MySkills => Me?.Skills ?? (IReadOnlyList<SkillId>)Array.Empty<SkillId>();
        public int FreeSkillPicks => Math.Max(0, SkillCatalog.StartCount - MySkills.Count);
        public long? NextSkillPrice => SkillCatalog.PriceOfNext(MySkills.Count);
        public bool CanBuySkill(SkillId id) => !MySkills.Contains(id) && NextSkillPrice is long price && Data.Money >= price;

        public bool BuySkill(SkillId id)
        {
            if (!CanBuySkill(id)) return false;
            Data.Money -= NextSkillPrice.Value;
            Season.SetMySkills(MySkills.Append(id));
            return true;
        }

        // 스킬 교체 (디자인 P35SkillSwap): 8칸이 모두 차면 가진 스킬 하나를 빼고 없는 스킬 하나를 그 자리에 넣는다. 값은 가장 비싼 칸 값
        public static long SkillSwapPrice => SkillCatalog.Prices.Max();
        public bool SkillsFull => MySkills.Count >= SkillCatalog.MaxCount;

        public bool CanSwapSkill(SkillId remove, SkillId add) =>
            SkillsFull && MySkills.Contains(remove) && !MySkills.Contains(add) && Data.Money >= SkillSwapPrice;

        public bool SwapSkill(SkillId remove, SkillId add)
        {
            if (!CanSwapSkill(remove, add)) return false;
            Data.Money -= SkillSwapPrice;
            Season.SetMySkills(MySkills.Select(s => s == remove ? add : s).ToList());
            return true;
        }

        // ── 노화 관리 (시즌이 끝날 때까지, 28세 이상. 산 시즌 뒤 오프시즌 한 번만 내 선수 하락 × 비율. 옆 파일에 남는다) ──

        // 이번 시즌 뒤 오프시즌에 쓰일 노화 관리 (없으면 None)
        public AgingCareTier ActiveAgingCare => Data.AgingItemYear == Year ? Data.AgingItem : AgingCareTier.None;

        // 이번 시즌 뒤 오프시즌의 내 선수 하락 비율 (100 = 그대로)
        public int MyDeclinePct => AgingCare.DeclinePct(ActiveAgingCare);

        // 노화 관리를 살 수 있는 때: 28세 이상, 은퇴 전 (시즌 중 언제든)
        public bool AgingCareOpen => !Retired && Me != null && Me.Age >= AgingCare.MinAge;   // 2026-11-19 사용자: 개막 전만이 아니라 시즌이 끝날 때까지 (효과는 그 시즌 뒤 오프시즌)

        // 지금 시즌 내 연봉 (개막 전이면 곧 시작할 시즌, 시즌 마무리 전이면 방금 끝난 시즌). 노화 관리·유료 훈련 값의 기준
        public long MySalary => Season.League.Contracts.Of(MyId)?.CurrentSalary ?? 0;

        // 노화 관리 값 (곧 시작할 시즌 연봉 기준)
        public long AgingCarePrice(AgingCareTier tier) => AgingCare.Price(tier, MySalary, Season.Options.UsesAbilityRetirement);

        public bool CanBuyAgingCare(AgingCareTier tier) =>
            AgingCareOpen && tier != AgingCareTier.None && AgingCare.IsDefined(tier) && ActiveAgingCare == AgingCareTier.None && Data.Money >= AgingCarePrice(tier);

        // 이 노화 관리를 쓰면 이번 시즌 뒤 오프시즌에 내 선수가 어떻게 되나 (지금 능력치 기준. None = 관리 없이)
        public Player PreviewAging(AgingCareTier tier) =>
            Me == null ? null : Offseason.PreviewNextSeason(Season, OffseasonSeed, Me, AgingCare.DeclinePct(tier)) ?? Me;

        public bool BuyAgingCare(AgingCareTier tier)
        {
            if (!CanBuyAgingCare(tier)) return false;
            Data.Money -= AgingCarePrice(tier);
            Data.AgingItem = tier;
            Data.AgingItemYear = Year;
            return true;
        }

        // ── 오프시즌 유료 훈련 (시즌을 마무리할 때 오프시즌 전에 고른다. 기본 캠프 + 집중 영역 3곳까지, 건너뛸 수 있다) ──

        private OffseasonCampPlan _campPlan;
        private int _campYear = -1;

        // 이번 시즌 마무리 때 훈련을 골랐거나 건너뛰었다
        public bool OffseasonCampDecided => _campYear == Year;
        public OffseasonCampPlan CampPlan => OffseasonCampDecided ? _campPlan : null;

        // 시즌이 끝나면 들어올 이번 시즌 연봉 + 보너스 (마무리 전에만. 훈련비는 이 돈까지 쓸 수 있다)
        public long PendingSeasonIncome
        {
            get
            {
                if (!CanFinishSeason) return 0;
                (long salary, long bonus) = MyContractOffers.SeasonIncome(Season, MyId, IsRookie);
                return salary + bonus;
            }
        }

        public long OffseasonBudget => Data.Money + PendingSeasonIncome;

        // 유료 훈련 값 (방금 끝난 시즌 연봉 기준)
        public long CampPrice(OffseasonCampPlan plan) => plan == null ? 0 : plan.Price(MySalary);
        public long CampBasePrice => OffseasonCamp.BasePriceFor(MySalary);
        public long CampFocusPrice(CampTier tier) => OffseasonCamp.Price(tier, MySalary);

        public bool CanAffordCamp(OffseasonCampPlan plan) => plan != null && CanFinishSeason && CampPrice(plan) <= OffseasonBudget;

        public bool SetOffseasonCamp(OffseasonCampPlan plan)
        {
            if (!CanAffordCamp(plan)) return false;
            _campPlan = plan;
            _campYear = Year;
            return true;
        }

        public void SkipOffseasonCamp()
        {
            _campPlan = null;
            _campYear = Year;
        }

        // 이 훈련으로 능력치마다 받는 경험치 (0.01 단위, 지금 나이·훈련 3칸·도구 기준)
        public int[] CampExp(OffseasonCampPlan plan) =>
            Me == null ? new int[RatingIds.Count] : OffseasonCamp.Exp(Me, Drills, plan, Season.Options.MyGrowthPct, Season.MyGear.ToList(), Season.Options.AgeCurve);

        // 지난 오프시즌 유료 훈련으로 오른 능력치 (훈련하지 않았으면 비어 있다. 저장하지 않는다)
        public IReadOnlyList<RatingGain> LastCampGains { get; private set; } = Array.Empty<RatingGain>();

        // ── 환생 신인 알림 (이번 오프시즌 드래프트에 돌아온 선수. 확인하면 다시 띄우지 않는다) ──

        public string RebirthKey => $"{Year}-reborn";

        // 이번 오프시즌에 돌아온 환생 신인 모두 (판 26 황금 세대. 그 전 세이브는 RebornPlayerId 한 명)
        public IReadOnlyList<int> RebornIds => Data.RebornPlayerIds is { Length: > 0 } ids ? ids
            : Data.RebornPlayerId >= 0 ? new[] { Data.RebornPlayerId } : Array.Empty<int>();

        // 여러 명이면 알림창을 한 명씩 차례로 (2026-11-16 B안): 확인한 선수마다 "{Year}-reborn-{Id}"를 남기고, 모두 보면 RebirthKey
        public string RebirthKeyOf(int playerId) => $"{RebirthKey}-{playerId}";

        public Player PendingRebirth => Data.SeenAlerts.Contains(RebirthKey) ? null
            : RebornIds.Where(id => !Data.SeenAlerts.Contains(RebirthKeyOf(id))).Select(id => League.FindPlayer(id)).FirstOrDefault(x => x != null);

        // 지금 띄운 선수를 본 것으로 (다음 선수가 있으면 그 선수가 뜬다)
        public void SeeRebirth()
        {
            if (PendingRebirth is Player shown && !Data.SeenAlerts.Contains(RebirthKeyOf(shown.Id))) Data.SeenAlerts.Add(RebirthKeyOf(shown.Id));
            if (PendingRebirth == null && !Data.SeenAlerts.Contains(RebirthKey)) Data.SeenAlerts.Add(RebirthKey);
        }

        // 환생 신인의 지명 자리 (지난 드래프트 결과에서. 결과는 세이브에 남아 불러온 뒤에도 같다). 결과에 없으면 null
        public DraftSlot? DraftSlotOf(int playerId) => DraftSlot.Of(Data.DraftResults, playerId);

        // ── 새 시즌 팀 변화 알림 (시작 연도 실제 리그: 확장팀·연고 이전. 그 시즌 처음 홈에 한 번) ──

        public string TeamChangesKey => $"{League.SeasonNumber}-teams";

        public IReadOnlyList<TeamChange> PendingTeamChanges => Data.SeenAlerts.Contains(TeamChangesKey)
            ? (IReadOnlyList<TeamChange>)Array.Empty<TeamChange>()
            : League.TeamChanges.Where(c => c.SeasonNumber == League.SeasonNumber).ToList();

        public void SeeTeamChanges()
        {
            if (!Data.SeenAlerts.Contains(TeamChangesKey)) Data.SeenAlerts.Add(TeamChangesKey);
        }

        // ── 내 집과 훈련 도구 (집·산 도구는 옆 파일, 놓은 도구는 시즌 기록에 남는다) ──

        public int HouseLevel => Data.HouseLevel;
        public int HouseSlots => MyHouse.SlotsAt(Data.HouseLevel);
        public HouseTier NextHouse => Data.HouseLevel < MyHouse.Tiers.Count ? MyHouse.Tiers[Data.HouseLevel] : null;
        public bool CanBuyNextHouse => NextHouse != null && Data.Money >= NextHouse.Price;
        public bool HasFreeSlot => Season.MyGear.Count < HouseSlots;

        // 1년 차 안내: 계약금으로 원룸 → 훈련 도구 순서로 산다. 다 샀거나 돈이 없으면 null
        public string StarterHint
        {
            get
            {
                if (Year != 1) return null;
                if (HouseLevel == 0) return CanBuyNextHouse ? $"계약금으로 먼저 {NextHouse.Name}을 구하세요" : null;
                return Season.MyGear.Count == 0 && Data.OwnedGear.Count == 0 && Data.Money >= MyHouse.GearPrice ? "남은 계약금으로 훈련 도구를 하나 놓으세요" : null;
            }
        }

        public bool IsGearPlaced(TrainingDrill drill) => Season.MyGear.Contains(drill);
        public bool OwnsGear(TrainingDrill drill) => Data.OwnedGear.Contains(drill) || IsGearPlaced(drill);

        // 훈련 이름: 집에 도구를 놓아 경험치가 늘어나는 훈련은 뒤에 +를 붙인다
        public string DrillLabel(DrillInfo d) => IsGearPlaced(d.Id) ? d.Name + "+" : d.Name;

        public bool BuyNextHouse()
        {
            if (!CanBuyNextHouse) return false;
            Data.Money -= NextHouse.Price;
            Data.HouseLevel++;
            return true;
        }

        // 도구를 사서 바로 놓는다. 놓을 빈 칸이 없으면 살 수 없다
        public bool BuyGear(TrainingDrill drill)
        {
            if (OwnsGear(drill) || !HasFreeSlot || Data.Money < MyHouse.GearPrice) return false;
            Data.Money -= MyHouse.GearPrice;
            Data.OwnedGear.Add(drill);
            PlaceGear(drill);
            return true;
        }

        public bool PlaceGear(TrainingDrill drill)
        {
            if (!OwnsGear(drill) || IsGearPlaced(drill) || !HasFreeSlot) return false;
            Season.SetMyGear(Season.MyGear.Append(drill));
            return true;
        }

        // 나이 보정 성장 배율 (%, 150 = ×1.5)
        public int GrowthAgePct => Me == null ? 100 : GameGrowth.AgePct(Me.Age, curve: Season.Options.AgeCurve);

        // 이번 정규 시즌에 소속 팀이 남긴 경기 수
        public int RemainingGames
        {
            get
            {
                int team = TeamId;
                if (team < 0 || Season.Phase == SeasonPhase.Playoffs || IsFinished) return 0;
                int left = 0;
                for (int i = Season.RegularSeasonGamesPlayed; i < Season.Schedule.Count; i++)
                {
                    if (Season.Schedule[i].HomeId == team || Season.Schedule[i].AwayId == team) left++;
                }
                return left;
            }
        }

        // ── 진행 ──

        public bool IsFinished => Season.Phase == SeasonPhase.Completed;

        public bool InvolvesMe(GameResult r) => r.Home.Team.Id == TeamId || r.Away.Team.Id == TeamId;

        // 하루 진행. 그날 열린 소속 팀 경기 결과 (없으면 null)
        public GameResult SimulateDay()
        {
            if (IsFinished) return null;
            int team = TeamId;
            GameResult mine = null;
            bool regular = RecordKeeper.IsRegularDay(Season);
            IReadOnlyList<GameResult> results = Season.SimulateDay();
            TrackRecords(results, regular);
            foreach (GameResult r in results)
            {
                if (r.Home.Team.Id != team && r.Away.Team.Id != team) continue;
                mine = r;
            }
            if (mine != null) Remember(mine);
            return mine;
        }

        // 소속 팀 경기가 열릴 때까지 진행 (플레이오프 쉬는 날도 넘긴다).
        // 플레이오프에 못 올랐거나 탈락했으면 시즌이 끝날 때까지 진행하고 null
        public GameResult PlayNextGame()
        {
            while (!IsFinished)
            {
                if (AtWinterCamp) return null;   // 겨울 훈련 휴식기는 캠프 화면에서 진행한다
                bool regular = Season.Phase == SeasonPhase.RegularSeason;
                bool noBracket = Season.Phase == SeasonPhase.Playoffs && Season.Playoffs == null;
                GameResult r = SimulateDay();
                if (r != null) return r;
                // 정규 시즌이 끝난 날·1라운드 대진이 나온 날에는 멈춘다: 시상식·플레이오프 시작 알림을 1차전 전에 본다
                if (regular && Season.Phase == SeasonPhase.Playoffs) return null;
                if (noBracket && Season.Playoffs != null) return null;
            }
            return null;
        }

        // PlayNextGame과 같지만 소속 팀 경기가 열린 날은 그 경기만 먼저 치러 돌려준다 (나머지 경기는 뒤에서, 경기 화면을 보는 동안).
        // 경기 화면이 끝날 때 PendingGame.Finish로 그날을 마친다. 그 전에는 시즌이 그날 경기 전 그대로다 (저장하지 않는다)
        public PendingGame BeginNextGame()
        {
            while (!IsFinished)
            {
                if (AtWinterCamp) return null;
                bool regular = RecordKeeper.IsRegularDay(Season);   // 개막일(Preseason)도 정규 시즌 날
                bool noBracket = Season.Phase == SeasonPhase.Playoffs && Season.Playoffs == null;
                Season.DayInProgress day = Season.BeginDay(TeamId);
                if (day.Focus != null)
                {
                    var game = new PendingGame(this, day, regular);
                    if (day.IsFinished) game.Finish();   // 기존 시뮬로 치른 날 등: 이미 다 치렀다
                    return game;
                }
                // 소속 팀 경기가 없는 날 (BeginDay가 다 치렀다)
                TrackRecords(day.Results, regular);
                if (regular && Season.Phase == SeasonPhase.Playoffs) return null;
                if (noBracket && Season.Playoffs != null) return null;
            }
            return null;
        }

        // 그날 하루를 마치고 소속 팀 경기를 남긴다 (SimulateDay 뒤와 같다)
        internal void FinishDay(Season.DayInProgress day, bool regular)
        {
            TrackRecords(Season.FinishDay(day), regular);
            Remember(day.Focus);
        }

        // 내 선수가 부상이면 나을 때까지 진행한다. 겨울 훈련 휴식기, 정규 시즌 끝, 플레이오프 대진이 나오면 멈춘다
        public void SkipInjury()
        {
            while (!IsFinished && !AtWinterCamp && Season.InjuryGamesRemaining(MyId) > 0)
            {
                bool regular = Season.Phase == SeasonPhase.RegularSeason;
                bool noBracket = Season.Phase == SeasonPhase.Playoffs && Season.Playoffs == null;
                SimulateDay();
                if (regular && Season.Phase == SeasonPhase.Playoffs) return;
                if (noBracket && Season.Playoffs != null) return;
            }
        }

        // ── 플레이오프 알림 (시작 · 라운드 진출 · 탈락 · 우승). 확인한 알림은 세이브에 남겨 다시 띄우지 않는다 ──

        public PlayoffAlert? CurrentPlayoffAlert
        {
            get
            {
                PlayoffAlert? a = PlayoffStage();
                return a.HasValue && !Data.SeenAlerts.Contains(a.Value.Key) ? a : null;
            }
        }

        public void SeePlayoffAlert()
        {
            PlayoffAlert? a = PlayoffStage();
            if (a.HasValue && !Data.SeenAlerts.Contains(a.Value.Key)) Data.SeenAlerts.Add(a.Value.Key);
            if (a?.Kind == PlayoffAlertKind.PlayInWon && !Data.SeenAlerts.Contains($"{Year}-r0")) Data.SeenAlerts.Add($"{Year}-r0");
        }

        // ── 시즌 시상식: 정규 시즌이 끝나면 다섯 상, 우승이 정해지면 플레이오프 MVP. 확인하면 세이브에 남긴다 ──

        public string AwardsKey => $"{Year}-awards";
        public string PlayoffMvpKey => $"{Year}-pomvp";

        // 지금 보여 줄 상 (없으면 빈 목록)
        public IReadOnlyList<SeasonAward> PendingAwards
        {
            get
            {
                if (Season.Phase < SeasonPhase.Playoffs) return Array.Empty<SeasonAward>();
                if (!Data.SeenAlerts.Contains(AwardsKey)) return SeasonAwards.Ceremony(Season, IsRookie);   // 다섯 상 + 신인상 뒤 올루키 팀
                if (Data.SeenAlerts.Contains(PlayoffMvpKey)) return Array.Empty<SeasonAward>();
                SeasonAward playoffMvp = SeasonAwards.PlayoffMvp(Season);
                return playoffMvp == null ? Array.Empty<SeasonAward>() : new[] { playoffMvp };
            }
        }

        // 시상식을 봤다: 다시 띄우지 않고, 내 선수가 받은 상은 커리어 기록에 남긴다
        public void SeeAwards(IReadOnlyList<SeasonAward> awards)
        {
            if (awards.Count == 0) return;
            string key = awards[0].Kind == AwardKind.PlayoffMvp ? PlayoffMvpKey : AwardsKey;
            if (Data.SeenAlerts.Contains(key)) return;
            Data.SeenAlerts.Add(key);
            foreach (SeasonAward a in awards.Where(a => a.Kind != AwardKind.AllRookie && a.Winner?.Player.Id == MyId))
            {
                Data.Awards.Add(Supermax.AwardLabel(Year, a.Kind));   // "시즌 3 MVP" (슈퍼맥스가 다시 읽는다)
            }
            // 올루키 팀은 수상이 아니라 선정: "시즌 1 올루키 1군" (커리어 기록의 꼬리표 · 기록 줄)
            SeasonAward allRookie = awards.FirstOrDefault(a => a.Kind == AwardKind.AllRookie);
            int team = allRookie == null ? 0 : SeasonAwards.AllRookieTeamOf(allRookie, MyId);
            if (team > 0) Data.Awards.Add(AllRookieMarks.Label(team, Year));
        }

        // 이번 시즌 내 선수가 받은 정규 시즌 상 ("신인상 · MVP", 없으면 빈 문자열)
        public string MyAwardNamesThisSeason() =>
            Season.Phase < SeasonPhase.Playoffs ? "" :
            string.Join(" · ", SeasonAwards.Regular(Season, IsRookie).Where(a => a.Winner?.Player.Id == MyId).Select(a => SeasonAwards.Name(a.Kind)));

        // 신인: 내 선수는 프로 1년 차, 다른 선수는 이 리그에서 처음 뛰는 시즌 (SeasonAwards.RookieTest. 지난 시즌 기록으로 가린다)
        public bool IsRookie(Player p)
        {
            if (p.Id == MyId) return Year == 1;
            if (_rookieTest == null || _rookieTestSeason != Season || _rookieTestHistory != Season.League.SeasonHistory.Count)
            {
                _rookieTest = SeasonAwards.RookieTest(Season);
                _rookieTestSeason = Season;
                _rookieTestHistory = Season.League.SeasonHistory.Count;
            }
            return _rookieTest(p);
        }

        private Func<Player, bool> _rookieTest;
        private Season _rookieTestSeason;
        private int _rookieTestHistory;

        // 소속 팀이 올라간 마지막 라운드의 시리즈 (없으면 null = 플레이오프에 못 올랐다)
        public PlayoffSeries MyLastSeries(out int round)
        {
            round = -1;
            PlayoffSeries last = null;
            PlayoffBracket b = Season.Playoffs;
            if (b == null) return null;
            for (int r = 0; r < b.Rounds.Count; r++)
            {
                PlayoffSeries s = b.Rounds[r].FirstOrDefault(x => x.HighId == TeamId || x.LowId == TeamId);
                if (s == null) continue;
                last = s;
                round = r;
            }
            return last;
        }

        // 소속 팀의 다음 플레이인 경기 (없으면 null)
        public PlayInGame MyPlayInGame => Season.PlayIn?.Pending.FirstOrDefault(g => g.Involves(TeamId));

        // 소속 팀이 마지막으로 치른 플레이인 경기 (없으면 null)
        public PlayInGame MyLastPlayInGame => Season.PlayIn?.Games.LastOrDefault(g => g.Played && g.Involves(TeamId));

        // 플레이인 알림: 시작 → (7·8위전 패배면) 결정전으로 → 진출 또는 탈락
        private PlayoffAlert? PlayInStage()
        {
            PlayInTournament playIn = Season.PlayIn;
            if (playIn == null || TeamId < 0 || playIn.SeedOf(TeamId) == 0) return null;
            PlayInGame last = MyLastPlayInGame;
            if (last == null) return new PlayoffAlert(PlayoffAlertKind.PlayInStart, -1, $"{Year}-pi");
            if (playIn.IsEliminated(TeamId)) return new PlayoffAlert(PlayoffAlertKind.PlayInOut, -1, $"{Year}-piout");
            if (last.WinnerId == TeamId && last.Kind != PlayInKind.NineTen) return new PlayoffAlert(PlayoffAlertKind.PlayInWon, -1, $"{Year}-piwin");
            return new PlayoffAlert(PlayoffAlertKind.PlayInNext, -1, last.Kind == PlayInKind.NineTen ? $"{Year}-pi3" : $"{Year}-pi2");
        }

        private PlayoffAlert? PlayoffStage()
        {
            PlayoffAlert? playIn = PlayInStage();
            // 플레이인을 뚫은 팀은 진출 알림을 먼저 보고, 1라운드 시작 알림은 건너뛴다 (시드·상대를 이미 알렸다)
            if (playIn.HasValue && !Data.SeenAlerts.Contains(playIn.Value.Key)) return playIn;
            PlayoffBracket b = Season.Playoffs;
            if (b == null || TeamId < 0) return null;
            PlayoffSeries s = MyLastSeries(out int round);
            if (s == null) return null;
            if (b.ChampionId == TeamId) return new PlayoffAlert(PlayoffAlertKind.Champion, round, $"{Year}-champ");
            if (s.IsOver && s.WinnerId != TeamId) return new PlayoffAlert(PlayoffAlertKind.Eliminated, round, $"{Year}-out");
            // 시리즈를 이기면 바로 다음 라운드 진출을 알린다. 다음 라운드는 그 라운드 시리즈가 모두 끝나야 생겨,
            // 기다리면 다음 라운드 경기를 치른 뒤에야 알림이 뜬다
            if (s.IsOver && round + 1 < TotalRounds(b)) return new PlayoffAlert(PlayoffAlertKind.Advanced, round + 1, $"{Year}-r{round + 1}");
            return new PlayoffAlert(round == 0 ? PlayoffAlertKind.Start : PlayoffAlertKind.Advanced, round, $"{Year}-r{round}");
        }

        // 1라운드 시리즈 수로 정한 전체 라운드 수 (8개 → 4라운드)
        public static int TotalRounds(PlayoffBracket b)
        {
            int rounds = 1;
            for (int n = b.Rounds[0].Count; n > 1; n /= 2) rounds++;
            return rounds;
        }

        // ── 겨울 훈련 캠프 (정규 시즌 중간 휴식기, 훈련 경험치 8배) ──

        public bool AtWinterCamp => !IsFinished && Season.IsWinterBreak(Season.Day);

        public int CampDaysLeft => AtWinterCamp ? Season.WinterBreakEnd - Season.Day : 0;

        // 휴식기 남은 날을 모두 훈련으로 보낸다
        public void RunWinterCamp()
        {
            while (AtWinterCamp) SimulateDay();
        }

        // ── 등번호 (한 팀에서 같은 번호는 하나. 나보다 명성이 높은 동료는 번호를 지키고, 낮은 동료는 양보한다) ──
        // 명성은 OVR이 아니라 MVP·우승 같은 업적과 연차 (Records.Prestige, 2026-11-15부터. 그 전에는 OVR 비교)

        public const int JerseyCount = 100;

        public int MyPrestige => Me == null ? 0 : Prestige.Of(League, Me);

        // 내가 쓸 수 없는 번호: 나보다 명성이 같거나 높은 동료의 번호 (낮은 동료는 내 번호를 양보하고 다른 번호로 바뀐다)
        public HashSet<int> TakenNumbers()
        {
            Team team = Team;
            if (team == null) return new HashSet<int>();
            Dictionary<int, int> numbers = JerseyNumbers.Assign(team.Roster.Where(p => p.Id != MyId));
            int mine = MyPrestige;
            return new HashSet<int>(team.Roster.Where(p => p.Id != MyId && Prestige.Of(League, p) >= mine && numbers.ContainsKey(p.Id)).Select(p => numbers[p.Id]));
        }

        public bool JerseyTaken => TakenNumbers().Contains(Jersey);

        // 그 팀에서 내 번호를 쓰는 선수 (없으면 null). 나보다 명성이 낮으면 양보하므로 TakenNumbers에 들지 않는다
        public Player JerseyHolderIn(Team team)
        {
            if (team == null) return null;
            Dictionary<int, int> numbers = JerseyNumbers.Assign(team.Roster.Where(p => p.Id != MyId));
            return team.Roster.FirstOrDefault(p => p.Id != MyId && numbers.TryGetValue(p.Id, out int n) && n == Jersey);
        }

        public bool Yields(Player holder) => holder != null && Me != null && Prestige.Of(League, holder) < MyPrestige;

        // ── 계약: 이번 시즌으로 계약이 끝나면 소속팀 재계약 + 다른 팀 오퍼 ──

        private List<MyContractOffer> _offers;
        private int _offersYear;

        public bool ContractEnding => CanFinishSeason && MyContractOffers.Expiring(Season, MyId);

        public IReadOnlyList<MyContractOffer> ContractOffers
        {
            get
            {
                if (!ContractEnding) return Array.Empty<MyContractOffer>();
                if (_offers == null || _offersYear != Year)
                {
                    _offers = MyContractOffers.For(Season, MyId, Seed * 1000 + (ulong)Year + OffersSalt, IsRookie, SupermaxEligible);
                    _offersYear = Year;
                }
                return _offers;
            }
        }

        private const ulong OffersSalt = 77;

        // 슈퍼맥스: 프로 8년 차 이상(이번 시즌 포함) + 최근 3시즌 안에 MVP·올해의 수비수·파이널 MVP → 소속팀 재계약 상한이 캡의 35%
        public bool SupermaxEligible
        {
            get
            {
                if (League.Rules == null) return false;
                var seasons = Supermax.SeasonsFromLabels(Data.Awards).ToList();
                if (Supermax.WonThisSeason(Season, MyId, IsRookie)) seasons.Add(Year);   // 아직 시상식을 안 봤어도 이번 시즌 상은 센다
                return Supermax.Eligible(League.Rules, Year, seasons, Year);
            }
        }

        public void SetJersey(int number)
        {
            if (number < 0 || number >= JerseyCount) throw new ArgumentOutOfRangeException(nameof(number), number, "must be 0-99");
            if (TakenNumbers().Contains(number)) throw new InvalidOperationException($"#{number} is worn by a teammate");
            Data.Jersey = number;
            JerseyNumbers.Pin(MyId, number);
        }

        // 원래 번호와 비슷한 빈 번호: 같은 숫자가 들어간 번호를 먼저, 그다음 가까운 번호
        public IReadOnlyList<int> SuggestedNumbers(int count = 3)
        {
            HashSet<int> taken = TakenNumbers();
            string digit = (Jersey % 10).ToString();
            return Enumerable.Range(0, JerseyCount).Where(n => !taken.Contains(n) && n != Jersey)
                .OrderBy(n => n.ToString().Contains(digit) ? 0 : 1).ThenBy(n => Math.Abs(n - Jersey)).ThenBy(n => n)
                .Take(count).ToList();
        }

        // 소속 팀의 이번 플레이오프 시리즈 (진행 중이거나 막 끝난 것. 없으면 null)
        public PlayoffSeries MySeries =>
            Season.Phase != SeasonPhase.Playoffs || Season.Playoffs == null ? null
            : Season.Playoffs.CurrentRound.FirstOrDefault(s => s.HighId == TeamId || s.LowId == TeamId);

        // 플레이오프 중이고 소속 팀이 아직 탈락하지 않았다
        public bool StillInPlayoffs
        {
            get
            {
                // 플레이인 중: 1~10위 안이고 아직 안 떨어졌다 (1라운드 대진은 플레이인이 끝나야 생긴다)
                if (Season.Phase == SeasonPhase.Playoffs && Season.Playoffs == null && Season.PlayIn != null)
                {
                    PlayInTournament playIn = Season.PlayIn;
                    bool listed = Enumerable.Range(0, playIn.PoolCount).Any(p => playIn.PoolTeams(p).Contains(TeamId));
                    return listed && !playIn.IsEliminated(TeamId);
                }
                PlayoffSeries s = MySeries;
                return s != null && (!s.IsOver || s.WinnerId == TeamId);
            }
        }

        // 화면에 보일 이번 시즌 기록: 플레이오프에서 뛰었으면 플레이오프 기록, 아니면 정규 시즌 기록
        public bool ShowsPlayoffLine => (Season.Phase == SeasonPhase.Playoffs || IsFinished) && (Season.PlayoffStats.Find(MyId)?.Games ?? 0) > 0;

        public PlayerSeasonLine MySeasonLine => ShowsPlayoffLine ? Season.PlayoffStats.Find(MyId) : Season.RegularSeasonStats.Find(MyId);

        // ── 커리어·시즌 하이: 득점·리바·어시·스틸·블록·3점. 처음 몇 경기는 무엇이든 최고라 표시하지 않는다 ──

        private const int HighMinGames = 5;
        private static readonly string[] HighNames = { "득점", "리바운드", "어시스트", "스틸", "블록", "3점" };

        // 방금 경기에서 세운 기록 (이름, 값, 커리어 하이인가)
        public IReadOnlyList<(string name, int value, bool career)> LastHighs { get; private set; } = Array.Empty<(string, int, bool)>();

        // 방금 경기가 공헌도로 따져 내 최고 경기였나 (아니면 null)
        public const string CareerBestLabel = "커리어 최고 경기", SeasonBestLabel = "시즌 최고 경기";
        public string LastBestGame { get; private set; }

        private void RecordHighs(GameResult r)
        {
            var list = new List<(string, int, bool)>();
            LastBestGame = null;
            PlayerLine line = r.Home.Lines.Concat(r.Away.Lines).FirstOrDefault(l => l.Player.Id == MyId);
            if (line != null && line.Played)
            {
                int[] today = { line.Points, line.Reb, line.Ast, line.Stl, line.Blk, line.Tpm };
                if (Data.CareerHighs.Length != today.Length) Data.CareerHighs = new int[today.Length];
                if (Data.SeasonHighs.Length != today.Length) Data.SeasonHighs = new int[today.Length];
                if (Data.CareerHighGames.Length != today.Length) Data.CareerHighGames = new string[today.Length];
                TeamBox rival = r.Home.Lines.Contains(line) ? r.Away : r.Home;
                var careerSet = new List<(int kind, int previous, int value)>();   // 커리어 하이 기록장에 남길 부문
                for (int i = 0; i < today.Length; i++)
                {
                    bool career = today[i] > Data.CareerHighs[i];
                    bool season = today[i] > Data.SeasonHighs[i];
                    if (career && Data.HighGames >= HighMinGames) list.Add((HighNames[i], today[i], true));
                    else if (season && Data.SeasonGames >= HighMinGames) list.Add((HighNames[i], today[i], false));
                    if (career)
                    {
                        careerSet.Add((i, Data.CareerHighs[i], today[i]));
                        Data.CareerHighs[i] = today[i];
                        Data.CareerHighGames[i] = $"시즌 {Year} · vs {rival.Team.Identity.KoreanName}";
                    }
                    if (season) Data.SeasonHighs[i] = today[i];
                }
                CareerHighBook.Note(this, r, line, careerSet);
                int score = GameSummary.GameScoreTenths(line);
                if (score > Data.CareerBestGame && Data.HighGames >= HighMinGames) LastBestGame = CareerBestLabel;
                else if (score > Data.SeasonBestGame && Data.SeasonGames >= HighMinGames) LastBestGame = SeasonBestLabel;
                if (score > Data.CareerBestGame)
                {
                    Data.CareerBestGame = score;
                    Data.BestGame = KeptGames.Describe(this, r);
                }
                if (score > Data.SeasonBestGame) Data.SeasonBestGame = score;
                if (GameSummary.Build(r, MyId).Mvp.Player.Id == MyId) Data.SeasonGameMvps++;   // 경기 요약의 경기 MVP
                int kind = MultiDoubles.KindOf(line.DoubleDigits);
                if (kind >= 0)
                {
                    if (Data.SeasonDoubles.Length != MultiDoubles.Kinds) Data.SeasonDoubles = new int[MultiDoubles.Kinds];
                    Data.SeasonDoubles[kind]++;
                }
                Data.HighGames++;
                Data.SeasonGames++;
            }
            LastHighs = list;
        }

        private void Remember(GameResult r)
        {
            _games.Add(r);
            // 좌표 기록(경기당 약 1MB)은 다시 볼 수 있는 최근 경기에만 남긴다
            int old = _games.Count - 1 - RecentGamesKept;
            if (old >= 0) _games[old] = _games[old].WithoutTrace();
            LastResult = r;
            if (Me != null && Season.InjuryGamesRemaining(MyId) == 0) Data.RehabLeftAfter = 0;   // 부상이 끝났다: 다음 부상에 다시 재활을 살 수 있다
            RecordHighs(r);
            LastGrowth = Season.LastGameGrowth.ToList();
            if (Me != null) Data.OvrTrend.Add(Me.Ovr);
        }

        // ── NBA 기록판: 실제 NBA 기록으로 시작해 리그 선수가 넘으면 바뀐다 (정규 시즌만) ──

        public LeagueRecordBook RecordBook
        {
            get
            {
                // 시작 연도 실제 리그는 그 해 개막 전 기록이 기준값 (HistoryData.RecordsOf)
                var baseline = League.History?.RecordsOf(League.StartYear);
                if (Data.LeagueRecords == null) Data.LeagueRecords = LeagueRecordBook.Create(League.StartYear, baseline);
                else if (Data.LeagueRecords.Records == null || Data.LeagueRecords.History == null || Data.LeagueRecords.Records.Count != NbaRecords.Defs.Count)
                    Data.LeagueRecords.EnsureAll(baseline);
                if (Data.LeagueRecords.StartYear == 0) Data.LeagueRecords.StartYear = League.StartYear;
                return Data.LeagueRecords;
            }
        }

        // 그날 새로 바뀐 기록 (마지막으로 치른 날)
        public IReadOnlyList<RecordChange> LastRecordChanges { get; private set; } = Array.Empty<RecordChange>();

        private void TrackRecords(IReadOnlyList<GameResult> results, bool regular) =>
            LastRecordChanges = RecordKeeper.AfterDay(RecordBook, Season, results, regular);

        // 정규 시즌의 다음 소속 팀 경기 (없으면 null)
        public ScheduledGame? NextScheduledGame() => TeamId < 0 ? null : TeamView.NextScheduledGame();

        // 이번 시즌 오른 능력치 (점, 오른 것만 큰 순서). 시즌 시작 값은 0.01점 단위로 저장돼 있다 (옛 세이브 호환)
        public IReadOnlyList<(RatingId id, int points)> SeasonGrowth()
        {
            Player me = Me;
            if (me == null) return Array.Empty<(RatingId, int)>();
            var list = new List<(RatingId, int)>();
            for (int i = 0; i < RatingIds.Count && i < Data.SeasonStart.Length; i++)
            {
                int d = me.Ratings[(RatingId)i] - Data.SeasonStart[i] / 100;
                if (d > 0) list.Add(((RatingId)i, d));
            }
            return list.OrderByDescending(x => x.Item2).ThenBy(x => x.Item1).ToList();
        }

        private int[] SeasonStartRatings()
        {
            Player me = Me;
            return me == null ? Array.Empty<int>() : me.Ratings.ToArray().Select(v => v * 100).ToArray();
        }

        private void StartSeasonTracking()
        {
            Data.SeasonGames = 0;
            Data.SeasonBestGame = 0;
            Data.SeasonGameMvps = 0;
            Data.SeasonDoubles = new int[MultiDoubles.Kinds];
            Array.Clear(Data.SeasonHighs, 0, Data.SeasonHighs.Length);
            Data.OvrTrend.Clear();
            if (Me != null) Data.OvrTrend.Add(Me.Ovr);
            Data.SeasonStart = SeasonStartRatings();
        }

        // ── 시즌 사이 ──

        public bool CanFinishSeason => IsFinished && !Retired;

        // 이번 시즌을 마치면 은퇴한다 (다음 시즌 모습 미리 보기로: 42세가 되거나 34세+ 종합 55 미만, 오프시즌과 같은 판정).
        // 2026-11-19 사용자: 41세 시즌 뒤 FA 계약까지 하고 은퇴했다 → 시즌 마무리 때 훈련 · 계약 · 면담 없이 바로 은퇴
        public bool RetiresAfterThisSeason => CanFinishSeason && Me != null && PlayerCareer.ShouldRetire(NextSeason(Me), Season.Options.UsesAbilityRetirement);

        // 이번 시즌 뒤 오프시즌의 시드 (FinishSeason이 연다)
        private ulong OffseasonSeed => Seed * 1000 + (ulong)Year;

        // 이 선수의 다음 시즌 모습: 오프시즌 성장·노화를 미리 (규칙 판 15부터 오프시즌 결과와 같다). 미리 알 수 없으면 지금 그대로
        // 내 선수는 산 노화 관리만큼 덜 깎인 모습 (오프시즌과 같은 비율)
        public Player NextSeason(Player p) => Offseason.PreviewNextSeason(Season, OffseasonSeed, p, p.Id == MyId ? MyDeclinePct : Progression.FullDeclinePct) ?? p;

        // 끝난 시즌 기록을 남기고 오프시즌을 끝까지 진행한다 (사람 팀 없음: 모든 결정을 AI가 한다).
        // 내 선수가 은퇴할 나이·실력이면 true (다음 시즌은 만들지 않는다)
        // choice: 계약이 끝나는 시즌이면 고른 오퍼 (없으면 소속팀 재계약)
        public bool FinishSeason(MyContractOffer choice = null)
        {
            if (!CanFinishSeason) throw new InvalidOperationException("the season is not over or the player already retired");
            (long salary, long bonus) = MyContractOffers.SeasonIncome(Season, MyId, IsRookie);
            Data.Money += salary + bonus;
            Data.LastSalary = salary;
            Data.LastBonus = bonus;
            bool byChoice = RetiresByChoice;   // 작업 79: 스스로 은퇴 (남은 계약 · FA와 상관없이)
            if (RetiringThisSeason) choice = null;   // 은퇴할 시즌: 계약을 고르지 않는다
            else if (ContractEnding) choice ??= ContractOffers.FirstOrDefault(o => o.Own);
            else choice = null;
            CareerSeasonLine line = CareerSeasonLine.From(Season, MyId);
            line.GameMvps = Data.SeasonGameMvps;
            MultiDoubles.Add(line, Data.SeasonDoubles);
            Data.Seasons.Add(line);
            TeamRecord rec = TeamId >= 0 ? Season.Standings.Of(TeamId) : null;
            Data.TeamRecords.Add(rec == null ? "" : $"{rec.Wins}승 {rec.Losses}패");

            int[] beforeOffseason = Me?.Ratings.ToArray() ?? Array.Empty<int>();
            // 유료 훈련: 경험치는 고를 때 본 그대로(오프시즌 전 나이·훈련) 정하고, 오프시즌 노화 뒤에 쌓는다
            long campPrice = CampPrice(CampPlan);   // 오프시즌 계약 갱신 전 연봉(방금 끝난 시즌)으로 정한다
            OffseasonCampPlan camp = CampPlan != null && campPrice <= Data.Money ? CampPlan : null;
            int[] campExp = camp == null ? null : CampExp(camp);
            _campPlan = null;
            LastCampGains = Array.Empty<RatingGain>();
            Offseason off = Offseason.Begin(Season, _pack, -1, OffseasonSeed);
            off.SharedPool = Share.RetireeShare.Pool();   // 작업 69: 서버에서 받은 남의 은퇴 선수 (지인 빌드만, 비면 그대로)
            if (choice != null) off.ChooseMyContract(choice);
            off.MyDeclinePct = MyDeclinePct;   // 노화 관리: 이번 오프시즌 한 번만
            Data.AgingItem = AgingCareTier.None;
            FaRequest request = ThisSeasonFaRequest;   // 판 37: 감독 면담에서 정한 영입 요청 (이번 오프시즌 한 번만)
            if (request != null && Season.Options.UsesFaRequest) off.MyFaRequest = request;
            off.RunToEnd(true);
            KeepFaRequestResult(request, off.FaRequestOutcome);
            _offers = null;
            if (byChoice || off.MyPlayerShouldRetire || off.League.FindPlayer(MyId) == null)
            {
                Data.Retired = true;
                return true;
            }

            IReadOnlyList<int> carry = Season.MyGrowthCarry;
            if (campExp != null)
            {
                Data.Money -= campPrice;
                carry = OffseasonCamp.Apply(off.League, MyId, carry, campExp, out IReadOnlyList<RatingGain> campGains);
                LastCampGains = campGains;
            }

            SeasonOptions o = Season.Options;
            Season = off.StartNextSeason(new SeasonOptions(gamesPerTeam: o.GamesPerTeam, playoffTeamsPerConference: o.PlayoffTeamsPerConference,
                myPlayerId: MyId, myGrowthPct: o.MyGrowthPct, myGrowthCarry: carry, myBuild: o.MyBuild, teamStyles: Season.TeamStyles,
                myDrills: Season.MyDrills, myGear: Season.MyGear, myOffense: Season.MyOffense, myDefense: Season.MyDefense,
                rulesVersion: SeasonRules.PlayerModeCurrent, rebirth: Season.Rebirth));
            Year++;
            _games.Clear();
            LastResult = null;
            LastGrowth = Array.Empty<RatingGain>();
            LastHighs = Array.Empty<(string, int, bool)>();
            LastBestGame = null;
            Data.OffseasonNews = off.Moves.ToList();
            Data.RebornPlayerId = off.RebornRookie?.Id ?? -1;
            Data.RebornPlayerIds = off.RebornRookies.Select(r => r.Id).ToArray();   // 판 26: 함께 돌아온 신인 모두
            Data.DraftResults = off.DraftResults.ToList();
            Data.Retirements = off.Retirements.ToList();
            Data.NewsSeenDay = -1;
            StartSeasonTracking();
            Data.SeasonDrops = Drops(beforeOffseason, Me?.Ratings.ToArray() ?? Array.Empty<int>());
            KeepSeasonStart();
            return false;
        }

        // 오프시즌에 깎인 만큼 (오르거나 그대로면 0)
        public static int[] Drops(int[] before, int[] after)
        {
            var drops = new int[Math.Min(before.Length, after.Length)];
            for (int i = 0; i < drops.Length; i++) drops[i] = Math.Max(0, before[i] - after[i]);
            return drops;
        }

        // 이번 시즌 시작 때 깎인 능력치: 이번 시즌에 한 번이라도 다시 오르면 0 (오른 만큼은 SeasonGrowth가 보여 준다)
        public int SeasonDrop(RatingId id)
        {
            int i = (int)id;
            if (Me == null || i >= Data.SeasonDrops.Length || Data.SeasonDrops[i] <= 0) return 0;
            bool rose = i < Data.SeasonStart.Length && Me.Ratings[id] > Data.SeasonStart[i] / 100;
            return rose ? 0 : Data.SeasonDrops[i];
        }

        // ── 리그 소식: 시즌 중 이적은 그날 소식, 오프시즌 FA 계약은 새 시즌 전에 FA 시장 화면에서 하루씩 공개 ──

        public string FaMarketKey => $"{Year}-fa";
        public bool FaMarketPending => Data.OffseasonNews.Count > 0 && !Data.SeenAlerts.Contains(FaMarketKey);

        public void SeeFaMarket() => SeeAlert(FaMarketKey);

        // 오프시즌 드래프트 결과 (FA 시장 앞) · 은퇴 선수 (FA 시장 뒤): 새 시즌 전에 한 번씩
        public string DraftKey => $"{Year}-draft";
        public bool DraftPending => Data.DraftResults.Count > 0 && !Data.SeenAlerts.Contains(DraftKey);
        public void SeeDraft() => SeeAlert(DraftKey);

        public string RetireesKey => $"{Year}-retire";
        public bool RetireesPending => Data.Retirements.Count > 0 && !Data.SeenAlerts.Contains(RetireesKey);
        public void SeeRetirees() => SeeAlert(RetireesKey);

        private void SeeAlert(string key)
        {
            if (!Data.SeenAlerts.Contains(key)) Data.SeenAlerts.Add(key);
        }

        // 아직 안 본 이번 시즌 소식 (리그 소식 화면을 열면 본 것으로 친다)
        public IReadOnlyList<LeagueNewsItem> UnseenNews => Season.News.Where(n => n.Day > Data.NewsSeenDay).ToList();

        public void SeeNews() => Data.NewsSeenDay = Season.Day;

        // ── 저장·불러오기 ──

        // 오프시즌은 FinishSeason 안에서 끝나므로 언제든 저장할 수 있다 (은퇴한 뒤에는 저장하지 않는다)
        public bool CanSave => !Retired;

        public SaveGame ToSave()
        {
            if (!CanSave) throw new InvalidOperationException("a retired career cannot be saved");
            return new SaveGame
            {
                Version = SaveGame.CurrentVersion,
                PackId = PackId,
                RulesId = RulesId,
                Season = Season.CreateSave(),
                Career = new CareerSave { HumanTeamId = -1, Year = Year, Seed = Seed, Owner = new OwnerSave { TeamId = -1 } },
            };
        }

        // data가 없으면(옆 파일이 지워진 세이브) 지금 상태로 새로 채운다
        public static PlayerCareerSession FromSave(SaveGame save, PlayerSaveData data, DataPack pack, LeagueRules rules)
        {
            CareerSave career = save.Career ?? throw new System.IO.InvalidDataException("this save has no career");
            if (save.Season.MyPlayerId < 0) throw new System.IO.InvalidDataException("this save is not a player-mode career");
            Season season = Season.Restore(save.Season, rules);
            UnityHistory.Attach(season.League, save.PackId);
            HallOfFame.SeedLegends(season.League, pack);   // 전설이 생기기 전의 실제 리그 세이브: 다음 오프시즌부터 후보
            bool fresh = data == null || data.MyPlayerId != season.MyPlayerId;
            data = fresh ? new PlayerSaveData { MyPlayerId = season.MyPlayerId, Jersey = 0 } : data;
            var session = new PlayerCareerSession(season, pack, career.Seed, data) { PackId = save.PackId, RulesId = save.RulesId, Year = career.Year };
            if (fresh)
            {
                data.DraftTeamId = session.TeamId;
                data.DraftTeamName = session.Team?.Identity.KoreanName ?? "";
                session.StartSeasonTracking();
            }
            session.UpgradeRulesBeforeFirstGame();   // 패치로 규칙 판이 올라갔고 시즌 첫 경기 전이면 묻지 않고 새 규칙으로
            return session;
        }
    }

    // 세이브 옆(slotN.player.json)에 남기는 육성 모드 화면 기록. 시즌 시뮬 상태는 시뮬 세이브가 가진다
    // 먼저 치른 소속 팀 경기 (그날 다른 경기는 뒤에서 도는 중일 수 있다). Finish는 한 번만 그날을 마친다
    public sealed class PendingGame
    {
        private readonly PlayerCareerSession _player;
        private readonly Season.DayInProgress _day;
        private readonly bool _regular;   // 정규 시즌 날 (리그 기록판은 정규 시즌만 센다)

        internal PendingGame(PlayerCareerSession player, Season.DayInProgress day, bool regular)
        {
            _player = player;
            _day = day;
            _regular = regular;
        }

        public GameResult Result => _day.Focus;
        public bool IsFinished { get; private set; }   // 그날을 마쳐 시즌에 반영했다
        public bool OthersDone => _day.OthersDone;     // 뒤에서 돌던 다른 경기가 다 끝났다 (마칠 때 기다리지 않는다)

        public void Finish()
        {
            if (IsFinished) return;
            IsFinished = true;
            _player.FinishDay(_day, _regular);
        }
    }

    public sealed class PlayerSaveData
    {
        public int MyPlayerId { get; set; } = -1;
        public int Jersey { get; set; }
        public int PickNumber { get; set; }
        public int Round { get; set; } = 1;
        public int DraftTeamId { get; set; } = -1;
        public string DraftTeamName { get; set; } = "";
        public List<CareerSeasonLine> Seasons { get; set; } = new List<CareerSeasonLine>();
        public List<string> TeamRecords { get; set; } = new List<string>();   // Seasons와 같은 순서의 소속 팀 성적
        public bool Retired { get; set; }
        public List<int> OvrTrend { get; set; } = new List<int>();            // 이번 시즌: 시작 OVR, 그 뒤 소속 팀 경기마다
        public int[] SeasonStart { get; set; } = Array.Empty<int>();           // 이번 시즌 시작 능력치 (0.01점)
        public int[] SeasonDrops { get; set; } = Array.Empty<int>();           // 이번 시즌 직전 오프시즌에 깎인 능력치 (점, 능력치 순서. 시즌마다 새로)
        public List<string> SeenAlerts { get; set; } = new List<string>();     // 확인한 플레이오프·시상식 알림 ("2-r1", "2-awards" 같은 키)
        public List<string> Awards { get; set; } = new List<string>();         // 내 선수가 받은 상 ("시즌 1 신인상")
        public long Money { get; set; }                                         // 보유 자금 (달러). 시즌이 끝날 때 연봉 + 보너스가 들어온다
        public long LastSalary { get; set; }                                    // 지난 시즌 연봉 수입
        public long LastBonus { get; set; }                                     // 지난 시즌 보너스 (수상·우승)
        public List<LeagueNewsItem> OffseasonNews { get; set; } = new List<LeagueNewsItem>();   // 지난 오프시즌 이적 소식 (FA 시장 화면·리그 소식)
        public int NewsSeenDay { get; set; } = -1;                              // 이번 시즌 리그 소식을 몇 일차까지 봤는지
        public int HouseLevel { get; set; }                                     // 내 집 등급 (0 = 집 없음, 1 = 원룸 ...)
        public int RebornPlayerId { get; set; } = -1;                           // 이번 오프시즌 드래프트에 돌아온 환생 신인
        public int[] RebornPlayerIds { get; set; } = Array.Empty<int>();       // 판 26: 함께 돌아온 환생 신인 모두 (첫 번째 = RebornPlayerId)
        public List<DraftResult> DraftResults { get; set; } = new List<DraftResult>();     // 지난 오프시즌 드래프트 지명 (신인 드래프트 결과 화면)
        public List<RetiredPlayer> Retirements { get; set; } = new List<RetiredPlayer>();  // 지난 오프시즌 은퇴 선수 (코트를 떠나는 선수들 화면)
        public int[] CareerHighs { get; set; } = Array.Empty<int>();            // 커리어 최고 (득점·리바·어시·스틸·블록·3점)
        public int[] SeasonHighs { get; set; } = Array.Empty<int>();            // 이번 시즌 최고
        public int HighGames { get; set; }                                      // 커리어 출전 경기
        public int SeasonGames { get; set; }                                    // 이번 시즌 출전 경기
        public List<KeptGame> KeptGames { get; set; } = new List<KeptGame>();   // 명경기 보관함
        public int CareerBestGame { get; set; }                                 // 커리어 최고 공헌도 (0.1 단위)
        public KeptGame BestGame { get; set; }                                  // 그 경기의 기록 (이 기능 전의 세이브는 새 최고 경기가 나올 때까지 null)
        public string[] CareerHighGames { get; set; } = Array.Empty<string>();   // CareerHighs와 같은 순서: 그 기록이 나온 경기 ("시즌 3 · vs 보스턴"), 모르면 null
        public CareerHighEntry[] CareerHighDetails { get; set; } = Array.Empty<CareerHighEntry>();   // CareerHighs와 같은 순서: 그 하이 경기의 자세한 기록 (예전 세이브는 비었고 칸이 null일 수 있다)
        public List<KeptGame> CareerHighKept { get; set; } = new List<KeptGame>();   // 부문별 지금 하이 경기의 보관 (같은 경기는 한 번만, CareerHighBook이 관리)
        public List<CareerHighEntry> CareerHighLog { get; set; } = new List<CareerHighEntry>();   // "새로 쓴 기록" 이력 (오래된 것이 앞, 최근 CareerHighBook.MaxLog개)
        public int SeasonBestGame { get; set; }                                 // 이번 시즌 최고 공헌도 (0.1 단위)
        public int SeasonGameMvps { get; set; }                                 // 이번 시즌 받은 경기 MVP (시즌이 끝나면 시즌별 기록으로 옮긴다)
        public int[] SeasonDoubles { get; set; } = Array.Empty<int>();          // 이번 시즌 더블더블·트리플더블·쿼드러플더블 경기 (MultiDoubles 칸, 시즌이 끝나면 시즌별 기록으로)
        public List<TrainingDrill> OwnedGear { get; set; } = new List<TrainingDrill>();   // 산 훈련 도구 (놓은 것은 시즌 기록의 MyGear)
        public LeagueRecordBook LeagueRecords { get; set; }                     // NBA 기록판 (이 기능 전의 세이브는 null: 처음 열 때 실제 NBA 기록으로 시작)
        public AgingCareTier AgingItem { get; set; }                            // 산 노화 관리 (AgingItemYear 시즌 뒤 오프시즌 한 번만. 옛 세이브는 None)
        public int AgingItemYear { get; set; }                                  // 노화 관리를 산 시즌 (0 = 산 적 없음)
        public bool FirstRunGuidePending { get; set; }                          // 처음 시작 안내를 아직 안 봤다 (새 커리어만 true. 이 칸이 없는 예전 세이브는 false = 본 것)
        public List<KeptGame> AllStarGames { get; set; } = new List<KeptGame>(); // 시즌마다 올스타전 한 판 (처음 볼 때 치르고 남긴다. 예전 세이브는 빈 목록)
        public int RehabYear { get; set; }                                       // 부상 재활을 산 시즌 (0 = 없음)
        public int RehabLeftAfter { get; set; }                                  // 재활 뒤 남았던 결장 경기 (이 부상이 끝나면 0)
        public FaRequest FaRequest { get; set; }                                 // 판 37 감독 면담에서 정한 영입 요청 (FaMeetingYear 시즌 뒤 오프시즌 한 번만, 요청 안 함이면 null)
        public int FaMeetingYear { get; set; }                                   // 감독 면담을 마친 시즌 (0 = 없음)
        public int RetireAskYear { get; set; }                                   // 작업 79: 은퇴 창을 연 시즌 (고르기 전에 저장해도 다시 뜬다, 0 = 없음)
        public int RetireChoiceYear { get; set; }                                // 은퇴 창에서 고른 시즌 (0 = 없음)
        public bool RetireByChoice { get; set; }                                 // 그 시즌에 은퇴를 골랐다
        public FaRequest LastFaRequest { get; set; }                             // 지난 오프시즌에 전한 요청 (FA 시장 화면의 "내 영입 요청" 칸)
        public FaRequestOutcome LastFaOutcome { get; set; }                      // 그 결과 (요청이 없었거나 팀을 옮겼으면 null)
        public byte[] SeasonStartPack { get; set; } = Array.Empty<byte>();       // 이번 시즌 시작 때 이 기록 (메시지팩, 이 칸은 비움). 규칙이 바뀌어 시즌을 처음부터 다시 할 때 (2026-11-17 전 세이브는 빈 배열)
    }

    public enum PlayoffAlertKind
    {
        Start,       // 플레이오프 시작 (1라운드)
        Advanced,    // 다음 라운드 진출
        Eliminated,  // 탈락
        Champion,    // 우승
        PlayInStart, // 플레이인 시작
        PlayInNext,  // 플레이인 다음 경기로 (7·8위전 패배 또는 9·10위전 승리 → 결정전)
        PlayInWon,   // 플레이인 통과 (7·8번 시드)
        PlayInOut,   // 플레이인 탈락
    }

    // 지금 띄울 플레이오프 알림. Round = 소속 팀이 올라간(또는 탈락한) 라운드 (0부터), Key = 확인했는지 남기는 이름
    public readonly struct PlayoffAlert
    {
        public PlayoffAlert(PlayoffAlertKind kind, int round, string key)
        {
            Kind = kind;
            Round = round;
            Key = key;
        }

        public PlayoffAlertKind Kind { get; }
        public int Round { get; }
        public string Key { get; }
    }
}
