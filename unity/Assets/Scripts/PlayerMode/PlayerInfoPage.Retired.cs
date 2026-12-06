using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴해 리그를 떠난 선수의 정보 (코트를 떠나는 선수들 화면에서 연다): 능력치는 남지 않으니 머리 한 줄 + 커리어 요약 + 시즌별 기록
    public sealed partial class PlayerInfoPage
    {
        // 지난 오프시즌 은퇴 선수 중에서 찾는다 (육성 모드만)
        private static RetiredPlayer RetiredOf(Shell shell, int playerId) =>
            shell.IsPlayerMode ? shell.Player.Data.Retirements.FirstOrDefault(r => r.PlayerId == playerId) : null;

        private static void RenderRetired(Shell shell, RectTransform content, Theme t, League league, RetiredPlayer r)
        {
            RetiredHead(shell, content, t, league, r);
            float bodyY = TopY + HeadH + Gap;
            RetiredSummary(content, t, r, PadX, bodyY, LeftW, BottomY - bodyY);
            float x = PadX + LeftW + Gap;
            Seasons(content, t, league, r.PlayerId, x, bodyY, Ui.Reference.x - PadX - x, BottomY - bodyY);
        }

        // 머리 한 줄: 마지막 팀 마크 · 이름과 "은퇴" 소개 · 전성기 종합 · 돌아가기
        private static void RetiredHead(Shell shell, RectTransform content, Theme t, League league, RetiredPlayer r)
        {
            float w = Ui.Reference.x - PadX * 2f;
            Image card = Ui.Card(content, "PlayerHead", PadX, TopY, w, HeadH, t);
            Ui.Border(card, t.Accent, 3f);
            Transform c = card.transform;
            TeamIdentity last = league.Teams.Select(x => x.Identity).FirstOrDefault(i => i.KoreanName == r.LastTeam);
            float tx = 22f;
            if (last != null)
            {
                Kit.Mark(c, "Badge", last, 22f, (HeadH - 76f) / 2f, 76f);
                tx = 22f + 76f + 22f;
            }
            const float btnW = 170f, ovrW = 150f;
            float bx = w - 22f - btnW, ox = bx - 22f - ovrW;
            Kit.Secondary(c, "ClosePlayer", "◀ 돌아가기", bx, (HeadH - 52f) / 2f, btnW, 52f, t, shell.ClosePlayerInfo, 17);
            Kit.Tile(c, "Ovr", "전성기 종합", r.PeakOvr.ToString(), ox, 12f, ovrW, HeadH - 24f, t, 43);

            float nameW = ox - 22f - tx;
            string name = KoreanNames.Of(r.Name);
            Ui.Label(c, "Name", name, tx, 14f, nameW, 50f, Kit.FitSize(name, 38, 24, nameW), t.Text, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            string lastTeam = string.IsNullOrEmpty(r.LastTeam) ? "" : $" · 마지막 팀 {r.LastTeam}";
            Ui.Label(c, "Sub", $"은퇴 · {r.Position} · {r.Age}세{lastTeam}", tx, 64f, nameW, 24f, 16, t.Sub, TextAnchor.MiddleLeft);
        }

        // 왼쪽: 커리어 요약 칸 (능력치 대신)
        private static void RetiredSummary(RectTransform content, Theme t, RetiredPlayer r, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Career", x, y, w, h, t).transform;
            Kit.Head(c, "Head", "커리어 요약", "은퇴한 선수는 능력치가 남지 않습니다", 18f, 14f, w - 36f, t, 18);
            (string label, string value)[] tiles =
            {
                ("전성기 종합", r.PeakOvr.ToString()), ("은퇴 시 종합", RetireesPage.FinalText(r)), ("뛴 시즌", r.Seasons.ToString()),
                ("MVP", r.Mvps > 0 ? $"{r.Mvps}회" : "-"), ("명예의 전당", r.HallOfFame ? "입성" : "-"),
            };
            const float top = 86f, gap = 12f, tileH = 96f;
            float tw = (w - 36f - gap) / 2f;
            for (int i = 0; i < tiles.Length; i++)
            {
                Kit.Tile(c, $"Tile {tiles[i].label}", tiles[i].label, tiles[i].value, 18f + i % 2 * (tw + gap), top + i / 2 * (tileH + gap), tw, tileH, t, 36);
            }
        }
    }
}
