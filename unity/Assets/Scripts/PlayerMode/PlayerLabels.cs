using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;

namespace Basketball.Unity.PlayerMode
{
    // 육성 모드 화면의 한글 표기
    public static class PlayerLabels
    {
        public static readonly Position[] Positions = { Position.PG, Position.SG, Position.SF, Position.PF, Position.C };

        public static readonly PlayerBuild[] Builds =
        {
            PlayerBuild.AllAround, PlayerBuild.Shooter, PlayerBuild.Slasher, PlayerBuild.Playmaker, PlayerBuild.Lockdown, PlayerBuild.Rebounder,
        };


        // 키가 경기에 주는 영향: 수치 없이 문장으로만 보여 준다. 리바운드·블록은 그 포지션 평균과 비교한다
        private const int HeightFar = 6;

        public static string HeightEffect(int cm, Position position)
        {
            int dev = cm - PlayerCareer.PositionHeightCm(position);
            string big = dev < -HeightFar ? "리바운드·블록 조금 약함" : dev > HeightFar ? "리바운드·블록 조금 강함" : "리바운드·블록 보통";
            string dunk = cm < 188 ? "덩크 어려움" : cm < 200 ? "점프력이 좋으면 덩크" : cm < 210 ? "덩크 종종" : "덩크 자주";
            string ball = cm < 185 ? "공 다루기 좋음 · " : cm < 190 ? "공 다루기 조금 좋음 · " : "";
            return $"{ball}{big} · {dunk}";
        }

        public static string PositionName(Position p) => p switch
        {
            Position.PG => "포인트 가드",
            Position.SG => "슈팅 가드",
            Position.SF => "스몰 포워드",
            Position.PF => "파워 포워드",
            Position.C => "센터",
            _ => p.ToString(),
        };

        public static string BuildName(PlayerBuild b) => b switch
        {
            PlayerBuild.AllAround => "올라운더",
            PlayerBuild.Shooter => "슈터",
            PlayerBuild.Slasher => "슬래셔",
            PlayerBuild.Playmaker => "플레이메이커",
            PlayerBuild.Lockdown => "락다운 수비수",
            PlayerBuild.Rebounder => "리바운더",
            _ => b.ToString(),
        };

        public static string BuildDescription(PlayerBuild b) => b switch
        {
            PlayerBuild.AllAround => "약점 없이 고르게 시작한다",
            PlayerBuild.Shooter => "외곽에서 슛으로 득점한다",
            PlayerBuild.Slasher => "빠른 돌파로 림까지 파고든다",
            PlayerBuild.Playmaker => "패스와 IQ로 공격을 이끈다",
            PlayerBuild.Lockdown => "상대 에이스를 막고 공을 뺏는다",
            PlayerBuild.Rebounder => "골밑 몸싸움과 리바운드를 잡는다",
            _ => "",
        };

        public static string Strengths(PlayerBuild b) => Join(PlayerCareer.StrengthsOf(b), "고른 능력치");

        public static string Weaknesses(PlayerBuild b) => Join(PlayerCareer.WeaknessesOf(b), "없음");

        public static string Ratings(IEnumerable<RatingId> ids) => Join(ids.ToList(), "없음");

        private static string Join(IReadOnlyList<RatingId> ids, string empty) => ids.Count == 0 ? empty : string.Join("·", ids.Select(Labels.Rating));

        public static string StyleName(TacticCardId card) => TacticCatalog.Get(card).Name;

        // 0.01점 → "+0.05", 100 이상이면 "+1.6"
        // 한 경기 성장: 게이지가 차서 오르면 "+1 ▲", 아니면 쌓인 경험치 "+18 EXP"
        public static string Gain(RatingGain g) => g.Points > 0 ? $"+{g.Points} ▲" : $"+{g.Exp} EXP";

        public static string Pct(int made, int att) => att == 0 ? "-" : $"{made * 100.0 / att:0.0}%";

        // 0.1 단위 정수 → "15.3"
        public static string Tenths(int tenths) => (tenths / 10.0).ToString("0.0");
    }
}
