using System;
using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Unity.Home;
using Basketball.Unity.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // 홈 장면 만들기와 배치 모드 스크린샷 (테마별 화면 확인용)
    public static class HomeSceneTools
    {
        public const string ScenePath = "Assets/Scenes/Home.unity";

        // 홈을 첫 장면으로, 재생 장면은 그 뒤에 둔다
        [MenuItem("Basketball/Create Home Scene")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Home").AddComponent<HomeBootstrap>();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = File.Exists(ReplaySceneTools.ScenePath)
                ? new[] { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(ReplaySceneTools.ScenePath, true) }
                : new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"Created {ScenePath}");
        }

        // Unity.exe -batchmode -projectPath unity -executeMethod Basketball.Unity.Editor.HomeSceneTools.CaptureFromCommandLine
        //   -homeShot <out.png> [-homeTheme <테마 이름>] [-homeGames <먼저 치를 경기 수>] [-homePage Home|GamePlan] -quit
        public static void CaptureFromCommandLine()
        {
            string path = ReplaySceneTools.Arg("-homeShot") ?? throw new ArgumentException("-homeShot <path.png> is required");
            string theme = ReplaySceneTools.Arg("-homeTheme") ?? ThemeCatalog.Default;
            int games = int.TryParse(ReplaySceneTools.Arg("-homeGames"), out int n) ? n : 0;
            Page page = Enum.TryParse(ReplaySceneTools.Arg("-homePage"), true, out Page p) ? p : Page.Home;
            Capture(path, theme, games, page, ReplaySceneTools.Arg("-homeCards"));
        }

        // 테마는 찍는 동안만 바꾸고 원래대로 돌린다. cards = "ZoneDefense" (첫 카드를 팀 기조로 쓴다. 쉼표 뒤는 무시)
        public static void Capture(string path, string theme, int games, Page page = Page.Home, string cards = null)
        {
            string previous = ThemeSettings.Selected;
            try
            {
                ThemeSettings.Set(theme);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
                string player = ReplaySceneTools.Arg("-player");
                if (player != null)
                {
                    PlayerModeShots.Capture(bootstrap, player, games, path);
                    Debug.Log($"Player-mode screenshot {player} ({theme}): {path}");
                    return;
                }
                if (ReplaySceneTools.Arg("-title") != null)
                {
                    // 타이틀 화면: -title 1 [-titleTeam ABBR] [-titleNotes first|list] (업데이트 소식 창: 첫 실행 한 편 / 버전 목록)
                    // [-titleEdition friends|public] (빌드 종류 흉내, 찍은 뒤 되돌린다: finally) [-titlePack fictional] (가상 리그를 고른 모습)
                    // 포트폴리오 캡처: -emptySaves 면 개발 PC의 세이브 대신 빈 임시 폴더를 보여 준다 (찍은 뒤 되돌린다: finally)
                    if (ReplaySceneTools.Arg("-emptySaves") != null)
                    {
                        string empty = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bm-empty-saves");
                        if (System.IO.Directory.Exists(empty)) System.IO.Directory.Delete(empty, true);
                        System.IO.Directory.CreateDirectory(empty);
                        Basketball.Unity.Career.SaveSlots.Root = empty;
                    }
                    string edition = ReplaySceneTools.Arg("-titleEdition");
                    if (edition == "friends") Basketball.Unity.Data.BuildEdition.Override = true;
                    if (edition == "public") Basketball.Unity.Data.BuildEdition.PublicOverride = true;
                    bootstrap.ShowTitle();
                    string pickPack = ReplaySceneTools.Arg("-titlePack");
                    if (pickPack != null) bootstrap.Title.PickPack(pickPack);
                    if (ReplaySceneTools.Arg("-titleMode") == "manager") bootstrap.Title.PickMode(false);   // 감독 모드 팀 고르기
                    string team = ReplaySceneTools.Arg("-titleTeam");
                    if (team != null) bootstrap.Title.PickTeam(team);
                    string notes = ReplaySceneTools.Arg("-titleNotes");
                    if (notes == "first")
                    {
                        string seen = Basketball.Unity.Data.PatchNotes.Seen;
                        Basketball.Unity.Data.PatchNotes.Seen = "";
                        bootstrap.Title.OpenNotesIfNew();
                        Basketball.Unity.Data.PatchNotes.Seen = seen;
                    }
                    else if (notes == "list") bootstrap.Title.OpenNotes();
                    ReplaySceneTools.RenderToPng(bootstrap.Camera, path);
                    Debug.Log($"Title screenshot ({theme}): {path}");
                    return;
                }
                bootstrap.Build();
                for (int i = 0; i < games; i++) bootstrap.View.Session.PlayNextGame();
                if (!string.IsNullOrEmpty(cards))
                {
                    string[] parts = cards.Split(',');
                    bootstrap.View.Session.SetStyle(Card(parts, 0));
                }
                if (page == Page.Result) bootstrap.View.PlayNextGame(); // 결과 화면은 한 경기를 더 치러 보여 준다
                bootstrap.View.Navigate(page);
                string progressAt = ReplaySceneTools.Arg("-progressAt");   // 경기 진행 화면: 0~1 진행률
                if (progressAt != null)
                {
                    float at = float.Parse(progressAt, System.Globalization.CultureInfo.InvariantCulture);
                    bootstrap.View.ProgressNextGame().Advance(Basketball.Unity.Results.GameProgress.DurationSeconds * at);
                }
                if (page == Page.Standings && Enum.TryParse(ReplaySceneTools.Arg("-standingsTab"), true, out Basketball.Unity.Rankings.StandingsTab tab))
                {
                    ((Basketball.Unity.Rankings.StandingsPage)bootstrap.View.PageOf(Page.Standings)).SelectTab(tab);
                }
                if (page == Page.Trade && ReplaySceneTools.Arg("-tradeDemo") != null) TradeDemo(bootstrap.View);
                if (page == Page.Roster && Enum.TryParse(ReplaySceneTools.Arg("-rosterTab"), true, out Basketball.Unity.Roster.RosterTab rosterTab))
                {
                    ((Basketball.Unity.Roster.RosterPage)bootstrap.View.PageOf(Page.Roster)).SelectTab(rosterTab);
                }
                if (Enum.TryParse(ReplaySceneTools.Arg("-offseason"), true, out Basketball.Sim.Offseasons.OffseasonPhase phase)) OffseasonDemo(bootstrap.View, phase);
                string watchAt = ReplaySceneTools.Arg("-watchAt");
                if (watchAt != null) CaptureWatch(bootstrap, float.Parse(watchAt, System.Globalization.CultureInfo.InvariantCulture), ReplaySceneTools.Arg("-watchCard"));
                ReplaySceneTools.RenderToPng(bootstrap.Camera, path);
                Debug.Log($"Home screenshot ({theme}, after {games} games): {path}");
            }
            finally
            {
                ThemeSettings.Set(previous);
                Basketball.Unity.Data.BuildEdition.Override = null;
                Basketball.Unity.Data.BuildEdition.PublicOverride = null;
                Basketball.Unity.Career.SaveSlots.Root = null;
            }
        }

        // 관전 화면: 다음 우리 경기를 열고 gameSeconds로 이동, card가 있으면 그 시각에 작전 타임으로 그 작전을 건다
        //   -homeShot out.png -watchAt 1500 [-watchCard RunAndGun]
        private static void CaptureWatch(HomeBootstrap bootstrap, float gameSeconds, string card)
        {
            Basketball.Unity.Watch.WatchGame watch = bootstrap.View.WatchNextGame();
            watch.View.Playing = false;
            watch.View.Seek(gameSeconds * 10f);
            if (!string.IsNullOrEmpty(card)) watch.CallTimeout(Enum.Parse<TacticCardId>(card, true));
            watch.View.Seek(watch.View.TimeDs + 600f); // 카드 뒤 1분
            foreach (var hud in UnityEngine.Object.FindObjectsByType<Basketball.Unity.Replay.ReplayHud>(FindObjectsSortMode.None)) hud.Refresh();
        }

        // 트레이드 화면 예시: 우리 팀 두 번째 선수 ↔ 상대 팀 가장 약한 선수 (-tradeDemo 1)
        private static void TradeDemo(Shell shell)
        {
            var page = (Basketball.Unity.Trade.TradePage)shell.PageOf(Page.Trade);
            var ours = shell.Session.Team.Roster.OrderByDescending(p => p.Ovr).ElementAt(1);
            var theirs = shell.Session.League.Teams[page.OpponentId].Roster.OrderBy(p => p.Ovr).First();
            page.Toggle(ours.Id, true);
            page.Toggle(theirs.Id, false);
        }

        // 오프시즌 화면 예시: 시즌을 끝내고 그 단계까지 진행 (-offseason FreeAgency). FA면 첫 선수를 골라 둔다
        private static void OffseasonDemo(Shell shell, Basketball.Sim.Offseasons.OffseasonPhase phase)
        {
            while (!shell.Session.IsFinished) shell.Session.SimulateDay();
            var page = (Basketball.Unity.OffseasonView.OffseasonPage)shell.PageOf(Page.Offseason);
            page.Begin(shell);
            while (shell.Session.Offseason.Phase < phase) page.Advance(true);
            if (phase == Basketball.Sim.Offseasons.OffseasonPhase.FreeAgency)
            {
                page.SelectAgent(shell.Session.Offseason.Market.Agents.OrderByDescending(a => a.Player.Ovr).First().Player.Id);
            }
            shell.Navigate(Page.Offseason);
        }

        private static TacticCardId? Card(string[] parts, int i) =>
            i < parts.Length && parts[i].Length > 0 ? Enum.Parse<TacticCardId>(parts[i].Trim(), true) : (TacticCardId?)null;
    }
}
