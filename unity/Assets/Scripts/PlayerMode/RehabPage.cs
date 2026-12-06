using System.Collections.Generic;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 부상 재활 (2026-11-19 사용자, 시안 없음 · 노화 관리와 같은 틀): 위 지금 상태(남은 결장 경기 · 보유 자금), 아래 재활 없이 / 재활 치료 / 집중 재활
    public sealed class RehabPage : IPage
    {
        private const float Top = Shell.PlayerTop, Left = Shell.PlayerLeft, Right = Shell.PlayerRight, Gap = 18f;
        private const float StatusY = Top + 42f, CardY = StatusY + 76f + 6f + 18f, CardH = 380f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private PlayerCareerSession P => _shell.Player;

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            Kit.Head(content, "Title", "부상 재활", "부상 한 번에 한 번 · 적어도 한 경기는 쉽니다", Left, Top, Right - Left - 240f, _t, 20);
            Kit.Secondary(content, "Back", "내 선수 홈으로", Right - 220f, Top - 4f, 220f, 44f, _t, () => _shell.Navigate(Page.PlayerHome), 15);
            Status();
            IReadOnlyList<PlayerCareerSession.RehabTier> tiers = PlayerCareerSession.RehabTiers;
            float w = (Right - Left - Gap * tiers.Count) / (tiers.Count + 1);
            TierCard(null, Left, w);
            for (int i = 0; i < tiers.Count; i++) TierCard(tiers[i], Left + (i + 1) * (w + Gap), w);
            Ui.Label(content, "Help", "남은 결장 경기를 줄여 줍니다 · 값은 지금 시즌 연봉에 비례 · 재활을 받아도 이번 부상의 마지막 한 경기는 쉽니다",
                Left, CardY + CardH + 24f, Right - Left, 22f, 15, _t.Sub);
        }

        private void Status()
        {
            float w = Right - Left;
            Transform c = Ui.Card(_content, "StatusCard", Left, StatusY, w, 76f, _t, _t.Dark).transform;
            string text = P.RehabTaken ? $"재활 받는 중 · 결장 {P.MyInjuryGames}경기 남음"
                : P.MyInjuryGames >= 2 ? $"결장 {P.MyInjuryGames}경기 남음 · 지금 재활을 받을 수 있습니다"
                : P.MyInjuryGames == 1 ? "결장 1경기 남음 · 재활 없이 곧 돌아옵니다" : "다치지 않았습니다";
            Ui.Label(c, "StatusHead", "지금 상태", 20f, 10f, 400f, 20f, 13, _t.SideText);
            Ui.Label(c, "Status", text, 20f, 30f, w - 300f, 34f, 20, P.RehabTaken ? _t.Me : _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tile(c, "Money", "보유 자금", Labels.Money(P.Data.Money), w - 12f - 240f, 8f, 240f, 60f, _t, 26, true);
        }

        public void Buy(PlayerCareerSession.RehabTier tier)
        {
            if (!P.BuyRehab(tier)) return;
            UiSound.MarkSelect();
            _shell.Rebuild();
        }

        private void TierCard(PlayerCareerSession.RehabTier tier, float x, float w)
        {
            Image card = Ui.Card(_content, tier == null ? "Rehab None" : $"Rehab {tier.CutPct}", x, CardY, w, CardH, _t);
            Transform c = card.transform;
            float inner = w - 40f;
            Ui.Label(c, "Name", tier == null ? "재활 없이" : tier.Name, 20f, 18f, inner, 36f, 26, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Effect", tier == null ? "결장 그대로" : $"남은 결장 {tier.CutPct}% 줄이기", 20f, 58f, inner, 24f, 16, tier == null ? _t.Sub : _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Tile(c, "Price", "값", tier == null ? "$0" : Labels.Money(P.RehabPrice(tier)), 20f, 96f, inner, 84f, _t, 40);
            int games = P.MyInjuryGames, after = tier == null ? games : games - P.RehabCut(tier);
            Kit.Tile(c, "Games", "남은 결장", games <= 0 ? "-" : $"{games} → {after}경기", 20f, 192f, inner, 84f, _t, 40);
            if (tier == null) return;
            bool can = P.CanBuyRehab(tier);
            string label = P.RehabTaken ? "이번 부상은 이미 받았다" : games < 2 ? "지금은 받을 수 없다" : $"{Labels.Money(P.RehabPrice(tier))} 내고 받기";
            Button buy = Kit.Primary(c, $"RehabBuy {tier.CutPct}", label, 20f, CardH - 20f - 56f - 5f, inner, 56f, _t, () => Buy(tier), 18, can);
            long missing = P.RehabPrice(tier) - P.Data.Money;
            if (!can && !P.RehabTaken && games >= 2 && missing > 0) Kit.Tip(buy.targetGraphic, MyHousePage.ShortText(missing), _t);
        }
    }
}
