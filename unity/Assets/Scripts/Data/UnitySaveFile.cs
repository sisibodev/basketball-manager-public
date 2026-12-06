using System.IO;
using Basketball.Sim.Saves;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Basketball.Unity.Data
{
    // 세이브 파일. 저장은 메시지팩(.sav, MsgPackMapper), 읽기는 메시지팩과 옛 JSON 둘 다 (파일 머리표로 가린다).
    // JSON은 CLI의 SaveGameFile과 같은 모양(camelCase, 열거형은 이름)이라 서로 읽을 수 있다.
    // 버전·필수 항목 검사는 시뮬의 SaveGameValidation
    public static class UnitySaveFile
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Converters = { new StringEnumConverter() },
            Formatting = Formatting.None,
        };

        public static string ToJson(SaveGame save) => JsonConvert.SerializeObject(save, Settings);

        public static SaveGame FromJson(string json)
        {
            SaveGame save;
            try
            {
                save = JsonConvert.DeserializeObject<SaveGame>(json, Settings);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"save file is not valid JSON ({ex.Message})");
            }
            return SaveGameValidation.Check(save);
        }

        // 메시지팩 세이브 확장자 (2026-11-10부터 저장은 이 형식. JSON 세이브는 읽기만 한다)
        public const string PackedExtension = ".sav";

        public static bool IsPacked(string path) => string.Equals(Path.GetExtension(path), PackedExtension, System.StringComparison.OrdinalIgnoreCase);

        // 임시 파일에 쓴 뒤 바꿔치기해서 쓰는 도중 실패해도 기존 세이브가 깨지지 않게 한다. 확장자가 .sav면 메시지팩, 아니면 JSON
        public static void Write(string path, SaveGame save)
        {
            if (IsPacked(path)) WriteBytes(path, MsgPackMapper.Pack(save));
            else WriteText(path, ToJson(save));
        }

        // 파일 머리표로 형식을 알아본다 (메시지팩이 아니면 JSON)
        public static SaveGame Read(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (!MsgPackMapper.HasMagic(data)) return FromJson(System.Text.Encoding.UTF8.GetString(data));
            return SaveGameValidation.Check(MsgPackMapper.Unpack<SaveGame>(data));
        }

        // 세이브 옆 파일(육성 기록)도 같은 규칙: .sav면 메시지팩, 읽을 때는 머리표로
        public static void WriteData<T>(string path, T value)
        {
            if (IsPacked(path)) WriteBytes(path, MsgPackMapper.Pack(value));
            else WriteJson(path, value);
        }

        public static T ReadData<T>(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            return MsgPackMapper.HasMagic(data) ? MsgPackMapper.Unpack<T>(data) : ReadJson<T>(path);
        }

        private static void WriteBytes(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        // 세이브 옆에 두는 화면 쪽 기록(육성 모드 등번호·커리어 기록 등). 같은 JSON 규칙, 같은 바꿔치기 쓰기
        public static void WriteJson<T>(string path, T value) => WriteText(path, JsonConvert.SerializeObject(value, Settings));

        public static T ReadJson<T>(string path)
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(File.ReadAllText(path), Settings);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"{Path.GetFileName(path)} is not valid JSON ({ex.Message})");
            }
        }
    }
}
