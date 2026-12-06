using System;
using System.IO;
using Basketball.Sim.Generation;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // 재생 장면 만들기와 배치 모드 스크린샷 (화면 확인·회귀 검사용)
    public static class ReplaySceneTools
    {
        public const string ScenePath = "Assets/Scenes/Replay.unity";
        private const int ShotWidth = 1920;
        private const int ShotHeight = 1080;
        private const float CourtShotSeconds = 120f;

        [MenuItem("Basketball/Create Replay Scene")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Replay").AddComponent<ReplayBootstrap>();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"Created {ScenePath}");
        }

        // Unity.exe -batchmode -projectPath unity -executeMethod Basketball.Unity.Editor.ReplaySceneTools.CaptureFromCommandLine
        //   -replayShot <out.png> [-replayAt <경기 시간(초)>] -quit
        public static void CaptureFromCommandLine()
        {
            string path = Arg("-replayShot") ?? throw new ArgumentException("-replayShot <path.png> is required");
            float at = float.TryParse(Arg("-replayAt"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 0f;
            Capture(path, at);
        }

        public static void Capture(string path, float gameSeconds)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrap = new GameObject("Replay").AddComponent<ReplayBootstrap>();
            bootstrap.Build();
            bootstrap.View.Playing = false;
            bootstrap.View.Seek(gameSeconds * 10f);

            bootstrap.Hud.Refresh();
            RenderToPng(bootstrap.Camera, path);
            Debug.Log($"Replay screenshot at {gameSeconds}s: {path}");
        }

        // 구단마다 홈 코트 경기 화면을 찍는다 (코트 가독성 확인용). {폴더}/{약칭}.png
        //   -courtShots <폴더> [-courtPack real] [-courtAt <경기 시간(초)>] -quit
        public static void CaptureCourtsFromCommandLine()
        {
            string folder = Arg("-courtShots") ?? throw new ArgumentException("-courtShots <folder> is required");
            string pack = Arg("-courtPack") ?? LeaguePacks.Real;
            float at = float.TryParse(Arg("-courtAt"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : CourtShotSeconds;
            Directory.CreateDirectory(folder);
            // -nameStyle plain|outline|plate: 이름 글씨 방식 비교용. -courtTeams DET,OKC: 이 구장만
            if (Enum.TryParse(Arg("-nameStyle"), true, out PlayerToken.NameStyle style)) PlayerToken.StyleOverride = style;
            string[] only = Arg("-courtTeams")?.Split(',');
            var teams = LeagueGenerator.Generate(UnityPackLoader.Load(pack), new LeagueOptions(0), 1).Teams;
            for (int i = 0; i < teams.Count; i++)
            {
                string home = teams[i].Identity.Abbr;
                if (only != null && Array.IndexOf(only, home) < 0) continue;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var bootstrap = new GameObject("Replay").AddComponent<ReplayBootstrap>();
                var serialized = new SerializedObject(bootstrap);
                serialized.FindProperty("packId").stringValue = pack;
                serialized.FindProperty("homeAbbr").stringValue = home;
                serialized.FindProperty("awayAbbr").stringValue = teams[(i + 1) % teams.Count].Identity.Abbr;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                bootstrap.Build();
                bootstrap.View.Playing = false;
                bootstrap.View.Seek(at * 10f);
                bootstrap.Hud.Refresh();
                RenderToPng(bootstrap.Camera, Path.Combine(folder, home + ".png"));
            }
            Debug.Log($"Court screenshots ({pack}, {teams.Count} teams): {folder}");
        }

        // 규칙 판 36 기술 동작 장면을 찍는다 (시험 경기 화면, 지금 규칙). {폴더}/{장면}_{1~3}.png: 동작의 앞·가운데·뒤
        //   -movesShots <폴더> [-movesSeed 1] -quit
        public static void CaptureMovesFromCommandLine()
        {
            string folder = Arg("-movesShots") ?? throw new ArgumentException("-movesShots <folder> is required");
            ulong seed = ulong.TryParse(Arg("-movesSeed"), out ulong sd) ? sd : 1UL;
            Directory.CreateDirectory(folder);
            var kinds = new[]
            {
                Basketball.Unity.SpatialTrial.SceneKind.SideStep, Basketball.Unity.SpatialTrial.SceneKind.EuroStep, Basketball.Unity.SpatialTrial.SceneKind.Spin,
                Basketball.Unity.SpatialTrial.SceneKind.DropStep, Basketball.Unity.SpatialTrial.SceneKind.Handoff, Basketball.Unity.SpatialTrial.SceneKind.Bank,
                Basketball.Unity.SpatialTrial.SceneKind.Turnaround, Basketball.Unity.SpatialTrial.SceneKind.LeadPass, Basketball.Unity.SpatialTrial.SceneKind.StepBack,
            };
            foreach (var kind in kinds)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var screen = new GameObject("SpatialTrial").AddComponent<Basketball.Unity.SpatialTrial.SpatialTrialScreen>();
                screen.LatestRules = true;
                int found = -1;
                for (ulong s = seed; s < seed + 30 && found < 0; s++)
                {
                    screen.Draw(s);
                    found = screen.Playback.FindScene(kind, -1);
                }
                if (found < 0)
                {
                    Debug.LogWarning($"Move shot {kind}: not found");
                    continue;
                }
                int leg = found + Basketball.Unity.SpatialTrial.SpatialPlayback.SceneLeadFrames;   // 그 동작의 프레임 사이
                float[] at = { -0.9f, -0.5f, 0.05f, 0.2f, 0.3f, 0.4f, 0.55f, 0.8f };   // 앞 프레임 사이(유로스텝 첫 걸음·치고 들어감)부터
                for (int i = 0; i < at.Length; i++)
                {
                    screen.SeekTo(leg + at[i]);
                    RenderToPng(screen.ShotCamera, Path.Combine(folder, $"{kind}_{i + 1}.png"));
                    // 동작하는 선수의 화면 자리 (찍은 그림에서 잘라 보기용)
                    int mover = kind == Basketball.Unity.SpatialTrial.SceneKind.LeadPass ? screen.Playback.HolderIdAt(leg + 1)   // 리드 패스는 받는 동료
                        : screen.Playback.HolderIdAt(leg) != 0 ? screen.Playback.HolderIdAt(leg) : screen.Playback.HolderIdAt(leg - 1);
                    if (screen.Tokens.TryGetValue(mover, out PlayerToken token))
                    {
                        Vector3 v = screen.ShotCamera.WorldToViewportPoint(token.Position);
                        Debug.Log($"Move pixel {kind}_{i + 1} {Mathf.RoundToInt(v.x * ShotWidth)} {Mathf.RoundToInt((1f - v.y) * ShotHeight)}");
                    }
                }
                Debug.Log($"Move shot {kind}: seed {screen.Seed}, frame {leg}");
                LogMoveGeometry(screen.Playback, leg);
            }
            Debug.Log($"Move screenshots: {folder}");
        }

        // 동작하는 선수(프레임 leg에 공을 가진 선수)와 가장 가까운 수비의 기록 자리 (leg, leg+1, 피트)
        private static void LogMoveGeometry(Basketball.Unity.SpatialTrial.SpatialPlayback p, int leg)
        {
            int off = p.OffenseSide(leg), holder = p.HolderIdAt(leg);
            for (int f = leg - 1; f <= leg + 1; f++)
            {
                Vector2 me = Vector2.zero;
                for (int s = 0; s < 5; s++) if (p.PlayerId(f, off, s) == holder) me = p.PlayerAt(f, off, s);
                Vector2 def = Vector2.zero;
                float best = float.MaxValue;
                for (int s = 0; s < 5; s++)
                {
                    Vector2 d = p.PlayerAt(f, 1 - off, s);
                    if ((d - me).sqrMagnitude < best) { best = (d - me).sqrMagnitude; def = d; }
                }
                Debug.Log($"Move geometry frame {f}: holder {me.x:F1},{me.y:F1} nearest defender {def.x:F1},{def.y:F1}");
            }
        }

        // 카메라(와 그 카메라에 붙은 Screen Space - Camera UI)를 1920×1080 PNG로 저장한다
        public static void RenderToPng(Camera cam, string path)
        {
            var rt = new RenderTexture(ShotWidth, ShotHeight, 24);
            Canvas.ForceUpdateCanvases();   // 화면 기준 배치를 먼저 확정하고
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();   // 렌더 대상(16:9)에 맞춰 다시 배치한 뒤 글자를 또렷하게 만든다
            var sharpened = SharpenCanvases(cam);
            cam.Render();
            foreach (Canvas canvas in sharpened) canvas.renderMode = RenderMode.ScreenSpaceCamera;

            RenderTexture.active = rt;
            var tex = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        // 배치 모드는 화면이 작아 글자가 작은 크기로 만들어진 뒤 1920으로 늘어나 흐리다.
        // 찍는 동안만 캔버스를 같은 자리의 월드 공간 캔버스로 바꿔 글자를 1920 기준(단위당 1픽셀)으로 다시 만든다
        private static System.Collections.Generic.List<Canvas> SharpenCanvases(Camera cam)
        {
            var changed = new System.Collections.Generic.List<Canvas>();
            if (Arg("-noSharpen") != null) return changed;   // 화면 배치가 다른 화면(경기 관전)은 그대로 찍는다
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceCamera || canvas.worldCamera != cam) continue;
                canvas.renderMode = RenderMode.WorldSpace;
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null && scaler.enabled)
                {
                    scaler.dynamicPixelsPerUnit = 1f;
                    scaler.enabled = false;
                    scaler.enabled = true;
                }
                foreach (var graphic in canvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) graphic.SetAllDirty();
                changed.Add(canvas);
            }
            if (changed.Count > 0) Canvas.ForceUpdateCanvases();
            return changed;
        }

        internal static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
