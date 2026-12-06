using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // Windows 64비트 실행 파일 빌드. 저장소 data/를 StreamingAssets로 먼저 복사하고, Build Settings의 장면(Home이 첫 장면)을 넣는다.
    //   Unity.exe -batchmode -quit -projectPath unity -executeMethod Basketball.Unity.Editor.BuildTools.BuildFromCommandLine [-buildOut <exe 경로>] [-edition friends]
    // -edition friends: 지인 빌드 (FRIENDS_BUILD 정의. 새 커리어는 실제 · 가상 리그를 고른다: BuildEdition)
    // -edition public: 공개판 (PUBLIC_BUILD 정의. 가상 리그만, 실제 리그 팩·연도 자료·구단 그림을 넣지 않는다)
    public static class BuildTools
    {
        public const string ExeName = "BasketballManager.exe";
        public const string FriendsDefine = "FRIENDS_BUILD";
        public const string PublicDefine = "PUBLIC_BUILD";

        public static string DefaultOutput => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows", ExeName));

        [MenuItem("Basketball/Build Windows")]
        public static void BuildWindows() => Build(DefaultOutput);

        public static void BuildFromCommandLine()
        {
            string edition = ReplaySceneTools.Arg("-edition");
            if (edition != null && edition != "friends" && edition != "public") throw new ArgumentException($"-edition {edition}: only 'friends' or 'public' is known");
            string exePath = ReplaySceneTools.Arg("-buildOut") ?? DefaultOutput;
            if (edition == "public") BuildPublic(exePath);
            else Build(exePath, edition == "friends");
        }

        // 공개판: 실제 리그 그림을 숨기고 StreamingAssets에서 실제 리그 데이터를 지운 채 빌드한 뒤 되돌린다.
        // 공개 저장소로 내보낸 프로젝트에는 처음부터 없으니 숨길 것도 지울 것도 없다
        private static readonly string PublicSkippedArt = Path.Combine(Application.dataPath, "Resources", "RealLeague");

        public static void BuildPublic(string exePath)
        {
            HideFromBuild(PublicSkippedArt);
            ShareBuildConfig.Remove();
            try
            {
                BuildPlayer(exePath, PublicDefine, removeRealData: true);
            }
            finally
            {
                ShowAgain(PublicSkippedArt);
                DataSync.Sync();   // 지운 실제 리그 데이터를 다시 복사한다 (원본 data/에 있을 때만)
            }
        }

        private const string IconPath = "Assets/Art/AppIcon.png";
        private const float SplashLogoSeconds = 2f;
        private static readonly Color SplashBackground = new Color(0.227f, 0.165f, 0.11f);   // 코트 우드 사이드바 색

        // 앱 아이콘과 실행 첫 화면: Unity 로고 없이 게임 아이콘만 보여 준다
        public static void ApplyBranding()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            if (importer == null) throw new InvalidOperationException($"missing {IconPath}");
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
            if (sprite == null) throw new InvalidOperationException($"{IconPath} has no sprite for the splash screen");
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = SplashBackground;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(SplashLogoSeconds, sprite) };
            AssetDatabase.SaveAssets();
        }

        public static void Build(string exePath, bool friends = false)
        {
            if (!friends)
            {
                ShareBuildConfig.Remove();   // 은퇴 선수 공유는 지인 빌드만
                BuildPlayer(exePath, null);
                return;
            }
            // 지인 빌드도 가상 리그를 고르므로 가상 리그 그림(Resources/VirtualLeague)을 넣는다 (작업 76, 2026-11-21)
            try
            {
                ShareBuildConfig.Write();   // 작업 69: 저장소 밖 키 파일이 있으면 공유 서버 설정을 넣는다
                BuildPlayer(exePath, FriendsDefine);
            }
            finally
            {
                ShareBuildConfig.Remove();
            }
        }

        private const string Hidden = "~";   // 이름 끝이 ~인 폴더·파일은 Unity가 읽지 않는다

        private static void HideFromBuild(string folder)
        {
            if (!Directory.Exists(folder)) return;
            Directory.Move(folder, folder + Hidden);
            if (File.Exists(folder + ".meta")) File.Move(folder + ".meta", folder + ".meta" + Hidden);
            AssetDatabase.Refresh();
        }

        private static void ShowAgain(string folder)
        {
            if (!Directory.Exists(folder + Hidden)) return;
            Directory.Move(folder + Hidden, folder);
            if (File.Exists(folder + ".meta" + Hidden)) File.Move(folder + ".meta" + Hidden, folder + ".meta");
            AssetDatabase.Refresh();
        }

        // 빌드 버전 = 메인.마이너.(가장 최신 패치노트의 날짜+그날 횟수), 예: 1.1.202611112 (GameVersion).
        // 15런처 배포 버전이고, 런처 알림이 "지금보다 새 버전인지" 볼 때도 쓴다 (LauncherNotice)
        public static string WriteVersion()
        {
            var notes = Basketball.Unity.Data.PatchNotes.LoadAll(Path.Combine(DataSync.RepoData, "patchnotes"));
            if (notes.Count == 0) throw new InvalidOperationException("data/patchnotes에 패치노트가 없어 빌드 버전을 정할 수 없습니다");
            string id = Basketball.Unity.Data.GameVersion.FromPatchNoteId(notes[0].Id);
            string dir = Path.Combine(Application.dataPath, "StreamingAssets");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, Basketball.Unity.Data.LauncherNotice.VersionFile), Basketball.Unity.Data.LauncherNotice.VersionJsonText(id));
            Debug.Log($"Build version {id}");
            return id;
        }

        // define: 붙일 빌드 정의 (내 빌드는 null). removeRealData: StreamingAssets에서 실제 리그 데이터를 빼고 빌드 (공개판)
        private static void BuildPlayer(string exePath, string define, bool removeRealData = false)
        {
            DataSync.Sync();
            if (removeRealData) DataSync.RemoveRealData();
            WriteVersion();
            ApplyBranding();
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != HomeSceneTools.ScenePath)
            {
                throw new InvalidOperationException($"Build Settings must start with {HomeSceneTools.ScenePath} (menu Basketball/Create Home Scene)");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(exePath));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = define != null ? new[] { define } : null,
            });
            BuildSummary s = report.summary;
            if (s.result != BuildResult.Succeeded) throw new InvalidOperationException($"Windows build {s.result}: {s.totalErrors} errors");
            string edition = define == FriendsDefine ? "friends" : define == PublicDefine ? "public" : "mine";
            Debug.Log($"Windows build ({edition}): {exePath} ({s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0}s)");
        }
    }
}
