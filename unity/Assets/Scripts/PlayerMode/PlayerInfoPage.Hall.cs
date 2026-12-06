using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 명예의 전당 선수 정보 (2026-11-17 사용자: 구단 전설 이름을 누르면 시즌 기록은 없어도 그 선수 정보를 보고 싶다).
    // 구단 전설(팩의 영구결번 · 리그 지배 선수, Id 음수)과 예전 오프시즌에 은퇴한 명예의 전당 선수: 능력치 전체는 남지 않으니
    // 머리 한 줄 + 왼쪽 커리어 요약 · 주특기 · 스킬, 오른쪽 시즌별 기록 (이 게임에서 뛴 시즌만, 구단 전설은 안내)
    public sealed partial class PlayerInfoPage
    {
        private const float StrengthH = 44f;

        public static HallEntry HallOf(League league, int playerId) => league.HallOfFame.FirstOrDefault(e => e.PlayerId == playerId);

        private static void RenderHall(Shell shell, RectTransform content, Theme t, League league, HallEntry e)
        {
            HallHead(shell, content, t, league, e);
            float bodyY = TopY + HeadH + Gap;
            HallSummary(content, t, e, PadX, bodyY, LeftW, BottomY - bodyY);
            float x = PadX + LeftW + Gap, w = Ui.Reference.x - PadX - x;
            if (e.Legend) LegendNote(content, t, e, x, bodyY, w, BottomY - bodyY);
            else Seasons(content, t, league, e.PlayerId, x, bodyY, w, BottomY - bodyY);
        }

        // 머리 한 줄: 구단(마지막 팀) 마크 · 이름과 소개 · 전성기 종합 · 돌아가기
        private static void HallHead(Shell shell, RectTransform content, Theme t, League league, HallEntry e)
        {
            float w = Ui.Reference.x - PadX * 2f;
            Image card = Ui.Card(content, "PlayerHead", PadX, TopY, w, HeadH, t);
            Ui.Border(card, t.Accent, 3f);
            Transform c = card.transform;
            TeamIdentity club = league.Teams.Select(x => x.Identity).FirstOrDefault(i => i.KoreanName == e.LastTeam);
            float tx = 22f;
            if (club != null)
            {
                Kit.Mark(c, "Badge", club, 22f, (HeadH - 76f) / 2f, 76f);
                tx = 22f + 76f + 22f;
            }
            const float btnW = 170f, ovrW = 150f;
            float bx = w - 22f - btnW, ox = bx - 22f - ovrW;
            Kit.Secondary(c, "ClosePlayer", "◀ 돌아가기", bx, (HeadH - 52f) / 2f, btnW, 52f, t, shell.ClosePlayerInfo, 17);
            Kit.Tile(c, "Ovr", "전성기 종합", Ovr.ShownFromRules(e.PeakOvr).ToString(), ox, 12f, ovrW, HeadH - 24f, t, 43);

            float nameW = ox - 22f - tx;
            string name = e.KoreanName;
            Ui.Label(c, "Name", name, tx, 14f, nameW, 50f, Kit.FitSize(name, 38, 24, nameW), t.Text, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(c, "Sub", HallSubline(e), tx, 64f, nameW, 24f, 16, t.Sub, TextAnchor.MiddleLeft);
        }

        // "구단 전설 · 보스턴 랜턴스 · SF/PF · 206cm" / "명예의 전당 · 시즌 3 은퇴 · 마지막 팀 OO · PG · 191cm"
        public static string HallSubline(HallEntry e)
        {
            string pos = e.Secondary.HasValue ? $"{e.Primary}/{e.Secondary.Value}" : e.Primary.ToString();
            string body = e.HeightCm > 0 ? $"{pos} · {e.HeightCm}cm" : pos;
            if (e.Legend) return string.IsNullOrEmpty(e.LastTeam) ? $"구단 전설 · {body}" : $"구단 전설 · {e.LastTeam} · {body}";
            string last = string.IsNullOrEmpty(e.LastTeam) ? "" : $" · 마지막 팀 {e.LastTeam}";
            return $"명예의 전당 · 시즌 {e.RetiredSeason} 은퇴{last} · {body}";
        }

        // 왼쪽: 커리어 요약 칸 + 주특기(높은 능력치 3개) + 스킬
        private static void HallSummary(RectTransform content, Theme t, HallEntry e, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Career", x, y, w, h, t).transform;
            Kit.Head(c, "Head", "커리어 요약", e.Legend ? "구단 전설은 능력치 전체가 남지 않습니다" : "은퇴한 선수는 능력치가 남지 않습니다", 18f, 14f, w - 36f, t, 18);
            (string label, string value)[] tiles =
            {
                ("전성기 종합", Ovr.ShownFromRules(e.PeakOvr).ToString()), ("뛴 시즌", e.Seasons > 0 ? e.Seasons.ToString() : "-"),
                ("MVP", e.Mvps > 0 ? $"{e.Mvps}회" : "-"), ("올스타", e.AllStars > 0 ? $"{e.AllStars}회" : "-"),
            };
            const float top = 86f, gap = 12f, tileH = 86f;
            float tw = (w - 36f - gap) / 2f;
            for (int i = 0; i < tiles.Length; i++)
            {
                Kit.Tile(c, $"Tile {tiles[i].label}", tiles[i].label, tiles[i].value, 18f + i % 2 * (tw + gap), top + i / 2 * (tileH + gap), tw, tileH, t, 34);
            }

            float sy = top + 2f * (tileH + gap) + 10f;
            Kit.Head(c, "StrengthsHead", "주특기", e.Strengths.Length == 0 ? "없음" : "가장 높았던 능력치", 18f, sy, w - 36f, t, 18);
            for (int i = 0; i < e.Strengths.Length; i++)
            {
                Transform box = Ui.Rect(c, $"Strength {e.Strengths[i]}", 18f, sy + 36f + i * (StrengthH + 8f), w - 36f, StrengthH, t.Panel2, 10).transform;
                Ui.Label(box, "Rank", $"{i + 1}", 14f, 0f, 24f, StrengthH, 18, t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
                Ui.Label(box, "Name", Labels.Rating(e.Strengths[i]), 44f, 0f, w - 36f - 58f, StrengthH, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            float skillY = sy + 36f + System.Math.Max(1, e.Strengths.Length) * (StrengthH + 8f) + 10f;
            Skills(c, t, e.Skills, 18f, skillY, w - 36f);
        }

        // 오른쪽 (구단 전설): 시즌별 기록 대신 안내
        private static void LegendNote(RectTransform content, Theme t, HallEntry e, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Seasons", x, y, w, h, t).transform;
            Kit.Head(c, "Head", "시즌별 기록", "구단 전설", 18f, 14f, w - 36f, t, 18);
            string club = string.IsNullOrEmpty(e.LastTeam) ? "이 구단" : e.LastTeam;
            Ui.Label(c, "Note", $"이 게임이 시작되기 전에 {club}에서 뛴 전설이라 시즌별 기록은 남아 있지 않습니다.\n왼쪽의 전성기 종합 · 주특기 · 스킬로 그 시절을 볼 수 있습니다.",
                18f, 70f, w - 36f, 80f, 17, t.Sub, TextAnchor.UpperLeft);
        }
    }
}
