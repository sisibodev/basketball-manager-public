using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Basketball.Unity.SpatialTrial
{
    // 빌드한 실행 파일 점검: BasketballManager.exe -spatialTrial -spatialCheck [-spatialCheckOut <폴더>]
    // 실제 창에서 재생을 돌려 선수 10명과 공이 기록 좌표대로 움직이는지, 버튼이 듣는지 보고 "SPATIAL OK"/"SPATIAL FAIL"을 로그에 남긴다.
    // 폴더를 주면 재생 중 화면을 그림 파일로 남긴다
    public sealed class SpatialTrialCheck : MonoBehaviour
    {
        private const string CheckArg = "-spatialCheck";
        private const string OutArg = "-spatialCheckOut";
        private const float Tolerance = 0.01f;
        private const float JumpFeet = 15f;      // 전력 질주가 틱당 약 9피트: 이보다 크면 시뮬이 옮겨 놓은 것이다
        private const float RealTimeSeconds = 3f;
        private const float FastSeconds = 2f;
        private const float FastSpeed = 8f;
        private const int ShotsAtRealTime = 6;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!args.Contains(CheckArg) || !args.Contains(SpatialTrialScreen.TrialArg)) return;
            new GameObject("SpatialTrialCheck").AddComponent<SpatialTrialCheck>();
        }

        private IEnumerator Start()
        {
            yield return null;
            SpatialTrialScreen screen = FindAnyObjectByType<SpatialTrialScreen>();
            string outDir = OutDir();
            string failure = Check(() => screen != null && screen.Playback != null, "the trial screen did not build a game");
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }

            float start = screen.Cursor;
            if (FindAnyObjectByType<AudioListener>() == null)
            {
                Finish("nothing is listening: the game sounds would be silent");
                yield break;
            }
            for (int i = 0; i < ShotsAtRealTime; i++)
            {
                yield return new WaitForSecondsRealtime(RealTimeSeconds / ShotsAtRealTime);
                failure = VerifyPositions(screen);
                if (failure != null)
                {
                    Finish(failure);
                    yield break;
                }
                Shot(outDir, $"play-{i}.png");
            }
            // 프레임마다 길이가 달라(점프볼 2.2초, 덩크 1.4초) 프레임 수가 아니라 재생 시간으로 잰다
            float realTimeFrames = screen.Cursor - start;
            float played = screen.Playback.PlaySeconds(start, screen.Cursor);
            failure = Check(() => played > 0.5f * RealTimeSeconds, $"playback barely moved at 1x ({realTimeFrames} frames, {played}s)");
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }

            float before = screen.Cursor;
            failure = Click(screen, "Speed 8");
            if (failure == null) failure = Check(() => Mathf.Approximately(screen.Speed, FastSpeed), "the 8x button did not change the speed");
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }
            yield return new WaitForSecondsRealtime(FastSeconds);
            float fastFrames = screen.Cursor - before;
            Shot(outDir, "fast.png");
            yield return null;

            failure = Click(screen, "Play");
            float paused = screen.Cursor;
            yield return new WaitForSecondsRealtime(0.3f);
            if (failure == null) failure = Check(() => Mathf.Approximately(paused, screen.Cursor), "pause did not stop the playback");
            if (failure == null) failure = Check(() => fastFrames > realTimeFrames * 2f, $"8x was not faster than 1x ({fastFrames} vs {realTimeFrames})");
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }

            SpatialPlayback first = screen.Playback;
            string firstTeams = $"{first.HomeTeam.Identity.KoreanName} vs {first.AwayTeam.Identity.KoreanName}";
            int jumps = first.CountJumps(JumpFeet);
            screen.SeekToEnd();
            yield return null;
            failure = Check(() => first.HomeScore(first.LastFrame) == first.Result.HomeScore && first.AwayScore(first.LastFrame) == first.Result.AwayScore,
                "the final score on screen differs from the game result");
            Shot(outDir, "final.png");
            yield return null;
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }

            int playedBeforeRedraw = screen.Sound.Played;
            ulong oldSeed = screen.Seed;
            failure = Click(screen, SpatialTrialScreen.RedrawButton);
            yield return new WaitForSecondsRealtime(0.5f);
            if (failure == null) failure = Check(() => screen.Seed != oldSeed && !ReferenceEquals(first, screen.Playback), "redraw did not make a new game");
            if (failure == null) failure = VerifyPositions(screen);
            Shot(outDir, "redraw.png");
            yield return null;
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }

            // 장면 버튼: 자유투 장면으로 건너뛰면 곧 자유투가 나온다
            float beforeScene = screen.Cursor;
            failure = Click(screen, SpatialTrialScreen.ScenePrefix + SceneKind.FreeThrow);
            yield return null;
            if (failure == null)
            {
                int frame = Mathf.FloorToInt(screen.Cursor);
                SpatialPlayback p = screen.Playback;
                int end = Mathf.Min(frame + SpatialPlayback.SceneLeadFrames + 1, p.LastFrame);
                bool found = false;
                for (int e = p.Result.Trace.EventCount(frame); e < p.Result.Trace.EventCount(end) && !found; e++) found = p.Result.Events[e].Type == GameEventType.FreeThrow;
                failure = Check(() => found && !Mathf.Approximately(beforeScene, screen.Cursor), "the free-throw scene button did not jump to a free throw");
            }
            Shot(outDir, "scene.png");
            yield return null;
            if (failure != null)
            {
                Finish(failure);
                yield break;
            }

            Debug.Log($"SPATIAL OK: sounds played {playedBeforeRedraw}, {firstTeams} seed {oldSeed}, {first.FrameCount} frames, final {first.Result.HomeScore}-{first.Result.AwayScore}, " +
                $"1x {realTimeFrames:0.0} frames in {RealTimeSeconds}s, 8x {fastFrames:0.0} frames in {FastSeconds}s, jumps over {JumpFeet}ft per frame: {jumps}, " +
                $"redraw {screen.Playback.HomeTeam.Identity.KoreanName} vs {screen.Playback.AwayTeam.Identity.KoreanName}");
            Application.Quit(0);
        }

        private static string Check(Func<bool> condition, string message) => condition() ? null : message;

        // 버튼의 화면 위치로 UI 입력 경로를 태워 누른다: 다른 것이 가리고 있으면 맨 위 물체가 버튼이 아니어서 실패한다
        private static string Click(SpatialTrialScreen screen, string name)
        {
            Canvas canvas = screen.Canvas;
            Button button = canvas.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name);
            if (button == null) return $"no button {name}";
            var rect = (RectTransform)button.transform;
            Vector2 at = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            if (hits.Count == 0) return $"nothing under button {name} at {at}";
            if (hits[0].gameObject != button.gameObject) return $"{hits[0].gameObject.name} covers button {name}";
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            return null;
        }

        // 화면의 선수 10명과 공이 재생 데이터와 같은 자리에 있는가
        private static string VerifyPositions(SpatialTrialScreen screen)
        {
            var poses = new List<PlayerPose>();
            screen.Playback.PlayersAt(screen.Cursor, poses);
            int visible = screen.Tokens.Values.Count(t => t.Visible);
            if (visible != poses.Count) return $"{visible} players on screen, expected {poses.Count}";
            foreach (PlayerPose pose in poses)
            {
                if (!screen.Tokens[pose.Id].Visible) return $"player {pose.Id} should be on the court";
                if (Vector2.Distance(screen.Tokens[pose.Id].Position, pose.Position) > Tolerance) return $"player {pose.Id} is not at the recorded position";
            }
            Vector2 ball = screen.Ball.localPosition;
            return Vector2.Distance(ball, screen.Playback.BallAt(screen.Cursor)) > Tolerance ? "the ball is not on its path" : null;
        }

        private static string OutDir()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, OutArg);
            if (i < 0 || i + 1 >= args.Length) return null;
            Directory.CreateDirectory(args[i + 1]);
            return args[i + 1];
        }

        private static void Shot(string dir, string name)
        {
            if (dir != null) ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
        }

        private static void Finish(string failure)
        {
            Debug.LogError($"SPATIAL FAIL {failure}");
            Application.Quit(1);
        }
    }
}
