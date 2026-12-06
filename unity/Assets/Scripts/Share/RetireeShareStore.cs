using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Basketball.Unity.Share
{
    // 내가 올린 선수 한 명 (기기에 남는다. 커리어 세이브가 아니라 새 커리어에서도 그대로)
    public sealed class RetireeUpload
    {
        public string Id { get; set; } = "";
        public string CareerKey { get; set; } = "";   // 어느 커리어의 선수인지 (시드:팩:선수 Id)
        public string Name { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string Date { get; set; } = "";        // 올린 날 "2026-11-20"
    }

    // 기기 설정: 닉네임(처음 올릴 때 한 번 정한다) · 내가 올린 선수 (PlayerPrefs) · 마지막으로 받은 목록 (persistentDataPath 파일)
    public static class RetireeShareStore
    {
        public const string CacheFileName = "retiree-share-cache.json";

        // 시험에서 실제 설정을 건드리지 않게 바꾼다
        public static string KeyPrefix { get; set; } = "share.";
        public static string CacheFolder { get; set; }

        private static string NicknameKey => KeyPrefix + "nickname";
        private static string UploadsKey => KeyPrefix + "uploads";
        private static string CachePath => Path.Combine(CacheFolder ?? Application.persistentDataPath, CacheFileName);

        // 정해 둔 닉네임 (아직 없으면 null)
        public static string Nickname
        {
            get
            {
                string n = PlayerPrefs.GetString(NicknameKey, "");
                return RetireeShareJson.NicknameError(n) == null ? n : null;
            }
            set
            {
                if (RetireeShareJson.NicknameError(value) != null) throw new ArgumentException("nickname is not valid", nameof(value));
                PlayerPrefs.SetString(NicknameKey, value);
                PlayerPrefs.Save();
            }
        }

        // 서버 선수 켬/끔 (작업 89 옵션 창 "서버 선수" 탭, 기본 켬). 끄면 다음 드래프트부터 서버 선수가 나오지 않는다(RetireeShare.Pool이 빈 목록).
        // 이미 리그에 들어온 서버 선수 · 목록 받기 · 내 선수 올리기는 그대로. 이 기기의 모든 커리어에 적용된다
        public static bool ServerPlayersOn
        {
            get => PlayerPrefs.GetInt(PlayersOnKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(PlayersOnKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private static string PlayersOnKey => KeyPrefix + "players.on";

        public static IReadOnlyList<RetireeUpload> Uploads
        {
            get
            {
                string json = PlayerPrefs.GetString(UploadsKey, "");
                if (json.Length == 0) return Array.Empty<RetireeUpload>();
                try
                {
                    return JsonConvert.DeserializeObject<List<RetireeUpload>>(json) ?? new List<RetireeUpload>();
                }
                catch (JsonException ex)
                {
                    Debug.LogWarning($"retiree uploads setting is broken, starting over: {ex.Message}");
                    return Array.Empty<RetireeUpload>();
                }
            }
        }

        public static void AddUpload(RetireeUpload upload)
        {
            var list = new List<RetireeUpload>(Uploads) { upload };
            PlayerPrefs.SetString(UploadsKey, JsonConvert.SerializeObject(list));
            PlayerPrefs.Save();
        }

        public static RetireeUpload UploadOf(string careerKey)
        {
            foreach (RetireeUpload u in Uploads)
            {
                if (u.CareerKey == careerKey) return u;
            }
            return null;
        }

        // ── 마지막으로 받은 목록 { FetchedAt, Body } ──

        private sealed class CacheFile
        {
            public DateTime FetchedAt { get; set; }
            public string Body { get; set; } = "";
        }

        public static void SaveList(string body, DateTime fetchedAt)
        {
            try
            {
                string path = CachePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonConvert.SerializeObject(new CacheFile { FetchedAt = fetchedAt, Body = body }));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning($"retiree list could not be cached: {ex.Message}");
            }
        }

        // 마지막으로 받은 목록 (없으면 null)
        public static (string body, DateTime fetchedAt)? LoadList()
        {
            try
            {
                string path = CachePath;
                if (!File.Exists(path)) return null;
                CacheFile c = JsonConvert.DeserializeObject<CacheFile>(File.ReadAllText(path));
                return c == null ? ((string, DateTime)?)null : (c.Body ?? "", c.FetchedAt);
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
            {
                Debug.LogWarning($"retiree list cache could not be read: {ex.Message}");
                return null;
            }
        }

        // 시험용: 닉네임 · 올린 기록 · 받은 목록을 지운다
        public static void ClearForTests()
        {
            PlayerPrefs.DeleteKey(NicknameKey);
            PlayerPrefs.DeleteKey(UploadsKey);
            PlayerPrefs.DeleteKey(PlayersOnKey);
            if (File.Exists(CachePath)) File.Delete(CachePath);
        }
    }
}
