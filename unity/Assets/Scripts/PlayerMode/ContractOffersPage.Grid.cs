using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 계약 오퍼 비교의 오퍼 격자: 팀은 가로(세로 칸), 조건은 세로(줄). ▲ = 그 줄에서 가장 좋은 값.
    // 맨 아래에 팀별 내 포지션 경쟁 선수 두 명과 내 순서, 그 아래 "선수단 보기"
    public sealed partial class ContractOffersPage
    {
        private const int PowerPlayers = 8;   // 팀 전력 = OVR 상위 8명 평균
        private const float LabelW = 150f, ColGap = 10f, TeamHeadH = 144f, BigRowH = 57f, RowH = 48f, RivalH = 92f, RosterBtnH = 44f;

        private void OffersCard(Transform content, PlayerCareerSession p, IReadOnlyList<MyContractOffer> offers, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Offers", x, y, w, h, _t).transform;
            float iw = w - PadX * 2f;
            Kit.Head(c, "Head", $"오퍼 {offers.Count}개", "팀은 가로로, 조건은 세로로 · ▲ = 그 줄에서 가장 좋은 값", PadX, PadY, iw, _t, 18);
            float colW = (iw - LabelW - ColGap * offers.Count) / offers.Count;
            float ColX(int i) => PadX + LabelW + ColGap + i * (colW + ColGap);

            long bestSalary = offers.Max(o => o.FirstYear), bestTotal = offers.Max(o => o.Total);
            float top = PadY + 28f + 10f;
            for (int i = 0; i < offers.Count; i++) TeamHead(c, p, offers[i], i, ColX(i), top, colW, bestTotal);

            int[] power = offers.Select(o => Power(p, o.TeamId)).ToArray();
            int bestPower = power.Max();
            var rows = new (string head, float h, int size, System.Func<int, (string name, string text, bool best)> cell)[]
            {
                ("연봉 / 년", BigRowH, 22, i => ("Salary", Labels.Money(offers[i].FirstYear), offers[i].FirstYear == bestSalary)),
                ("기간 · 총액", RowH, 16, i => ("Total", $"{offers[i].Years}년 · {Labels.Money(offers[i].Total)}", offers[i].Total == bestTotal)),
                ("예상 역할", RowH, 16, i => ("Role", RoleName(offers[i].Role), false)),
                ("성적 · 전력", RowH, 16, i => ("Record", $"{Labels.Record(p.Season.Standings.Of(offers[i].TeamId))} · {power[i]}", power[i] == bestPower)),
                ("팀 기조", RowH, 16, i => ("Style", PlayerLabels.StyleName(p.Season.StyleOf(offers[i].TeamId)), false)),
                ("함께 오르는 능력", RowH, 16, i => ("StyleGrowth", $"{StyleGrowth(p.Season.StyleOf(offers[i].TeamId))} 성장", false)),
                ("등번호", RowH, 16, i => ("Jersey", JerseyNote(p, p.League.Teams[offers[i].TeamId], offers[i].Own), false)),
            };
            float ry = top + TeamHeadH + 8f;
            foreach (var row in rows)
            {
                Ui.Label(c, $"RowHead {row.head}", row.head, PadX, ry, LabelW, row.h, 15, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 0; i < offers.Count; i++)
                {
                    (string name, string text, bool best) = row.cell(i);
                    Transform cell = Ui.Box(c, $"{name} Cell {i}", ColX(i), ry, colW, row.h);
                    if (i == _picked) Ui.Rect(cell, "Picked", 0f, 0f, colW, row.h, _t.MeRow);
                    Ui.Rect(cell, "Line", 0f, 0f, colW, 1f, _t.Line);
                    Color ink = name == "Salary" && best ? _t.GoodText : _t.Text;
                    Ui.Label(cell, name, best ? $"{text} ▲" : text, 4f, 1f, colW - 8f, row.h - 1f, row.size, ink, TextAnchor.MiddleCenter,
                        row.size > 16 || best ? FontStyle.Bold : FontStyle.Normal);
                }
                ry += row.h;
            }

            ry += 10f;
            Player me = p.Me;
            Ui.Label(c, "RowHead Rivals", me == null ? "경쟁 선수" : $"내 자리({me.Primary})\n경쟁 선수", PadX, ry, LabelW, RivalH, 15, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < offers.Count; i++) Rivals(c, p, offers[i], i, ColX(i), ry, colW);
            ry += RivalH + 10f;
            for (int i = 0; i < offers.Count; i++)
            {
                int index = i;
                if (_rosterOffer == i) Kit.Primary(c, $"Roster {i}", "선수단 보기", ColX(i), ry, colW, RosterBtnH, _t, () => ShowRoster(index), 16);
                else Kit.Secondary(c, $"Roster {i}", "선수단 보기", ColX(i), ry, colW, RosterBtnH, _t, () => ShowRoster(index), 16);
            }
        }

        // 팀 머리 칸 (누르면 그 오퍼를 고른다): 마크, 팀 이름, 꼬리표, 고름 표시
        private void TeamHead(Transform c, PlayerCareerSession p, MyContractOffer o, int i, float x, float y, float w, long bestTotal)
        {
            bool on = i == _picked;
            Team team = p.League.Teams[o.TeamId];
            Image card = Ui.Card(c, $"Offer {i}", x, y, w, TeamHeadH, _t, on ? _t.MeRow : (Color?)null);
            if (on) Ui.Border(card, _t.Me, 3f);
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            int index = i;
            button.onClick.AddListener(() => Pick(index));
            button.onClick.AddListener(UiSound.AfterClick);
            Transform r = card.transform;
            const float mark = 44f;
            Kit.Mark(r, "Badge", team.Identity, (w - mark) / 2f, 12f, mark);
            Ui.Label(r, "Team", team.Identity.KoreanName, 6f, 59f, w - 12f, 26f, 17, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            List<(string, Color, Color)> tags = Tags(o, bestTotal).ToList();
            float total = tags.Sum(tg => Kit.TextWidth(tg.Item1, 12, FontStyle.Bold) + 16f) + 4f * Mathf.Max(0, tags.Count - 1);
            float tx = (w - total) / 2f;
            foreach ((string text, Color fill, Color ink) in tags) tx += Kit.Tag(r, $"Tag {text}", text, tx, 88f, fill, ink, 12, 22f) + 4f;
            Ui.Label(r, "Radio", on ? "● 고름" : "○ 고르기", 6f, 114f, w - 12f, 20f, 13, _t.Sub, TextAnchor.MiddleCenter);
        }

        // 이 팀에서 내 포지션 경쟁 선수 두 명(종합 높은 순)과 그 사이 내 순서
        private void Rivals(Transform c, PlayerCareerSession p, MyContractOffer o, int i, float x, float y, float w)
        {
            Transform box = Ui.Rect(c, $"Rivals {i}", x, y, w, RivalH, _t.Panel2, 10).transform;
            Player me = p.Me;
            if (me == null) return;
            List<Player> same = p.League.Teams[o.TeamId].Roster.Where(x2 => x2.Id != p.MyId && x2.Primary == me.Primary).OrderByDescending(x2 => x2.DisplayOvr).ToList();
            int myOvr = me.DisplayOvr, rank = 1 + same.Count(x2 => x2.DisplayOvr > myOvr);
            const float pad = 12f, lineH = 21f;
            if (same.Count == 0) Ui.Label(box, "None", "같은 포지션 선수 없음", pad, 8f, w - pad * 2f, lineH, 14, _t.Sub, TextAnchor.MiddleLeft);
            for (int k = 0; k < same.Count && k < 2; k++)
            {
                float ly = 8f + k * (lineH + 2f);
                Ui.Label(box, $"Rival {k}", same[k].KoreanName, pad, ly, w - pad * 2f - 40f, lineH, 14, _t.Text, TextAnchor.MiddleLeft);
                Ui.Label(box, $"RivalOvr {k}", same[k].DisplayOvr.ToString(), w - pad - 40f, ly, 40f, lineH, 14, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            }
            Ui.Rect(box, "Line", pad, 56f, w - pad * 2f, 1f, _t.Line);
            Ui.Label(box, "MyRank", $"종합 {myOvr} · {(rank == 1 ? "내가 가장 높다" : $"{rank}번째")}", pad, 60f, w - pad * 2f, 24f, 14, _t.Text, TextAnchor.MiddleCenter,
                FontStyle.Bold);
        }

        private static int Power(PlayerCareerSession p, int teamId)
        {
            List<Player> others = p.League.Teams[teamId].Roster.Where(x => x.Id != p.MyId).ToList();
            return others.Count == 0 ? 0 : (int)others.OrderByDescending(x => x.DisplayOvr).Take(PowerPlayers).Average(x => x.DisplayOvr);
        }

        private IEnumerable<(string, Color, Color)> Tags(MyContractOffer o, long bestTotal)
        {
            // 슈퍼맥스 대상 재계약 (상한 캡의 35%)은 소속팀 자리에 슈퍼맥스로 (태그 칸이 좁다)
            if (o.Supermax) yield return (Supermax.Label, _t.Accent, _t.OnAccent);
            else if (o.Own) yield return ("소속팀", _t.Dark, _t.SideTitle);
            if (o.Contender) yield return ("우승 도전", _t.Me, _t.MeOn);
            if (o.Total == bestTotal) yield return ("총액 최고", _t.GoodBg, _t.GoodText);
        }
    }
}
