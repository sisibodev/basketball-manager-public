namespace Basketball.Sim.Core
{
    // 이름 뒤 한글 조사: 마지막 글자의 받침으로 고른다. 한글이 아닌 글자로 끝나면 받침이 없는 것으로 친다. 끝에 붙은 서식 태그(</b>)는 건너뛴다
    public static class Josa
    {
        private const char HangulFirst = '가', HangulLast = '힣';
        private const int FinalCount = 28;
        private const int RieulFinal = 8;

        private static int FinalOf(string word)
        {
            if (string.IsNullOrEmpty(word)) return 0;
            int end = word.Length - 1;
            while (end >= 0 && word[end] == '>')
            {
                end = word.LastIndexOf('<', end) - 1;
            }
            if (end < 0) return 0;
            char last = word[end];
            return last < HangulFirst || last > HangulLast ? 0 : (last - HangulFirst) % FinalCount;
        }

        // 예: Of("보스턴", "을", "를") → "보스턴을"
        public static string Of(string word, string withFinal, string withoutFinal) =>
            word + (FinalOf(word) != 0 ? withFinal : withoutFinal);

        // "로/으로"는 ㄹ 받침이면 "로"다
        public static string Ro(string word)
        {
            int final = FinalOf(word);
            return word + (final != 0 && final != RieulFinal ? "으로" : "로");
        }
    }
}
