using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Runtime.InteropServices;
using TrayDrop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop.Views
{
    public sealed partial class EdgeIndicatorWindow : Window
    {
        private const int IndicatorWidth = 10;
        private const int IndicatorHeight = 160;
        private const int RightEdgeInset = 0;

        private const int GwlExStyle = -20;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
        private const int SwpNoMove = 0x0002;
        private const int SwpNoSize = 0x0001;
        private const int SwpNoActivate = 0x0010;
        private const int SwpShowWindow = 0x0040;
        private const long WsExToolWindow = 0x00000080L;
        private const long WsExAppWindow = 0x00040000L;

        private static readonly nint HwndTopmost = new(-1);

        private readonly nint _windowHandle;
        private readonly AppWindow _appWindow;

        public event EventHandler? IndicatorPointerEntered;
        public event EventHandler? IndicatorPointerExited;

        public EdgeIndicatorWindow()
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(null);

            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);
            WindowIconService.Apply(_appWindow);

            ConfigurePresenter();
            HideFromTaskbar();
            PositionOnRightEdge();
            SetAlwaysOnTop();

            IndicatorRoot.PointerEntered += (_, _) => IndicatorPointerEntered?.Invoke(this, EventArgs.Empty);
            IndicatorRoot.PointerExited += (_, _) => IndicatorPointerExited?.Invoke(this, EventArgs.Empty);
        }

        public void ShowIndicator()
        {
            Activate();
            SetAlwaysOnTop();
        }

        private void ConfigurePresenter()
        {
            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.IsResizable = false;
            }
        }

        private void PositionOnRightEdge()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var x = Math.Max(0, screenWidth - IndicatorWidth - RightEdgeInset);
            var y = Math.Max(0, (screenHeight - IndicatorHeight) / 2);

            _appWindow.MoveAndResize(new RectInt32(x, y, IndicatorWidth, IndicatorHeight));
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
                SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow);
        }

        private void HideFromTaskbar()
        {
            var extendedStyle = GetWindowLongPtr(_windowHandle, GwlExStyle).ToInt64();
            extendedStyle &= ~WsExAppWindow;
            extendedStyle |= WsExToolWindow;
            SetWindowLongPtr(_windowHandle, GwlExStyle, new nint(extendedStyle));
        }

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

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);
    }
}
