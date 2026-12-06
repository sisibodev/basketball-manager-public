using System.Text.Json;
using System.Text.Json.Serialization;
using Basketball.Sim.Saves;

namespace Basketball.Sim.IO;

// 세이브 파일 (JSON). 열거형은 이름으로 쓴다. 버전·필수 항목 검사는 SaveGameValidation (Unity와 같이 쓴다)
public static class SaveGameFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string ToJson(SaveGame save) => JsonSerializer.Serialize(save, Options);

    public static SaveGame FromJson(string json) => SaveGameValidation.Check(JsonSerializer.Deserialize<SaveGame>(json, Options));

    public static void Write(string path, SaveGame save)
    {
        // 임시 파일에 쓴 뒤 바꿔치기해서 쓰는 도중 실패해도 기존 세이브가 깨지지 않게 한다
        string temp = path + ".tmp";
        File.WriteAllText(temp, ToJson(save));
        File.Move(temp, path, overwrite: true);
    }

    public static SaveGame Read(string path) => FromJson(File.ReadAllText(path));
}
