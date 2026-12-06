using System;
using System.Collections;
using System.IO;
using System.Linq;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Home
{
    // 빌드한 실행 파일 점검: BasketballManager.exe -smokeTest 로 켜면 타이틀에서 첫 팀으로 시작해 3경기를 치르고,
    // 모든 메뉴 화면을 그린 뒤 임시 슬롯에 저장·불러오기를 하고 "SMOKE OK"/"SMOKE FAIL"을 로그에 남기고 끝낸다 (종료 코드 0/1).
    // 인자가 없으면 아무 일도 하지 않는다
    public sealed class SmokeTest : MonoBehaviour
    {
        private const int Games = 3;

        // 감독 모드 커리어에는 없는 육성 모드 화면
        private static readonly Page[] PlayerModeOnly = { Page.PlayerHome, Page.TeamRoster, Page.CareerRecord, Page.Retirement, Page.TrainingPick, Page.WinterCamp, Page.ContractOffers,
            Page.LeagueNews, Page.FreeAgencyDays, Page.DraftResults, Page.Retirees, Page.MyHouse, Page.MySkills, Page.HallOfFame, Page.LeagueRecords, Page.ReplayBox, Page.TacticBook, Page.PlayStyle, Page.PlayerInfo,
            Page.OffseasonCamp, Page.AgingCare, Page.FaRequest, Page.Rehab, Page.PlayerSearch };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            if (!Environment.GetCommandLineArgs().Contains("-smokeTest")) return;
            DontDestroyOnLoad(new GameObject("SmokeTest").AddComponent<SmokeTest>());
        }

        // 단계 사이에 한 프레임씩 쉰다 (플레이 모드에서는 다시 그린 화면의 옛 오브젝트가 프레임 끝에 지워진다)
        private IEnumerator Start()
        {
            HomeBootstrap boot = null;
            Action[] steps =
            {
                () => boot = PickFirstTeam(),
                () => Click(boot.Title.Canvas, "Start"),
                () => Play(boot),
            };
            foreach (Action step in steps)
            {
                yield return null;
                try
                {
                    step();
                }
                catch (Exception e)
                {
                    Debug.LogError($"SMOKE FAIL {e}");
                    Application.Quit(1);
                    yield break;
                }
            }
            yield return MeasureFrames(boot);   // 프레임 측정은 실패해도 스모크 결과를 바꾸지 않는다
            Application.Quit(0);
        }

        // ── 프레임 측정: 관전 화면을 1배속 PerfNormalSeconds초 + 4배속 PerfFastSeconds초 재생하며 프레임 시간 · GC 할당을 잰다.
        // 로그에 한 줄 "PERF frameAvg=.. frameP95=.. frameMax=.. fps=.. gcPerFrame=..(KB) gcCount=.. screen=watch" (릴리스 스크립트가 ^PERF (.*)$로 읽는다).
        // -batchmode에서는 GPU로 그리지 않아 CPU 쪽 시간만 나온다
        private const float PerfNormalSeconds = 12f, PerfFastSeconds = 3f, PerfWarmupSeconds = 1f;

        private IEnumerator MeasureFrames(HomeBootstrap boot)
        {
            Watch.WatchGame watch;
            float speedBefore;
            try
            {
                watch = boot.View.WatchNextGame();
                speedBefore = watch.View.Speed;
                watch.View.Speed = 1f;
                watch.View.Seek(watch.View.Timeline.PeriodStartDs(2));   // 2쿼터 시작부터 (선수들이 코트에 다 있다)
                watch.View.Playing = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"PERF skipped: {e.Message}");
                yield break;
            }

            var perf = new FrameStats();
            for (float t = 0f; t < PerfWarmupSeconds; t += Time.unscaledDeltaTime) yield return null;
            perf.Begin();
            for (float t = 0f; t < PerfNormalSeconds; t += Time.unscaledDeltaTime)
            {
                yield return null;
                perf.Frame();
            }
            watch.View.Speed = 4f;
            for (float t = 0f; t < PerfFastSeconds; t += Time.unscaledDeltaTime)
            {
                yield return null;
                perf.Frame();
            }
            try
            {
                Debug.Log(perf.Line("watch"));
                Debug.Log($"PERFNOTE gc source = {perf.Source}");   // "PERF "로 시작하지 않게 (릴리스 스크립트는 마지막 PERF 줄을 읽는다)
                watch.View.Speed = speedBefore;   // 배속 설정은 원래대로
                watch.Finish();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"PERF cleanup: {e.Message}");
            }
            perf.Dispose();
        }

        // 프레임 시간(Time.unscaledDeltaTime)과 GC 할당. 할당은 프로파일러 카운터(GC Allocated In Frame)가 있으면 그것으로,
        // 없으면 관리 힙 사용량 증가분(줄어든 프레임은 GC로 보고 뺀다)으로 어림한다
        private sealed class FrameStats : IDisposable
        {
            private readonly System.Collections.Generic.List<float> _ms = new System.Collections.Generic.List<float>(4096);
            private global::Unity.Profiling.ProfilerRecorder _gcAlloc;
            private long _bytes, _lastMono;
            private int _gcStart, _allocFrames;
            private bool _counter;

            public string Source => _counter ? "GC Allocated In Frame" : "Profiler.GetMonoUsedSizeLong increases";

            public void Begin()
            {
                _gcAlloc = global::Unity.Profiling.ProfilerRecorder.StartNew(global::Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
                _counter = _gcAlloc.Valid;
                _lastMono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                _gcStart = GC.CollectionCount(0);
            }

            public void Frame()
            {
                _ms.Add(Time.unscaledDeltaTime * 1000f);
                if (_counter)
                {
                    _bytes += Math.Max(0L, _gcAlloc.LastValue);
                    _allocFrames++;
                    return;
                }
                long mono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                if (mono > _lastMono) _bytes += mono - _lastMono;
                _lastMono = mono;
                _allocFrames++;
            }

            public string Line(string screen)
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                if (_ms.Count == 0) return $"PERF frameAvg=0 frameP95=0 frameMax=0 fps=0 gcPerFrame=0 gcCount=0 screen={screen}";
                var sorted = new System.Collections.Generic.List<float>(_ms);
                sorted.Sort();
                float sum = 0f;
                foreach (float m in _ms) sum += m;
                float avg = sum / _ms.Count;
                float p95 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.95f) - 1, 0, sorted.Count - 1)];
                float max = sorted[sorted.Count - 1];
                double kb = _allocFrames > 0 ? _bytes / 1024.0 / _allocFrames : 0.0;
                return string.Format(inv, "PERF frameAvg={0:0.00} frameP95={1:0.00} frameMax={2:0.00} fps={3:0.0} gcPerFrame={4:0.00} gcCount={5} screen={6}",
                    avg, p95, max, avg > 0f ? 1000f / avg : 0f, kb, GC.CollectionCount(0) - _gcStart, screen);
            }

            public void Dispose()
            {
                if (_gcAlloc.Valid) _gcAlloc.Dispose();
            }
        }

        private static HomeBootstrap PickFirstTeam()
        {
            HomeBootstrap boot = FindAnyObjectByType<HomeBootstrap>();
            if (boot == null) throw new InvalidOperationException("no HomeBootstrap in the first scene");
            if (boot.Title == null) throw new InvalidOperationException("the game did not open on the title screen");
            boot.Title.PickMode(false);   // 타이틀 기본은 육성 모드: 스모크 테스트는 감독 모드로 한 시즌을 돈다
            boot.Title.Canvas.GetComponentsInChildren<Button>().First(b => b.name.StartsWith("Team ")).onClick.Invoke();
            return boot;
        }

        private static void Click(Canvas canvas, string name) =>
            canvas.GetComponentsInChildren<Button>().First(b => b.name == name && b.interactable).onClick.Invoke();

        private static void Play(HomeBootstrap boot)
        {
            Shell shell = boot.View;
            if (shell == null) throw new InvalidOperationException("starting a career did not open the main screen");
            SaveSlots.Root = Path.Combine(Application.temporaryCachePath, "smoke");   // 경기마다 쓰는 자동 저장이 사용자 세이브를 덮지 않게 먼저 옮긴다
            for (int i = 0; i < Games; i++) shell.PlayNextGame();
            if (!File.Exists(SaveSlots.PathOf(SaveSlots.Auto))) throw new InvalidOperationException("no autosave after the games");
            foreach (Page page in Enum.GetValues(typeof(Page)))
            {
                if (!PlayerModeOnly.Contains(page)) shell.Navigate(page);
            }

            SaveSlots.Save(1, shell.Session);
            CareerSession loaded = SaveSlots.Load(1);
            if (loaded.Season.Day != shell.Session.Season.Day || loaded.Record.Wins != shell.Session.Record.Wins)
            {
                throw new InvalidOperationException("the loaded career differs from the saved one");
            }
            Debug.Log($"SMOKE OK: {shell.Session.Team.Identity.KoreanName} {shell.Session.Record.Wins}-{shell.Session.Record.Losses}, " +
                $"day {loaded.Season.Day + 1}, save {new FileInfo(SaveSlots.PathOf(1)).Length} bytes");
        }
    }
}
