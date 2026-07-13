using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using TrayDrop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop.Views
{
    public sealed partial class WelcomeWindow : Window
    {
        private const int WindowWidth = 500;
        private const int WindowHeight = 340;

        public WelcomeWindow()
        {
            InitializeComponent();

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
            var left = workArea.X + Math.Max(0, (workArea.Width - WindowWidth) / 2);
            var top = workArea.Y + Math.Max(0, (workArea.Height - WindowHeight) / 2);
            appWindow.MoveAndResize(new RectInt32(left, top, WindowWidth, WindowHeight));
        }

        private void OnAcknowledgedClicked(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
