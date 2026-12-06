using System;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 하이를 새로 쓴 경기 하나 (커리어 기록 · 커리어 하이 탭, 확정 시안 D12S01).
    // 세이브에 남는다: PlayerSaveData.CareerHighDetails(부문별 지금 하이) · CareerHighLog("새로 쓴 기록" 이력).
    // 이 기능 전의 세이브에는 없다 → 화면은 글자 · "-"로 대신하고 버튼을 끈다
    public sealed class CareerHighEntry
    {
        // Box 칸 순서 (그날 내 기록)
        public const int BoxPoints = 0, BoxReb = 1, BoxAst = 2, BoxStl = 3, BoxBlk = 4, BoxFgm = 5, BoxFga = 6, BoxTpm = 7, BoxTpa = 8,
            BoxFtm = 9, BoxFta = 10, BoxPlusMinus = 11, BoxLength = 12;

        public int Kind { get; set; }                               // 부문 (CareerHighs 순서: 득점·리바·어시·스틸·블록·3점)
        public int Value { get; set; }                              // 새로 쓴 기록
        public int Previous { get; set; }                           // 종전 기록 (0 = 첫 기록)
        public int Year { get; set; }                               // 시즌 번호
        public int Day { get; set; }                                // 일차 (명경기 보관함의 "N일차"와 같은 값)
        public string Stage { get; set; } = "";                     // "정규 시즌" · "플레이오프"
        public bool Home { get; set; }                              // 내 팀이 홈이었나
        public bool Won { get; set; }
        public int MyScore { get; set; }                            // 내 팀 점수
        public int TheirScore { get; set; }
        public string OpponentAbbr { get; set; } = "";
        public string OpponentName { get; set; } = "";
        public int[] Box { get; set; } = Array.Empty<int>();        // 그날 내 기록 (BoxLength칸)
        public string GameId { get; set; } = "";                    // CareerHighKept에 보관한 경기 (KeptGame.Id). 보관이 없으면 빈 글자

        // 저장하지 않는 읽기 도우미 (속성이 아니라 메서드라 세이브에 들어가지 않는다)
        public int BoxAt(int index) => Box != null && index >= 0 && index < Box.Length ? Box[index] : 0;
        public bool HasBox() => Box != null && Box.Length >= BoxLength;
    }
}
