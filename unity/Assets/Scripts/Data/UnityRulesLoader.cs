using System.IO;
using Basketball.Sim.Finance;
using Newtonsoft.Json;

namespace Basketball.Unity.Data
{
    // StreamingAssets/data/rules/*.json → LeagueRules. 문서 모양·검증은 시뮬의 RulesDocument를 그대로 쓴다
    // (.NET CLI의 LeagueRulesLoader와 같은 규칙: 모르는 키·빠진 필수 값은 오류)
    public static class UnityRulesLoader
    {
        public const string DefaultRulesId = "nba-2025-26";

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
        };

        public static LeagueRules Load(string rulesId)
        {
            string path = Path.Combine(UnityPackLoader.DataRoot, "rules", rulesId + ".json");
            if (!File.Exists(path)) throw new LeagueRulesException($"rules file not found: {path}");
            return Parse(File.ReadAllText(path), Path.GetFileName(path));
        }

        public static LeagueRules Parse(string json, string sourceName)
        {
            RulesDocument doc;
            try
            {
                doc = JsonConvert.DeserializeObject<RulesDocument>(json, Settings);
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
}
