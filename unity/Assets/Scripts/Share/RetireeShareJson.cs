using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Basketball.Unity.Share
{
    // 서버와 주고받는 글 (server/retiree-share/src/validate.js와 같은 규칙).
    // 올리기: { id, nickname, firstName, lastName, primary, secondary, heightCm, strengths[], skills[], peakOvr, seasons, mvps, titles } (열거형은 이름)
    // 목록: { count, retirees: [ 위와 같은 줄 + uploadedAt ] }. 틀린 줄은 건너뛰고, 모르는 스킬 · 능력치 이름은 뺀다
    public static class RetireeShareJson
    {
        private static readonly Regex NicknameChars = new Regex("^[가-힣A-Za-z0-9]+$");
        private static readonly Regex NamePart = new Regex("^[가-힣A-Za-z0-9 .'-]{0,16}$");

        // 닉네임 검사: 문제가 없으면 null, 있으면 화면에 띄울 글
        public static string NicknameError(string nickname)
        {
            string n = nickname ?? "";
            if (n.Length == 0) return "닉네임을 적어 주세요.";
            if (n.Length > SharedRetiree.MaxNicknameLength) return $"{SharedRetiree.MaxNicknameLength}자를 넘었습니다. {n.Length - SharedRetiree.MaxNicknameLength}자를 줄여 주세요.";
            if (!NicknameChars.IsMatch(n)) return "한글 · 영문 · 숫자만 쓸 수 있습니다.";
            return null;
        }

        // 서버가 받는 줄인가 (성은 비면 안 된다)
        public static bool IsUploadable(SharedRetiree r) =>
            r != null && NicknameError(r.Nickname) == null && NamePart.IsMatch(r.FirstName ?? "") && NamePart.IsMatch(r.LastName ?? "")
            && (r.LastName ?? "").Trim().Length > 0 && r.HeightCm >= SharedRetiree.MinHeightCm && r.HeightCm <= SharedRetiree.MaxHeightCm;

        public static string ToUploadJson(SharedRetiree r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var o = new JObject
            {
                ["id"] = r.Id, ["nickname"] = r.Nickname, ["firstName"] = r.FirstName ?? "", ["lastName"] = r.LastName ?? "",
                ["primary"] = r.Primary.ToString(), ["secondary"] = r.Secondary?.ToString(),
                ["heightCm"] = r.HeightCm, ["strengths"] = new JArray(r.Strengths.Take(3).Select(s => s.ToString())),
                ["skills"] = new JArray(r.Skills.Take(SharedRetiree.MaxSkills).Select(s => s.ToString())),
                ["peakOvr"] = Clamp(r.PeakOvr, 0, 120), ["seasons"] = Clamp(r.Seasons, 0, 40), ["mvps"] = Clamp(r.Mvps, 0, 40), ["titles"] = Clamp(r.Titles, 0, 40),
            };
            return o.ToString(Formatting.None);
        }

        // 목록 글 → 선수 목록 (틀린 글이면 null, 틀린 줄은 뺀다)
        public static List<SharedRetiree> ParseList(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                JToken root = JToken.Parse(json);
                JArray items = root as JArray ?? (root as JObject)?["retirees"] as JArray;
                if (items == null) return null;
                return items.OfType<JObject>().Select(ParseOne).Where(r => r != null).ToList();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static SharedRetiree ParseOne(JObject o)
        {
            try
            {
                if (!Enum.TryParse((string)o["primary"], out Position primary) || !Enum.IsDefined(typeof(Position), primary)) return null;
                string second = (string)o["secondary"];
                Position? secondary = second != null && Enum.TryParse(second, out Position s) && Enum.IsDefined(typeof(Position), s) ? s : (Position?)null;
                var r = new SharedRetiree
                {
                    Id = (string)o["id"] ?? "", Nickname = (string)o["nickname"] ?? "",
                    FirstName = (string)o["firstName"] ?? "", LastName = (string)o["lastName"] ?? "",
                    Primary = primary, Secondary = secondary, HeightCm = (int?)o["heightCm"] ?? 0,
                    Strengths = Names<RatingId>(o["strengths"]).Take(3).ToArray(),
                    Skills = Names<SkillId>(o["skills"]).Take(SharedRetiree.MaxSkills).ToArray(),
                    PeakOvr = (int?)o["peakOvr"] ?? 0, Seasons = (int?)o["seasons"] ?? 0, Mvps = (int?)o["mvps"] ?? 0, Titles = (int?)o["titles"] ?? 0,
                };
                return IsUploadable(r) && r.Id.Length > 0 ? r : null;
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is OverflowException || ex is ArgumentException)
            {
                return null;
            }
        }

        private static IEnumerable<T> Names<T>(JToken token) where T : struct, Enum =>
            (token as JArray)?.Select(t => t.Type == JTokenType.String ? (string)t : null)
                .Where(n => n != null && Enum.TryParse(n, out T v) && Enum.IsDefined(typeof(T), v))
                .Select(n => (T)Enum.Parse(typeof(T), n)).Distinct() ?? Enumerable.Empty<T>();

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        // 날짜 글 "2026-11-20" (올린 날 · 목록을 받은 날)
        public static string Day(DateTime when) => when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
