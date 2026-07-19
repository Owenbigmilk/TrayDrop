using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Runtime.InteropServices;
using TrayDrop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop.Views
{
    public sealed partial class WelcomeWindow : Window
    {
        private const int WindowWidth = 560;
        private const int WindowHeight = 500;
        private const int WorkAreaMargin = 32;

        public WelcomeWindow()
        {
            InitializeComponent();
            if (Content is FrameworkElement root) LocalizationService.Apply(root);
            Title = LocalizationService.T(Title);

            var windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(windowHandle);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            WindowIconService.Apply(appWindow);

            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.IsResizable = false;
            }

            var workArea = DisplayArea.Primary.WorkArea;
            var dpi = Math.Max(96u, GetDpiForWindow(windowHandle));
            var width = Math.Min(ToPhysicalPixels(WindowWidth, dpi), Math.Max(1, workArea.Width - WorkAreaMargin));
            var height = Math.Min(ToPhysicalPixels(WindowHeight, dpi), Math.Max(1, workArea.Height - WorkAreaMargin));
            var left = workArea.X + Math.Max(0, (workArea.Width - width) / 2);
            var top = workArea.Y + Math.Max(0, (workArea.Height - height) / 2);
            appWindow.MoveAndResize(new RectInt32(left, top, width, height));
        }

        private void OnAcknowledgedClicked(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private static int ToPhysicalPixels(int effectivePixels, uint dpi)
        {
            return Math.Max(1, (int)Math.Round(effectivePixels * dpi / 96.0));
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint windowHandle);
    }
}
