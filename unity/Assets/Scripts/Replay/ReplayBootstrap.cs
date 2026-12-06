using Basketball.Sim.Data;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.Data;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 재생 장면을 코드로 구성한다: 카메라, 코트, 경기 시뮬, 재생 뷰, UI.
    // 지금은 팩·시드로 한 경기를 만들어 보여 준다 (시즌·커리어 화면과 연결은 다음 단계)
    public sealed class ReplayBootstrap : MonoBehaviour
    {
        private const float CameraSize = 38f;          // 세로 76피트: 코트 58 + 위 점수판·아래 버튼 자리
        private const float CameraY = -3f;
        private static readonly Color Background = new Color(0.10f, 0.12f, 0.17f);

        [SerializeField] private string packId = "fictional";
        [SerializeField] private int leagueSeed = 1;
        [SerializeField] private int gameSeed = 7;
        [SerializeField] private string homeAbbr = "";
        [SerializeField] private string awayAbbr = "";
        [SerializeField] private Color homeColor = new Color(0.16f, 0.36f, 0.78f);
        [SerializeField] private Color awayColor = new Color(0.80f, 0.20f, 0.22f);

        public ReplayView View { get; private set; }
        public ReplayHud Hud { get; private set; }
        public Camera Camera { get; private set; }
        public DataPack PackOverride { get; set; }   // 테스트가 기준 리그를 넣을 때 (없으면 packId 파일)

        private void Start()
        {
            if (View == null) Build();
        }

        public void Build()
        {
            Camera = SetUpCamera();

            LeagueArt.Current = packId;
            DataPack pack = PackOverride ?? UnityPackLoader.Load(packId);
            League league = LeagueGenerator.Generate(pack, new LeagueOptions(0), (ulong)leagueSeed);
            LeagueArt.UseLeague(packId, () => league);
            Team home = Pick(league, homeAbbr, null);
            Team away = Pick(league, awayAbbr, home);
            if (ReferenceEquals(home, away)) throw new System.ArgumentException($"home and away are the same team ({home.Identity.Abbr})");
            GameResult result = GameSimulator.Simulate(new GameSetup(home, away, (ulong)gameSeed));
            CourtRenderer.Build(transform, home.Identity);

            View = new GameObject("Players").AddComponent<ReplayView>();
            View.transform.SetParent(transform, false);
            View.Init(ReplayTimeline.Build(result), homeColor, awayColor);
            Hud = ReplayHud.Build(Camera, View);
            Ui.EnsureEventSystem();
        }

        // 약칭이 비어 있으면 리그 앞쪽에서 other가 아닌 첫 팀
        private static Team Pick(League league, string abbr, Team other)
        {
            if (!string.IsNullOrEmpty(abbr)) return league.Find(abbr); // 없는 약칭은 KeyNotFoundException (약칭이 메시지에 들어간다)
            foreach (Team t in league.Teams)
            {
                if (!ReferenceEquals(t, other)) return t;
            }
            throw new System.InvalidOperationException("league needs at least two teams");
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
            cam.orthographicSize = CameraSize;
            cam.transform.position = new Vector3(0f, CameraY, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            return cam;
        }
    }
}
