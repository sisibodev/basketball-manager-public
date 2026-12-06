using Basketball.Sim.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 점수판 머리띠 (확정 시안 D01-08 · 11 · 12): 양쪽에 팀 마크 · 이름 · 전적, 팀 색 그라데이션 사선 칸이 점수 앞에서 끝나고 가운데는 점수와 시간.
    // 2026-11-15 확정 (시안 P50Bands의 "그라데이션" 줄): 팀 칸은 바깥 끝 짙은 주 색 → 55% 주 색 → 사선 쪽 끝 보조 색, 사선 옆 두 줄은 보조 색 100% · 50%
    public static class ScoreBand
    {
        public const float Height = 96f;
        public const float Slant = 48f;          // 사선 기울기 (높이 96에 48 = 26.6도). 오늘의 스타팅 VS도 같은 기울기
        private const float StripeW = 12f;
        private const float MarkSize = 58f;
        private const float ScoreGap = 26f;
        private const float ScoreW = 110f;
        private const float MainStop = 0.55f;    // 팀 칸 그라데이션에서 주 색이 오는 자리 (바깥 끝 0 → 사선 쪽 끝 1)
        private static readonly float[] StripeAlpha = { 1f, 0.5f };   // 사선 옆 두 줄의 보조 색 불투명도 (사선 쪽부터)

        public struct Side
        {
            public TeamIdentity Team;
            public string Name;
            public string Record;   // 예: "0승 3패" (없으면 빈 글자)
            public string Score;    // 예: "17" (경기 전이면 "")
        }

        public const float MinCenterW = 150f;   // 가운데(시간 · 설명) 칸의 가장 좁은 폭

        // 머리띠 카드 Image를 돌려준다. center1 = 시간(숫자 글꼴), center2 = 작은 설명.
        // centerMinW: 가운데 칸을 더 넓게 비울 때 (경기 화면 시계 옆 샷 클락 칸). bandMinW: 팀 칸을 더 길게 그릴 때 (경기 요약 3안, 한쪽 약 660)
        public static Image Draw(Transform parent, float x, float y, float w, Side left, Side right, string center1, string center2, Theme t,
            float centerMinW = MinCenterW, float bandMinW = 0f)
        {
            Image card = Ui.Card(parent, "Score Band", x, y, w, Height, t, edge: false);   // 머리띠는 팀 칸이 양쪽 팀 색이라 위쪽 보조 색 줄을 긋지 않는다

            // 가운데 폭: 연장전으로 시간 글자가 길어져도 사선 칸과 겹치지 않게 잰다
            float centerW = Mathf.Max(centerMinW, Kit.TextWidth(center1, 29, FontStyle.Bold, Kit.NumFont(center1)) + 20f, Kit.TextWidth(center2, 14) + 20f);
            float maxBand = w / 2f - centerW / 2f - ScoreGap - ScoreW - 12f;
            float nameMax = Mathf.Max(NameW(left.Name), NameW(right.Name));
            float bandW = Mathf.Clamp(Mathf.Max(26f + MarkSize + 14f + nameMax + 24f + Slant, bandMinW), w * 0.26f, Mathf.Max(w * 0.26f, maxBand));

            Band(card.transform, "Left", left.Team, 0f, bandW, false, t);
            Band(card.transform, "Right", right.Team, w - bandW, bandW, true, t);
            TeamBlock(card.transform, "Left", left, 26f, bandW - Slant - 34f, false);
            TeamBlock(card.transform, "Right", right, w - bandW + Slant + 8f, bandW - Slant - 34f, true);

            float mid = w / 2f;
            Ui.Label(card.transform, "Center", center1 ?? "", mid - centerW / 2f, 14f, centerW, 40f, Kit.NumFont(center1) == Ui.Num ? 29 : 24, t.Text, TextAnchor.MiddleCenter, FontStyle.Bold, Kit.NumFont(center1));
            Ui.Label(card.transform, "CenterSub", center2 ?? "", mid - centerW / 2f, 54f, centerW, 22f, 14, t.Sub, TextAnchor.MiddleCenter);
            Ui.Label(card.transform, "LeftScore", left.Score ?? "", mid - centerW / 2f - ScoreGap - ScoreW, 0f, ScoreW, Height, 60, t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Label(card.transform, "RightScore", right.Score ?? "", mid + centerW / 2f + ScoreGap, 0f, ScoreW, Height, 60, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            return card;
        }

        // 그 팀의 머리띠 색 (짙은 주 색 → 주 색). 팀 색 최소 규칙에서 강조 토큰은 금색이 되므로 팀 주 색 토큰(TeamDeep · TeamMain)을 읽는다
        // 올스타 팀(2026-11-16 인계 문서): 팀 색 대신 고정 동부 파랑 / 서부 빨강, 사선 쪽 끝은 밝은 쪽 (#3D7BE0 · #E0555B)
        public static (Color deep, Color main) TeamColors(TeamIdentity team, Theme t)
        {
            if (AllStarStyle.IsAllStar(team)) return (AllStarStyle.Of(team.Conference), AllStarStyle.Of(team.Conference));
            Theme tt = TeamColorTheme.For(team, t);
            return (tt.TeamDeep, tt.TeamMain);
        }

        // 그 팀의 보조 색 (팀 데이터 secondary 그대로). 팀 색이 없으면 머리띠 주 색
        public static Color SecondaryColor(TeamIdentity team, Theme t) =>
            AllStarStyle.IsAllStar(team) ? AllStarStyle.LightOf(team.Conference) : TeamColorTheme.SecondaryOf(team, TeamColors(team, t).main);

        private static void Band(Transform parent, string name, TeamIdentity team, float x, float w, bool mirror, Theme t)
        {
            (Color deep, Color main) = TeamColors(team, t);
            Color secondary = SecondaryColor(team, t);
            // 바깥 끝 짙은 주 색 → 55% 주 색 (곧은 칸, 바깥 모서리는 카드와 같이 둥글게) → 사선 쪽 끝 보조 색 (사선 칸).
            // SlantGraphic은 색 두 개 사이 직선 그라데이션이라 두 조각으로 나눠 그린다. 이음매가 비지 않게 바깥 조각을 1 겹친다
            float outerW = Mathf.Min(Mathf.Round(w * MainStop), w - Slant);
            float innerW = w - outerW;
            if (mirror)
            {
                SlantGraphic.Add(parent, name + " Band", x, 0f, innerW, Height, main, secondary, Slant, true);
                SlantGraphic.Add(parent, name + " BandOuter", x + innerW - 1f, 0f, outerW + 1f, Height, deep, main, 0f, true, t.Radius);
            }
            else
            {
                SlantGraphic.Add(parent, name + " BandOuter", x, 0f, outerW + 1f, Height, deep, main, 0f, false, t.Radius);
                SlantGraphic.Add(parent, name + " Band", x + outerW, 0f, innerW, Height, main, secondary, Slant, false);
            }
            // 사선 바로 바깥의 보조 색 띠 두 개
            for (int i = 0; i < 2; i++)
            {
                float gap = 6f + i * 22f;
                Color c = secondary;
                c.a = StripeAlpha[i];
                float sx = mirror ? x - gap - StripeW : x + w - Slant + gap;
                StripeGraphic.Add(parent, $"{name} Stripe {i}", sx, 0f, StripeW, Height, Slant, c, mirror);
            }
        }

        private static void TeamBlock(Transform parent, string name, Side side, float x, float w, bool mirror)
        {
            float markX = mirror ? x + w - MarkSize : x;
            Kit.Mark(parent, name + " Mark", side.Team, markX, (Height - MarkSize) / 2f, MarkSize);
            float tx = mirror ? x : x + MarkSize + 14f;
            float tw = Mathf.Max(0f, w - MarkSize - 14f);
            Ui.Label(parent, name + " Name", side.Name ?? "", tx, 14f, tw, 38f, 24, Color.white, mirror ? TextAnchor.LowerRight : TextAnchor.LowerLeft, FontStyle.Bold);
            Ui.Label(parent, name + " Record", side.Record ?? "", tx, 54f, tw, 22f, 14, new Color(1f, 1f, 1f, 0.9f), mirror ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
        }

        private static float NameW(string s) => Kit.TextWidth(s, 24, FontStyle.Bold);
    }
}
