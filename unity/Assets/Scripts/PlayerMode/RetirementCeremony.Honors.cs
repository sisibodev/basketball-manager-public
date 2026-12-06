using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴식 장면 ④ 영구결번 · ⑤ 명예의 전당 헌액 (시안 P52Retired · P52Hall)
    public sealed partial class RetirementCeremony
    {
        // 명예의 전당 고유 색 (팀 색과 상관없이 어두운 갈색 + 금색, 시안 GOLD #F2C14E)
        private static readonly Color HallGold = Rgb(0xF2, 0xC1, 0x4E), HallMuted = Rgb(0xCF, 0xC6, 0xB8), HallText = Rgb(0xE9, 0xE2, 0xD6);
        private static readonly Color HallPlate = Rgb(0x1E, 0x1A, 0x16), HallTop = Rgb(0x2A, 0x23, 0x1C), HallBottom = Rgb(0x14, 0x11, 0x0E);
        private static readonly Color RetiredBottom = Rgb(0x17, 0x13, 0x1A);   // 영구결번 바탕 아래 (거의 검정)

        private const float BannerX = 1150f, BannerY = 166f, BannerW = 360f, BannerH = 600f, BannerEdge = 12f;
        private const float BannerShoulder = 0.88f;
        private const int GradientBands = 24, GlowLayers = 4;

        // ④ 영구결번: 결번하는 팀 색. 오른쪽 천장 줄에 깃발이 아래에서 올라와 걸리고, 왼쪽에 팀 · "영구결번" · 등번호와 시즌 수
        private void Retired(Transform b, Theme t)
        {
            RetiredNumber rn = _e.RetiredNumber;
            TeamIdentity team = _retiredTeam;
            string abbr = rn?.TeamAbbr ?? "";
            VerticalGradient(b, "RetiredBg", t.Side, RetiredBottom);
            Glow(b, "BannerGlow", 1330f, 430f, 1240f, 1520f, Color.white, 0.05f);
            Ui.Rect(b, "Ceiling", 0f, 96f, Ui.Reference.x, 10f, new Color(0f, 0f, 0f, 0.45f));
            Ui.Rect(b, "CordL", 1196f, 100f, 4f, 70f, new Color(1f, 1f, 1f, 0.7f));
            Ui.Rect(b, "CordR", 1460f, 100f, 4f, 70f, new Color(1f, 1f, 1f, 0.7f));

            _banner = Ui.Box(b, "Banner", BannerX, BannerY, BannerW, BannerH);
            _bannerY = BannerY;
            BannerGraphic.Add(_banner, "BannerEdge", 0f, 0f, BannerW, BannerH, t.Me, BannerShoulder);
            BannerGraphic.Add(_banner, "BannerFill", BannerEdge, BannerEdge, BannerW - BannerEdge * 2f, BannerH - BannerEdge * 2f, t.TeamMain, BannerShoulder + 0.002f);
            string city = Spaced((team != null && team.City.Length > 0 ? team.City : abbr).ToUpperInvariant());
            Ui.Label(_banner, "BannerCity", city, 0f, 52f, BannerW, 28f, 22, t.MeHi, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(_banner, "BannerName", _name, 0f, 84f, BannerW, 66f, Fit(_name, 54, BannerW - 40f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(_banner, "BannerNumber", _jersey.ToString(), 0f, 150f, BannerW, 290f, 300, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            string span = rn == null ? "" : $"시즌 {rn.FirstSeason} – {rn.LastSeason}";
            Ui.Label(_banner, "BannerSeasons", span, 0f, 450f, BannerW, 30f, 20, t.MeHi, TextAnchor.MiddleCenter, FontStyle.Bold);

            const float x = LeftX, w = 880f, markSize = 64f;
            Ui.Circle(b, "RetiredRing", x, 280f, markSize, t.Me, "", 1);
            Kit.Mark(b, "RetiredMark", team, x + 4f, 284f, markSize - 8f);
            Ui.Label(b, "RetiredTeam", team?.KoreanName ?? abbr, x + markSize + 14f, 280f, w, markSize, 30, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "RetiredTitle", "영구결번", x, 366f, w, 190f, 170, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "RetiredNo", $"등번호 {_jersey} · {rn?.Seasons ?? 0}시즌", x, 566f, w, 54f, 40, t.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text words = Ui.Label(b, "RetiredWords", $"가장 오래 뛴 팀이 번호를 걸어 올립니다.\n이 팀에서는 이제 누구도 {_jersey}번을 달지 않습니다.", x, 640f, w, 80f, 24, t.SideText);
            words.lineSpacing = 1.3f;
        }

        // ⑤ 명예의 전당 헌액: 가운데 금색 판에 등번호 · 이름 · 등급과 톤 문구 · 요약 한 줄
        private void Hall(Transform b)
        {
            VerticalGradient(b, "HallBg", HallTop, HallBottom);
            Glow(b, "HallGlow", 960f, 480f, 1800f, 1200f, HallGold, 0.06f);
            const float px = 460f, py = 170f, pw = 1000f, ph = 660f;
            Image plate = Ui.Rect(b, "HallPlate", px, py, pw, ph, HallPlate, 20);
            Ui.Border(plate, HallGold, 4f);
            Kit.Drop(plate, new Color(0f, 0f, 0f, 0.4f), 14f);
            Image inner = Ui.Rect(plate.transform, "HallInner", 12f, 12f, pw - 24f, ph - 24f, HallPlate, 12);
            Ui.Border(inner, Alpha(HallGold, 0.5f), 2f);
            Transform c = plate.transform;
            Ui.Label(c, "HallHead", Spaced("명예의 전당"), 0f, 52f, pw, 34f, 26, HallGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "HallSeason", $"시즌 {_e.LastSeasonNumber} 헌액", 0f, 90f, pw, 28f, 20, HallMuted, TextAnchor.MiddleCenter);
            const float ring = 130f, edge = 5f;
            Ui.Circle(c, "HallRing", (pw - ring) / 2f, 134f, ring, HallGold, "", 1);
            Image disc = Ui.Circle(c, "HallNumber", (pw - ring) / 2f + edge, 134f + edge, ring - edge * 2f, HallPlate, _jersey.ToString(), 74, HallGold);
            Text number = disc.GetComponentInChildren<Text>();
            number.font = Ui.Num;
            Ui.CenterOnGlyphs(number);
            Ui.Label(c, "HallName", _name, 0f, 282f, pw, 130f, Fit(_name, 110, pw - 100f), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "HallGrade", $"{_e.GradeName} · \"{_e.Tone}\"", 0f, 418f, pw, 40f, 30, HallGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Rect(c, "HallRule", (pw - 520f) / 2f, 486f, 520f, 2f, Alpha(HallGold, 0.5f));
            string retiredName = _e.RetiredNumber == null ? null : ShortName(_retiredTeam, _e.RetiredNumber.TeamAbbr);
            Ui.Label(c, "HallSummary", _e.HallSummary(retiredName, _jersey), 0f, 506f, pw, 34f, 24, HallText, TextAnchor.MiddleCenter);
        }

        // 위 → 아래 색 띠 (CSS linear-gradient 180deg 대신 가는 띠를 쌓는다)
        private static void VerticalGradient(Transform b, string name, Color top, Color bottom)
        {
            float h = Ui.Reference.y / GradientBands;
            for (int i = 0; i < GradientBands; i++)
            {
                Color c = Color.Lerp(top, bottom, (i + 0.5f) / GradientBands);
                Ui.Rect(b, $"{name} {i}", 0f, Mathf.Floor(i * h), Ui.Reference.x, Mathf.Ceil(h) + 1f, c).raycastTarget = false;
            }
        }

        // 옅은 타원 조명 (가운데가 밝게 보이도록 크기를 줄이며 겹친다)
        private static void Glow(Transform b, string name, float cx, float cy, float w, float h, Color color, float alpha)
        {
            for (int i = 0; i < GlowLayers; i++)
            {
                float k = 1f - i / (float)GlowLayers;
                Image g = Ui.Rect(b, $"{name} {i}", cx - w * k / 2f, cy - h * k / 2f, w * k, h * k, Alpha(color, alpha));
                g.sprite = Shapes.Circle;
                g.raycastTarget = false;
            }
        }

        // 글자 사이를 띄운다 (자간 넓게: "MIAMI" → "M I A M I")
        private static string Spaced(string text) => string.Join(" ", text.Select(ch => ch.ToString()));

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
