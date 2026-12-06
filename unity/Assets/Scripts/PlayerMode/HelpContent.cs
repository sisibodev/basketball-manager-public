using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Unity.UI;

namespace Basketball.Unity.PlayerMode
{
    // 도움말 내용 (한 곳): 도움말 화면, 도움말 창(선수 만들기 · 처음 시작 안내), 선수 만들기의 능력치 설명 줄이 모두 여기서 가져간다.
    // 능력치 이름은 선수 만들기 · 내 선수 홈과 같은 긴 이름(Labels.Rating). 능력치 설명에는 숫자를 쓰지 않는다
    public static class HelpContent
    {
        // 능력치 무리: RatingId 순서 그대로 (공격 7 · 수비 5 · 신체 4 · 정신 3)
        public static readonly (string group, (string name, string role)[] items)[] Ratings =
        {
            ("공격", new[]
            {
                (Labels.Rating(RatingId.MidRange), "높으면 미드레인지가 잘 들어가고 더 자주 쏩니다"),
                (Labels.Rating(RatingId.Three), "높으면 3점이 잘 들어가고 더 자주 쏩니다"),
                (Labels.Rating(RatingId.Inside), "높으면 골밑 슛이 잘 들어가고 더 자주 쏩니다"),
                (Labels.Rating(RatingId.FreeThrow), "높으면 자유투가 잘 들어갑니다"),
                (Labels.Rating(RatingId.Dribble), "높으면 턴오버가 줄고 공을 더 자주 잡습니다"),
                (Labels.Rating(RatingId.Pass), "높으면 어시스트가 늘고 턴오버가 줄어듭니다"),
                (Labels.Rating(RatingId.OffReb), "높으면 공격 리바운드를 더 많이 잡습니다"),
            }),
            ("수비", new[]
            {
                (Labels.Rating(RatingId.PerimeterD), "높으면 맞상대의 점프슛과 3점이 덜 들어가고 스틸이 늡니다"),
                (Labels.Rating(RatingId.InsideD), "높으면 상대 골밑 슛이 덜 들어갑니다"),
                (Labels.Rating(RatingId.Block), "높으면 블록이 늘고 골밑을 더 잘 지킵니다"),
                (Labels.Rating(RatingId.Steal), "높으면 상대 턴오버와 내 스틸이 늡니다"),
                (Labels.Rating(RatingId.DefReb), "높으면 수비 리바운드를 더 많이 잡습니다"),
            }),
            ("신체", new[]
            {
                (Labels.Rating(RatingId.Speed), "높으면 외곽 수비가 좋아지고 속공에서 앞서 달립니다"),
                (Labels.Rating(RatingId.Jump), "높으면 골밑 슛이 잘 들어가고 앨리웁을 받을 수 있습니다"),
                (Labels.Rating(RatingId.Strength), "높으면 골밑 슛이 잘 들어갑니다"),
                (Labels.Rating(RatingId.Stamina), "높으면 경기 중 덜 지치고 컨디션이 빨리 회복됩니다"),
            }),
            ("정신", new[]
            {
                (Labels.Rating(RatingId.IQ), "높으면 턴오버와 파울이 줄고 공을 더 자주 잡습니다"),
                (Labels.Rating(RatingId.Clutch), "높으면 접전 막판에 슛이 잘 들어갑니다"),
                (Labels.Rating(RatingId.Mental), "높으면 슛이 안 풀리는 경기에서 더 빨리 살아납니다"),
            }),
        };

        public const string RatingsNote = "종합(OVR)은 포지션마다 중요한 능력치가 다르고, 클러치와 멘탈은 종합에 들어가지 않습니다.";

        // 그 능력치의 설명 한 줄 (RatingId 순서 = 무리 순서)
        public static string Role(RatingId id) => Ratings.SelectMany(g => g.items).ElementAt((int)id).role;

        // 그 무리의 첫 능력치 번호
        public static int GroupStart(int group) => Ratings.Take(group).Sum(g => g.items.Length);

        public static readonly (string title, bool playerOnly, string[] lines)[] Tips =
        {
            ("출전과 파울", false, new[] { "개인 파울 6개면 퇴장합니다. 3개부터 선수가 조심하는 대신 수비가 조금 약해집니다", "쿼터 팀 파울 5개부터 상대가 자유투를 얻습니다", "감독은 파울이 많은 선수를 벤치로 부르고, 4쿼터 3분 전까지 관리합니다" }),
            ("체력", false, new[] { "체력이 80% 아래로 내려가면 교체될 가능성이 커집니다", "지칠수록 슛 성공률이 떨어집니다. 체력 0이면 -5%", "작전 타임마다 코트 위 선수 체력이 3% 회복됩니다" }),
            ("접전과 부진", false, new[] { "마지막 2분 5점 차 이내에서는 클러치가 슛 성공률을 움직입니다", "자유투는 클러치의 영향을 받지 않습니다. 강심장 스킬만 예외", "슛이 안 들어가도 멘탈이 있으면 차츰 풀립니다" }),
            ("돈과 집", true, new[] { "드래프트 직후 계약금으로 원룸과 훈련 도구 하나를 살 수 있습니다", "그 뒤로 연봉과 보너스는 시즌이 끝날 때 들어옵니다", "훈련 도구를 집에 놓으면 그 훈련 경험치가 25% 늘어납니다" }),
            ("성장", true, new[] { "젊을수록 빨리 자랍니다. 25세까지 성장이 가장 빠릅니다", "소속 팀의 기조에 맞는 능력치가 경기마다 함께 오릅니다", "훈련 3칸을 주 능력치에 몰면 종합이 빨리 오릅니다" }),
            ("수비와 리바운드", false, new[] { "골밑 슛은 코트에서 골밑 수비가 가장 좋은 선수가 막습니다", "리바운드는 능력치와 키로 정합니다", "작전 카드에는 상성이 있습니다. 작전 카드 탭에서 확인하세요" }),
        };

        public static readonly (string title, string[] lines)[] Growth =
        {
            ("훈련", new[] { "훈련 3칸을 고르면 바꿀 때까지 이어집니다", "특훈은 한 능력치, 종합 훈련은 여러 능력치를 함께 올립니다", "시즌 중간 겨울 훈련 캠프에서도 경험치가 쌓입니다" }),
            ("나이", new[] { "25세까지 가장 빨리 자랍니다", "28세부터 성장이 더뎌지고 31세부터 더 느려집니다", "나이가 들면 능력치가 조금씩 떨어집니다" }),
            ("팀 기조", new[] { "소속 팀 기조에 맞는 능력치가 경기마다 함께 오릅니다", "우리 팀 기조는 소속 팀 화면의 작전 안내에서 볼 수 있습니다" }),
            ("집과 훈련 도구", new[] { "도구를 놓으면 그 훈련 경험치가 25% 늘어납니다", "집이 클수록 도구를 더 놓을 수 있습니다", "이사는 원룸부터 차례로 합니다" }),
            ("스킬", new[] { "처음 3칸은 무료로 고릅니다", "4번째 칸부터는 돈으로 삽니다", "스킬 설명은 스킬 탭에서 볼 수 있습니다" }),
        };

        public static string TabName(HelpPage.Tab tab) => tab switch
        {
            HelpPage.Tab.Ratings => "능력치",
            HelpPage.Tab.Cards => "작전 카드",
            HelpPage.Tab.Skills => "스킬",
            HelpPage.Tab.Growth => "훈련과 성장",
            _ => "경기 팁",
        };

        // 그 모드에서 보이는 탭 (스킬 · 훈련과 성장은 내 선수가 있는 육성 모드만)
        public static List<HelpPage.Tab> Tabs(bool player) =>
            ((HelpPage.Tab[])Enum.GetValues(typeof(HelpPage.Tab))).Where(tab => player || (tab != HelpPage.Tab.Skills && tab != HelpPage.Tab.Growth)).ToList();

        // 경기 팁 탭 묶음 (감독 모드는 돈 · 성장 이야기를 뺀다)
        public static List<(string title, string[] lines)> TipSections(bool player) =>
            Tips.Where(g => player || !g.playerOnly).Select(g => (g.title, g.lines)).ToList();

        public static List<(string title, string[] lines)> GrowthSections() => Growth.ToList();
    }
}
