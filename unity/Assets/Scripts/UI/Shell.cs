using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    public enum Page
    {
        Home,
        GamePlan,
        Roster,
        Standings,
        Trade,
        Offseason,
        Saves,
        Schedule,
        Result,     // 경기 요약 (메뉴에는 없다)
        Details,    // 경기 세부 정보: 팀별 박스 스코어 (메뉴에는 없다)
        PlayerHome,    // 육성 모드: 내 선수
        TeamRoster,    // 육성 모드: 소속 팀 (읽기 전용)
        CareerRecord,  // 육성 모드: 커리어 기록
        Retirement,    // 육성 모드: 은퇴 (메뉴에는 없다)
        TrainingPick,  // 육성 모드: 훈련 고르기 (내 선수 홈에서 연다)
        WinterCamp,    // 육성 모드: 겨울 훈련 캠프 (정규 시즌 중간 휴식기)
        ContractOffers, // 육성 모드: 계약이 끝나는 오프시즌의 오퍼 비교 (메뉴에는 없다)
        LeagueNews,     // 육성 모드: 리그 이적 소식
        FreeAgencyDays, // 육성 모드: 오프시즌 FA 시장 소식을 하루씩 (새 시즌 전, 메뉴에는 없다)
        DraftResults,   // 육성 모드: 신인 드래프트 결과 (FA 시장 앞, 메뉴에는 없다)
        Retirees,       // 육성 모드: 코트를 떠나는 선수들 (FA 시장 뒤, 메뉴에는 없다)
        MyHouse,        // 육성 모드: 내 집과 훈련 도구
        MySkills,       // 육성 모드: 내 스킬
        HallOfFame,     // 육성 모드: 명예의 전당
        ReplayBox,      // 육성 모드: 명경기 보관함
        TacticBook,     // 육성 모드: 감독이 쓰는 작전 안내
        PlayStyle,      // 육성 모드: 내 선수 공격·수비 스타일
        PlayerInfo,     // 선수 정보: 능력치와 시즌별 기록 (이름을 눌러 연다, 메뉴에는 없다)
        Help,           // 도움말: 능력치·작전 카드·스킬·성장·경기 팁
        LeagueRecords,  // 육성 모드: NBA 기록판 (실제 NBA 기록에서 시작해 리그 선수가 넘으면 바뀐다)
        OffseasonCamp,  // 육성 모드: 오프시즌 유료 훈련 (시즌 마무리 때 오프시즌 전에, 메뉴에는 없다)
        AgingCare,      // 육성 모드: 노화 관리 아이템 (개막 전 28세 이상, 내 선수 홈에서 연다)
        Rehab,          // 육성 모드: 부상 재활 (내 선수가 다쳤을 때 내 선수 홈의 추천에서 연다)
        FaRequest,      // 육성 모드: 감독 면담 · FA 영입 요청 (규칙 판 37, 시즌 마무리 때 오프시즌 전에, 메뉴에는 없다)
        PlayerSearch,   // 육성 모드: 선수 검색 (작업 목록 73, 리그 소식 아래)
    }

    // 사이드바 오른쪽에 그려지는 화면 하나. Shell이 다시 그릴 때마다 Render가 불린다 (화면 안 상태는 페이지가 들고 있다)
    public interface IPage
    {
        void Render(Shell shell, RectTransform content);
    }

    // 운영 화면의 틀: 사이드바(팀·메뉴·테마 설정)와 지금 페이지. 상태가 바뀌면(경기 진행, 테마·페이지 변경) 전체를 다시 그린다
    public sealed partial class Shell : MonoBehaviour
    {
        public const float SideWidth = 260f;
        public const float Left = 300f;     // 본문 왼쪽 (사이드바 + 여백)
        public const float Right = 1880f;   // 본문 오른쪽

        // 육성 모드 화면 틀 (UI 다시 만들기 확정 시안): 왼쪽 메뉴 220, 본문은 여백 26 · 위 22 · 아래 24
        public const float PlayerSideWidth = 220f;
        public const float PlayerLeft = 246f;
        public const float PlayerRight = 1894f;
        public const float PlayerTop = 22f;
        public const float PlayerBottom = 1056f;

        // 메뉴 순서. Page가 null이면 아직 없는 화면 ("준비 중")
        private static readonly (string label, Page? page)[] Menu =
        {
            ("홈", Page.Home), ("일정", Page.Schedule), ("경기 준비", Page.GamePlan), ("로스터·훈련", Page.Roster), ("순위", Page.Standings), ("트레이드", Page.Trade), ("오프시즌", Page.Offseason), ("도움말", Page.Help), ("설정·저장", Page.Saves),
        };

        // 육성 모드 메뉴: 시즌 진행은 내 선수 화면에서만 한다. 일정·순위는 소속 팀 기준으로 읽기만 한다.
        // 하위 메뉴가 있으면 누를 때 펼쳐지고 첫 화면으로 간다 (디자인 P3Sidebar.dc.html)
        private static readonly (string label, Page page, (string label, Page page)[] kids)[] PlayerMenu =
        {
            ("내 선수", Page.PlayerHome, new[] { ("내 선수", Page.PlayerHome), ("내 스킬", Page.MySkills), ("플레이 스타일", Page.PlayStyle), ("내 집", Page.MyHouse) }),
            ("일정", Page.Schedule, null), ("소속 팀", Page.TeamRoster, null), ("순위", Page.Standings, null), ("리그 소식", Page.LeagueNews, null),
            ("선수 검색", Page.PlayerSearch, null),
            ("커리어", Page.CareerRecord, new[] { ("커리어 기록", Page.CareerRecord), ("명경기 보관함", Page.ReplayBox), ("명예의 전당", Page.HallOfFame), ("NBA 기록판", Page.LeagueRecords) }),
            ("도움말", Page.Help, null), (SavesLabel, Page.Saves, null),   // 저장·불러오기 바로 위에 "옵션" (창을 띄운다, Shell.Menus.cs)
        };

        public const string SavesLabel = "저장·불러오기";

        // 공개판은 NBA 기록판을 메뉴에서 뺀다 (실제 NBA 선수 기록에서 시작하는 화면)
        internal static bool IsMenuShown(Page page) => page != Page.LeagueRecords || !Data.BuildEdition.IsPublic;

        private const float MenuTopY = 130f, MenuRowH = 48f, MenuKidH = 44f, MenuKidIndent = 16f;

        // 사이드바 없이 화면 전체를 쓰는 페이지 (경기 요약·세부 정보·은퇴·훈련 고르기)
        private static readonly HashSet<Page> FullScreen = new HashSet<Page>
        {
            Page.Result, Page.Details, Page.Retirement, Page.WinterCamp, Page.FreeAgencyDays, Page.DraftResults, Page.Retirees, Page.PlayerInfo,
            Page.OffseasonCamp, Page.FaRequest,
        };

        private readonly Dictionary<Page, IPage> _pages = new Dictionary<Page, IPage>();
        private Camera _camera;
        private RectTransform _content;
        private CareerSession _session;

        // 감독 모드는 맡은 팀 커리어, 육성 모드는 소속 팀 기준 읽기 전용 세션 (Player.TeamView)
        public CareerSession Session => Player != null ? Player.TeamView : _session;

        // 육성 모드 커리어 (감독 모드면 null)
        public PlayerMode.PlayerCareerSession Player { get; private set; }
        public bool IsPlayerMode => Player != null;
        public Page HomePage => IsPlayerMode ? Page.PlayerHome : Page.Home;
        public Camera Camera => _camera;
        public Canvas Canvas { get; private set; }
        public Theme T { get; private set; }
        public Page Current { get; private set; }

        public static Shell Build(Camera camera, CareerSession session, IReadOnlyDictionary<Page, IPage> pages)
        {
            Canvas canvas = Ui.Root("Shell", camera);
            var shell = canvas.gameObject.AddComponent<Shell>();
            shell._camera = camera;
            shell.Canvas = canvas;
            shell._session = session;
            shell.AutoSaves = Application.isPlaying;
            foreach (var kv in pages) shell._pages[kv.Key] = kv.Value;
            ThemeSettings.Changed += shell.OnThemeChanged;
            shell.Rebuild();
            return shell;
        }

        // 육성 모드 화면: 내 선수 홈에서 시작한다
        public static Shell BuildPlayer(Camera camera, PlayerMode.PlayerCareerSession player, IReadOnlyDictionary<Page, IPage> pages)
        {
            Canvas canvas = Ui.Root("Shell", camera);
            var shell = canvas.gameObject.AddComponent<Shell>();
            shell._camera = camera;
            shell.Canvas = canvas;
            shell.Player = player ?? throw new System.ArgumentNullException(nameof(player));
            shell.Current = player.Retired ? Page.Retirement : Page.PlayerHome;
            shell.AutoSaves = Application.isPlaying;
            foreach (var kv in pages) shell._pages[kv.Key] = kv.Value;
            ThemeSettings.Changed += shell.OnThemeChanged;
            shell.Rebuild();
            return shell;
        }

        public IPage PageOf(Page page) => _pages[page];

        // 육성 모드: 하루 진행 (소속 팀 경기가 열리면 경기 요약으로)
        public void PlayerSimulateDay()
        {
            GameResult r = Player.SimulateDay();
            if (r != null) ShowResult(r, 0);
            else Rebuild();
        }

        // 육성 모드: 지난 경기를 다시 본다. 시즌은 그대로이고 끝나면 back 화면으로 돌아간다 (Result면 그 경기 요약으로)
        public PlayerMode.MyGameScreen PlayerRewatch(GameResult r, Page back)
        {
            return PlayerMode.MyGameScreen.Begin(this, _camera, Player, r, back);
        }

        // 지금 상태를 자동 저장 칸에 남긴다 (보관함을 바꿨을 때)
        public void SaveNow() => AutoSave();

        // 육성 모드 올스타전 관전: 처음 볼 때 한 번 치러 세이브에 남기고, 끝나면 그 경기 요약(자동 저장 · 방금 경기로 남기지 않는다)
        public PlayerMode.MyGameScreen PlayerWatchAllStar()
        {
            GameResult r = Player.AllStarResult();
            if (r == null) return null;
            AutoSave();
            return PlayerMode.MyGameScreen.Begin(this, _camera, Player, r, Page.Result);
        }

        // 올스타전 결과만 본다 ("계속" = 내 선수 홈으로)
        public void PlayerAllStarResult()
        {
            GameResult r = Player.AllStarResult();
            if (r == null) return;
            AutoSave();
            ShowPastResult(r, Page.PlayerHome);
        }

        // 육성 모드: 부상이 나을 때까지 건너뛴다 (겨울 훈련 휴식기면 캠프 화면으로)
        public void PlayerSkipInjury()
        {
            Player.SkipInjury();
            if (Player.AtWinterCamp) Navigate(Page.WinterCamp);
            else Rebuild();
        }

        // 육성 모드: 다음 소속 팀 경기를 치르고 경기 화면(벤치 진행 ↔ 코트)으로. 경기가 없었으면 홈을 다시 그린다.
        // 그날 다른 경기는 경기 화면을 보는 동안 뒤에서 돌고, 경기 화면이 끝날 때 그날을 마친 뒤 저장한다
        public PlayerMode.MyGameScreen PlayerPlayNextGame()
        {
            PlayerMode.PendingGame game = Player.BeginNextGame();
            if (game == null)
            {
                if (Player.AtWinterCamp) Navigate(Page.WinterCamp);   // 휴식기에 닿았다: 겨울 훈련 캠프
                else Rebuild();
                return null;
            }
            return PlayerMode.MyGameScreen.Begin(this, _camera, Player, game);
        }

        // 육성 모드: 시즌을 마무리하고 오프시즌을 진행한다. 은퇴하면 은퇴 화면, 아니면 새 시즌 내 선수 화면
        public void PlayerFinishSeason()
        {
            // 이번 시즌으로 은퇴가 정해졌으면 유료 훈련 · 계약 오퍼 · 감독 면담 없이 바로 은퇴 (2026-11-19 사용자)
            if (Player.RetiringThisSeason)
            {
                PlayerFinishSeason(null);
                return;
            }
            // 작업 79: 35세 이상이면 훈련 · 계약 · 면담 전에 은퇴를 묻는다 (홈 위의 창이 PlayerChooseRetirement를 부른다)
            if (Player.RetireChoicePending && _pages.ContainsKey(Page.PlayerHome))
            {
                Player.AskRetirement();
                AutoSave();
                Navigate(Page.PlayerHome);
                return;
            }
            // 오프시즌 유료 훈련을 먼저 고른다 (고르거나 건너뛰면 훈련 화면이 다시 PlayerFinishSeason()을 부른다)
            if (!Player.OffseasonCampDecided && _pages.ContainsKey(Page.OffseasonCamp))
            {
                Navigate(Page.OffseasonCamp);
                return;
            }
            // 계약이 끝나면 오퍼를 비교해 고른 뒤에 오프시즌으로 (오퍼 화면이 PlayerFinishSeason(choice)를 부른다)
            if (Player.ContractEnding && _pages.ContainsKey(Page.ContractOffers))
            {
                Navigate(Page.ContractOffers);
                return;
            }
            PlayerFinishSeason(null);
        }

        public void PlayerFinishSeason(Basketball.Sim.PlayerMode.MyContractOffer choice)
        {
            // 판 37: 팀에 남는 중심 선수면 오프시즌 전에 감독 면담 (면담 화면이 PlayerFinishFaMeeting으로 이어 간다)
            if (!Player.FaMeetingDone && !Player.RetiringThisSeason && Player.FaMeetingOpen(choice) && _pages.ContainsKey(Page.FaRequest))
            {
                _meetingChoice = choice;
                Navigate(Page.FaRequest);
                return;
            }
            bool retired = Player.FinishSeason(choice);
            // 은퇴가 정해지면 은퇴 기록 화면 위에 은퇴식(연출)을 먼저 띄운다
            if (retired && _pages.TryGetValue(Page.Retirement, out IPage page) && page is PlayerMode.CareerRecordPage record) record.OpenCeremony();
            Navigate(retired ? Page.Retirement : PlayerStartPage());
        }

        // 작업 79: 은퇴 창에서 고른 뒤 시즌 마무리를 이어 간다 (은퇴 = 바로 은퇴 화면, 계속 = 저장하고 훈련 · 계약 · 면담으로)
        public void PlayerChooseRetirement(bool retire)
        {
            Player.ChooseRetirement(retire);
            if (!retire) AutoSave();
            PlayerFinishSeason();
        }

        private Basketball.Sim.PlayerMode.MyContractOffer _meetingChoice;   // 면담을 여는 동안 기다리는 계약 선택

        // 감독 면담을 마치고(요청 또는 요청 안 함) 오프시즌을 이어 간다
        public void PlayerFinishFaMeeting(Basketball.Sim.PlayerMode.FaRequest request)
        {
            Player.FinishFaMeeting(request);
            Basketball.Sim.PlayerMode.MyContractOffer choice = _meetingChoice;
            _meetingChoice = null;
            PlayerFinishSeason(choice);
        }

        public void ReplacePlayer(PlayerMode.PlayerCareerSession player)
        {
            Player = player ?? throw new System.ArgumentNullException(nameof(player));
            Navigate(player.Retired ? Page.Retirement : PlayerStartPage());
        }

        // 새 시즌 첫 화면: 아직 안 본 오프시즌 소식부터 (신인 드래프트 → FA 시장 → 은퇴 선수 → 내 선수 홈)
        private Page PlayerStartPage()
        {
            if (Player.DraftPending && _pages.ContainsKey(Page.DraftResults)) return Page.DraftResults;
            if (Player.FaMarketPending && _pages.ContainsKey(Page.FreeAgencyDays)) return Page.FreeAgencyDays;
            if (Player.RetireesPending && _pages.ContainsKey(Page.Retirees)) return Page.Retirees;
            return Page.PlayerHome;
        }

        // 오프시즌 소식 화면 하나를 본 뒤 다음 안 본 화면으로 (다 봤으면 내 선수 홈)
        public void PlayerContinueOffseason() => Navigate(PlayerStartPage());

        // 은퇴 화면의 "새 선수로 다시 시작" 요청. 부트스트랩이 받아 선수 만들기 화면을 연다
        public event System.Action NewPlayerRequested;

        public void RequestNewPlayer() => NewPlayerRequested?.Invoke();

        public void Navigate(Page page)
        {
            Current = page;
            RosterTeamId = -1;
            RosterBack = null;
            Rebuild();
        }

        // 소속 팀 화면에서 보는 다른 팀 (-1 = 우리 팀)
        public int RosterTeamId { get; private set; } = -1;

        // 다른 팀을 연 화면 (순위 등). 팀 화면의 "← 돌아가기"가 그 화면으로 돌아간다 (탭 등은 그 화면이 기억한다)
        public Page? RosterBack { get; private set; }

        public void ShowTeamRoster(int teamId)
        {
            if (Current != Page.TeamRoster && Current != Page.PlayerInfo) RosterBack = Current;
            Current = Page.TeamRoster;
            RosterTeamId = teamId;
            Rebuild();
        }

        // 선수 정보: 어느 화면에서 열었는지 기억했다가 닫으면 돌아간다
        public int ShownPlayerId { get; private set; } = -1;
        private Page _infoBack;
        private int _infoBackTeam = -1;

        public bool CanShowPlayer => _pages.ContainsKey(Page.PlayerInfo);

        public void ShowPlayer(int playerId)
        {
            if (!CanShowPlayer) return;
            if (Current != Page.PlayerInfo)
            {
                _infoBack = Current;
                _infoBackTeam = RosterTeamId;
            }
            ShownPlayerId = playerId;
            Current = Page.PlayerInfo;
            Rebuild();
        }

        public void ClosePlayerInfo()
        {
            Current = _infoBack;
            RosterTeamId = _infoBackTeam;
            Rebuild();
        }

        // 이름 위에 겹치는 투명 버튼: 누르면 선수 정보
        public void AddPlayerLink(Transform parent, int playerId, float x, float y, float w, float h)
        {
            if (CanShowPlayer) Ui.Button(parent, $"PlayerLink {playerId}", "", x, y, w, h, new Color(0f, 0f, 0f, 0f), T.Text, 6, () => ShowPlayer(playerId));
        }

        // 마지막으로 치른 우리 경기와 그 전 컨퍼런스 순위 (결과 화면용)
        public GameResult LastResult { get; private set; }
        public int RankBeforeLastGame { get; private set; }

        // 결과만 보기: 바로 치르고 결과 화면으로 (그날 우리 경기가 없었으면 홈)
        public void PlayNextGame()
        {
            int rank = Session.ConferenceRank();
            ShowResult(Session.PlayNextGame(), rank);
        }

        // 경기 진행: 치른 뒤 점수가 올라가는 진행 화면을 보여 주고(건너뛰기 가능) 결과 화면으로
        public Results.GameProgress ProgressNextGame()
        {
            int rank = Session.ConferenceRank();
            GameResult r = Session.PlayNextGame();
            if (r == null || !_pages.ContainsKey(Page.Result))
            {
                ShowResult(r, rank);
                return null;
            }
            return Results.GameProgress.Begin(this, _camera, r, rank);
        }

        public void ShowResult(GameResult result, int rankBefore)
        {
            if (result == null || !_pages.ContainsKey(Page.Result))
            {
                Navigate(HomePage);
                return;
            }
            LastResult = result;
            RankBeforeLastGame = rankBefore;
            _pastResultBack = null;
            AutoSave();
            Navigate(Page.Result);
        }

        private Page? _pastResultBack;

        // 지난 경기의 요약을 보는 중인지 (방금 치른 경기가 아니다)
        public bool ViewingPastResult => _pastResultBack.HasValue;

        // 지난 경기의 요약을 본다 (저장하지 않는다). "계속"을 누르면 back으로 돌아간다
        public void ShowPastResult(GameResult result, Page back)
        {
            LastResult = result ?? throw new System.ArgumentNullException(nameof(result));
            RankBeforeLastGame = 0;
            _pastResultBack = back;
            Navigate(Page.Result);
        }

        // 경기 요약·세부 정보의 "계속"
        public void LeaveResult()
        {
            Page next = _pastResultBack ?? HomePage;
            _pastResultBack = null;
            Navigate(next);
        }

        // 경기가 끝날 때마다 자동 저장 슬롯에 쓴다 (게임이 강제 종료돼도 마지막 경기까지 남는다).
        // 에디터 테스트는 사용자 세이브 폴더를 건드리지 않게 기본으로 끈다
        public bool AutoSaves { get; set; }   // Build/BuildPlayer가 Application.isPlaying으로 정한다
        public string LastAutoSaveError { get; private set; }

        private void AutoSave()
        {
            if (!AutoSaves) return;
            try
            {
                if (IsPlayerMode) SaveSlots.Save(SaveSlots.Auto, Player);
                else SaveSlots.Save(SaveSlots.Auto, Session);
                LastAutoSaveError = null;
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException)
            {
                LastAutoSaveError = ex.Message;
                Debug.LogWarning($"autosave failed: {ex.Message}");
            }
        }

        public void SimulateDay()
        {
            Session.SimulateDay();
            Rebuild();
        }

        public void PickTheme(string name) => ThemeSettings.Set(name);

        // 메인 메뉴(타이틀)로 가 달라는 요청. 부트스트랩이 받아 이 화면을 지운다
        public event System.Action TitleRequested;

        public void ExitToTitle() => TitleRequested?.Invoke();

        // 불러온 커리어로 바꾸고 홈으로
        public void ReplaceSession(CareerSession session)
        {
            _session = session ?? throw new System.ArgumentNullException(nameof(session));
            Player = null;
            Replay.JerseyNumbers.ClearPins(); // 육성 모드 내 선수 등번호 고정을 감독 모드로 가져가지 않는다
            Navigate(Page.Home);
        }

        // 다음 우리 경기를 관전한다 (그날까지 진행). 관전이 끝나면 WatchGame이 이 화면을 다시 켠다
        public Watch.WatchGame WatchNextGame() => Watch.WatchGame.Begin(this, _camera);

        private void OnThemeChanged(Theme _)
        {
            if (this == null)
            {
                ThemeSettings.Changed -= OnThemeChanged; // 지워진 화면은 구독을 끊는다
                return;
            }
            Rebuild();
        }

        private void OnDestroy() => ThemeSettings.Changed -= OnThemeChanged;

        public void Rebuild()
        {
            ApplyThemeContext();
            T = ThemeSettings.Current;
            if (_camera != null) _camera.backgroundColor = T.Bg;
            if (_content != null)
            {
                if (Application.isPlaying) Destroy(_content.gameObject);
                else DestroyImmediate(_content.gameObject);
            }
            _content = Ui.Stage(Canvas.transform, "Content");
            Ui.Rect(_content, "Background", 0f, 0f, Ui.Reference.x, Ui.Reference.y, T.Bg);
            if (!FullScreen.Contains(Current)) Sidebar();
            _pages[Current].Render(this, _content);
            if (IsPlayerMode) Kit.RecolorOnBackground(_content, T);   // 짙은 팀 색 바탕 위 머리글은 흰 글자
            DrawMenus();   // ESC 메뉴 · 옵션 창 · 업데이트 소식 (육성 모드, Shell.Menus.cs)
        }

        // 감독 모드는 예전 색 · 모양, 육성 모드는 소속 팀 색(테마가 "팀 색"일 때)
        public void ApplyThemeContext()
        {
            if (IsPlayerMode) ThemeSettings.UsePlayer(Session?.Team?.Identity);
            else ThemeSettings.UseManager();
        }

        private void Sidebar()
        {
            if (IsPlayerMode)
            {
                PlayerSidebar();
                return;
            }
            Transform s = Ui.Rect(_content, "Sidebar", 0f, 0f, SideWidth, Ui.Reference.y, T.Side).transform;
            Team team = Session.Team;
            Ui.TeamBadge(s, "Badge", 20f, 28f, 52f, TeamUniforms.Club(team.Identity, T.Home), team.Identity.Abbr, 19);
            Ui.Label(s, "TeamName", team.Identity.KoreanName, 84f, 26f, 160f, 52f, 19, T.SideTitle, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(s, "SeasonDay", $"시즌 {Session.Year} · {Labels.SeasonGames(Session.Season, Session.TeamId)}", 84f, 84f, 160f, 20f, 13, T.SideMuted);
            for (int i = 0; i < Menu.Length; i++) MenuItem(s, Menu[i].label, Menu[i].page, MenuTopY + i * MenuRowH);
            LauncherUpdateCard(s, 20f, 220f);
        }

        // 15런처가 게임 중에 새 버전을 찾으면 사이드바 아래에 알린다 (설치는 게임을 끈 뒤 런처에서)
        private void LauncherUpdateCard(Transform s, float x, float w, float y = 952f)
        {
            string version = Data.LauncherNotice.NewVersion;
            if (version == null) return;
            const float h = 104f;
            Ui.Rect(s, "UpdateCard", x, y, w, h, T.SideActive, 10);
            Ui.Rect(s, "UpdateCardBar", x, y, 3f, h, T.SideAccent);
            // 제목 · 버전 번호 · 안내를 줄마다 따로 (2026-11-18 사용자: 버전 번호가 길어 두 줄로 넘어가 아래 안내와 겹쳤다)
            string label = Data.GameVersion.Label(version);
            float tw = w - 28f;
            Ui.Label(s, "UpdateTitle", "새 버전", x + 16f, y + 10f, tw, 22f, 15, T.SideAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(s, "UpdateVersion", label, x + 16f, y + 32f, tw, 24f, Kit.FitSize(label, 18, 12, tw, FontStyle.Bold, Ui.Num), T.SideAccent, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(s, "UpdateBody", "게임을 끄면 15런처에서\n설치할 수 있습니다.", x + 16f, y + 60f, tw, 38f, 13, T.SideText);
        }

        // 육성 모드 왼쪽 메뉴 (확정 시안 D01): 맨 위 팀 마크 + "육성 모드", 팀 · 시즌, 메뉴(하위 메뉴는 들여 쓰기), 맨 아래 보유 자금
        private const float PMenuX = 14f, PMenuW = 192f, PGroupH = 42f, PKidH = 36f, PKidIndent = 14f, PMenuGap = 3f;

        private void PlayerSidebar()
        {
            Transform s = Ui.Rect(_content, "Sidebar", 0f, 0f, PlayerSideWidth, Ui.Reference.y, T.Side).transform;
            Team team = Session.Team;
            Kit.Mark(s, "Badge", team.Identity, 18f, 20f, 44f);
            Ui.Label(s, "Mode", "육성 모드", 72f, 20f, 140f, 44f, 18, T.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(s, "SeasonDay", $"{team.Identity.KoreanName} · 시즌 {Player.Year}\n{Labels.SeasonGames(Player.Season, Player.TeamId)}", 22f, 70f, 190f, 40f, 13, T.SideText);

            float y = 122f;
            foreach ((string label, Page page, (string label, Page page)[] kids) in PlayerMenu)
            {
                bool open = kids != null && kids.Any(k => k.page == Current);
                if (page == Page.Saves)
                {
                    OptionsMenuItem(s, y, PGroupH);
                    y += PGroupH + PMenuGap;
                }
                if (kids == null) PlayerMenuItem(s, label, page, y, PGroupH, 0f, 16);
                else
                {
                    Ui.Button(s, $"Group {label}", "", PMenuX, y, PMenuW, PGroupH, new Color(0f, 0f, 0f, 0f), T.SideText, 8, () => Navigate(page));
                    Ui.Label(s, $"GroupLabel {label}", label, PMenuX + 14f, y, PMenuW - 28f, PGroupH, 16, open ? T.SideTitle : T.SideText, TextAnchor.MiddleLeft, open ? FontStyle.Bold : FontStyle.Normal);
                    if (!open) PlayerMenuBadge(s, y, PGroupH, kids.Where(k => IsMenuShown(k.page)).Sum(k => UnseenOf(k.page)));
                }
                y += PGroupH + PMenuGap;
                if (!open) continue;
                foreach ((string kidLabel, Page kidPage) in kids)
                {
                    if (!IsMenuShown(kidPage)) continue;
                    PlayerMenuItem(s, kidLabel, kidPage, y, PKidH, PKidIndent, 15);
                    y += PKidH + PMenuGap;
                }
            }

            // 보유 자금 칸 (새 버전 알림이 있으면 그 위)
            const float moneyH = 52f;
            float moneyY = Ui.Reference.y - 20f - moneyH;
            // 팀 색 테마는 팀과 상관없이 먹색 칸 + 흰 20% 테두리 + 금색 숫자 (팀 색 최소 규칙, 시안 P54). 메뉴 가장자리 보조 색 줄은 없다
            Image money = Ui.Rect(s, "Money", PMenuX, moneyY, PMenuW, moneyH, T.SideCard, 12);
            if (T.SideCardLine.a > 0f) Ui.Border(money, T.SideCardLine);
            Ui.Label(money.transform, "Key", "보유 자금", 12f, 0f, 80f, moneyH, 14, T.SideText, TextAnchor.MiddleLeft);
            Ui.Label(money.transform, "Value", Labels.Money(Player.Data.Money), 84f, 0f, PMenuW - 96f, moneyH, 20, T.MeHi, TextAnchor.MiddleRight, FontStyle.Bold);
            LauncherUpdateCard(s, PMenuX, PMenuW, moneyY - 12f - 104f);
        }

        // 지금 페이지는 고른 메뉴 색 칸 (팀 색 테마는 금색 알약, 다른 테마는 강조색), 나머지는 누르면 이동
        private void PlayerMenuItem(Transform s, string label, Page page, float y, float h, float indent, int fontSize)
        {
            bool active = page == Current;
            float x = PMenuX + indent, w = PMenuW - indent;
            if (active) Ui.Rect(s, "Active", x, y, w, h, T.SideSel, 8);
            else Ui.Button(s, $"Menu {label}", "", x, y, w, h, new Color(0f, 0f, 0f, 0f), T.SideText, 8, () => Navigate(page));
            Color color = active ? T.SideSelOn : T.SideText;
            Ui.Label(s, $"MenuLabel {label}", label, x + 12f, y, w - 24f, h, fontSize, color, TextAnchor.MiddleLeft, active ? FontStyle.Bold : FontStyle.Normal);
            if (!active) PlayerMenuBadge(s, y, h, UnseenOf(page));
        }

        private void PlayerMenuBadge(Transform s, float y, float h, int count)
        {
            if (count <= 0) return;
            Ui.Rect(s, "NewsBadge", PMenuX + PMenuW - 40f, y + (h - 22f) / 2f, 32f, 22f, T.MeHi, 11);   // 짙은 메뉴 위 배지 (팀 색 테마는 금색)
            Ui.Label(s, "NewsBadgeText", count.ToString(), PMenuX + PMenuW - 40f, y + (h - 22f) / 2f, 32f, 22f, 13, T.MeHiOn, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 지금 페이지는 강조, 있는 페이지는 누르면 이동, 없는 페이지는 "준비 중"
        private void MenuItem(Transform s, string label, Page? page, float y, float indent = 0f)
        {
            bool active = page == Current;
            if (active)
            {
                Ui.Rect(s, "Active", 20f, y, 220f, 44f, T.SideActive, 10);
                Ui.Rect(s, "ActiveBar", 20f, y, 3f, 44f, T.Accent);
            }
            else if (page.HasValue)
            {
                Page target = page.Value;
                Ui.Button(s, $"Menu {label}", "", 20f, y, 220f, 44f, T.Side, T.SideText, 10, () => Navigate(target));
            }
            Color color = active ? T.SideTitle : page.HasValue ? T.SideText : T.SideMuted;
            Ui.Label(s, $"MenuLabel {label}", label, 36f + indent, y, 140f, 44f, 16, color, TextAnchor.MiddleLeft, active ? FontStyle.Bold : FontStyle.Normal);
            if (!page.HasValue) Ui.Label(s, "Soon", "준비 중", 168f, y, 64f, 44f, 11, T.SideMuted, TextAnchor.MiddleRight);
            if (!active && page.HasValue) MenuBadge(s, y, UnseenOf(page.Value));
        }

        // 리그 소식: 아직 안 본 소식 수, 내 스킬: 아직 고르지 않은 무료 칸 수
        private int UnseenOf(Page page) =>
            !IsPlayerMode ? 0 : page == Page.LeagueNews ? Player.UnseenNews.Count : page == Page.MySkills ? Player.FreeSkillPicks : 0;

        private void MenuBadge(Transform s, float y, int count)
        {
            if (count <= 0) return;
            Ui.Rect(s, "NewsBadge", 196f, y + 11f, 32f, 22f, T.Me, 11);
            Ui.Label(s, "NewsBadgeText", count.ToString(), 196f, y + 11f, 32f, 22f, 13, T.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
    }
}
