using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using Basketball.Unity.Watch;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Basketball.Unity.Tests
{
    // 경기 화면의 프레임당 할당 (프로파일러 카운터 GC Allocated In Frame) 과 시간을 잰다. 결과는 "PERFTEST ..." 줄로 로그에 남는다.
    // 화면 갱신(Canvas.ForceUpdateCanvases)까지 한 프레임으로 센다
    public sealed class PerfAllocationTests
    {
        private const float Frame = 1f / 60f;
        private const int BenchRefreshDs = 300;   // 벤치 칸 값을 다시 읽는 주기 (MyGameScreen.Board.cs, 경기 시간 30초)
        private const int Warmup = 120;
        private const int Frames = 600;

        private string _root;
        private Camera _camera;
        private int _highlightsBefore;
        private string _previousTheme;

        [SetUp]
        public void SetUp()
        {
            _previousTheme = ThemeSettings.Current.Name;
            _root = Path.Combine(Path.GetTempPath(), "bb-perf-tests-" + Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _highlightsBefore = PlayerPrefs.GetInt(MyGameScreen.HighlightsKey, -1);
            PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
        }

        [TearDown]
        public void TearDown()
        {
            ThemeSettings.Set(_previousTheme);
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (_highlightsBefore < 0) PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
            else PlayerPrefs.SetInt(MyGameScreen.HighlightsKey, _highlightsBefore);
            PlayerPrefs.Save();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private readonly struct Sample
        {
            public Sample(long bytes, double ms, double maxMs, int frames, long medianBytes, long maxBytes)
            {
                MedianBytes = medianBytes;
                MaxBytes = maxBytes;
                Bytes = bytes;
                Ms = ms;
                MaxMs = maxMs;
                FrameCount = frames;
            }

            public long Bytes { get; }
            public long MedianBytes { get; }   // 프레임 하나의 가운데 값 (가끔 다시 그리는 프레임을 뺀 평소 값)
            public long MaxBytes { get; }
            public double Ms { get; }
            public double MaxMs { get; }
            public int FrameCount { get; }
            public long BytesPerFrame => FrameCount > 0 ? Bytes / FrameCount : 0;
            public double MsPerFrame => FrameCount > 0 ? Ms / FrameCount : 0;
        }

        // frame()이 false를 돌려주면 일찍 멈춘다
        private static Sample Measure(Func<bool> frame, int frames)
        {
            for (int i = 0; i < 3; i++) GC.Collect();
            var watch = new Stopwatch();
            double max = 0;
            int done = 0;
            // 에디터 Mono는 GC.GetAllocatedBytesForCurrentThread가 0을 돌려준다. 테스트는 에디터 한 프레임 안에서 돌아 이 값이 누적된다
            using var rec = global::Unity.Profiling.ProfilerRecorder.StartNew(global::Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            Assert.That(rec.Valid, Is.True, "GC Allocated In Frame counter");
            long before = rec.CurrentValue;
            var perFrame = new long[frames];
            while (done < frames)
            {
                long frameStart = rec.CurrentValue;
                long tick = watch.ElapsedTicks;
                watch.Start();
                bool go = frame();
                Canvas.ForceUpdateCanvases();
                watch.Stop();
                max = Math.Max(max, (watch.ElapsedTicks - tick) * 1000.0 / Stopwatch.Frequency);
                perFrame[done] = rec.CurrentValue - frameStart;
                done++;
                if (!go) break;
            }
            long bytes = rec.CurrentValue - before;
            long[] used = perFrame.Take(done).OrderBy(b => b).ToArray();
            return new Sample(bytes, watch.Elapsed.TotalMilliseconds, max, done, used.Length > 0 ? used[used.Length / 2] : 0, used.Length > 0 ? used[used.Length - 1] : 0);
        }

        private static void Report(string name, Sample s) =>
            UnityEngine.Debug.Log($"PERFTEST {name} bytesPerFrame={s.BytesPerFrame} medianBytes={s.MedianBytes} maxFrameBytes={s.MaxBytes} msPerFrame={s.MsPerFrame:0.000} maxMs={s.MaxMs:0.00} frames={s.FrameCount}");

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);

        private MyGameScreen NewGame()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            MyGameScreen game = shell.PlayerPlayNextGame();
            Assert.That(game, Is.Not.Null);
            game.DismissIntro();
            return game;
        }

        [Test]
        public void MyGame_CourtView_AllocationPerFrame()
        {
            MyGameScreen game = NewGame();
            game.View.Seek(game.View.Timeline.PeriodStartDs(2));
            game.WatchFromBench();
            for (int i = 0; i < Warmup; i++) game.Advance(Frame);
            Sample s = Measure(() =>
            {
                game.Advance(Frame);
                return !game.Finished;
            }, Frames);
            Report($"myGameCourt trace={game.View.TraceMode} mode={game.Mode}", s);
            Assert.That(s.FrameCount, Is.GreaterThan(100));
        }

        [Test]
        public void MyGame_BenchView_AllocationPerFrame()
        {
            MyGameScreen game = NewGame();
            int bench = -1;
            for (int ds = 600; ds < game.View.Timeline.LengthDs - 3000; ds += 50)
            {
                if (!MyGameFlow.IsOnCourt(game.View.Timeline, ds, game.MyId) && !MyGameFlow.IsOnCourt(game.View.Timeline, ds + 1500, game.MyId))
                {
                    bench = ds;
                    break;
                }
            }
            Assume.That(bench, Is.GreaterThanOrEqualTo(0), "my player sits for a while");
            game.View.Seek(bench);
            game.BackToBench();
            Assert.That(game.Mode, Is.EqualTo(MyGameView.Bench));
            for (int i = 0; i < 5; i++) game.Advance(Frame);
            Sample s = Measure(() =>
            {
                game.Advance(Frame);
                return game.Mode == MyGameView.Bench && !game.Finished;
            }, Frames);
            Report("myGameBench", s);
        }

        [Test]
        public void MyGame_HighlightsSkip_AllocationPerFrame()
        {
            MyGameScreen game = NewGame();
            game.SetHighlightsOnly(true);
            for (int i = 0; i < 5 && game.Mode != MyGameView.Skip; i++) game.Advance(Frame);
            Assume.That(game.Mode, Is.EqualTo(MyGameView.Skip), "starts between my scenes");
            Sample s = Measure(() =>
            {
                game.Advance(Frame);
                return game.Mode == MyGameView.Skip && !game.Finished;
            }, Frames);
            Report("myGameSkip", s);
        }

        // 값만 바꿔 온 화면이 처음부터 다시 그린 화면과 같은가 (보이는 글자 · 칸의 자리 · 크기 · 색)
        private static string[] Visible(MyGameScreen game) =>
            game.Hud.GetComponentsInChildren<Graphic>()
                .Where(g => g.enabled && g.gameObject.activeInHierarchy)
                .Select(g =>
                {
                    RectTransform rt = g.rectTransform;
                    Vector3 p = rt.position;
                    string what = g is Text text ? $"T:{text.text}|{text.fontSize}|{text.font?.name}|{text.fontStyle}" : $"G:{g.GetType().Name}";
                    return $"{what}|{g.color}|{p.x:0.00},{p.y:0.00}|{rt.rect.width:0.0}x{rt.rect.height:0.0}";
                })
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToArray();

        private static void AssertSameAsRebuild(MyGameScreen game)
        {
            string[] inPlace = Visible(game);
            game.TogglePause();   // 두 번 눌러 상태는 그대로, 화면은 처음부터 다시 그린다
            game.TogglePause();
            string[] rebuilt = Visible(game);
            TestContext.WriteLine($"t={game.View.TimeDs} timeout={game.View.InTimeout} mode={game.Mode}");
            foreach (string s in inPlace.Except(rebuilt)) TestContext.WriteLine("in-place only: " + s);
            foreach (string s in rebuilt.Except(inPlace)) TestContext.WriteLine("rebuilt only: " + s);
            Assert.That(inPlace.Except(rebuilt), Is.Empty, "only in the in-place screen");
            Assert.That(rebuilt.Except(inPlace), Is.Empty, "only in the rebuilt screen");
        }

        [Test]
        public void MyGame_BenchView_ValuesUpdatedInPlace_MatchAFreshRebuild()
        {
            MyGameScreen game = NewGame();
            int bench = -1;
            for (int ds = 600; ds < game.View.Timeline.LengthDs - 3000; ds += 50)
            {
                if (!MyGameFlow.IsOnCourt(game.View.Timeline, ds, game.MyId) && !MyGameFlow.IsOnCourt(game.View.Timeline, ds + 1500, game.MyId))
                {
                    bench = ds;
                    break;
                }
            }
            Assume.That(bench, Is.GreaterThanOrEqualTo(0), "my player sits for a while");
            game.View.Seek(bench);
            game.BackToBench();
            for (int i = 0; i < 40 && game.Mode == MyGameView.Bench; i++) game.Advance(Frame);
            // 벤치 칸은 경기 시간 30초마다 값을 다시 읽는다: 막 다시 읽은 순간에 비교한다 (그 사이에는 그 순간의 값을 보여 주는 게 맞다)
            int tick = (int)game.TimeDs / BenchRefreshDs;
            for (int i = 0; i < 2000 && game.Mode == MyGameView.Bench && (int)game.TimeDs / BenchRefreshDs == tick; i++) game.Advance(Frame);
            Assume.That(game.Mode, Is.EqualTo(MyGameView.Bench));
            AssertSameAsRebuild(game);
        }

        [Test]
        public void MyGame_HighlightsSkip_ValuesUpdatedInPlace_MatchAFreshRebuild()
        {
            MyGameScreen game = NewGame();
            game.SetHighlightsOnly(true);
            for (int i = 0; i < 5 && game.Mode != MyGameView.Skip; i++) game.Advance(Frame);
            for (int i = 0; i < 30 && game.Mode == MyGameView.Skip; i++) game.Advance(Frame);
            Assume.That(game.Mode, Is.EqualTo(MyGameView.Skip));
            AssertSameAsRebuild(game);
        }

        [Test]
        public void MyGame_CourtFeed_PooledRows_MatchAFreshRebuild()
        {
            MyGameScreen game = NewGame();
            game.View.Seek(game.View.Timeline.PeriodStartDs(2));
            game.WatchFromBench();
            for (int i = 0; i < 900 && !game.Finished; i++) game.Advance(Frame);   // 새 중계가 여러 번 들어온다
            // 1초마다 바뀌는 글("투입 5분 28초째" · 출전 "5:28")은 한 프레임 앞 시각으로 그려져 있다: 시간 0으로 한 번 갱신해 같은 시각에서 비교한다
            // (규칙 판 38 경기에서 비교 순간이 투입 시간 초 경계에 걸려 1초 차이가 났다)
            game.Advance(0f);
            AssertSameAsRebuild(game);
        }

        [Test]
        public void Watch_PanelValuesUpdatedInPlace_MatchAFreshRender()
        {
            WatchGame watch = OpenWatch();
            Action update = Updater(watch);
            watch.View.Playing = false;
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(3));
            update();
            for (int i = 0; i < 1200 && !watch.View.Finished; i++)   // 경기 시간 40초: 패널 값을 네 번 다시 읽는다
            {
                watch.View.Step(Frame * 2f);
                update();
            }
            // 패널 값을 막 다시 읽은 순간에서 비교한다 (그 뒤로는 다음 10초까지 그 순간의 값을 보여 준다)
            int tick = (int)watch.View.TimeDs / 100;
            while ((int)watch.View.TimeDs / 100 == tick && !watch.View.Finished) watch.View.Step(Frame);
            update();
            string[] inPlace = PanelGraphics(watch);
            typeof(WatchGame).GetMethod("RenderPanel", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(watch, null);
            string[] rendered = PanelGraphics(watch);
            Assert.That(inPlace, Is.EqualTo(rendered));
        }

        private static string[] PanelGraphics(WatchGame watch) =>
            watch.Panel.GetComponentsInChildren<Graphic>()
                .Where(g => g.enabled && g.gameObject.activeInHierarchy)
                .Select(g => $"{(g is Text t ? t.text : g.GetType().Name)}|{g.color}|{g.rectTransform.position.x:0.00},{g.rectTransform.position.y:0.00}")
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToArray();

        private WatchGame OpenWatch()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            Shell shell = bootstrap.View;
            shell.Navigate(Page.GamePlan);
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Watch").onClick.Invoke();
            WatchGame watch = Object.FindAnyObjectByType<WatchGame>();
            Assert.That(watch, Is.Not.Null);
            return watch;
        }

        private static GameResult TracedGame(ulong seed)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, quarterlyCoaching: true);
            return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
        }

        private static GameResult ScriptGame(ulong seed)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            return GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReplayView_Step_AllocationPerFrame(bool traced)
        {
            var root = new GameObject("PerfReplay");
            var view = new GameObject("Players").AddComponent<ReplayView>();
            view.transform.SetParent(root.transform, false);
            view.Init(ReplayTimeline.Build(traced ? TracedGame(7) : ScriptGame(7)), Color.white, Color.red);
            view.Playing = false;
            Assert.That(view.TraceMode, Is.EqualTo(traced));
            view.Seek(view.Timeline.PeriodStartDs(2));
            for (int i = 0; i < Warmup; i++) view.Step(Frame);
            Sample s = Measure(() =>
            {
                view.Step(Frame);
                return !view.Finished;
            }, Frames);
            Report($"replayView trace={traced}", s);
        }

        [Test]
        public void Watch_Update_AllocationPerFrame_LateInTheGame()
        {
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.Build();
            Shell shell = bootstrap.View;
            shell.Navigate(Page.GamePlan);
            shell.Canvas.GetComponentsInChildren<Button>().First(b => b.name == "Watch").onClick.Invoke();
            WatchGame watch = Object.FindAnyObjectByType<WatchGame>();
            Assert.That(watch, Is.Not.Null);
            Action update = Updater(watch);
            watch.View.Playing = false;
            watch.View.Seek(watch.View.Timeline.PeriodStartDs(4) + 600f);
            for (int i = 0; i < Warmup; i++)
            {
                watch.View.Step(Frame);
                update();
            }
            // 패널은 경기 시간 10초마다 다시 읽는다: 2배속 600프레임 = 경기 시간 20초 (두 번)
            Sample s = Measure(() =>
            {
                watch.View.Step(Frame * 2f);
                update();
                return !watch.View.Finished;
            }, Frames);
            Report($"watchLate trace={watch.View.TraceMode}", s);
        }

        // MonoBehaviour의 private Update를 할당 없이 부르는 대리자 (점수판 ReplayHud는 따로 재지 않는다)
        private static Action Updater(MonoBehaviour target)
        {
            if (target == null) return null;
            MethodInfo m = target.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return m != null ? (Action)Delegate.CreateDelegate(typeof(Action), target, m) : null;
        }
    }
}
