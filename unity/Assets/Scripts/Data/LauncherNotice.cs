using System;
using System.IO;
using UnityEngine;

namespace Basketball.Unity.Data
{
    // 15런처와 주고받는 파일.
    //   StreamingAssets/version.json: 이 빌드의 버전 (BuildTools가 빌드할 때 쓴다) { "id": "1.1.202611112" } (GameVersion)
    //   <런처>\Games\basketball\update-available.json: 런처가 게임 중에 새 버전을 찾으면 쓴다 { "version": "1.1.202611121", "name": "농구 선수 매니저" }
    //   예전 빌드·런처는 날짜 id("2026-11-10")를 썼다. GameVersion.Compare가 두 형식을 함께 비교한다
    // 게임은 런처가 설치한 Games\basketball\<버전>\ 폴더에서 돌므로 알림 파일은 게임 폴더의 한 단계 위에 있다.
    // 런처 없이 켠 게임(zip, 에디터)에는 이 파일이 없어서 아무것도 보이지 않는다
    public static class LauncherNotice
    {
        public const string VersionFile = "version.json";
        public const string NoticeFile = "update-available.json";
        private const float RecheckSeconds = 60f;

        [Serializable]
        private sealed class VersionJson
        {
            public string id;
        }

        [Serializable]
        private sealed class NoticeJson
        {
            public string version;
            public string name;
        }

        private static string _buildVersion;
        private static string _cached;
        private static float _checkedAt = float.NegativeInfinity;

        // 이 빌드의 버전 (없으면 빈 값)
        public static string BuildVersion => _buildVersion ?? (_buildVersion = ReadVersion(Path.Combine(Application.streamingAssetsPath, VersionFile)));

        // 실행 파일이 있는 폴더 (BasketballManager_Data의 부모)
        public static string GameFolder => Path.GetDirectoryName(Application.dataPath);

        // 화면을 다시 그릴 때마다 부르므로 파일은 1분에 한 번만 읽는다. 에디터에서는 읽지 않는다
        public static string NewVersion
        {
            get
            {
                if (Application.isEditor) return null;
                if (Time.realtimeSinceStartup - _checkedAt < RecheckSeconds) return _cached;
                _checkedAt = Time.realtimeSinceStartup;
                _cached = Read(GameFolder, BuildVersion);
                return _cached;
            }
        }

        // 지금 버전보다 새 버전이 있다고 적혀 있으면 그 버전 id, 아니면 null
        public static string Read(string gameFolder, string currentVersion)
        {
            try
            {
                string parent = Directory.GetParent(gameFolder)?.FullName;
                if (parent == null) return null;
                string path = Path.Combine(parent, NoticeFile);
                if (!File.Exists(path)) return null;
                NoticeJson notice = JsonUtility.FromJson<NoticeJson>(File.ReadAllText(path));
                if (string.IsNullOrEmpty(notice?.version)) return null;
                return GameVersion.Compare(notice.version, currentVersion) > 0 ? notice.version : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Debug.LogWarning($"LauncherNotice: {ex.Message}");
                return null;
            }
        }

        public static string ReadVersion(string path)
        {
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<VersionJson>(File.ReadAllText(path))?.id ?? "" : "";
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                Debug.LogWarning($"LauncherNotice: {path} not read: {ex.Message}");
                return "";
            }
        }

        public static string VersionJsonText(string id) => JsonUtility.ToJson(new VersionJson { id = id });
    }
}
