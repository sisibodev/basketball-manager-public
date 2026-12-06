using System.Collections.Generic;
using Basketball.Unity.Calendar;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using Basketball.Unity.GamePlan;
using Basketball.Unity.OffseasonView;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Rankings;
using Basketball.Unity.Results;
using Basketball.Unity.Roster;
using Basketball.Unity.Saves;
using Basketball.Unity.Title;
using Basketball.Unity.Trade;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Home
{
    // 홈 장면을 코드로 구성한다: 카메라, 타이틀(새 커리어·이어 하기), 운영 화면.
    // startWithTitle을 끄면 인스펙터 값(팩·규정·팀·시드)으로 바로 새 커리어를 시작한다
    public sealed class HomeBootstrap : MonoBehaviour
    {
        [SerializeField] private bool startWithTitle = true;
        private static string packId => LeaguePacks.Default;   // 실제 리그 (내 빌드는 -pack fictional 로 가상 리그)
        [SerializeField] private string rulesId = UnityRulesLoader.DefaultRulesId;
        [SerializeField] private string teamAbbr = "";
        [SerializeField] private int seed = 1;
        [SerializeField] private int gamesPerTeam = 82;

        public Shell View { get; private set; }
        public TitleScreen Title { get; private set; }
        public PlayerCreateScreen Create { get; private set; }
        public Camera Camera { get; private set; }

        private void Start()
        {
            if (View != null || Title != null || Create != null) return;
            if (!startWithTitle)
            {
                Build();
                return;
            }
            ShowTitle();
            Title.OpenNotesIfNew();   // 새 버전을 처음 켰을 때만 패치노트가 뜬다
        }

        // 타이틀 없이 인스펙터 값으로 새 커리어 (테스트·캡처 도구용)
        public void Build()
        {
            if (Camera == null) Camera = SetUpCamera();
            StartCareer(CareerSession.NewCareer(UnityPackLoader.Load(packId), UnityRulesLoader.Load(rulesId), teamAbbr, (ulong)seed, gamesPerTeam,
                packId, rulesId));
        }

        public void ShowTitle()
        {
            if (Camera == null) Camera = SetUpCamera();
            ClearScreens();
            Title = TitleScreen.Build(Camera, StartCareer, rulesId, ShowPlayerCreate, StartPlayerCareer);
            Ui.EnsureEventSystem();
        }

        public void StartCareer(CareerSession session)
        {
            ClearScreens();
            JerseyNumbers.ClearPins();
            JerseyNumbers.UseLeague(session.League);
            View = Shell.Build(Camera, session, Pages());
            View.TitleRequested += ShowTitle;
            Ui.EnsureEventSystem();
        }

        // 육성 모드: 선수 만들기 → 드래프트 → 내 선수 홈. packId·seed는 타이틀에서 고른 리그
        public void ShowPlayerCreate(string pack, int leagueSeed)
        {
            if (Camera == null) Camera = SetUpCamera();
            ClearScreens();
            Create = PlayerCreateScreen.Build(Camera, pack, rulesId, leagueSeed, gamesPerTeam, StartPlayerCareer, ShowTitle);
            Ui.EnsureEventSystem();
        }

        public void ShowPlayerCreate() => ShowPlayerCreate(packId, seed);

        public void StartPlayerCareer(PlayerCareerSession session)
        {
            if (Camera == null) Camera = SetUpCamera();
            ClearScreens();
            View = Shell.BuildPlayer(Camera, session, Pages());
            View.TitleRequested += ShowTitle;
            View.NewPlayerRequested += () => ShowPlayerCreate(session.PackId, seed);   // 리그는 리그 시드로 (세션 시드는 커리어마다 무작위다)
            Ui.EnsureEventSystem();
        }

        private void ClearScreens()
        {
            if (Title != null) Remove(Title.Canvas.gameObject);
            if (Create != null) Remove(Create.Canvas.gameObject);
            if (View != null) Remove(View.Canvas.gameObject);
            Title = null;
            Create = null;
            View = null;
        }

        private static Dictionary<Page, IPage> Pages() => new Dictionary<Page, IPage>
        {
            [Page.Home] = new HomePage(),
            [Page.Schedule] = new SchedulePage(),
            [Page.GamePlan] = new GamePlanPage(),
            [Page.Roster] = new RosterPage(),
            [Page.Standings] = new StandingsPage(),
            [Page.Trade] = new TradePage(),
            [Page.Offseason] = new OffseasonPage(),
            [Page.Saves] = new SavePage(),
            [Page.Result] = new ResultPage(),
            [Page.Details] = new DetailsPage(),
            [Page.PlayerHome] = new PlayerHomePage(),
            [Page.TeamRoster] = new TeamRosterPage(),
            [Page.CareerRecord] = new CareerRecordPage(false),
            [Page.Retirement] = new CareerRecordPage(true),
            [Page.TrainingPick] = new TrainingPickPage(),
            [Page.WinterCamp] = new WinterCampPage(),
            [Page.OffseasonCamp] = new OffseasonCampPage(),
            [Page.AgingCare] = new AgingCarePage(),
            [Page.Rehab] = new RehabPage(),
            [Page.ContractOffers] = new ContractOffersPage(),
            [Page.FaRequest] = new FaRequestPage(),
            [Page.LeagueNews] = new LeagueNewsPage(),
            [Page.PlayerSearch] = new PlayerSearchPage(),
            [Page.FreeAgencyDays] = new FreeAgencyDaysPage(),
            [Page.DraftResults] = new DraftResultsPage(),
            [Page.Retirees] = new RetireesPage(),
            [Page.MyHouse] = new MyHousePage(),
            [Page.MySkills] = new MySkillsPage(),
            [Page.HallOfFame] = new HallOfFamePage(),
            [Page.LeagueRecords] = new LeagueRecordsPage(),
            [Page.ReplayBox] = new ReplayBoxPage(),
            [Page.TacticBook] = new TacticBookPage(),
            [Page.Help] = new HelpPage(),
            [Page.PlayStyle] = new PlayStylePage(),
            [Page.PlayerInfo] = new PlayerInfoPage(),
        };

        private static void Remove(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private static Camera SetUpCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ThemeSettings.Current.Bg;
            return cam;
        }
    }
}
