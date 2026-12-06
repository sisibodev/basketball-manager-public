using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Development;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Sim.Offseasons
{
    public enum OffseasonPhase
    {
        TeamOptions, // 다음 시즌 옵션 결정 → 계약 만료 선수 FA로
        Draft,
        FreeAgency,
        RosterCuts,  // 13~15명 맞추기 → 성장·노화
        Complete,
    }

    public readonly struct AdvanceResult
    {
        public AdvanceResult(bool moved, string? waitingFor)
        {
            Moved = moved;
            WaitingFor = waitingFor;
        }

        public bool Moved { get; }
        public string? WaitingFor { get; } // 사람 팀의 결정이 필요하면 그 내용
    }

    // 시즌 사이의 오프시즌 전체. 단계마다 Advance()로 진행하고, 사람이 맡은 팀(humanTeamId)의 결정이 필요하면 멈춘다.
    // humanTeamId = -1이면 모든 팀을 AI가 처리한다
    public sealed class Offseason
    {
        private const ulong DraftOrderSalt = 11;
        private const ulong DraftClassSalt = 12;
        private const ulong FreeAgencySalt = 13;
        private const ulong CutsSalt = 14;
        private const ulong ProgressionSalt = 15;
        private const ulong NextSeasonSalt = 16;
        private const ulong RebirthSalt = 17;
        private const ulong SharedDraftSalt = 19;   // 작업 69 서버 선수 (18은 은퇴 뒤 채우기)

        private readonly Season _season;
        private readonly DataPack _names;
        private readonly ulong _seed;
        private readonly List<string> _news = new List<string>();
        private readonly List<OptionDecision> _options;
        private List<FreeAgentInfo> _expired = new List<FreeAgentInfo>();

        private Offseason(Season season, DataPack names, int humanTeamId, ulong seed)
        {
            _season = season;
            _names = names;
            _seed = seed;
            HumanTeamId = humanTeamId;
            _myTeamAtStart = MyPlayerId >= 0 ? season.League.TeamOf(MyPlayerId)?.Id ?? -1 : -1;
            if (season.Options.RetiresBeforeFreeAgency)
            {
                // 판 20: 지난 시즌 기록을 남긴 뒤, 옵션·FA 전에 노장 은퇴를 정한다 (은퇴할 선수는 옵션·FA 시장에 나오지 않는다)
                HallOfFame.RecordSeason(League, season);
                SeasonHistoryBook.Record(League, season);
                RetireVeterans(NextSeasonAgeOffset);
                if (season.Options.UsesCoachChanges) Coaching.CoachChanges.Review(League, season, _seed, humanTeamId, _news);   // 판 25: 지난 시즌의 팀 방향으로 평가
                if (season.Options.UsesFranchiseStars) TeamDirections.Refresh(League, MyPlayerId);   // 판 23: 이번 오프시즌·다음 시즌의 팀 방향
                _options = ContractRollover.PendingOptions(League);
            }
            else
            {
                _options = ContractRollover.PendingOptions(League);
                HallOfFame.RecordSeason(League, season);
                SeasonHistoryBook.Record(League, season);
            }
            foreach (OptionDecision d in _options)
            {
                // 플레이어 옵션은 선수가, AI 팀의 팀 옵션은 AI가 바로 정한다. 사람 팀의 팀 옵션만 기다린다
                if (d.Kind == ContractOption.Player || d.TeamId != humanTeamId) d.Exercised = ContractRollover.AutoExercise(d, Rules);
                if (d.Kind == ContractOption.Team && d.Player.Id == season.Options.MyPlayerId) d.Exercised = true; // 내 선수는 팀이 내보내지 않는다
            }
        }

        private const ulong PlayerProgressionSalt = 1UL << 32;   // + 선수 Id (다른 소금과 겹치지 않게)

        private static Rng PlayerRng(ulong seed, int playerId) => Rng.Derive(seed, PlayerProgressionSalt + (ulong)playerId);

        // 끝난 시즌 뒤 seed로 열 오프시즌에서 이 선수가 성장·노화한 모습. 규칙 판 15 전 시즌이면 미리 알 수 없어 null.
        // 오프시즌 중 능력치를 바꾸는 단계는 성장뿐이라 그대로 맞는다 (은퇴는 따로)
        // myDeclinePct: 내 선수 노화 하락 비율 (노화 관리 아이템, 오프시즌의 MyDeclinePct와 같게 넘긴다)
        public static Player? PreviewNextSeason(Season completed, ulong seed, Player p, int myDeclinePct = Progression.FullDeclinePct)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (!completed.Options.UsesCatchFirst) return null;
            bool mine = p.Id == completed.Options.MyPlayerId;
            return Progression.Develop(p, PlayerRng(seed, p.Id), ageGrowth: !mine, declinePct: mine ? myDeclinePct : Progression.FullDeclinePct,
                gentleAging: completed.Options.UsesAbilityRetirement, steepOldAge: completed.Options.UsesDraftRookies,
                steeperOldAge: completed.Options.UsesSteeperOldAge, npcGrowth: completed.Options.UsesNpcGrowth);
        }

        // 육성 모드 내 선수의 이번 오프시즌 노화 하락 비율 (100 = 그대로). 성장·노화 단계 전에 정한다
        public int MyDeclinePct
        {
            get => _myDeclinePct;
            set
            {
                if (value < 0 || value > Progression.FullDeclinePct) throw new ArgumentOutOfRangeException(nameof(value), value, "must be 0-100");
                if (Phase == OffseasonPhase.Complete) throw new InvalidOperationException("the offseason is already over");
                _myDeclinePct = value;
            }
        }

        private int _myDeclinePct = Progression.FullDeclinePct;

        // 판 37: 육성 모드 내 선수의 FA 영입 요청 (감독 면담에서 정한 것, 없으면 null). FA 시장이 열리기 전에 넣는다
        public PlayerMode.FaRequest? MyFaRequest
        {
            get => _myFaRequest;
            set
            {
                if (Phase == OffseasonPhase.FreeAgency || Phase == OffseasonPhase.RosterCuts || Phase == OffseasonPhase.Complete)
                {
                    throw new InvalidOperationException("free agency has already opened");
                }
                _myFaRequest = value;
            }
        }

        private PlayerMode.FaRequest? _myFaRequest;
        private readonly int _myTeamAtStart;   // 시즌이 끝났을 때 내 선수 팀 (요청은 그 팀에 남을 때만)

        private Contract? _myContractBeforeCut;   // 판 39: 연봉 양보 전 내 계약 (돌려줄 때 쓴다)
        private long _myCut;

        // 판 39: 다음 시즌 내 연봉(첫해)을 pct% 깎는다 (나머지 해는 그대로). 0이면 아무것도 안 한다
        private void CutMySalary(int pct)
        {
            if (pct <= 0) return;
            if (!FaRequests.SalaryCuts.Contains(pct)) throw new ArgumentOutOfRangeException(nameof(pct), pct, "salary cut must be 10, 20 or 30");
            Contract? c = League.Contracts.Of(MyPlayerId);
            if (c == null || c.YearsRemaining == 0) return;
            long first = c.Salaries[0];
            long cut = Contract.RoundToThousand(first * pct / 100);
            long min = Finance.CapMath.MinSalary(Rules, League.FindPlayer(MyPlayerId)?.YearsPro ?? 0);
            cut = Math.Min(cut, Math.Max(0, first - min));
            if (cut <= 0) return;
            var salaries = c.Salaries.ToArray();
            salaries[0] = first - cut;
            _myContractBeforeCut = c;
            _myCut = cut;
            League.Contracts.Set(MyPlayerId, new Contract(salaries, c.Kind, c.FinalYearOption), League.Contracts.SeasonsWithTeam(MyPlayerId));
        }

        private void ReturnMyCutIfFailed()
        {
            if (_myContractBeforeCut == null) return;
            FaRequestOutcome? o = Market?.RequestOutcome;
            bool got = o != null && (o.State == FaRequestState.Success || o.State == FaRequestState.Similar);
            if (got) return;
            League.Contracts.Set(MyPlayerId, _myContractBeforeCut, League.Contracts.SeasonsWithTeam(MyPlayerId));
            _cutReturned = true;
        }

        private bool _cutReturned;

        // 판 37: 영입 요청 결과 (요청이 없었거나 시장이 아직이면 null)
        public PlayerMode.FaRequestOutcome? FaRequestOutcome
        {
            get
            {
                FaRequestOutcome? o = Market?.IsOver == true ? Market.RequestOutcome : null;
                if (o != null) o.CutReturned = _cutReturned;
                return o;
            }
        }

        public static Offseason Begin(Season completed, DataPack names, int humanTeamId, ulong seed)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (names == null) throw new ArgumentNullException(nameof(names));
            if (completed.Phase != SeasonPhase.Completed) throw new InvalidOperationException("the season is not completed yet");
            if (completed.League.Rules == null) throw new InvalidOperationException("the league has no salary cap rules");
            if (completed.OffseasonStarted) throw new InvalidOperationException("an offseason was already started for this season");
            if (humanTeamId < -1 || humanTeamId >= completed.League.Teams.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(humanTeamId), humanTeamId, "must be a team id or -1");
            }
            completed.OffseasonStarted = true; // 같은 시즌으로 두 번 계약을 넘기지 않게
            return new Offseason(completed, names, humanTeamId, seed);
        }

        public League League => _season.League;
        private LeagueRules Rules => League.Rules!;
        public int HumanTeamId { get; }
        public OffseasonPhase Phase { get; private set; } = OffseasonPhase.TeamOptions;
        public IReadOnlyList<string> News => _news;
        // 오프시즌 이적 소식 (Day = 내 계약 0, FA 시장 라운드 순서, 끝까지 남은 내 선수 계약은 마지막)
        public IReadOnlyList<Seasons.LeagueNewsItem> Moves => _moves;
        private readonly List<Seasons.LeagueNewsItem> _moves = new List<Seasons.LeagueNewsItem>();

        // 육성 모드 내 선수 (-1 = 감독 모드). 시즌 옵션에서 가져온다
        public int MyPlayerId => _season.Options.MyPlayerId;

        // 이번 오프시즌 성장·노화 뒤 내 선수가 은퇴할 나이·실력이 됐는지 (RosterCuts 단계가 끝나야 정해진다)
        public bool MyPlayerShouldRetire { get; private set; }
        public Player? RebornRookie { get; private set; }   // 이번 드래프트에 돌아온 환생 신인 (없으면 null. 여럿이면 첫 번째)
        public IReadOnlyList<Player> RebornRookies { get; private set; } = Array.Empty<Player>();   // 판 26: 함께 돌아온 환생 신인 모두
        // 작업 69: 서버에서 받은 다른 사람의 은퇴 선수 (드래프트 전에 넣는다. 비어 있으면 아무것도 바뀌지 않는다)와 이번 드래프트에 나온 선수
        public SharedRetireePool SharedPool { get; set; } = SharedRetireePool.Empty;
        public Player? SharedRookie { get; private set; }
        public DraftBoard? Draft { get; private set; }
        public FreeAgencyMarket? Market { get; private set; }

        // 사람 팀이 정해야 하는 팀 옵션
        public IReadOnlyList<OptionDecision> HumanTeamOptions =>
            _options.Where(o => o.TeamId == HumanTeamId && o.Kind == ContractOption.Team).ToList();

        public bool IsHumanOnTheClock => Phase == OffseasonPhase.Draft && Draft?.Current?.TeamId == HumanTeamId;

        public void DecideTeamOption(int playerId, bool exercise)
        {
            RequirePhase(OffseasonPhase.TeamOptions);
            OptionDecision d = HumanTeamOptions.FirstOrDefault(o => o.Player.Id == playerId)
                ?? throw new ArgumentException($"no pending team option for player {playerId}");
            d.Exercised = exercise;
        }

        public void HumanPick(int playerId)
        {
            if (!IsHumanOnTheClock) throw new InvalidOperationException("your team is not on the clock");
            RecordPick(DraftEngine.MakePick(League, Draft!, playerId, _news));
        }

        // ── 오프시즌 결과 (화면용 기록. 시뮬레이션 결과는 바꾸지 않는다) ──

        // 이번 드래프트 지명 순서대로. 오프시즌이 끝나면 성장·노화 뒤 모습으로 갱신된다
        public IReadOnlyList<DraftResult> DraftResults => _draftResults;
        private List<DraftResult> _draftResults = new List<DraftResult>();

        // 이번 오프시즌 은퇴 선수 (계약 중인 노장 → 계약 없는 선수 순, 각각 Id 순). 내 선수의 은퇴는 들지 않는다
        public IReadOnlyList<RetiredPlayer> Retirements => _retirements;
        private readonly List<RetiredPlayer> _retirements = new List<RetiredPlayer>();

        private void RecordPick((DraftPick pick, Player player) made)
        {
            HallEntry? from = RebornRookies.Any(r => r.Id == made.player.Id)
                ? League.HallOfFame.LastOrDefault(e => e.Reborn && e.FirstName == made.player.FirstName && e.LastName == made.player.LastName)
                : null;
            _draftResults.Add(DraftResult.Of(made.pick, made.player, from));
        }

        // 성장·노화가 끝난 뒤 지명 선수의 지금 모습으로 (리그에서 사라진 선수는 지명 때 그대로)
        private void RefreshDraftResults() =>
            _draftResults = _draftResults.Select(r => League.FindPlayer(r.PlayerId) is Player p ? r.With(p) : r).ToList();

        public SigningCheck Offer(int playerId, long firstYear, int years)
        {
            RequireHuman();
            RequirePhase(OffseasonPhase.FreeAgency);
            return Market!.Offer(HumanTeamId, playerId, firstYear, years);
        }

        // 웨이브 (FA·로스터 정리 단계). 남은 연봉은 데드 머니로 남는다
        public void Waive(int playerId)
        {
            RequireHuman();
            if (Phase != OffseasonPhase.FreeAgency && Phase != OffseasonPhase.RosterCuts)
            {
                throw new InvalidOperationException("players can be waived during free agency or roster cuts");
            }
            Player p = RosterCuts.Waive(League, League.Teams[HumanTeamId], playerId, _news);
            if (Phase == OffseasonPhase.FreeAgency) Market!.AddAgent(FreeAgentPricing.Unattached(p, Rules));
        }

        // 로스터 정리 단계: 남은 FA를 최소 연봉 1년으로 바로 영입 (13명을 채우는 용도)
        public void SignMinimum(int playerId)
        {
            RequireHuman();
            RequirePhase(OffseasonPhase.RosterCuts);
            Team team = League.Teams[HumanTeamId];
            if (team.Roster.Count >= Rules.MaxRoster) throw new InvalidOperationException($"roster is already at {Rules.MaxRoster}");
            if (!League.FreeAgents.Any(p => p.Id == playerId)) throw new ArgumentException($"player {playerId} is not a free agent");

            Player signing = League.RemoveFreeAgent(playerId);
            team.Add(signing);
            League.Contracts.Set(signing.Id, new Contract(new[] { CapMath.MinSalary(Rules, signing.YearsPro) }, ContractKind.Minimum), 0);
            _news.Add($"{team.Identity.Abbr} signed {signing.Name} to a 1-year minimum");
        }

        // 다음 단계(또는 FA 한 라운드)로. decideForHuman = true면 사람 팀의 남은 결정을 AI가 대신한다
        public AdvanceResult Advance(bool decideForHuman = false)
        {
            switch (Phase)
            {
                case OffseasonPhase.TeamOptions: return FinishOptions(decideForHuman);
                case OffseasonPhase.Draft: return RunDraft(decideForHuman);
                case OffseasonPhase.FreeAgency: return RunFreeAgencyRound();
                case OffseasonPhase.RosterCuts: return FinishRosterCuts(decideForHuman);
                default: return new AdvanceResult(false, null);
            }
        }

        public void RunToEnd(bool decideForHuman = true)
        {
            while (Phase != OffseasonPhase.Complete)
            {
                AdvanceResult r = Advance(decideForHuman);
                if (!r.Moved) throw new InvalidOperationException("offseason is stuck: " + r.WaitingFor);
            }
        }

        public Season StartNextSeason(SeasonOptions options)
        {
            RequirePhase(OffseasonPhase.Complete);
            return Season.Create(League, options, Rng.Derive(_seed, NextSeasonSalt).NextUInt32(), SeasonAwards.QualifiedImpact(_season));
        }

        private AdvanceResult FinishOptions(bool decideForHuman)
        {
            var undecided = _options.Where(o => o.Exercised == null).ToList();
            if (undecided.Count > 0 && !decideForHuman)
            {
                return Wait("decide team options: " + string.Join(", ", undecided.Select(o => o.Player.Name)));
            }
            foreach (OptionDecision d in undecided) d.Exercised = ContractRollover.AutoExercise(d, Rules);

            // 판 23: 계약이 넘어가기 전(아직 로스터에 있을 때) 팀마다 프랜차이즈 스타를 정해 둔다
            Dictionary<int, List<(int id, string label)>>? stars = _season.Options.UsesFranchiseStars ? FranchiseStarIds() : null;
            _expired = ContractRollover.Apply(League, _options, _news, id => Morale.Of(_season, id), _season.Options.UsesAbilityRetirement);
            SignMyChoice();
            if (stars != null) KeepFranchiseStars(stars);
            var picks = DraftEngine.BuildOrder(_season, Rules, Rng.Derive(_seed, DraftOrderSalt), _news);
            // 시작 연도 실제 리그: 그 해(시즌이 끝난 해) 실제 신인 (2026-11-15). 자료가 없는 해(2027~)는 생성 신인
            IReadOnlyList<HistoryRookie> real = League.History?.DraftOf(League.CurrentYear + 1) ?? Array.Empty<HistoryRookie>();
            Dictionary<int, int>? realPicks = null;
            var prospects = real.Count > 0
                ? HistoryDraft.Prospects(League, real, _names, Rng.Derive(_seed, DraftClassSalt), picks.Count, out realPicks)
                : DraftClass.Generate(League, _names, Rng.Derive(_seed, DraftClassSalt), picks.Count);
            if (!_season.Rebirth)
            {
                RebornRookies = Array.Empty<Player>();   // 환생 꺼짐: 환생 신인 없음, 환생 카운터도 그대로 둔다
            }
            else if (_season.Options.UsesGoldenGenerations)
            {
                RebornRookies = HallOfFame.TryGoldenGeneration(League, prospects, Rng.Derive(_seed, RebirthSalt));   // 판 26: 황금 세대
            }
            else
            {
                Player? one = HallOfFame.TryRebirth(League, prospects, Rng.Derive(_seed, RebirthSalt), pity: _season.Options.UsesRebirthPity);
                RebornRookies = one == null ? Array.Empty<Player>() : new[] { one };
            }
            RebornRookie = RebornRookies.FirstOrDefault();
            foreach (Player r in RebornRookies) _news.Add($"Legend returns as a rookie: {r.Name}");
            SharedRookie = SharedDraft.TryDraft(League, prospects, SharedPool ?? SharedRetireePool.Empty, Rng.Derive(_seed, SharedDraftSalt));
            if (SharedRookie != null) _news.Add($"Shared retiree joins the draft: {SharedRookie.Name}");
            Draft = new DraftBoard(picks, prospects, realPicks);
            Phase = OffseasonPhase.Draft;
            return Moved();
        }

        private AdvanceResult RunDraft(bool decideForHuman)
        {
            DraftBoard board = Draft!;
            TeamFitContext? fit = _season.Options.UsesTeamFit ? TeamFit.For(League, MyPlayerId) : null;   // 판 24
            while (!board.IsComplete)
            {
                Team team = League.Teams[board.Current!.TeamId];
                if (team.Id == HumanTeamId && !decideForHuman) return Wait($"your pick: #{board.Current.Number}");
                int choice = board.FollowsRealOrder ? DraftEngine.RealOrderChoice(board) : DraftEngine.AiChoice(team, board, fit);
                RecordPick(DraftEngine.MakePick(League, board, choice, _news));
            }
            OpenFreeAgency(board.TakeUndrafted());
            return Moved();
        }

        private void OpenFreeAgency(List<Player> undrafted)
        {
            foreach (Player p in undrafted) League.AddFreeAgent(p);
            var expiredIds = new HashSet<int>(_expired.Select(a => a.Player.Id));
            var agents = new List<FreeAgentInfo>(_expired);
            foreach (Player p in League.FreeAgents)
            {
                if (!expiredIds.Contains(p.Id)) agents.Add(FreeAgentPricing.Unattached(p, Rules));
            }
            Market = new FreeAgencyMarket(League, agents, HumanTeamId, _moves, _season.Options.UsesTeamFit, MyPlayerId);
            // 판 37: 내 선수의 영입 요청 (내 선수가 시즌 끝 팀에 남았을 때만 그 팀이 낸다. 다른 팀으로 옮겼으면 요청은 없던 것으로)
            if (MyFaRequest != null && _season.Options.UsesFaRequest && League.TeamOf(MyPlayerId) is Team mine && mine.Id == _myTeamAtStart)
            {
                if (_season.Options.UsesFaBoost) CutMySalary(MyFaRequest.SalaryCutPct);   // 판 39: 내 연봉 양보 (팀 연봉이 내려간 뒤 예산을 잰다)
                Market.SetRequest(mine.Id, MyFaRequest, _season.Options.UsesFaRequestExceptions,
                    _season.Options.UsesFaBoost && FaRequests.RingChaseTeam(League, mine.Id, MyPlayerId), _myCut);
            }
            Phase = OffseasonPhase.FreeAgency;
            _news.Add($"Free agency opens with {agents.Count} players");
        }

        private AdvanceResult RunFreeAgencyRound()
        {
            FreeAgencyMarket market = Market!;
            market.MakeAiOffers(Rng.Derive(_seed, FreeAgencySalt + (ulong)(market.Round * 100)));
            market.ResolveRound(_news);
            if (market.IsOver)
            {
                ReturnMyCutIfFailed();   // 판 39: 영입에 실패했으면 깎은 연봉을 돌려준다
                Phase = OffseasonPhase.RosterCuts;
            }
            return Moved();
        }

        private AdvanceResult FinishRosterCuts(bool decideForHuman)
        {
            if (HumanTeamId >= 0 && !decideForHuman)
            {
                int n = League.Teams[HumanTeamId].Roster.Count;
                if (n > Rules.MaxRoster) return Wait($"roster has {n} players: waive down to {Rules.MaxRoster}");
                if (n < Rules.MinRoster) return Wait($"roster has {n} players: sign free agents to minimum deals up to {Rules.MinRoster} (or let AI fill)");
            }

            Rng cuts = Rng.Derive(_seed, CutsSalt);
            SignMyPlayerIfUnsigned();
            foreach (Team t in League.Teams) RosterCuts.Fix(League, t, _names, cuts, _news, MyPlayerId);
            DevelopAll();
            RefreshDraftResults();
            League.SeasonNumber++;
            // 시작 연도 실제 리그: 다음 시즌 실제 팀 목록에 맞춘다 (연고 이전·확장팀). 새 팀은 로스터를 채운다
            int teamsBefore = League.Teams.Count;
            HistoryTransitions.Apply(League, MyPlayerId, _news);
            // 확장 드래프트로 선수를 내준 팀까지 인원을 다시 맞춘다 (확장팀이 들어온 해만)
            if (League.Teams.Count > teamsBefore)
            {
                foreach (Team t in League.Teams) RosterCuts.Fix(League, t, _names, cuts, _news, MyPlayerId);
            }
            Phase = OffseasonPhase.Complete;
            return Moved();
        }

        // 로스터와 FA 풀의 모든 선수가 한 살 먹고 성장·노화한다 (Id 순으로 처리해 결정론 유지)
        // 규칙 판 15부터는 선수마다 따로 굴린다 (그래서 오프시즌 전에 PreviewNextSeason으로 똑같이 미리 볼 수 있다)
        private void DevelopAll()
        {
            var rng = Rng.Derive(_seed, ProgressionSalt);
            bool perPlayer = _season.Options.UsesCatchFirst;
            var everyone = League.Teams.SelectMany(t => t.Roster).Concat(League.FreeAgents).OrderBy(p => p.Id).ToList();
            foreach (Player p in everyone)
            {
                bool mine = p.Id == MyPlayerId;
                League.ReplacePlayer(Progression.Develop(p, perPlayer ? PlayerRng(_seed, p.Id) : rng, ageGrowth: !mine, declinePct: mine ? _myDeclinePct : Progression.FullDeclinePct,
                    gentleAging: _season.Options.UsesAbilityRetirement, steepOldAge: _season.Options.UsesDraftRookies,
                    steeperOldAge: _season.Options.UsesSteeperOldAge, npcGrowth: _season.Options.UsesNpcGrowth));
            }
            bool veterans = _season.Options.RetiresContractedVeterans && !_season.Options.RetiresBeforeFreeAgency;   // 판 20은 오프시즌 시작에 이미 정했다
            if (veterans) RetireVeterans(0);
            RetireUnsigned();
            if (veterans) RefillAfterRetirements();
            Player? me = MyPlayerId >= 0 ? League.FindPlayer(MyPlayerId) : null;
            MyPlayerShouldRetire = me != null && PlayerCareer.ShouldRetire(me, _season.Options.UsesAbilityRetirement);
        }

        // ── 규칙 판 23: 프랜차이즈 스타 우선 협상 ──

        private const ulong FranchiseStarSalt = 3UL << 32;   // + 선수 Id (성장·은퇴 소금과 겹치지 않게)

        private const string StarLabel = "franchise star";
        private const string CoreLabel = "core player";

        // AI 팀 → 우선 협상할 선수: 프랜차이즈 스타, 리빌딩 팀은 팀 중심 선수(종합 1위)도 (사람 팀과 육성 모드 내 선수는 빼고)
        private Dictionary<int, List<(int id, string label)>> FranchiseStarIds()
        {
            var targets = new Dictionary<int, List<(int id, string label)>>();
            foreach (Team t in League.Teams)
            {
                if (t.Id == HumanTeamId) continue;
                var list = new List<(int id, string label)>();
                Player? star = TeamDirections.FranchiseStar(League, t, MyPlayerId);
                if (star != null) list.Add((star.Id, StarLabel));
                Player? core = League.DirectionOf(t.Id) == TeamDirection.Rebuild ? TeamDirections.CorePlayer(League, t, MyPlayerId) : null;
                if (core != null && core.Id != star?.Id) list.Add((core.Id, CoreLabel));
                if (list.Count > 0) targets[t.Id] = list;
            }
            return targets;
        }

        private void KeepFranchiseStars(Dictionary<int, List<(int id, string label)>> targets)
        {
            foreach (Team team in League.Teams)
            {
                if (!targets.TryGetValue(team.Id, out var list)) continue;
                foreach (var (id, label) in list) KeepOne(team, id, label);
            }
        }

        // 계약이 끝난 선수에게 원소속 팀이 시장 요구액·요구 기간으로 먼저 제안한다 (2차 에이프런까지). 거절하거나 계약할 수 없으면 FA 시장으로.
        // label: 소식에 쓰는 이름 (프랜차이즈 스타 / 중심 선수)
        private void KeepOne(Team team, int playerId, string label)
        {
            FreeAgentInfo? a = _expired.FirstOrDefault(x => x.Player.Id == playerId && x.PreviousTeamId == team.Id);
            if (a == null) return;   // 계약이 남았거나 이미 다른 길로 갔다

            TeamDirection direction = League.DirectionOf(team.Id) ?? TeamDirection.Balanced;
            int leaveBp = FranchiseStars.LeaveChanceBp(a.Morale, direction, a.Player.Age);
            if (Rng.Derive(_seed, FranchiseStarSalt + (ulong)playerId).NextInt(Bp.Scale) < leaveBp)
            {
                _news.Add($"{team.Identity.Abbr}: {label} {a.Player.Name} tests free agency (morale {a.Morale})");
                return;
            }

            long price = a.Asking;
            int years = Math.Min(a.AskingYears, a.BirdTeamId == team.Id ? Rules.MaxYearsBird : Rules.MaxYearsOther);
            SigningCheck check = SigningRules.Check(League, team, a, price, years, new TeamExceptionUse(), Rules.OffseasonMaxRoster);
            bool affordable = CapMath.TeamSalary(League.Contracts, team) + price <= Rules.SecondApron;
            if (!check.Ok || !affordable)
            {
                _news.Add($"{team.Identity.Abbr}: could not afford to keep {label} {a.Player.Name}");
                return;
            }

            SigningMethod method = check.Method!.Value;
            Player kept = League.RemoveFreeAgent(playerId);
            team.Add(kept);
            League.Contracts.Set(playerId, Contract.WithRaises(price, years, SigningRules.RaiseBp(method, Rules), ContractKind.Standard),
                method == SigningMethod.BirdRights ? a.PreviousTenure : 0);
            _expired.Remove(a);
            _moves.Add(Seasons.LeagueNews.Signing(team, kept, team.Id, years, price, 0));
            _news.Add($"{team.Identity.Abbr} re-signed {label} {kept.Name} ({years} years, {price / 1_000_000.0:0.0}M first year)");
        }

        // ── 육성 모드: 내 선수가 고른 계약 (계약이 끝나 FA가 되면 FA 시장에 나가기 전에 그 팀과 계약한다) ──

        private PlayerMode.MyContractOffer? _myChoice;

        public void ChooseMyContract(PlayerMode.MyContractOffer offer)
        {
            RequirePhase(OffseasonPhase.TeamOptions);
            _myChoice = offer ?? throw new ArgumentNullException(nameof(offer));
        }

        private void SignMyChoice()
        {
            if (_myChoice == null) return;
            FreeAgentInfo? info = _expired.FirstOrDefault(a => a.Player.Id == MyPlayerId);
            if (info == null) return;
            _expired.Remove(info);
            Player me = League.RemoveFreeAgent(MyPlayerId);
            Team team = League.Teams[_myChoice.TeamId];
            team.Add(me);
            League.Contracts.Set(me.Id, _myChoice.ToContract(), _myChoice.Own ? info.PreviousTenure : 0);
            _moves.Add(Seasons.LeagueNews.Signing(team, me, info.PreviousTeamId, _myChoice.Years, _myChoice.FirstYear, 0));
            _news.Add($"{team.Identity.Abbr} signed {me.Name} ({_myChoice.Years} years, {_myChoice.FirstYear / 1_000_000.0:0.0}M first year)");
        }

        // 내 선수가 계약 없이 남았으면 로스터가 가장 적은 팀(같으면 Id 순)이 최저 연봉 1년으로 데려간다
        private void SignMyPlayerIfUnsigned()
        {
            if (MyPlayerId < 0 || !League.FreeAgents.Any(p => p.Id == MyPlayerId)) return;
            Team team = League.Teams.OrderBy(t => t.Roster.Count).ThenBy(t => t.Id).First();
            Player me = League.RemoveFreeAgent(MyPlayerId);
            team.Add(me);
            long salary = CapMath.MinSalary(Rules, me.YearsPro);
            League.Contracts.Set(me.Id, new Contract(new[] { salary }, ContractKind.Minimum), 0);
            _news.Add($"{team.Identity.Abbr} signed {me.Name} to a 1-year minimum");
            _moves.Add(Seasons.LeagueNews.Signing(team, me, -1, 1, salary, (Market?.Round ?? 0) + 1));
        }

        private const int RetireAge = 34;
        private const int RetireOvr = 42;
        private const int MaxFreeAgentPool = 120;
        private const ulong UnsignedRetireSalt = 3UL << 32;   // 판 34: FA 은퇴 굴림 (+ 선수 Id)

        // 계약 없는 선수 중 나이가 많거나 실력이 너무 낮으면 은퇴. 풀이 너무 커지면 하위권부터 은퇴
        private void RetireUnsigned()
        {
            // 판 34: 나이 컷 대신 나이 + 실력 확률 (계약이 없으니 절반으로 줄이지 않는다). 실력이 너무 낮으면(42 미만) 그대로 은퇴
            bool ability = _season.Options.UsesAbilityRetirement;
            var retiring = League.FreeAgents.Where(p => p.Id != MyPlayerId && (p.Ovr < RetireOvr || (ability
                ? Rng.Derive(_seed, UnsignedRetireSalt + (ulong)p.Id).Chance(RetirementOdds.ChanceBp(p.Age, p.DisplayOvr, false, _season.Options.UsesStarLongevity))
                : p.Age >= RetireAge))).ToList();
            var rest = League.FreeAgents.Except(retiring).Where(p => p.Id != MyPlayerId).OrderByDescending(p => p.Ovr).ThenBy(p => p.Id).ToList();
            retiring.AddRange(rest.Skip(MaxFreeAgentPool));
            foreach (Player p in retiring.OrderBy(p => p.Id))
            {
                League.RemoveFreeAgent(p.Id);
                _retirements.Add(HallOfFame.Retire(League, p));
            }
            if (retiring.Count > 0) _news.Add($"{retiring.Count} unsigned players retired");
        }

        // ── 규칙 판 17: 계약 중인 노장 은퇴 ──

        private const ulong VeteranRetireSalt = 2UL << 32;   // + 선수 Id (성장 소금과 겹치지 않게)
        private const ulong VeteranRefillSalt = 18;
        private const int VeteranRetireMinAge = 35;
        // 성장·노화 뒤 나이별 은퇴 확률 (bp): 35세 25%, 36세 40%, 37세 60%, 38세 80%, 39세 이상 100%
        private static readonly int[] VeteranRetireBp = { 2500, 4000, 6000, 8000, Bp.Scale };

        internal static int VeteranRetireChanceBp(int age) =>
            age < VeteranRetireMinAge ? 0 : VeteranRetireBp[Math.Min(age - VeteranRetireMinAge, VeteranRetireBp.Length - 1)];

        private const int NextSeasonAgeOffset = 1;   // 판 20: 아직 한 살 먹기 전이라 다음 시즌 나이로 확률을 본다 (판 17과 같은 확률)

        // 로스터의 35세 이상 선수(내 선수 빼고)가 선수마다 따로 굴려 은퇴한다. 계약은 지우고 데드 머니는 남기지 않는다.
        // ageOffset: 확률을 볼 나이 = 지금 나이 + ageOffset (성장·노화 뒤면 0, 오프시즌 시작이면 1)
        private void RetireVeterans(int ageOffset)
        {
            bool ability = _season.Options.UsesAbilityRetirement;   // 판 34: 나이 + 실력 (+ 계약이 남았으면 절반)
            var retiring = League.Teams.SelectMany(t => t.Roster)
                .Where(p => p.Id != MyPlayerId && Rng.Derive(_seed, VeteranRetireSalt + (ulong)p.Id).Chance(ability
                    ? RetirementOdds.ChanceBp(p.Age + ageOffset, p.DisplayOvr, RetirementOdds.UnderContractNextSeason(League.Contracts.Of(p.Id)), _season.Options.UsesStarLongevity)
                    : VeteranRetireChanceBp(p.Age + ageOffset)))
                .OrderBy(p => p.Id).ToList();
            foreach (Player p in retiring)
            {
                Team team = League.TeamOf(p.Id)!;
                League.Contracts.Remove(p.Id);
                team.Remove(p.Id);
                _retirements.Add(HallOfFame.Retire(League, p));
                _news.Add($"{team.Identity.Abbr}: {p.Name} (age {p.Age}) retired");
            }
        }

        // 은퇴로 최소 인원보다 적어진 팀을 최소 연봉으로 채운다
        private void RefillAfterRetirements()
        {
            Rng refill = Rng.Derive(_seed, VeteranRefillSalt);
            foreach (Team t in League.Teams) RosterCuts.Fix(League, t, _names, refill, _news, MyPlayerId);
        }

        private void RequirePhase(OffseasonPhase phase)
        {
            if (Phase != phase) throw new InvalidOperationException($"only allowed during {phase} (now {Phase})");
        }

        private void RequireHuman()
        {
            if (HumanTeamId < 0) throw new InvalidOperationException("no human-controlled team in this offseason");
        }

        private static AdvanceResult Moved() => new AdvanceResult(true, null);
        private static AdvanceResult Wait(string why) => new AdvanceResult(false, why);
    }
}
