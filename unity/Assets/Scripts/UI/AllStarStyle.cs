using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 올스타전 화면의 고정 색과 글자 마크 (인계 문서 allstar-ui-handover-2026-11-16). 팀 색 테마와 상관없이 늘 같다
    public static class AllStarStyle
    {
        public static readonly Color East = Theme.Hex("#1D428A"), EastLight = Theme.Hex("#3D7BE0");
        public static readonly Color West = Theme.Hex("#C8102E"), WestLight = Theme.Hex("#E0555B");
        public static readonly Color Ink = Theme.Hex("#23262E");        // 올스타 경기 · 결과 화면 바탕
        public static readonly Color Panel = Theme.Hex("#1B1D22");      // 발표 창 왼쪽 먹색 판
        public static readonly Color Gold = Theme.Hex("#F2C14E");       // 흰 칸 위 줄 · 금색 버튼 · 꼬리표 바탕
        public static readonly Color GoldInk = Theme.Hex("#3A2A1C");    // 금색 위 글자
        public static readonly Color Star = Theme.Hex("#C99A1E");       // 흰 바탕 위 ★
        public static readonly Color MeRow = Theme.Hex("#FBF0D2");      // 내 선수 줄 · 올스타 칸 옅은 금색
        public static readonly Color Loser = Theme.Hex("#A9A49B");      // 진 쪽 점수

        public const string StarMark = "★";

        public static bool IsAllStar(TeamIdentity team) => team != null && (team.Abbr == "EAST" || team.Abbr == "WEST");

        public static bool IsAllStar(GameResult result) =>
            result != null && result.Home.Team.Id == AllStarGame.EastTeamId && result.Away.Team.Id == AllStarGame.WestTeamId;

        public static Color Of(Conference conference) => conference == Conference.East ? East : West;
        public static Color LightOf(Conference conference) => conference == Conference.East ? EastLight : WestLight;

        public static string Name(Conference conference) => conference == Conference.East ? "동부 올스타" : "서부 올스타";
        public static string Letter(Conference conference) => conference == Conference.East ? "동" : "서";

        // 팀 마크 대신: 흰 원 + 컨퍼런스 색 테두리 + 굵은 "동" / "서"
        public static Image LetterMark(Transform parent, string name, TeamIdentity team, float x, float y, float size)
        {
            Conference c = team?.Conference ?? Conference.East;
            Image circle = Ui.Rect(parent, name, x, y, size, size, Color.white, Mathf.RoundToInt(size / 2f));
            Ui.Border(circle, Of(c), Mathf.Max(1.5f, size / 14f));
            Ui.Label(circle.transform, "Letter", Letter(c), 0f, 0f, size, size, Mathf.Max(9, Mathf.RoundToInt(size * 0.5f)), Of(c),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            return circle;
        }

        // 금색 꼬리표 ("★ 올스타 N회" 같은 글)
        public static float GoldTag(Transform parent, string name, string text, float x, float y, int fontSize = 13, float h = 24f) =>
            Kit.Tag(parent, name, text, x, y, Gold, GoldInk, fontSize, h);
    }
}
