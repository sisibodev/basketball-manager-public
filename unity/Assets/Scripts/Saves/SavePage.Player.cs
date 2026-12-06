using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Saves
{
    // 저장·불러오기 육성 모드 (확정 시안 D04-15 · 16, 작업 89 P89All ②): 왼쪽 슬롯 카드 3장(덮어쓰기 경고는 그 슬롯 카드 안),
    // 오른쪽 지금 · 설명 · 옵션 한 줄(테마 · 소리 · 환생 · 서버 선수는 옵션 창으로 옮겼다) · 업데이트 소식 · 메인 메뉴로
    public sealed partial class SavePage
    {
        public const string OptionsLineName = "OpenOptions";
        private const float PTop = 124f, PSideW = 520f, PGap = 18f, PCardGap = 14f;
        private const float OptionsLineH = 50f;

        private float PBottom => Shell.PlayerBottom - 12f;
        private float PSideX => Shell.PlayerRight - PSideW;

        private void RenderPlayer()
        {
            float left = Shell.PlayerLeft;
            Ui.Label(_content, "Sub", "슬롯 3개 · 시즌 시작 리그와 결정 기록을 저장하고, 불러올 때 같은 날까지 다시 진행합니다", left, 28f, 1200f, 22f, 15, _t.Sub);
            Ui.Label(_content, "Title", Shell.SavesLabel, left, 50f, 900f, 60f, 44, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float w = PSideX - PGap - left, h = (PBottom - PTop - PCardGap * (SaveSlots.Count - 1)) / SaveSlots.Count;
            for (int slot = 1; slot <= SaveSlots.Count; slot++) PlayerSlotCard(slot, left, PTop + (slot - 1) * (h + PCardGap), w, h);
            PlayerSideCard();
            if (_notesOpen) PatchNotesWindow.Draw(_content, ThemeSettings.PlayerBase, Notes, _noteIndex, true, PickNote, CloseNotes);
        }

        // 슬롯 카드: 큰 번호 · 팀 마크 · 요약 · 저장 · 불러오기. 덮어쓰기 경고와 알림은 카드 아래쪽에
        private void PlayerSlotCard(int slot, float x, float y, float w, float h)
        {
            Image card = Ui.Card(_content, $"Slot {slot}", x, y, w, h, _t);
            bool warn = _armedSave == slot && _overwriteTitle != null;
            if (warn) Ui.Border(card, _t.BadText, 4f);
            Transform c = card.transform;
            bool note = warn || (_message != null && _messageSlot == slot);
            float rowH = note ? h - 28f - 96f : h - 56f, ry = 28f;
            SlotSummary s = SaveSlots.Peek(slot);

            Ui.Label(c, "SlotHead", "슬롯", 28f, ry + rowH / 2f - 50f, 90f, 20f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(c, "Name", slot.ToString(), 28f, ry + rowH / 2f - 30f, 90f, 80f, 76, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            const float mx = 136f;
            SlotSummaryView(c, s, mx, ry, w - mx - 28f - 200f - 170f - 36f, rowH);

            bool saveArmed = _armedSave == slot, loadArmed = _armedLoad == slot;
            UnityAction save = CanSave ? () => Save(slot) : (UnityAction)null;
            UnityAction load = s != null && s.IsReadable ? () => Load(slot) : (UnityAction)null;
            float by = ry + (rowH - 64f) / 2f, loadX = w - 28f - 170f, saveX = loadX - 18f - 200f;
            if (saveArmed) Ui.Button(c, $"Save {slot}", "덮어쓰기 확인", saveX, by, 200f, 64f, _t.BadText, Color.white, Kit.ButtonRadius, save, fontSize: 20);
            else Kit.Primary(c, $"Save {slot}", "여기에 저장", saveX, by, 200f, 64f, _t, save, 20, interactable: save != null);
            if (loadArmed) Ui.Button(c, $"Load {slot}", "불러오기 확인", loadX, by, 170f, 64f, _t.BadText, Color.white, Kit.ButtonRadius, load, fontSize: 20);
            else Ui.Button(c, $"Load {slot}", "불러오기", loadX, by, 170f, 64f, load == null ? _t.Panel2 : _t.Panel, load == null ? _t.Sub : _t.Text, Kit.ButtonRadius, load,
                load == null ? (Color?)null : _t.Line2, 20);

            if (warn) Warning(c, 28f, h - 28f - 84f, w - 56f, 84f, _overwriteTitle, _overwriteBody);
            else if (note) MessageStrip(c, 28f, h - 28f - 60f, w - 56f, 60f);
        }

        // 팀 마크 + 요약 세 줄 (빈 슬롯은 옅은 테두리 동그라미)
        private void SlotSummaryView(Transform c, SlotSummary s, float x, float y, float w, float h)
        {
            float my = y + (h - 64f) / 2f;
            if (s != null && s.IsReadable && s.Identity != null) Kit.Mark(c, "Mark", s.Identity, x, my, 64f);
            else
            {
                Image ring = Ui.Circle(c, "Mark", x, my, 64f, new Color(0f, 0f, 0f, 0f), "", 1);
                Ui.Border(ring, _t.Line2, 3f);
            }
            float tx = x + 80f, tw = w - 80f;
            if (s == null)
            {
                Ui.Label(c, "Body", "비어 있음", tx, y, tw, h, 22, _t.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
                return;
            }
            if (!s.IsReadable)
            {
                Ui.Label(c, "Body", $"읽을 수 없는 세이브 ({s.Error})", tx, y, tw, h, 18, _t.Bad, TextAnchor.MiddleLeft, FontStyle.Bold);
                return;
            }
            float cy = y + h / 2f - 46f;
            Ui.Label(c, "Headline", s.Headline, tx, cy, tw, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Body", $"시즌 {s.Year} · {s.Day + 1}일차 · {Labels.Phase(s.Phase)}", tx, cy + 34f, tw, 24f, 16, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(c, "Saved", $"저장 {s.SavedAt:yyyy-MM-dd HH:mm}", tx, cy + 62f, tw, 26f, 18, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
        }

        // 다른 커리어 세이브를 덮어쓰려 할 때: 그 슬롯 카드 안 빨간 경고
        private void Warning(Transform c, float x, float y, float w, float h, string title, string body)
        {
            Transform box = Ui.Rect(c, "OverwriteAlert", x, y, w, h, _t.BadBg, 10).transform;
            Ui.Rect(box, "Edge", 0f, 0f, 8f, h, _t.BadText);
            Ui.Label(box, "Title", title, 24f, 10f, w - 44f, 26f, 19, _t.BadText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "Body", body, 24f, 38f, w - 44f, h - 44f, 16, _t.BadText);
        }

        // 저장했다 · 한 번 더 누르면 … 같은 알림 한 줄
        private void MessageStrip(Transform c, float x, float y, float w, float h)
        {
            Transform box = Ui.Rect(c, "Message", x, y, w, h, _messageBad ? _t.BadBg : _t.GoodBg, 10).transform;
            Ui.Rect(box, "Edge", 0f, 0f, 8f, h, _messageBad ? _t.BadText : _t.GoodText);
            Ui.Label(box, "Text", _message, 24f, 0f, w - 44f, h, 17, _messageBad ? _t.BadText : _t.GoodText, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 오른쪽 칸: 지금 · 설명 · 옵션 한 줄 · 업데이트 소식 · 메인 메뉴로 (사이 빈자리는 비워 둔다)
        private void PlayerSideCard()
        {
            float x = PSideX, h = PBottom - PTop;
            Transform c = Ui.Card(_content, "Side", x, PTop, PSideW, h, _t).transform;
            const float pad = 24f;
            float w = PSideW - pad * 2f;
            NowBox(c, pad, 22f, w);
            Ui.Label(c, "Note", "육성 모드 세이브는 시즌 진행과 함께 등번호·지명·지난 시즌 기록을 옆 파일에 남깁니다. 최근 경기 목록은 저장하지 않습니다.",
                pad, 124f, w, 44f, 15, CanSave ? _t.Sub : _t.Warn);
            // 테마가 있던 자리: 작은 제목 "옵션" + 한 줄 버튼(누르면 옵션 창) + 설명
            Ui.Label(c, "OptionsTitle", "옵션", pad, 182f, w, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Button line = Ui.Button(c, OptionsLineName, "", pad, 216f, w, OptionsLineH, _t.Panel2, _t.Text, Kit.ButtonRadius, _shell.OpenOptions, _t.Line2);
            Ui.Label(line.transform, "Label", Options.OptionsWindow.SummaryLine(Share.RetireeShare.Enabled), 18f, 0f, w - 56f, OptionsLineH, 17, _t.Text, TextAnchor.MiddleLeft);
            Ui.Label(line.transform, "Arrow", "›", w - 34f, 0f, 20f, OptionsLineH, 22, _t.AccentText, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "OptionsHelp", "화면 설정은 옵션으로 옮겼습니다. 어느 화면에서나 ESC를 누르면 메뉴가 열립니다.", pad, 216f + OptionsLineH + 10f, w, 40f, 14, _t.Sub);

            float by = h - 24f - 60f, half = (w - 10f) / 2f;
            if (Notes.Count > 0)
            {
                Ui.Button(c, "Notes", "업데이트 소식", pad, by, half, 60f, _t.Panel, _t.Text, Kit.ButtonRadius, OpenNotes, _t.Line2, 19);
                SideButton(c, "ToTitle", "메인 메뉴로", pad + half + 10f, by, half);
            }
            else SideButton(c, "ToTitle", "메인 메뉴로", pad, by, w);
        }

        // 지금 진행 중인 커리어 (짙은 칸 + 팀 마크)
        private void NowBox(Transform c, float x, float y, float w)
        {
            PlayerMode.PlayerCareerSession p = _shell.Player;
            Transform box = Ui.Rect(c, "NowBox", x, y, w, 88f, _t.Dark, 14).transform;
            if (Session.Team != null) Kit.Mark(box, "Mark", Session.Team.Identity, 18f, 18f, 52f);
            Ui.Label(box, "NowHead", "지금", 84f, 10f, w - 100f, 20f, 14, _t.SideText);
            Ui.Label(box, "Now", $"{p.Me?.KoreanName ?? ""} · {Session.Team?.Identity.KoreanName}", 84f, 30f, w - 100f, 28f, 20, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(box, "NowLine", $"시즌 {p.Year} · {p.Season.Day + 1}일차 · {Labels.Phase(p.Season.Phase)}", 84f, 58f, w - 100f, 22f, 15, _t.SideText);
        }

        private void SideButton(Transform c, string name, string label, float x, float y, float w)
        {
            Button b = Ui.Button(c, name, label, x, y, w, 60f, _t.Dark, _t.SideTitle, Kit.ButtonRadius, _shell.ExitToTitle, fontSize: 19);
            Kit.Drop(b.targetGraphic, new Color(0f, 0f, 0f, 0.3f), 5f);
        }
    }
}
