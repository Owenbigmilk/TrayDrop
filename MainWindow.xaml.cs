using Microsoft.UI.Xaml;
using Microsoft.UI.Windowing;
using System.Runtime.InteropServices;
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop
{
    public sealed partial class MainWindow : Window
    {
        private const int ShowWindowHide = 0;
        private const int ShowWindowNoActivate = 4;
        private const int ShowWindowShow = 5;
        private const int PreviewWidth = 360;
        private const int PreviewHeight = 560;
        private const int RightEdgeGap = 18;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
        private const int SwpNoMove = 0x0002;
        private const int SwpNoSize = 0x0001;
        private const int SwpNoActivate = 0x0010;
        private const long HwndTopmostValue = -1;

        private static readonly nint HwndTopmost = new(HwndTopmostValue);

        private readonly AppWindow _appWindow;
        private readonly nint _windowHandle;

        public event System.EventHandler? PreviewPointerEntered;
        public event System.EventHandler? PreviewPointerExited;

        public MainWindow()
        {
            InitializeComponent();
            Title = "托一下";
            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);

            if (Content is FrameworkElement root)
            {
                root.PointerEntered += (_, _) => PreviewPointerEntered?.Invoke(this, System.EventArgs.Empty);
                root.PointerExited += (_, _) => PreviewPointerExited?.Invoke(this, System.EventArgs.Empty);
            }

            SetInitialWindowSize();
        }

        public void ShowPreview(bool activate = true)
        {
            PositionNearRightEdge();
            ShowWindow(_windowHandle, activate ? ShowWindowShow : ShowWindowNoActivate);
            SetAlwaysOnTop();

            if (activate)
            {
                Activate();
            }
        }

        public void HidePreview()
        {
            ShowWindow(_windowHandle, ShowWindowHide);
        }

        private void SetInitialWindowSize()
        {
            _appWindow.Resize(new SizeInt32(PreviewWidth, PreviewHeight));
        }

        private void PositionNearRightEdge()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var x = System.Math.Max(0, screenWidth - PreviewWidth - RightEdgeGap);
            var y = System.Math.Max(0, (screenHeight - PreviewHeight) / 2);

            _appWindow.MoveAndResize(new RectInt32(x, y, PreviewWidth, PreviewHeight));
        }

        private void SetAlwaysOnTop()
        {
            SetWindowPos(
                _windowHandle,
                HwndTopmost,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoActivate);
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(nint hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            nint hWnd,
            nint hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);
    }
}
