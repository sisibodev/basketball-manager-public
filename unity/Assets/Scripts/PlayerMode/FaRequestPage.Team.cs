using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Trades;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 감독 면담 왼쪽 아래 "우리 팀 포지션" (2026-11-19 사용자: 어느 포지션이 부족한지 보며 요청을 고른다).
    // 포지션마다 선수 (종합 순, 위 두 명 이름 · 종합), 인원, 이번 시즌으로 계약이 끝나는 선수 수. 상위 10명 안에 가장 적은 포지션은 "보강 필요"
    public sealed partial class FaRequestPage
    {
        private const float TeamRowH = 44f;

        private void TeamCard(Transform content, PlayerCareerSession p)
        {
            Transform c = Ui.Card(content, "TeamPositions", X, GuideY, SideW, GuideH, _t).transform;
            const float pad = 22f;
            float w = SideW - pad * 2f;
            Ui.Label(c, "Head", "우리 팀 포지션", pad, 14f, w, 28f, 20, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Sub", "종합 순 · 계약 끝 = 이번 시즌으로 계약이 끝나는 선수", pad, 40f, w, 20f, 13, _t.Sub, TextAnchor.MiddleLeft);

            List<Player> roster = p.Team.Roster.Where(x => x.Id != p.MyId).ToList();
            List<Player> top = p.Team.Roster.OrderByDescending(x => x.Ovr).ThenBy(x => x.Id).Take(TeamFit.TopRoster).ToList();
            Position[] all = Positions;
            int thinnest = all.Min(pos => top.Count(x => x.Primary == pos));
            for (int i = 0; i < all.Length; i++)
            {
                Position pos = all[i];
                float y = 66f + i * TeamRowH;
                List<Player> at = roster.Where(x => x.Primary == pos).OrderByDescending(x => x.DisplayOvr).ThenBy(x => x.Id).ToList();
                bool mine = p.Me != null && p.Me.Primary == pos;
                bool thin = top.Count(x => x.Primary == pos) == thinnest;
                Image row = Ui.Rect(c, $"Pos {pos}", pad - 6f, y, w + 12f, TeamRowH - 4f, thin ? FixedPalette.PickedRow : FixedPalette.Soft, 8);
                if (thin) Ui.Border(row, FixedPalette.Gold, 1.5f);
                Transform r = row.transform;
                Ui.Label(r, "Pos", pos.ToString(), 10f, 0f, 40f, TeamRowH - 4f, 17, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                string names = at.Count == 0 ? "없음" : string.Join(" · ", at.Take(2).Select(x => $"{x.KoreanName} {x.DisplayOvr}"));
                if (mine) names = at.Count == 0 ? "나" : $"나 · {names}";
                const float nameX = 52f;
                float tagW = thin ? 74f : 0f, endW = 70f, countW = 40f;
                float nameW = w + 12f - nameX - countW - endW - tagW - 16f;
                Ui.Label(r, "Names", names, nameX, 0f, nameW, TeamRowH - 4f, Kit.FitSize(names, 15, 11, nameW, FontStyle.Normal), at.Count == 0 ? FixedPalette.Bad : FixedPalette.Text,
                    TextAnchor.MiddleLeft).horizontalOverflow = HorizontalWrapMode.Overflow;
                float x = nameX + nameW + 4f;
                Ui.Label(r, "Count", $"{at.Count + (mine ? 1 : 0)}명", x, 0f, countW, TeamRowH - 4f, 14, FixedPalette.SubText, TextAnchor.MiddleRight);
                int ending = at.Count(x => (p.League.Contracts.Of(x.Id)?.YearsRemaining ?? 0) <= 1);
                Ui.Label(r, "Ending", ending > 0 ? $"계약 끝 {ending}" : "", x + countW + 4f, 0f, endW, TeamRowH - 4f, 13, FixedPalette.Bad, TextAnchor.MiddleRight);
                if (thin) Kit.Tag(r, "Thin", "보강 필요", w + 12f - 8f - tagW + 4f, (TeamRowH - 4f - 22f) / 2f, FixedPalette.Gold, FixedPalette.OnGold, 12, 22f);
            }
            Ui.Label(c, "Guide", "요청은 보장이 아닙니다 · 놓치면 비슷한 선수 · 오프시즌마다 한 번", pad, GuideH - 34f, w, 22f, 12, _t.Sub, TextAnchor.MiddleLeft);
        }
    }
}
