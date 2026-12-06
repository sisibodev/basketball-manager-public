using Basketball.Sim.Model;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // 팀 "주 색 · 보조 색" (인계 문서 2026-11-15 참고: 주 색 = ScoreBand.TeamColors의 main, 보조 색 = 팀 데이터 secondary 그대로)
    public static class TeamAccents
    {
        // 팀 데이터의 보조 색. 팀 색이 없거나 읽지 못하면 null (화면은 지금 모양으로 둔다)
        public static Color? Secondary(TeamIdentity team)
        {
            if (team == null || !team.HasColors) return null;
            return ColorUtility.TryParseHtmlString(team.SecondaryColor, out Color c) ? c : (Color?)null;
        }

        // 주 색 → 보조 색 한 쌍. 보조 색이 없으면 둘 다 주 색
        public static (Color main, Color secondary) Pair(TeamIdentity team, Theme t)
        {
            Color main = ScoreBand.TeamColors(team, t).main;
            return (main, Secondary(team) ?? main);
        }
    }
}
