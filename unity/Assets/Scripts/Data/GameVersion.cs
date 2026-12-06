using System;
using System.Globalization;

namespace Basketball.Unity.Data
{
    // 게임 버전: 메인.마이너.패치 (예: 1.1.202611112).
    //   메인: 지금은 1.
    //   마이너: 시뮬레이터 계산 공식이 바뀌면 올린다 (새 SeasonRules 판을 넣을 때).
    //   패치: 가장 최신 패치노트 id의 날짜 + 그날 몇 번째 배포인지 (2026-11-11 → 202611111, 2026-11-11-2 → 202611112).
    // 예전 빌드는 패치노트 id(2026-11-10, 2026-11-09-2)를 그대로 버전으로 썼다. 그런 id는 새 형식보다 항상 오래된 것으로 본다
    public static class GameVersion
    {
        public const int Major = 1;
        public const int Minor = 18;  // 18: 규칙 판 43 (NPC 24~27세 성장 조금 더), 17: 규칙 판 42 (37세부터 노화 하락 더 크게), 16: 규칙 판 41 (자유투 70 위쪽 가파르게 · 상한 99%), 15: 규칙 판 40 (첫 시즌 신인 = 드래프트 명단 · 38세+ 노화), 14: 규칙 판 39 (연봉 양보 · 우승 도전 할인), 13: 규칙 판 38 (선발 자리 다시 나누기 · 요청 선수 예외 조항), 12: 규칙 판 37 (FA 영입 요청 · 감독 면담), 11: 규칙 판 36 (NBA 자유투 대형 · 리바운드 순간 이동 없음), 10: 규칙 판 35 (홈·원정 강세 · 통증 · 주전급 은퇴 완화), 9: 규칙 판 34 (나이 + 실력 은퇴 · 완만한 노화), 2: 규칙 판 27 (작전 타임 뒤 사이드라인 인바운드), 3: 규칙 판 28 (빈 길 마무리·레이업/골밑슛), 4: 규칙 판 29 (골밑 성공률·앨리웁 덩크), 5: 규칙 판 30 (골밑 4ft·플로터/훅슛), 6: 규칙 판 31 (3점 밸런스), 7: 규칙 판 32 (포지션 역할·클러치·골밑슛), 8: 규칙 판 33 (헤이브 기록 규칙)

        // 패치노트 id → 이 빌드의 버전 (형식이 아니면 예외: 빌드를 멈춰야 한다)
        public static string FromPatchNoteId(string noteId)
        {
            if (!TryPatchNumber(noteId, out long patch)) throw new FormatException($"패치노트 id 형식이 아닙니다: '{noteId}' (yyyy-MM-dd 또는 yyyy-MM-dd-n)");
            return $"{Major}.{Minor}.{patch}";
        }

        // 2026-11-11 → 202611111, 2026-11-11-2 → 202611112, 2026-11-11-10 → 2026111110
        public static bool TryPatchNumber(string noteId, out long patch)
        {
            patch = 0;
            if (string.IsNullOrEmpty(noteId)) return false;
            string[] parts = noteId.Split('-');
            if (parts.Length != 3 && parts.Length != 4) return false;
            if (!DateTime.TryParseExact($"{parts[0]}-{parts[1]}-{parts[2]}", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return false;
            int count = 1;
            if (parts.Length == 4 && (!int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 2)) return false;
            patch = long.Parse(parts[0] + parts[1] + parts[2] + count.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            return true;
        }

        // 메인.마이너.패치 세 숫자
        public static bool TryParse(string version, out int major, out int minor, out long patch)
        {
            major = minor = 0;
            patch = 0;
            if (string.IsNullOrEmpty(version)) return false;
            string[] parts = version.Split('.');
            return parts.Length == 3
                && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor)
                && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out patch);
        }

        // a가 b보다 새것이면 양수. 순서: 빈 값 < 예전 날짜 id(날짜·번호 순) < 메인.마이너.패치(숫자 순)
        public static int Compare(string a, string b)
        {
            bool newA = TryParse(a, out int maA, out int miA, out long paA);
            bool newB = TryParse(b, out int maB, out int miB, out long paB);
            if (newA && newB)
            {
                if (maA != maB) return maA.CompareTo(maB);
                return miA != miB ? miA.CompareTo(miB) : ComparePatch(paA, paB);
            }
            if (newA != newB) return newA ? 1 : -1;
            return PatchNotes.CompareIds(a, b);
        }

        // 패치는 앞 8자리 날짜, 나머지 그날 횟수로 나눠 비교한다.
        // 그냥 숫자로 비교하면 같은 날 열 번째(2026111110)가 다음 날 첫 배포(202611121)보다 커진다
        public static int ComparePatch(long a, long b)
        {
            SplitPatch(a, out long dateA, out long countA);
            SplitPatch(b, out long dateB, out long countB);
            return dateA != dateB ? dateA.CompareTo(dateB) : countA.CompareTo(countB);
        }

        private static void SplitPatch(long patch, out long date, out long count)
        {
            string s = patch.ToString(CultureInfo.InvariantCulture);
            if (s.Length <= 8)
            {
                date = patch;
                count = 0;
                return;
            }
            date = long.Parse(s.Substring(0, 8), CultureInfo.InvariantCulture);
            count = long.Parse(s.Substring(8), CultureInfo.InvariantCulture);
        }

        // 화면에 보이는 이름: 새 형식은 그대로, 예전 날짜 id는 2026-11-09 (2)
        public static string Label(string version) =>
            TryParse(version, out _, out _, out _) ? version : PatchNotes.VersionLabel(version ?? "");
    }
}
