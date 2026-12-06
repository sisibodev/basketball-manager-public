using Basketball.Sim.Model;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // 원 하나의 유니폼 색: 바탕, 테두리, 글자 (디자인 TeamUniforms.dc.html)
    public readonly struct TeamUniform
    {
        public TeamUniform(Color fill, Color ring, Color text)
        {
            Fill = fill;
            Ring = ring;
            Text = text;
        }

        public Color Fill { get; }
        public Color Ring { get; }
        public Color Text { get; }
    }

    // 경기에서는 홈 = 흰 유니폼(흰 바탕·팀 색 테두리·팀 색 글자), 원정 = 팀 색 유니폼(팀 색 바탕·보조색 테두리·흰 글자, 밝은 팀 색은 검은 글자).
    // 경기 밖에서는 팀 색 유니폼 하나. 팩에 팀 색이 없으면 테마 색(fallback) 바탕에 흰 글자
    public static class TeamUniforms
    {
        private static readonly Color DarkText = new Color(0.07f, 0.07f, 0.07f);
        private const float MinContrast = 4.5f;

        public static TeamUniform Game(TeamIdentity team, bool home, Color fallback)
        {
            if (!team.HasColors) return new TeamUniform(fallback, fallback, Color.white);
            Color primary = Hex(team.PrimaryColor), secondary = Hex(team.SecondaryColor);
            return home ? new TeamUniform(Color.white, primary, primary) : new TeamUniform(primary, secondary, OnColor(primary));
        }

        public static TeamUniform Club(TeamIdentity team, Color fallback) => Game(team, home: false, fallback);

        // 흰 글자가 4.5:1을 넘으면 흰색, 아니면 검은색
        public static Color OnColor(Color fill) => (1.05f / (Luminance(fill) + 0.05f)) >= MinContrast ? Color.white : DarkText;

        private static float Luminance(Color c) => 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        private static float Linear(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.gray;
    }
}
