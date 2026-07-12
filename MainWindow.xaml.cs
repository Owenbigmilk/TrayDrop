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
        private const int ShowWindowShow = 5;

        private readonly nint _windowHandle;

        public MainWindow()
        {
            InitializeComponent();
            Title = "托一下";
            _windowHandle = WindowNative.GetWindowHandle(this);
            SetInitialWindowSize();
        }

        public void ShowPreview()
        {
            ShowWindow(_windowHandle, ShowWindowShow);
            Activate();
        }

        public void HidePreview()
        {
            ShowWindow(_windowHandle, ShowWindowHide);
        }

        private void SetInitialWindowSize()
        {
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            var appWindow = AppWindow.GetFromWindowId(windowId);

            appWindow.Resize(new SizeInt32(360, 560));
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(nint hWnd, int nCmdShow);
    }
}
