using System.IO;
using Basketball.Sim.Data;
using Newtonsoft.Json;
using UnityEngine;

namespace Basketball.Unity.Data
{
    // StreamingAssets/data/packs/*.json → DataPack. 문서 모양·검증은 시뮬의 PackDocument를 그대로 쓴다
    // (.NET CLI의 DataPackLoader와 같은 규칙: 모르는 키는 오류)
    public static class UnityPackLoader
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
        };

        // 저장소의 data/ 폴더가 에디터에서 여기로 복사된다 (Editor/DataSync)
        public static string DataRoot => Path.Combine(Application.streamingAssetsPath, "data");

        // "real-1996" 같은 시작 연도 팩은 data/history/season-1996.json
        public static string PathOf(string packId) => LeaguePacks.YearOf(packId) is int year
            ? Path.Combine(DataRoot, "history", $"season-{year}.json")
            : Path.Combine(DataRoot, "packs", packId + ".json");

        public static bool Exists(string packId) => File.Exists(PathOf(packId));

        public static DataPack Load(string packId)
        {
            string path = PathOf(packId);
            if (!File.Exists(path)) throw new DataPackException($"pack file not found: {path}");
            return Parse(File.ReadAllText(path), Path.GetFileName(path));
        }

        public static DataPack Parse(string json, string sourceName)
        {
            PackDocument doc;
            try
            {
                doc = JsonConvert.DeserializeObject<PackDocument>(json, Settings);
            }
            catch (JsonException ex)
            {
                throw new DataPackException($"{sourceName}: invalid JSON ({ex.Message})");
            }
            if (doc == null) throw new DataPackException($"{sourceName}: empty pack");

            try
            {
                return doc.Map();
            }
            catch (DataPackException ex)
            {
                throw new DataPackException($"{sourceName}: {ex.Message}");
            }
        }
    }
}
