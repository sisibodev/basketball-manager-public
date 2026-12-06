using Basketball.Sim.Generation;
using Basketball.Sim.Offseasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Share
{
    // 남의 선수 꼬리표 "{닉네임}의 선수" (시안 P69All): 남보라 채움 + 흰 굵은 글. 환생 꼬리표(금색 · 먹색)와 색으로 구별한다
    public static class SharedTags
    {
        public static readonly Color Fill = Theme.Hex("#4B4FA8");
        public static readonly Color SoftText = Theme.Hex("#C9C7F5");   // 짙은 판 위 설명 줄
        public const string TagName = "SharedTag";

        // 그 선수가 서버에서 온 선수면 꼬리표를 그리고 폭을 돌려준다 (아니면 0)
        public static float Draw(Transform parent, League league, int playerId, float x, float y, int fontSize, float h)
        {
            SharedOrigin o = SharedDraft.OriginOf(league, playerId);
            return o == null ? 0f : Kit.Tag(parent, TagName, o.Tag, x, y, Fill, Color.white, fontSize, h);
        }

        // 드래프트 결과 줄: "파워차가 올린 은퇴 선수 · 전성기 종합 99 · 스킬 4개를 물려받았다"
        public static string DraftLine(SharedOrigin o) =>
            $"{Subject(o.Nickname)} 올린 은퇴 선수 · 전성기 종합 {o.PeakOvr} · 스킬 {o.SkillCount}개를 물려받았습니다";

        // 선수 정보 둘째 줄 끝: "· 파워차가 올린 은퇴 선수 (전성기 종합 99)"
        public static string InfoLine(SharedOrigin o) => $"· {Subject(o.Nickname)} 올린 은퇴 선수 (전성기 종합 {o.PeakOvr})";

        // 선수 정보 둘째 줄 뒤에 붙일 남보라 굵은 글 (서버 선수가 아니면 빈 글)
        public static string InfoSuffix(League league, int playerId)
        {
            SharedOrigin o = SharedDraft.OriginOf(league, playerId);
            return o == null ? "" : $" <color=#{ColorUtility.ToHtmlStringRGB(Fill)}><b>{InfoLine(o)}</b></color>";
        }

        private static string Subject(string nickname) => Basketball.Sim.Core.Josa.Of(nickname, "이", "가");
    }
}
