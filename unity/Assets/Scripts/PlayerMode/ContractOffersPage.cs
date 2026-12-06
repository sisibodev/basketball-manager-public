using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 계약 오퍼 비교 (확정 시안 D01-24): 계약이 끝난 오프시즌에 소속팀 재계약과 다른 팀 오퍼를 한 화면에서 비교해 고른다.
    // 왼쪽 = 내 선수 칸, 오른쪽 = 팀을 세로 칸으로 나란히(조건은 줄로, ContractOffersPage.Grid.cs), 아래 = 고른 오퍼와 계약 버튼.
    // "선수단 보기"는 오퍼 팀 선수단 창 (ContractOffersPage.Roster.cs)
    public sealed partial class ContractOffersPage : IPage
    {
        private const float Left = Shell.PlayerLeft, Right = Shell.PlayerRight, Top = Shell.PlayerTop, Bottom = Shell.PlayerBottom;
        private const float HeadH = 68f, Gap = 18f, MeW = 340f, BarH = 84f, StackGap = 12f, PadX = 18f, PadY = 14f;

        // 이 기조의 팀에서 경기에 뛰면 함께 오르는 능력치 (계약하면 다음 시즌부터 적용되니 지금 규칙으로 본다)
        public static string StyleGrowth(TacticCardId style) => PlayerLabels.Ratings(TrainingPlan.StyleRatingsFor(style));

        private Shell _shell;
        private Theme _t;
        private int _picked;
        private int _pickedYear = -1;

        private int _rosterOffer = -1;   // 선수단을 펼친 오퍼 (-1 = 닫힘)

        public int Picked => _picked;
        public int RosterOffer => _rosterOffer;

        public void ShowRoster(int offer)
        {
            _rosterOffer = _rosterOffer == offer ? -1 : offer;
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            if (_pickedYear != p.Year)
            {
                _picked = 0;   // 소속팀 제시가 기본
                _pickedYear = p.Year;
                _rosterOffer = -1;
            }
            IReadOnlyList<MyContractOffer> offers = p.ContractOffers;
            float w = Right - Left;
            string sub = offers.Count == 0 ? $"시즌 {p.Year} 오프시즌 · FA" : $"시즌 {p.Year} 오프시즌 · FA · 계약이 끝났습니다 · 소속팀 제시와 다른 팀 오퍼를 비교해 고르세요";
            Ui.Label(content, "Phase", sub, Left, Top, w, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(content, "Title", "계약 오퍼 비교", Left, Top + 20f, w, 50f, 43, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float y = Top + HeadH + Gap;
            if (offers.Count == 0)
            {
                Ui.Label(content, "None", "이번 오프시즌에는 계약이 끝나지 않습니다", Left, y, 900f, 30f, 20, _t.Sub);
                Kit.Primary(content, "Back", "내 선수 홈으로", Left, y + 50f, 220f, 56f, _t, () => _shell.Navigate(Page.PlayerHome));
                return;
            }
            _picked = Mathf.Clamp(_picked, 0, offers.Count - 1);
            MeCard(content, p, Left, y, MeW, Bottom - y);
            float ox = Left + MeW + Gap, ow = Right - ox, barY = Bottom - BarH;
            OffersCard(content, p, offers, ox, y, ow, barY - StackGap - y);
            ChosenBar(content, p, offers[_picked], ox, barY, ow);
            if (_rosterOffer >= 0 && _rosterOffer < offers.Count) RosterWindow(content, p, offers[_rosterOffer]);
        }

        public void Pick(int index)
        {
            UiSound.MarkSelect();
            _picked = index;
            _shell.Rebuild();
        }

        // 고른 오퍼로 계약하고 오프시즌으로 (stay = 소속팀 제시로)
        public void Sign(bool stay)
        {
            IReadOnlyList<MyContractOffer> offers = _shell.Player.ContractOffers;
            MyContractOffer choice = stay ? offers.First(o => o.Own) : offers[_picked];
            _shell.PlayerFinishSeason(choice);
        }

        // 내 선수: 이름, 이번 시즌 숫자 4칸, 돈 네 줄, 안내
        private void MeCard(Transform content, PlayerCareerSession p, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Me", x, y, w, h, _t).transform;
            float iw = w - PadX * 2f;
            Kit.Head(c, "Head", "내 선수", null, PadX, PadY, iw, _t, 18);
            Player me = p.Me;
            Team team = p.Team;
            const float num = 56f;
            PlayerUi.Number(c, "Number", PadX + 3f, 55f, num, team == null ? new TeamUniform(_t.Home, _t.Home, Color.white) : TeamUniforms.Club(team.Identity, _t.Home),
                p.Jersey.ToString(), 26, _t, true);
            float nx = PadX + num + 16f;
            Ui.Label(c, "Name", me?.KoreanName ?? "", nx, 52f, w - nx - PadX, 36f, 29, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Sub", me == null ? "" : $"{me.Primary} · {me.Age}세 · 종합 {me.DisplayOvr}", nx, 88f, w - nx - PadX, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);

            PlayerSeasonLine l = p.Season.RegularSeasonStats.Find(p.MyId);
            int g = l?.Games ?? 0;
            string award = p.MyAwardNamesThisSeason();
            (string k, string v)[] cells =
            {
                ("득점", g == 0 ? "-" : (l.Points / (double)g).ToString("0.0")), ("3점", l == null ? "-" : PlayerLabels.Pct(l.Tpm, l.Tpa)),
                ("출전", g == 0 ? "-" : $"{l.TimeDs / 600 / g}분"), ("수상", award.Length == 0 ? "-" : award),
            };
            const float tileH = 68f, gap = 8f, tilesY = 124f;
            float tw = (iw - gap) / 2f;
            for (int i = 0; i < cells.Length; i++) Kit.Tile(c, $"Stat {cells[i].k}", cells[i].k, cells[i].v, PadX + i % 2 * (tw + gap), tilesY + i / 2 * (tileH + gap), tw, tileH, _t, 27);

            (long salary, long bonus) = MyContractOffers.SeasonIncome(p.Season, p.MyId, p.IsRookie);
            (string k, string v)[] money =
            {
                ("시장 가치", me == null ? "-" : $"{Labels.Money(MyContractOffers.MarketValue(p.Season, me, p.IsRookie))} / 년"),
                ("보유 자금", Labels.Money(p.Data.Money)),
                ("이번 시즌 수입", $"+{Labels.Money(salary + bonus)}"),
                ("지금 계약", $"{Labels.Money(salary)} · 끝남"),
            };
            const float rowH = 40f;
            float my = tilesY + tileH * 2f + gap + 10f;
            for (int i = 0; i < money.Length; i++)
            {
                float ry = my + i * rowH;
                Ui.Rect(c, $"MoneyLine {i}", PadX, ry, iw, 1f, _t.Line);
                Ui.Label(c, $"MoneyKey {i}", money[i].k, PadX, ry, iw - 150f, rowH, 15, _t.Text, TextAnchor.MiddleLeft);
                Ui.Label(c, $"MoneyValue {i}", money[i].v, PadX + iw - 170f, ry, 170f, rowH, 15, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            }
            // 슈퍼맥스가 상한을 실제로 올릴 때만 (프로 10년 차 이상은 어느 팀이든 상한이 이미 같다 → 그 사실을 적는다)
            string supermax = p.ContractOffers.Any(o => o.Supermax) ? " 슈퍼맥스 대상: 소속팀 재계약은 연봉 상한이 캡의 35%입니다."
                : p.SupermaxEligible ? " 프로 10년 차 이상은 어느 팀이든 연봉 상한이 캡의 35%라 소속팀과 같습니다." : "";
            float ny = my + money.Length * rowH + 10f;
            Ui.Label(c, "Note", $"연봉과 보너스는 시즌이 끝날 때 보유 자금에 들어옵니다. 우승 도전 팀은 덜 주는 대신 우승 보너스(+$3M)와 수상 기회가 큽니다.{supermax}",
                PadX, ny, iw, h - ny - PadY, 14, _t.Sub);
        }

        // 아래 줄: 고른 오퍼 · 기조 설명 · 소속팀에 남기 · 이 팀과 계약
        private void ChosenBar(Transform content, PlayerCareerSession p, MyContractOffer chosen, float x, float y, float w)
        {
            Transform c = Ui.Card(content, "Chosen Bar", x, y, w, BarH, _t).transform;
            Team ct = p.League.Teams[chosen.TeamId];
            const float btnH = 60f, signW = 230f, by = (BarH - btnH) / 2f - 2f;
            float stayW = Kit.TextWidth("소속팀에 남기", 20, FontStyle.Bold) + 40f, textW = w - 16f - signW - 12f - stayW - 28f;
            TacticCardId style = p.Season.StyleOf(ct.Id);
            Ui.Label(c, "Chosen", $"고른 오퍼 · {ct.Identity.KoreanName} · {Labels.Money(chosen.FirstYear)} × {chosen.Years}년", 16f, 12f, textW, 28f, 18, _t.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "ChosenStyle", $"기조 <b>{PlayerLabels.StyleName(style)}</b> · 경기에 뛰면 {Josa.Of(StyleGrowth(style), "이", "가")} 함께 오릅니다. 선수단이 바뀌면 기조도 바뀔 수 있습니다",
                16f, 42f, textW, 24f, 14, _t.Sub, TextAnchor.MiddleLeft);
            Kit.Secondary(c, "Stay", "소속팀에 남기", w - 16f - signW - 12f - stayW, by, stayW, btnH, _t, () => Sign(true), 20);
            Kit.Primary(c, "SignOffer", "이 팀과 계약 ▶", w - 16f - signW, by, signW, btnH, _t, () => Sign(false), 20);
        }

        public static string RoleName(MyRole role) => role switch
        {
            MyRole.Ace => "주전 · 1옵션",
            MyRole.Starter => "주전",
            MyRole.SixthMan => "식스맨",
            _ => "벤치",
        };

        // 그 팀에서 내 번호: 비었으면 그대로, 나보다 명성(업적)이 낮은 선수가 쓰면 양보, 높으면 새 번호
        public static string JerseyNote(PlayerCareerSession p, Team team, bool own)
        {
            if (own) return $"{p.Jersey}번 그대로";
            Player holder = p.JerseyHolderIn(team);
            if (holder == null) return $"{p.Jersey}번 사용 가능";
            return p.Yields(holder) ? $"{Josa.Of(holder.KoreanName, "이", "가")} {p.Jersey}번 양보" : "새 번호 필요";
        }

        // 다음 시즌 종합. 올해와 다르면 옆에 바뀐 만큼 (+2 / -2)
        public static string OvrText(PlayerCareerSession p, Player next)
        {
            int now = p.League.FindPlayer(next.Id)?.DisplayOvr ?? next.DisplayOvr, diff = next.DisplayOvr - now;
            return diff == 0 ? next.DisplayOvr.ToString() : $"{next.DisplayOvr}<size=12> ({diff:+0;-0})</size>";
        }
    }
}
