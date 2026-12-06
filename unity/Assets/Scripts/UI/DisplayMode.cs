using UnityEngine;

namespace Basketball.Unity.UI
{
    // 실행 파일 화면 크기: 기본은 1920×1080(FHD) 창. 전체 화면(Alt+Enter)으로 바꾸면 모니터 원래 해상도로 그려
    // 글자가 늘어나 뭉개지지 않게 하고, 창으로 돌아오면 다시 FHD. 모니터가 FHD보다 작으면 창을 16:9로 줄인다 (에디터에서는 쓰지 않는다)
    public sealed class DisplayMode : MonoBehaviour
    {
        public const int WindowWidth = 1920;
        public const int WindowHeight = 1080;
        private const int TitleBarAllowance = 40;   // 창 제목 표시줄·테두리 여유 (px)

        private bool _wasFullScreen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Application.isEditor) return;
            DontDestroyOnLoad(new GameObject("DisplayMode").AddComponent<DisplayMode>());
        }

        private void Start()
        {
            _wasFullScreen = Screen.fullScreen;
            if (_wasFullScreen) FitFullScreen();
            else if (Screen.width > MaxWindow().x || Screen.height > MaxWindow().y) FitWindow();
        }

        private void Update()
        {
            if (Screen.fullScreen == _wasFullScreen) return;
            _wasFullScreen = Screen.fullScreen;
            if (_wasFullScreen) FitFullScreen();
            else FitWindow();
        }

        private static void FitFullScreen()
        {
            DisplayInfo d = Screen.mainWindowDisplayInfo;
            if (d.width <= 0 || (Screen.width == d.width && Screen.height == d.height)) return;
            Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow);
        }

        private static void FitWindow()
        {
            Vector2Int max = MaxWindow();
            Screen.SetResolution(max.x, max.y, FullScreenMode.Windowed);
        }

        // 모니터 작업 영역 안에 들어가는 가장 큰 16:9 창 (최대 FHD)
        private static Vector2Int MaxWindow()
        {
            RectInt area = Screen.mainWindowDisplayInfo.workArea;
            if (area.width <= 0 || area.height <= 0) return new Vector2Int(WindowWidth, WindowHeight);
            float scale = Mathf.Min(1f, area.width / (float)WindowWidth, (area.height - TitleBarAllowance) / (float)WindowHeight);
            return new Vector2Int(Mathf.RoundToInt(WindowWidth * scale), Mathf.RoundToInt(WindowHeight * scale));
        }
    }
}
