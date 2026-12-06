using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Basketball.Unity.Share
{
    // 은퇴 선수 공유 서버 설정 (작업 69): StreamingAssets/retiree-share.json { "baseUrl": "https://…", "uploadKey": "…" }.
    // 지인 빌드만 BuildTools가 저장소 밖 파일(%USERPROFILE%\.game-release\share-server.url · share-upload.key)로 만들어 넣는다.
    // 파일이 없거나 틀리면 null → 이 기능은 보이지 않는다
    public sealed class RetireeShareConfig
    {
        public const string FileName = "retiree-share.json";
        private const int MaxKeyLength = 200;

        public RetireeShareConfig(string baseUrl, string uploadKey)
        {
            BaseUrl = baseUrl.TrimEnd('/');
            UploadKey = uploadKey;
        }

        public string BaseUrl { get; }
        public string UploadKey { get; }
        public string ListUrl => BaseUrl + "/retirees";

        // 글 → 설정 (틀리면 null). 주소는 https만 (에디터 시험용 http://localhost · 127.0.0.1은 허용)
        public static RetireeShareConfig Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                JObject o = JObject.Parse(json);
                string url = ((string)o["baseUrl"] ?? "").Trim(), key = ((string)o["uploadKey"] ?? "").Trim();
                if (!IsAllowedUrl(url) || key.Length == 0 || key.Length > MaxKeyLength) return null;
                return new RetireeShareConfig(url, key);
            }
            catch (Exception ex) when (ex is Newtonsoft.Json.JsonException || ex is InvalidCastException || ex is ArgumentException)
            {
                Debug.LogWarning($"retiree share config is broken: {ex.Message}");
                return null;
            }
        }

        public static bool IsAllowedUrl(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out Uri u) && (u.Scheme == Uri.UriSchemeHttps
                || u.Scheme == Uri.UriSchemeHttp && (u.Host == "localhost" || u.Host == "127.0.0.1"));

        public static string ToJson(string baseUrl, string uploadKey) =>
            new JObject { ["baseUrl"] = baseUrl.Trim(), ["uploadKey"] = uploadKey.Trim() }.ToString();

        public static RetireeShareConfig Load(string folder)
        {
            string path = Path.Combine(folder, FileName);
            try
            {
                return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
            }
            catch (IOException ex)
            {
                Debug.LogWarning($"retiree share config could not be read: {ex.Message}");
                return null;
            }
        }
    }
}
