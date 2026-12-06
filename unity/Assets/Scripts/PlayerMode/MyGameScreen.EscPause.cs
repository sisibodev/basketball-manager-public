using Basketball.Unity.Options;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 작업 89 (확정 시안 P89All ⑨): 경기 화면에서 ESC = 경기를 멈추고 먹색 일시정지 창 [계속하기] [옵션] (저장 · 메인 메뉴는 없다).
    // 한 번 더 ESC(또는 계속하기)면 이어진다. 옵션 창이 떠 있으면 ESC는 옵션 창부터 닫고 일시정지 창으로 돌아온다.
    // 아래 [일시정지] 버튼(Paused)과는 따로 둔다: ESC 전에 이미 멈춰 있었으면 ESC 창을 닫아도 그대로 멈춰 있다.
    // 창은 경기 화면 위 제 캔버스에 그린다 (경기 글자판을 다시 그려도 사라지지 않게)
    public sealed partial class MyGameScreen
    {
        private const int EscSortingOrder = 100;
        private Canvas _escCanvas;
        private RectTransform _escStage;
        private OptionsWindow _gameOptions;

        public bool EscPaused { get; private set; }

        public OptionsWindow GameOptions => _gameOptions ??= new OptionsWindow(RedrawEsc, () => _player);

        public void PressEscape()
        {
            if (_done) return;
            if (_gameOptions != null && _gameOptions.IsOpen)
            {
                _gameOptions.Close();
                return;
            }
            SetEscPaused(!EscPaused);
        }

        public void ResumeFromEsc() => SetEscPaused(false);

        private void SetEscPaused(bool paused)
        {
            EscPaused = paused;
            if (!paused)
            {
                ApplyPlayFx();   // 옵션에서 경기 화면 글자 설정을 바꿨을 수 있다
                Refresh(force: true);
            }
            RedrawEsc();
        }

        private void RedrawEsc()
        {
            if (_escCanvas == null)
            {
                _escCanvas = Ui.Root("MyGameEsc", _camera);
                _escCanvas.sortingOrder = EscSortingOrder;
                _escCanvas.transform.SetParent(transform, false);
            }
            Clear(_escStage);
            _escStage = null;
            _escCanvas.gameObject.SetActive(EscPaused);
            if (!EscPaused) return;
            _escStage = Ui.Stage(_escCanvas.transform, "EscStage");
            if (GameOptions.IsOpen) GameOptions.Draw(_escStage, ThemeSettings.Current, _player.Team?.Identity);
            else EscMenus.DrawPause(_escStage, ResumeFromEsc, () => GameOptions.Open());
        }
    }
}
