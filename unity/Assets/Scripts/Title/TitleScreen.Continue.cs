using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Title
{
    // 타이틀 오른쪽 "이어 하기" (확정 시안 D04-01): 위 짙은 칸 = 자동 저장(그 세이브 팀의 짙은 색), 아래 흰 칸 = 슬롯 1~3 (줄마다 그 세이브 팀 색: 왼쪽 띠 · 번호 · 버튼)
    public sealed partial class TitleScreen
    {
        private const float FeatureH = 292f, RowGap = 4f;

        private void ContinueCard()
        {
            SlotSummary auto = SaveSlots.Peek(SaveSlots.Auto);
            if (auto != null) AutoSaveCard(auto);
            else NoAutoSaveCard();
            float y = GridY + FeatureH + 16f, h = GridBottom - y;
            Transform c = Ui.Card(_content, "Continue", LoadX, y, LoadW, h, _t).transform;
            float rowH = (h - 20f - (SaveSlots.Count - 1) * (RowGap * 2f + 1f)) / SaveSlots.Count;
            for (int slot = 1; slot <= SaveSlots.Count; slot++)
            {
                float ry = 10f + (slot - 1) * (rowH + RowGap * 2f + 1f);
                if (slot > 1) Ui.Rect(c, "SlotLine", 18f, ry - RowGap - 1f, LoadW - 36f, 1f, _t.Line);
                SlotRow(c, slot, ry, rowH);
            }
        }

        // 자동 저장이 있을 때: 그 세이브 팀의 짙은 칸 (경기가 끝날 때마다 저장된다)
        private void AutoSaveCard(SlotSummary sum)
        {
            Theme tt = sum.Identity != null ? ThemeSettings.ForTeam(sum.Identity) : _t;
            Image card = Ui.Rect(_content, $"Slot {SaveSlots.Auto}", LoadX, GridY, LoadW, FeatureH, tt.Side, 20);
            Ui.Border(card, tt.Me, 3f);
            Kit.Drop(card, _t.ShadowColor, 10f);
            Transform c = card.transform;
            const float pad = 28f;
            float w = LoadW - pad * 2f;
            Ui.Label(c, "Title", "이어 하기", pad, 22f, 200f, 40f, 30, tt.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Image tag = Ui.Rect(c, "AutoTag", LoadW - pad - 214f, 30f, 214f, 26f, tt.Me, 6);
            Ui.Label(tag.transform, "Name", SaveSlots.NameOf(SaveSlots.Auto), 10f, 0f, 70f, 26f, 14, tt.MeOn, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(tag.transform, "AutoTagText", "· 경기 끝날 때마다", 76f, 0f, 134f, 26f, 14, tt.MeOn, TextAnchor.MiddleLeft, FontStyle.Bold);

            if (!sum.IsReadable)
            {
                Ui.Label(c, "Body", "읽을 수 없는 세이브", pad, 78f, w, 40f, 22, tt.SideText, TextAnchor.MiddleLeft, FontStyle.Bold);
                Kit.Primary(c, $"Load {SaveSlots.Auto}", "불러오기", pad, FeatureH - 26f - 64f, w, 64f, tt, null, 22, interactable: false);
                return;
            }
            float mark = sum.Identity != null ? 56f : 0f;
            if (sum.Identity != null) Kit.Mark(c, "Mark", sum.Identity, pad, 78f, mark);
            float tx = pad + (mark > 0f ? mark + 14f : 0f);
            Ui.Label(c, "Who", sum.IsPlayerMode ? sum.PlayerName : sum.Team, tx, 72f, w - tx + pad, 38f, 28, tt.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Team", sum.IsPlayerMode ? $"육성 · {sum.Team}" : "감독 모드", tx, 108f, w - tx + pad, 24f, 16, tt.SideText, TextAnchor.MiddleLeft);
            Transform info = Ui.Rect(c, "Info", pad, 146f, w, 44f, tt.SideActive, 10).transform;
            Ui.Label(info, "When", $"시즌 {sum.Year} · {sum.Day + 1}일차 · {Labels.Phase(sum.Phase)}", 14f, 0f, w - 28f, 44f, 16, tt.SideText, TextAnchor.MiddleLeft);
            Ui.Label(info, "Saved", $"저장 {sum.SavedAt:yyyy-MM-dd HH:mm}", 14f, 0f, w - 28f, 44f, 16, tt.SideText, TextAnchor.MiddleRight);
            Kit.Primary(c, $"Load {SaveSlots.Auto}", "불러오기", pad, FeatureH - 26f - 64f, w, 64f, tt, () => Load(SaveSlots.Auto), 22);
        }

        // 자동 저장이 아직 없을 때: 기본 색 짙은 칸에 안내만
        private void NoAutoSaveCard()
        {
            Image card = Ui.Rect(_content, "ContinueHead", LoadX, GridY, LoadW, FeatureH, _t.Side, 20);
            Kit.Drop(card, _t.ShadowColor, 10f);
            Transform c = card.transform;
            Ui.Label(c, "Title", "이어 하기", 28f, 22f, 300f, 40f, 30, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "AutoNone", "자동 저장은 경기가 끝날 때마다 여기에 생깁니다.\n직접 저장한 커리어는 아래 슬롯에서 불러옵니다.", 28f, 80f, LoadW - 56f, 80f, 17, _t.SideText);
        }

        // 슬롯 한 줄: 그 세이브 팀 색 (옅은 바탕 + 왼쪽 띠 · 번호 · 버튼). 빈 슬롯은 바탕 없이
        private const int SlotHeadMin = 13;   // 슬롯 제목 줄을 이보다 작게 줄이지 않는다

        private void SlotRow(Transform c, int slot, float y, float h)
        {
            SlotSummary sum = SaveSlots.Peek(slot);
            bool filled = sum != null && sum.IsReadable;
            Theme tt = filled && sum.Identity != null ? ThemeSettings.ForTeam(sum.Identity) : _t;
            Image row = Ui.Rect(c, $"Slot {slot}", 10f, y, LoadW - 20f, h, filled ? tt.Panel : new Color(0f, 0f, 0f, 0f), 12);
            Transform r = row.transform;
            if (filled) Ui.Rect(r, "Stripe", 0f, 0f, 8f, h, tt.Accent, 4);
            float w = LoadW - 20f;
            Ui.Label(r, "SlotHead", "슬롯", 20f, h / 2f - 30f, 52f, 18f, 13, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(r, "SlotNumber", slot.ToString(), 20f, h / 2f - 12f, 52f, 40f, 34, filled ? tt.AccentText : _t.Line2, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            const float buttonW = 120f, textX = 88f;
            float textW = w - textX - buttonW - 32f;
            if (sum == null) Ui.Label(r, "Body", "비어 있음", textX, 0f, textW, h, 18, _t.Dim, TextAnchor.MiddleLeft);
            else if (!sum.IsReadable) Ui.Label(r, "Body", "읽을 수 없는 세이브", textX, 0f, textW, h, 18, _t.Bad, TextAnchor.MiddleLeft, FontStyle.Bold);
            else
            {
                // 한 줄 고정: "육성 · 파워차 (디트로이트 모터스)"처럼 길면 글자를 줄이고, 그래도 넘치면 괄호 속 팀 이름을 뺀다
                // (두 줄이 되면 아래 시즌 줄과 겹친다. 팀은 줄 색 · 왼쪽 띠로도 보인다)
                string head = sum.Headline;
                int cut = head.IndexOf(" (", System.StringComparison.Ordinal);
                if (cut > 0 && Kit.TextWidth(head, SlotHeadMin, FontStyle.Bold) > textW) head = head.Substring(0, cut);
                Ui.Label(r, "Headline", head, textX, h / 2f - 34f, textW, 26f, Kit.FitSize(head, 18, SlotHeadMin, textW), _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold)
                    .horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Label(r, "Body", $"시즌 {sum.Year} · {sum.Day + 1}일차 · {Labels.Phase(sum.Phase)}\n저장 {sum.SavedAt:yyyy-MM-dd HH:mm}", textX, h / 2f - 6f, textW, 44f, 14, _t.Sub);
            }
            UnityAction load = filled ? () => Load(slot) : (UnityAction)null;
            Kit.Secondary(r, $"Load {slot}", "불러오기", w - 16f - buttonW, (h - 48f) / 2f, buttonW, 48f, tt, load, 16, interactable: filled);
        }
    }
}
