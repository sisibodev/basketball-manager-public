using System.Text.Json;
using Basketball.Sim.Data;

namespace Basketball.Sim.IO;

// data/packs/*.json → DataPack. 형식 오류는 파일 이름을 포함한 DataPackException으로 알린다.
// 문서 모양과 검증은 PackDocument(시뮬 라이브러리)에 있어 Unity 로더와 같이 쓴다
public static class DataPackLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // 오타 키("strenghts" 등)가 조용히 무시되지 않게 한다
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    public static DataPack LoadFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new DataPackException($"pack file not found: {path}");
        }
        return Parse(File.ReadAllText(path), Path.GetFileName(path));
    }

    public static DataPack Parse(string json, string sourceName)
    {
        PackDocument? doc;
        try
        {
            doc = JsonSerializer.Deserialize<PackDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new DataPackException($"{sourceName}: invalid JSON ({ex.Message})");
        }

        if (doc == null)
        {
            throw new DataPackException($"{sourceName}: empty pack");
        }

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
