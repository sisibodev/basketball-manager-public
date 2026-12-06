using System.Text.Json;
using System.Text.Json.Serialization;
using Basketball.Sim.Finance;

namespace Basketball.Sim.IO;

// data/rules/*.json → LeagueRules (검증 포함).
// 문서 모양과 검증은 RulesDocument(시뮬 라이브러리)에 있어 Unity 로더와 같이 쓴다
public static class LeagueRulesLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static LeagueRules LoadFile(string path)
    {
        if (!File.Exists(path)) throw new LeagueRulesException($"rules file not found: {path}");
        return Parse(File.ReadAllText(path), Path.GetFileName(path));
    }

    public static LeagueRules Parse(string json, string sourceName)
    {
        RulesDocument? doc;
        try
        {
            doc = JsonSerializer.Deserialize<RulesDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new LeagueRulesException($"{sourceName}: invalid JSON ({ex.Message})");
        }
        if (doc == null) throw new LeagueRulesException($"{sourceName}: empty rules");

        try
        {
            return doc.Map();
        }
        catch (LeagueRulesException ex)
        {
            throw new LeagueRulesException($"{sourceName}: {ex.Message}");
        }
    }
}
