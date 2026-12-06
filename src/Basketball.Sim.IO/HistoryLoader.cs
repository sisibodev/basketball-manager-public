using System.Text.Json;
using Basketball.Sim.Data;

namespace Basketball.Sim.IO;

// data/history/ → HistoryData (시작 연도 실제 리그, 2026-11-15). 시즌 팩은 처음 쓸 때 읽어 둔다.
// 2026 시작 = data/packs/real.json (realPackPath)
public static class HistoryLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string SeasonFile(string historyDir, int year) => Path.Combine(historyDir, $"season-{year}.json");

    public static HistoryData Load(string historyDir, string realPackPath)
    {
        var drafts = Read<Dictionary<string, List<HistoryRookieDocument>>>(Path.Combine(historyDir, "drafts.json"));
        var records = Read<Dictionary<string, List<HistoryRecordDocument>>>(Path.Combine(historyDir, "records.json"));
        var cache = new Dictionary<int, DataPack?>();
        DataPack? Season(int year)
        {
            if (cache.TryGetValue(year, out DataPack? pack)) return pack;
            string path = year == HistoryData.LastYear ? realPackPath : SeasonFile(historyDir, year);
            pack = File.Exists(path) ? DataPackLoader.LoadFile(path) : null;
            cache[year] = pack;
            return pack;
        }
        return HistoryData.Map(drafts, records, Season);
    }

    private static T Read<T>(string path) where T : class
    {
        if (!File.Exists(path)) throw new DataPackException($"history file not found: {path}");
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? throw new DataPackException($"{Path.GetFileName(path)}: empty");
        }
        catch (JsonException ex)
        {
            throw new DataPackException($"{Path.GetFileName(path)}: invalid JSON ({ex.Message})");
        }
    }
}
