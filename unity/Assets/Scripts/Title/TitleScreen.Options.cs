using Basketball.Unity.Options;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Title
{
    // 작업 89 (확정 시안 P89All ⑩): 오른쪽 위 [연출 보기] 왼쪽에 같은 모양의 [옵션] → 옵션 창(화면 · 소리 · 서버 선수, 이 커리어 탭은 없다).
    // 타이틀의 ESC는 지금처럼 업데이트 소식 창 닫기, 옵션 창이 떠 있으면 옵션 창 닫기만 한다
    public sealed partial class TitleScreen
    {
        public const string OptionsButtonName = "Options";
        private OptionsWindow _options;

        public OptionsWindow Options => _options ??= new OptionsWindow(Rebuild, null);

        public void PressEscape()
        {
            if (_notesOpen) CloseNotes();
            else if (Options.IsOpen) Options.Close();
        }

        private void OptionsButton(float right)
        {
            const float H = 52f, Y = 62f;
            float w = Kit.TextWidth("옵션", 18, FontStyle.Bold) + 44f;
            Ui.Button(_content, OptionsButtonName, "옵션", right - 12f - w, Y, w, H, new Color(0f, 0f, 0f, 0f), _t.SideTitle, 12, () => Options.Open(), _t.SideText, 18);
        }
    }
}
