using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Records;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 글자 겹침 검사 (2026-11-17 사용자: 화면마다 긴 이름이 두 줄로 넘어가 아래 글과 겹쳤다).
    // 주요 화면을 그린 뒤, 한 줄 높이 칸에서 줄이 넘어간 글과 한 줄 고정 글이 칸 밖으로 넘친 것을 찾는다.
    // 실제 리그 팩(긴 이름이 많다)이 있으면 그것으로, 없으면 가상 리그로 본다
    public sealed class TextOverflowTests
    {
        private const float LineFactor = 1.9f;   // 칸 높이가 글자 크기 × 1.9보다 낮으면 한 줄 칸으로 본다
        private const float SpillAllowance = 6f; // 한 줄 고정 글이 칸 폭보다 이만큼 넘치는 것까지는 봐준다

        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-overflow-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
                Object.DestroyImmediate(go);
        }

        private static string Pack => UnityPackLoader.Exists("real") ? "real" : "fictional";

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(Pack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20, packId: Pack);

        // 2026-11-17 사용자: 저장 슬롯 줄 "육성 · 파워차 (긴 팀 이름)"이 두 줄로 넘어가 아래 줄과 겹쳤다
        [Test]
        public void TitleSaveSlots_HaveNoWrappedOrSpillingSingleLineText()
        {
            PlayerCareerSession p = NewCareer();
            p.PlayNextGame();
            SaveSlots.Save(2, p);
            var home = new GameObject("Home").AddComponent<Basketball.Unity.Home.HomeBootstrap>();
            home.ShowTitle();
            List<string> problems = Overflows(home.Title.Canvas, "Title").ToList();
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void MainScreens_HaveNoWrappedOrSpillingSingleLineText()
        {
            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 3; i++) p.PlayNextGame();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            var problems = new List<string>();

            foreach (Page page in new[] { Page.PlayerHome, Page.Schedule, Page.Standings, Page.TeamRoster, Page.CareerRecord, Page.LeagueNews,
                         Page.MyHouse, Page.MySkills, Page.HallOfFame, Page.PlayStyle, Page.TacticBook, Page.PlayerSearch })
            {
                shell.Navigate(page);
                problems.AddRange(Overflows(shell.Canvas, page.ToString()));
            }

            var records = (LeagueRecordsPage)shell.PageOf(Page.LeagueRecords);
            shell.Navigate(Page.LeagueRecords);
            foreach (RecordScope scope in new[] { RecordScope.Career, RecordScope.Season, RecordScope.Game })
            {
                records.Pick(scope);
                problems.AddRange(Overflows(shell.Canvas, $"LeagueRecords {scope}"));
            }

            // 이름이 가장 긴 팀 · 선수
            Team longTeam = p.League.Teams.OrderByDescending(t => t.Identity.KoreanName.Length).First(t => t.Id != p.TeamId);
            shell.ShowTeamRoster(longTeam.Id);
            problems.AddRange(Overflows(shell.Canvas, $"TeamRoster {longTeam.Identity.KoreanName}"));
            foreach (Player pl in p.League.Teams.SelectMany(t => t.Roster).OrderByDescending(x => x.KoreanName.Length).Take(3))
            {
                shell.ShowPlayer(pl.Id);
                problems.AddRange(Overflows(shell.Canvas, $"PlayerInfo {pl.KoreanName}"));
            }

            shell.Navigate(Page.PlayerHome);
            shell.PlayNextGame();
            problems.AddRange(Overflows(shell.Canvas, "Result"));

            Assert.That(problems, Is.Empty, $"{problems.Count} labels overflow:\n" + string.Join("\n", problems.Take(60)));
        }

        // 한 줄 칸에서 줄이 넘어간 글 · 한 줄 고정 글이 칸 폭보다 넘친 것 (가운데 · 오른쪽 맞춤 글은 양옆으로 넘쳐도 이웃과 덜 겹치지만 함께 본다)
        internal static IEnumerable<string> Overflows(Component root, string where)
        {
            var gen = new TextGenerator();
            foreach (Text t in root.GetComponentsInChildren<Text>())
            {
                if (string.IsNullOrEmpty(t.text) || !t.enabled || t.color.a < 0.05f) continue;
                Rect r = t.rectTransform.rect;
                if (r.width < 4f || r.height < 4f) continue;
                bool singleLineBox = r.height < t.fontSize * LineFactor && t.text.IndexOf('\n') < 0;
                if (!singleLineBox) continue;

                if (t.horizontalOverflow == HorizontalWrapMode.Wrap)
                {
                    TextGenerationSettings s = t.GetGenerationSettings(new Vector2(r.width, 10000f));
                    s.verticalOverflow = VerticalWrapMode.Overflow;
                    gen.Populate(t.text, s);
                    if (gen.lineCount > 1) yield return $"[{where}] wraps: {NodePath(t)} \"{t.text}\" ({r.width:0}x{r.height:0}, size {t.fontSize})";
                }
                else
                {
                    float need = t.preferredWidth;
                    if (need > r.width + SpillAllowance) yield return $"[{where}] spills: {NodePath(t)} \"{t.text}\" (needs {need:0}, box {r.width:0}, size {t.fontSize})";
                }
            }
        }

        private static string NodePath(Component c)
        {
            var names = new List<string>();
            for (Transform x = c.transform; x != null && names.Count < 4; x = x.parent) names.Add(x.name);
            names.Reverse();
            return string.Join("/", names);
        }
    }
}
