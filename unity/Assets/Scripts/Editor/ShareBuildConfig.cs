using System;
using System.IO;
using Basketball.Unity.Share;
using UnityEditor;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // 은퇴 선수 공유 서버 설정을 지인 빌드에만 넣는다 (작업 69). 비밀 값은 저장소 밖에서 빌드할 때만 읽는다:
    //   %USERPROFILE%\.game-release\share-server.url  (한 줄: https://retiree-share.<이름>.workers.dev)
    //   %USERPROFILE%\.game-release\share-upload.key  (한 줄: 서버 UPLOAD_KEYS에 넣은 올리기 키)
    // 둘 다 있으면 StreamingAssets/retiree-share.json을 쓰고, 빌드가 끝나면 지운다. 하나라도 없으면 쓰지 않는다 (게임에서 기능이 숨는다)
    public static class ShareBuildConfig
    {
        public const string UrlFile = "share-server.url";
        public const string KeyFile = "share-upload.key";

        public static string SecretFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".game-release");

        private static string Target => Path.Combine(Application.dataPath, "StreamingAssets", RetireeShareConfig.FileName);

        // 지인 빌드 전에: 쓰면 true
        public static bool Write()
        {
            string url = ReadLine(Path.Combine(SecretFolder, UrlFile)), key = ReadLine(Path.Combine(SecretFolder, KeyFile));
            if (url == null || key == null)
            {
                Debug.LogWarning($"retiree share: {UrlFile} or {KeyFile} missing in {SecretFolder}, friends build ships without sharing");
                Remove();
                return false;
            }
            string json = RetireeShareConfig.ToJson(url, key);
            if (RetireeShareConfig.Parse(json) == null) throw new InvalidOperationException($"retiree share: {UrlFile} must be an https address and {KeyFile} 1-200 characters");
            Directory.CreateDirectory(Path.GetDirectoryName(Target));
            File.WriteAllText(Target, json);
            AssetDatabase.Refresh();
            Debug.Log("retiree share: config written for the friends build");
            return true;
        }

        // 빌드가 끝난 뒤, 또는 지인 빌드가 아닐 때: 남은 설정을 지운다
        public static void Remove()
        {
            if (!File.Exists(Target)) return;
            File.Delete(Target);
            if (File.Exists(Target + ".meta")) File.Delete(Target + ".meta");
            AssetDatabase.Refresh();
        }

        private static string ReadLine(string path)
        {
            if (!File.Exists(path)) return null;
            string text = File.ReadAllText(path).Trim();
            return text.Length == 0 ? null : text;
        }
    }
}
