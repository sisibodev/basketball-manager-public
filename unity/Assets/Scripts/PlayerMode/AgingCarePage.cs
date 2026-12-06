using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 노화 관리 (시안 없음 · 내 선수 하위 화면과 같은 틀). 내 선수 홈의 "추천"에서 연다.
    // 시즌이 끝날 때까지(2026-11-19, 전에는 개막 전에만), 28세 이상이면 회복 관리 max($3M, 연봉 8%)(하락 ×85%) · 전담 의료진 max($8M, 연봉 20%)(하락 ×70%) 중 하나를 산다.
    // 규칙 판 34부터 값: 회복 관리 max($3M, 연봉 30%) · 전담 의료진 max($8M, 연봉 50%) (AgingCare.Price)
    // 이번 시즌 뒤 오프시즌 한 번만 효과가 있고 해마다 다시 산다. 은퇴 나이는 그대로
    public sealed class AgingCarePage : IPage
    {
        private const float Top = Shell.PlayerTop;
        private const float Left = Shell.PlayerLeft;
        private const float Right = Shell.PlayerRight;
        private const float Gap = 18f;
        private const float StatusY = Top + 42f;
        private const float CardY = StatusY + 76f + 6f + 18f;
        private const float CardH = 470f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;

        private PlayerCareerSession P => _shell.Player;

        // 돌아갈 화면 (내 선수 홈의 추천 · 내 집 상시 메뉴, 2026-11-17 사용자)
        public Page ReturnTo { get; private set; } = Page.PlayerHome;

        public static void Open(Shell shell, Page from)
        {
            if (shell.PageOf(Page.AgingCare) is AgingCarePage page) page.ReturnTo = from;
            shell.Navigate(Page.AgingCare);
        }

        // 지금 상태 한 줄 (내 집 상시 메뉴 · 이 화면 위 칸)
        public static string StatusLine(PlayerCareerSession p)
        {
            Player me = p.Me;
            AgingCareTier active = p.ActiveAgingCare;
            if (active != AgingCareTier.None) return $"이번 시즌 {AgingCare.Name(active)} 적용 중 · 다음 오프시즌 하락 ×{AgingCare.DeclinePct(active)}%";
            if (me == null || p.Retired) return "은퇴한 선수는 살 수 없습니다";
            if (me.Age < AgingCare.MinAge) return $"{AgingCare.MinAge}세부터 살 수 있습니다 (지금 {me.Age}세)";
                        return $"{me.Age}세 · 지금 살 수 있습니다 (효과는 이번 시즌 뒤 오프시즌)";
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            Player me = P.Me;
            Kit.Head(content, "Title", "노화 관리", $"시즌 {P.Year} · 시즌이 끝날 때까지", Left, Top, Right - Left - 240f, _t, 20);
            Page back = ReturnTo;
            Kit.Secondary(content, "Back", back == Page.MyHouse ? "내 집으로" : "내 선수 홈으로", Right - 220f, Top - 4f, 220f, 44f, _t, () => _shell.Navigate(back), 15);
            StatusCard(me);

            IReadOnlyList<AgingCareTier> tiers = AgingCare.Tiers;
            float w = (Right - Left - Gap * tiers.Count) / (tiers.Count + 1);
            TierCard(AgingCareTier.None, Left, w);
            for (int i = 0; i < tiers.Count; i++) TierCard(tiers[i], Left + (i + 1) * (w + Gap), w);
            Ui.Label(content, "Help", $"{AgingCare.MinAge}세부터 · 시즌이 끝날 때까지 씁니다 · 이번 시즌 뒤 오프시즌의 능력치 하락만 줄입니다 · 한 시즌만, 해마다 다시 삽니다 · 은퇴 나이는 그대로입니다",
                Left, CardY + CardH + 6f + 18f, Right - Left, 22f, 15, _t.Sub);
        }

        // 위 한 줄: 지금 상태(진한 칸) + 보유 자금
        private void StatusCard(Player me)
        {
            float w = Right - Left;
            Transform c = Ui.Card(_content, "StatusCard", Left, StatusY, w, 76f, _t, _t.Dark).transform;
            bool on = P.ActiveAgingCare != AgingCareTier.None;
            Ui.Label(c, "StatusHead", "지금 상태", 20f, 10f, 400f, 20f, 13, _t.SideText);
            Ui.Label(c, "Status", StatusLine(P), 20f, 30f, w - 300f, 34f, 20, on ? _t.Me : _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tile(c, "Money", "보유 자금", Labels.Money(P.Data.Money), w - 12f - 240f, 8f, 240f, 60f, _t, 26, true);
        }

        public void Buy(AgingCareTier tier)
        {
            if (!P.BuyAgingCare(tier)) return;
            UiSound.MarkSelect();
            _shell.Rebuild();
        }

        // 관리 없음 / 회복 관리 / 전담 의료진: 값, 다음 오프시즌 예상 종합과 깎이는 능력치 합. 산 칸은 옅은 보조 강조 + 테두리
        private void TierCard(AgingCareTier tier, float x, float w)
        {
            bool active = tier != AgingCareTier.None && P.ActiveAgingCare == tier;
            Image card = Ui.Card(_content, $"Care {tier}", x, CardY, w, CardH, _t, active ? _t.MeRow : (Color?)null);
            if (active) Ui.Border(card, _t.Me, 3f);
            Transform c = card.transform;
            float inner = w - 40f;
            string name = tier == AgingCareTier.None ? "관리 없이" : AgingCare.Name(tier);
            Ui.Label(c, "Name", name, 20f, 18f, inner, 36f, 26, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string effect = tier == AgingCareTier.None ? "하락 그대로" : $"하락 ×{AgingCare.DeclinePct(tier)}% · {100 - AgingCare.DeclinePct(tier)}% 덜 깎입니다";
            Ui.Label(c, "Effect", effect, 20f, 58f, inner, 24f, 16, tier == AgingCareTier.None ? _t.Sub : _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tile(c, "Price", "값", tier == AgingCareTier.None ? "$0" : Labels.Money(P.AgingCarePrice(tier)), 20f, 96f, inner, 84f, _t, 40);

            Player me = P.Me, next = P.PreviewAging(tier);
            if (me != null && next != null)
            {
                int lost = 0;
                foreach (RatingId id in System.Enum.GetValues(typeof(RatingId))) lost += System.Math.Max(0, me.Ratings[id] - next.Ratings[id]);
                Kit.Tile(c, "Ovr", "다음 시즌 종합", $"{me.DisplayOvr} → {next.DisplayOvr}", 20f, 192f, inner, 84f, _t, 40);
                Ui.Label(c, "Lost", lost == 0 ? "깎이는 능력치 없음" : $"능력치 합 −{lost} ({me.Age + 1}세가 되며, 지금 능력치 기준)", 20f, 288f, inner, 44f, 15, _t.Sub);
            }
            if (tier == AgingCareTier.None) return;
            bool can = P.CanBuyAgingCare(tier);
            string label = active ? "적용 중" : P.ActiveAgingCare != AgingCareTier.None ? "이번 시즌은 이미 샀다" : !P.AgingCareOpen ? "지금은 살 수 없다"
                : $"{Labels.Money(P.AgingCarePrice(tier))} 사기";
            float by = CardH - 20f - 56f - 5f;
            if (active) Ui.Button(c, $"AgingBuy {tier}", label, 20f, by, inner, 56f, _t.Me, _t.MeOn, Kit.ButtonRadius, () => Buy(tier), fontSize: 18);
            else
            {
                // 돈이 모자라면 못 누르는 버튼 + 마우스를 올리면 모자란 금액 말풍선 (버튼 글에 "부족"을 적지 않는다, 시안 P55House)
                Button buy = Kit.Primary(c, $"AgingBuy {tier}", label, 20f, by, inner, 56f, _t, () => Buy(tier), 18, can);
                long missing = P.AgingCarePrice(tier) - P.Data.Money;
                if (!can && P.AgingCareOpen && P.ActiveAgingCare == AgingCareTier.None && missing > 0) Kit.Tip(buy.targetGraphic, MyHousePage.ShortText(missing), _t);
            }
        }
    }
}
