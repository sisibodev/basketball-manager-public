using System.Collections.Generic;
using System.IO;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Newtonsoft.Json;

namespace Basketball.Unity.Data
{
    // StreamingAssets/data/history/ → HistoryData (시작 연도 실제 리그 1990~2026, 2026-11-15).
    // 실제 리그 세션(새 커리어·불러오기)마다 리그에 붙인다: 오프시즌 실제 신인 · 연고 이전 · 확장팀이 이 자료로 나온다
    public static class UnityHistory
    {
        private static HistoryData _data;

        public static string Folder => Path.Combine(UnityPackLoader.DataRoot, "history");

        // 공개판은 연도 자료가 없다 (남은 파일이 있어도 읽지 않는다)
        public static bool Available => !BuildEdition.IsPublic && File.Exists(Path.Combine(Folder, "drafts.json"));

        public static HistoryData Data => _data ??= Load();

        // 실제 리그(지금 2026 팩이든 시작 연도 팩이든)면 역대 자료를 붙인다. 자료가 없는 빌드면 그대로 (생성 신인)
        public static void Attach(League league, string packId)
        {
            if (league == null || !LeaguePacks.IsReal(packId) || !Available) return;
            league.History = Data;
        }

        private static HistoryData Load()
        {
            var drafts = Read<Dictionary<string, List<HistoryRookieDocument>>>("drafts.json");
            var records = Read<Dictionary<string, List<HistoryRecordDocument>>>("records.json");
            var cache = new Dictionary<int, DataPack>();
            DataPack Season(int year)
            {
                if (cache.TryGetValue(year, out DataPack pack)) return pack;
                string id = LeaguePacks.ForYear(year);
                pack = UnityPackLoader.Exists(id) ? UnityPackLoader.Load(id) : null;
                cache[year] = pack;
                return pack;
            }
            return HistoryData.Map(drafts, records, Season);
        }

        private static T Read<T>(string file) where T : class
        {
            string path = Path.Combine(Folder, file);
            if (!File.Exists(path)) throw new DataPackException($"history file not found: {path}");
            try
            {
                return JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) ?? throw new DataPackException($"{file}: empty");
            }
            catch (JsonException ex)
            {
                throw new DataPackException($"{file}: invalid JSON ({ex.Message})");
            }
        }
    }
}
