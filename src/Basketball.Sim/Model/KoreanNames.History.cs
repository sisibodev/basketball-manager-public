using System.Collections.Generic;

namespace Basketball.Sim.Model
{
    // 공개판 대체 파일: 역대 실제 선수 이름 한글 표기는 비공개 저장소에만 있다 (tools/export-public.ps1이 쓴다)
    public static partial class KoreanNames
    {
        private static readonly Dictionary<string, string> HistoryWords = new Dictionary<string, string>();
    }
}