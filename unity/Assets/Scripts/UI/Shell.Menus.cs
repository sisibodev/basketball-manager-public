using System.Collections.Generic;
using Basketball.Unity.Options;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // 작업 89 (확정 시안 P89All): 육성 모드 운영 화면의 ESC 메뉴 · 옵션 창 · ESC 메뉴에서 연 업데이트 소식.
    // ESC = 떠 있는 창부터 닫는다(옵션 → 업데이트 소식 → 메뉴), 아무 창도 없으면 메뉴를 연다.
    // 감독 모드는 예전 화면 그대로라 ESC를 받지 않는다 (감독 모드 경기 진행 화면의 ESC = 넘기기도 그대로)
    public sealed partial class Shell
    {
        public const string OptionsMenuLabel = "옵션";

        private OptionsWindow _options;
        private IReadOnlyList<Data.PatchNote> _menuNotes;
        private bool _menuNotesOpen;
        private int _menuNoteIndex;

        public OptionsWindow Options => _options ??= new OptionsWindow(Rebuild, () => Player);
        public bool EscMenuOpen { get; private set; }
        public bool MenuNotesOpen => _menuNotesOpen;

        private IReadOnlyList<Data.PatchNote> MenuNotes => _menuNotes ??= Data.PatchNotes.LoadAll();

        private void Update()
        {
            if (IsPlayerMode && Input.GetKeyDown(KeyCode.Escape)) PressEscape();
        }

        public void PressEscape()
        {
            if (!IsPlayerMode) return;
            if (Options.IsOpen) Options.Close();
            else if (_menuNotesOpen) CloseMenuNotes();
            else if (Current == Page.Saves && _pages.TryGetValue(Page.Saves, out IPage p) && p is Saves.SavePage saves && saves.NotesOpen) saves.CloseNotes();
            else if (EscMenuOpen) CloseEscMenu();
            else OpenEscMenu();
        }

        public void OpenEscMenu()
        {
            if (!IsPlayerMode) return;
            EscMenuOpen = true;
            Rebuild();
        }

        public void CloseEscMenu()
        {
            EscMenuOpen = false;
            Rebuild();
        }

        // 옵션 창 (왼쪽 메뉴 · ESC 메뉴 · 저장·불러오기 줄). 페이지는 그대로 두고 위에 띄운다. ESC 메뉴에서 열면 메뉴는 닫는다
        public void OpenOptions()
        {
            EscMenuOpen = false;
            Options.Open();
        }

        private void EscToSaves()
        {
            EscMenuOpen = false;
            Navigate(Page.Saves);
        }

        private void EscToTitle()
        {
            EscMenuOpen = false;
            ExitToTitle();
        }

        private void OpenMenuNotes()
        {
            if (MenuNotes.Count == 0) return;
            EscMenuOpen = false;
            _menuNotesOpen = true;
            _menuNoteIndex = 0;
            Rebuild();
        }

        private void PickMenuNote(int index)
        {
            _menuNoteIndex = Mathf.Clamp(index, 0, Mathf.Max(0, MenuNotes.Count - 1));
            Rebuild();
        }

        private void CloseMenuNotes()
        {
            _menuNotesOpen = false;
            if (MenuNotes.Count > 0) Data.PatchNotes.Seen = MenuNotes[0].Id;
            Rebuild();
        }

        // Rebuild 끝에서 페이지 위에 그린다
        private void DrawMenus()
        {
            if (!IsPlayerMode) return;
            if (_menuNotesOpen) PatchNotesWindow.Draw(_content, ThemeSettings.PlayerBase, MenuNotes, _menuNoteIndex, true, PickMenuNote, CloseMenuNotes);
            else if (Options.IsOpen) Options.Draw(_content, T, Session?.Team?.Identity);
            else if (EscMenuOpen) EscMenus.DrawMenu(_content, MenuNotes.Count > 0, CloseEscMenu, OpenOptions, EscToSaves, OpenMenuNotes, EscToTitle);
        }

        // 왼쪽 메뉴 "옵션" (저장·불러오기 바로 위): 페이지가 아니라 창을 띄운다
        private void OptionsMenuItem(Transform s, float y, float h)
        {
            Ui.Button(s, $"Menu {OptionsMenuLabel}", "", PMenuX, y, PMenuW, h, new Color(0f, 0f, 0f, 0f), T.SideText, 8, OpenOptions);
            Ui.Label(s, $"MenuLabel {OptionsMenuLabel}", OptionsMenuLabel, PMenuX + 12f, y, PMenuW - 24f, h, 16, T.SideText, TextAnchor.MiddleLeft);
        }
    }
}
