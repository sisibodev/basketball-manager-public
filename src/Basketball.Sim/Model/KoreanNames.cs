using System.Collections.Generic;
using System.Text;

namespace Basketball.Sim.Model
{
    // 선수 이름 한글 표기. 두 팩의 이름 목록·대표 선수 이름을 단어 단위로 옮긴다 (없는 단어는 영문 그대로)
    public static partial class KoreanNames
    {
        private static readonly Dictionary<string, string> Words = new Dictionary<string, string>
        {
            ["Aaron"] = "에런", ["Abbott"] = "애벗", ["Adrian"] = "에이드리언", ["Alex"] = "알렉스",
            ["Alston"] = "올스턴", ["Andre"] = "안드레", 
            ["Anthony"] = "앤서니", ["Austin"] = "오스틴",
            ["Barker"] = "바커", 
            ["Bennett"] = "베넷", ["Blackwell"] = "블랙웰", ["Blake"] = "블레이크", 
            ["Bowman"] = "보먼", ["Brandon"] = "브랜던", ["Brian"] = "브라이언",
            ["Brooks"] = "브룩스", ["Caldwell"] = "콜드웰", ["Caleb"] = "케일럽",
            ["Cameron"] = "캐머런", ["Carter"] = "카터", ["Carver"] = "카버", ["Chambers"] = "체임버스", 
            ["Chris"] = "크리스", ["Cody"] = "코디", ["Coleman"] = "콜먼", ["Colin"] = "콜린", 
            ["Crawford"] = "크로퍼드", ["Dalton"] = "돌턴", ["Damon"] = "데이먼",
            ["Darius"] = "대리어스", ["Dawson"] = "도슨", 
            ["Derek"] = "데릭", ["Devin"] = "데빈", 
            ["Dixon"] = "딕슨", ["Dominic"] = "도미닉", 
            ["Donovan"] = "도노반", ["Dylan"] = "딜런",
            ["Elijah"] = "일라이자", ["Ellis"] = "엘리스", ["Emerson"] = "에머슨",
            ["Eric"] = "에릭", ["Ethan"] = "이선", ["Evan"] = "에번", ["Fleming"] = "플레밍",
            ["Fowler"] = "파울러", ["Gaines"] = "게인스", 
            ["Garrison"] = "개리슨", ["Gavin"] = "개빈", ["Gibbs"] = "깁스", 
            ["Gilgeous-Alexandre"] = "길저스알렉산더", ["Grant"] = "그랜트", ["Graves"] = "그레이브스", 
            ["Hale"] = "헤일", ["Harmon"] = "하먼",
            ["Hayes"] = "헤이스", ["Holloway"] = "할러웨이", 
            ["Hudson"] = "허드슨", ["Ingram"] = "잉그램", ["Isaac"] = "아이작",
            ["Isaiah"] = "아이재아", ["Jace"] = "제이스", ["Jalen"] = "제일런", ["Jamal"] = "자말",
            ["Jared"] = "재러드", ["Jason"] = "제이슨", 
            ["Jennings"] = "제닝스", ["Jerome"] = "제롬",
            ["Jordan"] = "조던",
            ["Josh"] = "조시", ["Jr."] = "주니어", ["Julian"] = "줄리언", ["Justin"] = "저스틴",
            ["Kai"] = "카이", ["Karl-Antony"] = "칼앤토니", 
            ["Keith"] = "키스", ["Keller"] = "켈러", ["Kendall"] = "켄들", ["Kendrick"] = "켄드릭", ["Kevin"] = "케빈",
            ["Kyle"] = "카일", 
            ["Lamar"] = "라마", ["Lambert"] = "램버트", ["Landon"] = "랜던", 
            ["Lawson"] = "로슨", ["Logan"] = "로건", ["Lucas"] = "루커스",
            ["Lyons"] = "라이언스", ["Maddox"] = "매덕스", ["Malik"] = "말리크", ["Marcus"] = "마커스",
            ["Marsh"] = "마시", ["Mason"] = "메이슨", ["McCall"] = "매콜",
            ["Mercer"] = "머서", ["Miles"] = "마일스", 
            ["Monroe"] = "먼로", ["Nash"] = "내시",
            ["Nathan"] = "네이선", ["Nolan"] = "놀런", ["Norwood"] = "노우드", 
            ["Oakley"] = "오클리", ["Omar"] = "오마르", ["Owen"] = "오언", ["Owens"] = "오언스", 
            ["Parrish"] = "패리시", ["Pierce"] = "피어스", ["Porter"] = "포터", ["Quentin"] = "쿠엔틴",
            ["Quinn"] = "퀸", ["Ramsey"] = "램지", ["Reed"] = "리드", 
            ["Reggie"] = "레지", ["Rhodes"] = "로즈", ["Rowland"] = "롤런드", ["Ryan"] = "라이언",
            ["Sanders"] = "샌더스", 
            ["Shelton"] = "셸턴", ["Simmons"] = "시먼스", ["Sloan"] = "슬론",
            ["Stanton"] = "스탠턴", ["Sutton"] = "서턴", ["Tate"] = "테이트", 
            ["Terrence"] = "테런스", ["Thornton"] = "손턴", ["Tillman"] = "틸먼", 
            ["Trevor"] = "트레버", ["Tyler"] = "타일러",
            ["Underwood"] = "언더우드", ["Vance"] = "밴스", ["Vaughn"] = "본", ["Victor"] = "빅터",
            ["Wade"] = "웨이드", ["Walsh"] = "월시",
            ["Warren"] = "워런", ["Wesley"] = "웨슬리", ["Whitfield"] = "휫필드", 
            ["Wilder"] = "와일더", ["Winslow"] = "윈슬로",
            ["Wolfe"] = "울프", ["Xavier"] = "재비어", ["Yates"] = "예이츠", ["York"] = "요크", 
            ["Zach"] = "잭", ["Zimmer"] = "지머", 
        };

        public static bool Has(string word) => Words.ContainsKey(word) || RealWords.ContainsKey(word) || HistoryWords.ContainsKey(word);

        // 단어마다 한글로 바꾼다 ("Marcus Porter Jr." → "마커스 포터 주니어")
        public static string Of(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string[] words = name.Split(' ');
            var sb = new StringBuilder();
            for (int i = 0; i < words.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(Words.TryGetValue(words[i], out string? ko) || RealWords.TryGetValue(words[i], out ko)
                    || HistoryWords.TryGetValue(words[i], out ko) ? ko : words[i]);
            }
            return sb.ToString();
        }
    }
}
