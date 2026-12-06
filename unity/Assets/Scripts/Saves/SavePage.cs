using System;
using System.Collections.Generic;
using System.IO;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.Saves
{
    // 저장·불러오기: 슬롯 3개. 덮어쓰기와 불러오기는 두 번 눌러야 실행된다. "메인 메뉴로"는 타이틀 화면.
    // 육성 모드는 확정 시안 D04-15 · 16 배치(SavePage.Player), 감독 모드는 예전 모양 그대로
    public sealed partial class SavePage : IPage
    {
        private const float TopY = 140f;
        private const float SlotW = 1000f;
        private const float SlotH = 200f;
        private const float Gap = 20f;

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private string _message;
        private bool _messageBad;
        private int _messageSlot;   // 그 알림이 어느 슬롯 이야기인지 (육성 모드는 그 슬롯 카드 안에 쓴다)
        private int _armedSave;   // 덮어쓰기 확인을 기다리는 슬롯 (0 = 없음)
        private int _armedLoad;
        private string _overwriteTitle, _overwriteBody;   // 다른 선수·팀 세이브를 덮어쓰려 할 때 빨간 경고 (디자인 P5SaveWarn)
        private IReadOnlyList<PatchNote> _notes;          // 업데이트 소식 (디자인 P28HomeNotes)
        private bool _notesOpen;
        private int _noteIndex;

        private CareerSession Session => _shell.Session;

        public string Message => _message;

        public IReadOnlyList<PatchNote> Notes => _notes ?? (_notes = PatchNotes.LoadAll());
        public bool NotesOpen => _notesOpen;
        public int NoteIndex => _noteIndex;

        public void OpenNotes()
        {
            if (Notes.Count == 0) return;
            _notesOpen = true;
            _noteIndex = 0;
            _shell.Rebuild();
        }

        public void PickNote(int index)
        {
            _noteIndex = Mathf.Clamp(index, 0, Math.Max(0, Notes.Count - 1));
            _shell.Rebuild();
        }

        public void CloseNotes()
        {
            _notesOpen = false;
            if (Notes.Count > 0) PatchNotes.Seen = Notes[0].Id;
            _shell.Rebuild();
        }

        private bool CanSave => _shell.IsPlayerMode ? _shell.Player.CanSave : Session.CanSave;

        // 빈 슬롯은 바로, 차 있는 슬롯은 두 번째 누를 때 저장한다
        public void Save(int slot)
        {
            _messageSlot = slot;
            if (SaveSlots.Exists(slot) && _armedSave != slot)
            {
                _armedSave = slot;
                _armedLoad = 0;
                SetOverwriteWarning(slot);
                Say(_overwriteTitle != null ? null : $"슬롯 {slot}에 이미 세이브가 있습니다. 한 번 더 누르면 덮어씁니다.");
                return;
            }
            _armedSave = 0;
            _overwriteTitle = _overwriteBody = null;
            try
            {
                if (_shell.IsPlayerMode) SaveSlots.Save(slot, _shell.Player);
                else SaveSlots.Save(slot, Session);
                Say($"슬롯 {slot}에 저장했습니다.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Say($"저장하지 못했습니다: {ex.Message}", bad: true);
            }
        }

        // 두 번째 누를 때 불러온다 (저장하지 않은 진행은 사라진다)
        public void Load(int slot)
        {
            _messageSlot = slot;
            if (_armedLoad != slot)
            {
                _armedLoad = slot;
                _armedSave = 0;
                _overwriteTitle = _overwriteBody = null;
                Say($"슬롯 {slot}을 불러오면 저장하지 않은 진행은 사라집니다. 한 번 더 누르면 불러옵니다.");
                return;
            }
            _armedLoad = 0;
            try
            {
                _message = null;
                if (SaveSlots.IsPlayerSave(slot)) _shell.ReplacePlayer(SaveSlots.LoadPlayer(slot));
                else _shell.ReplaceSession(SaveSlots.Load(slot));
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
            {
                Say($"불러오지 못했습니다: {ex.Message}", bad: true);
            }
        }

        // 지금 진행 중인 커리어: 육성은 선수 이름, 감독은 맡은 팀
        private string CurrentOwner => _shell.IsPlayerMode ? _shell.Player.Me?.KoreanName ?? "" : $"{Session.Team.Identity.KoreanName} 감독";

        private static string OwnerOf(SlotSummary s) => s.PlayerName ?? $"{s.Team} 감독";

        // 슬롯에 있는 세이브가 지금 커리어의 것인가. 읽을 수 없는 세이브는 이름을 비교할 수 없어 경고하지 않는다
        public bool IsOtherCareer(int slot)
        {
            SlotSummary s = SaveSlots.Peek(slot);
            return s != null && s.IsReadable && OwnerOf(s) != CurrentOwner;
        }

        private void SetOverwriteWarning(int slot)
        {
            _overwriteTitle = _overwriteBody = null;
            if (!IsOtherCareer(slot)) return;
            string saved = OwnerOf(SaveSlots.Peek(slot)), who = _shell.IsPlayerMode ? "선수" : "커리어";
            _overwriteTitle = $"슬롯 {slot}은 다른 {who}의 세이브입니다";
            _overwriteBody = $"저장된 {who} {saved} → 지금 {who} {CurrentOwner}. 덮어쓰면 {saved}의 커리어를 되살릴 수 없습니다. 계속하려면 '덮어쓰기 확인'을 한 번 더 누르세요.";
        }

        public string OverwriteWarning => _overwriteTitle;

        private void Say(string message, bool bad = false)
        {
            _message = message;
            _messageBad = bad;
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            if (shell.IsPlayerMode)
            {
                RenderPlayer();
                return;
            }
            Ui.Label(_content, "Sub", "슬롯 3개 · 시즌 시작 리그와 결정 기록을 저장하고, 불러올 때 같은 날까지 다시 진행한다", Shell.Left, 32f, 1200f, 22f, 15, _t.Muted);
            Ui.Label(_content, "Title", "설정·저장", Shell.Left, 58f, 900f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            for (int slot = 1; slot <= SaveSlots.Count; slot++) SlotCard(slot, TopY + (slot - 1) * (SlotH + Gap));
            SideCard();
            if (_overwriteTitle != null) OverwriteAlert();
            else if (_message != null)
            {
                Ui.Label(_content, "Message", _message, Shell.Left, TopY + SaveSlots.Count * (SlotH + Gap) + 4f, SlotW, 24f, 16, _messageBad ? _t.Bad : _t.Good,
                    TextAnchor.UpperLeft, FontStyle.Bold);
            }
            if (_notesOpen) PatchNotesWindow.Draw(_content, _t, Notes, _noteIndex, true, PickNote, CloseNotes, legacy: true);
            else if (_soundOpen)
            {
                float x = Shell.Left + SlotW + 20f - Basketball.Unity.Replay.SoundPanel.W - 16f;
                Basketball.Unity.Replay.SoundPanel.Build(_content, x, TopY + 3 * SlotH + 2 * Gap - Basketball.Unity.Replay.SoundPanel.H, _t, _shell.Rebuild, ToggleSound);
            }
        }

        private void OverwriteAlert()
        {
            Transform box = Ui.Rect(_content, "OverwriteAlert", Shell.Left, TopY + SaveSlots.Count * (SlotH + Gap) + 4f, SlotW, 92f, _t.BadBg, 10).transform;
            Ui.Rect(box, "Edge", 0f, 0f, 6f, 92f, _t.Bad);
            Ui.Label(box, "Title", _overwriteTitle, 22f, 12f, SlotW - 44f, 26f, 18, _t.BadText, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(box, "Body", _overwriteBody, 22f, 40f, SlotW - 44f, 44f, 15, _t.BadText);
        }

        private void SlotCard(int slot, float y)
        {
            Image card = Ui.Card(_content, $"Slot {slot}", Shell.Left, y, SlotW, SlotH, _t);
            if (_armedSave == slot && _overwriteTitle != null) Ui.Border(card, _t.Bad, 3f);
            Transform c = card.transform;
            SlotSummary s = SaveSlots.Peek(slot);
            Ui.Label(c, "Name", $"슬롯 {slot}", 24f, 20f, 200f, 30f, 22, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            string body = s == null ? "비어 있음"
                : !s.IsReadable ? $"읽을 수 없는 세이브 ({s.Error})"
                : $"{s.Headline} ({s.Abbr})\n시즌 {s.Year} · {s.Day + 1}일차 · {Labels.Phase(s.Phase)}\n저장: {s.SavedAt:yyyy-MM-dd HH:mm}";
            Ui.Label(c, "Body", body, 24f, 60f, 600f, 120f, 16, s == null ? _t.Muted : s.IsReadable ? _t.Sub : _t.Bad);

            bool saveArmed = _armedSave == slot, loadArmed = _armedLoad == slot;
            UnityAction save = CanSave ? () => Save(slot) : (UnityAction)null;
            UnityAction load = s != null && s.IsReadable ? () => Load(slot) : (UnityAction)null;
            Ui.Button(c, $"Save {slot}", saveArmed ? "덮어쓰기 확인" : "여기에 저장", SlotW - 464f, 70f, 210f, 60f, saveArmed ? _t.Bad : _t.Accent, _t.OnAccent, 12, save,
                fontSize: 17);
            Ui.Button(c, $"Load {slot}", loadArmed ? "불러오기 확인" : "불러오기", SlotW - 234f, 70f, 210f, 60f, loadArmed ? _t.Bad : _t.Panel, loadArmed ? _t.OnAccent : _t.Text, 12,
                load, loadArmed ? (Color?)null : _t.Line2, 17);
        }

        // 화면 설정: 테마와 소리, 육성 모드 환생 (디자인 P3Settings.dc.html)
        private void ViewSettings(Transform c, float w)
        {
            const float ThemeH = 40f, ThemeStep = 46f, ThemeTop = 226f;
            Ui.Label(c, "ThemeTitle", "테마", 24f, 198f, w - 48f, 22f, 14, _t.Sub);
            for (int i = 0; i < ThemeCatalog.All.Count; i++)
            {
                string name = ThemeCatalog.All[i].Name;
                bool on = ThemeSettings.Selected == name;
                Ui.Button(c, $"Theme {name}", name, 24f, ThemeTop + i * ThemeStep, w - 48f, ThemeH, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Text, 10, () => _shell.PickTheme(name), fontSize: 15);
            }
            // 테마 바로 아래 한 줄: 소리 설정 (육성 모드는 옆에 환생 켜기/끄기). 구장 이미지·이름표는 고정이라 고르는 버튼이 없다
            float y = ThemeTop + ThemeCatalog.All.Count * ThemeStep + 4f;
            bool player = _shell.IsPlayerMode;
            float soundW = player ? (w - 48f - 10f) / 2f : w - 48f;
            bool sound = Basketball.Unity.Replay.SoundSettings.On;
            Ui.Button(c, "Sound", sound ? "소리 설정 · 켬" : "소리 설정 · 끔", 24f, y, soundW, ThemeH, _soundOpen ? _t.Accent : _t.Panel2,
                _soundOpen ? _t.OnAccent : sound ? _t.Text : _t.Muted, 10, ToggleSound, fontSize: 15);
            if (!player) return;
            bool rebirth = _shell.Player.Rebirth;
            Ui.Button(c, "Rebirth", rebirth ? "환생 · 켬" : "환생 · 끔", 24f + soundW + 10f, y, soundW, ThemeH, rebirth ? _t.Accent : _t.Panel2,
                rebirth ? _t.OnAccent : _t.Muted, 10, ToggleRebirth, fontSize: 15);
        }

        // 환생 켜기/끄기 (육성 모드). 다음 오프시즌부터 적용되고, 저장하면 세이브에 남는다
        public void ToggleRebirth()
        {
            if (!_shell.IsPlayerMode) return;
            _shell.Player.SetRebirth(!_shell.Player.Rebirth);
            _shell.Rebuild();
        }

        // 소리 설정 (경기 화면 아래 '소리' 버튼에서 옮겨 왔다): 같은 사운드 패널을 오른쪽 카드 왼편에 띄운다
        private bool _soundOpen;
        public bool SoundOpen => _soundOpen;

        public void ToggleSound()
        {
            _soundOpen = !_soundOpen;
            _shell.Rebuild();
        }

        private void SideCard()
        {
            float x = Shell.Left + SlotW + 20f, w = Shell.Right - x;
            Transform c = Ui.Card(_content, "Side", x, TopY, w, 3 * SlotH + 2 * Gap, _t).transform;
            Text now = Ui.Label(c, "Now", $"지금: {Session.Team.Identity.KoreanName}\n시즌 {Session.Year} · {Session.Season.Day + 1}일차 · {Labels.Phase(Session.Season.Phase)}",
                24f, 24f, w - 48f, 60f, 16, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            if (_shell.IsPlayerMode)
            {
                PlayerMode.PlayerCareerSession p = _shell.Player;
                string who = p.Me == null ? "" : p.Me.KoreanName;
                now.text = $"지금: {who} · {Session.Team.Identity.KoreanName}\n시즌 {p.Year} · {p.Season.Day + 1}일차 · {Labels.Phase(p.Season.Phase)}";
            }
            string note = _shell.IsPlayerMode
                ? "육성 모드 세이브는 시즌 진행과 함께 등번호·지명·지난 시즌 기록을 옆 파일에 남깁니다. 최근 경기 목록은 저장하지 않습니다."
                : Session.CanSave
                ? "저장하면 지금까지의 결정(작전·훈련·트레이드·경기 중 카드)이 남는다. 최근 경기 목록은 저장하지 않는다."
                : "오프시즌 중에는 저장할 수 없다. 다음 시즌을 시작한 뒤(프리시즌) 저장한다.";
            Ui.Label(c, "Note", note, 24f, 100f, w - 48f, 90f, 14, CanSave ? _t.Sub : _t.Warn);
            ViewSettings(c, w);
            float bottom = 3 * SlotH + 2 * Gap - 84f, half = (w - 48f - 12f) / 2f;
            if (Notes.Count > 0)
            {
                Ui.Button(c, "Notes", "업데이트 소식", 24f, bottom, half, 60f, _t.Panel2, _t.Text, 12, OpenNotes, _t.Line2, 17);
                Ui.Button(c, "ToTitle", "메인 메뉴로", 24f + half + 12f, bottom, half, 60f, _t.Panel2, _t.Text, 12, _shell.ExitToTitle, _t.Line2, 17);
            }
            else Ui.Button(c, "ToTitle", "메인 메뉴로", 24f, bottom, w - 48f, 60f, _t.Panel2, _t.Text, 12, _shell.ExitToTitle, _t.Line2, 17);
        }
    }
}
