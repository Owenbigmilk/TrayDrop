using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using TrayDrop.Services;

namespace TrayDrop
{
    public partial class App : Application
    {
        private MainWindow? _mainWindow;
        private TrayIconService? _trayIconService;
        private EdgeIndicatorService? _edgeIndicatorService;
        private readonly DispatcherTimer _hidePreviewTimer;
        private bool _isPointerOverIndicator;
        private bool _isPointerOverPreview;
        private bool _isTrayFlyoutOpen;
        private bool _isExiting;

        public App()
        {
            InitializeComponent();

            _hidePreviewTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(700)
            };
            _hidePreviewTimer.Tick += (_, _) => HidePreviewIfPointerIsAway();
        }

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            _trayIconService ??= new TrayIconService(
                DispatcherQueue.GetForCurrentThread(),
                ShowTrayPreview,
                HideTrayPreview,
                ExitApplication);

            _edgeIndicatorService ??= new EdgeIndicatorService();
            _edgeIndicatorService.IndicatorPointerEntered += OnIndicatorPointerEntered;
            _edgeIndicatorService.IndicatorPointerExited += OnIndicatorPointerExited;
            _edgeIndicatorService.Show();
        }

        private void ShowTrayPreview()
        {
            ShowTrayPreview(activate: true);
        }

        private void ShowTrayPreview(bool activate)
        {
            if (_mainWindow is null)
            {
                _mainWindow = new MainWindow();
                _mainWindow.PreviewPointerEntered += OnPreviewPointerEntered;
                _mainWindow.PreviewPointerExited += OnPreviewPointerExited;
                _mainWindow.PreviewFlyoutOpened += OnPreviewFlyoutOpened;
                _mainWindow.PreviewFlyoutClosed += OnPreviewFlyoutClosed;
                _mainWindow.Closed += (_, _) =>
                {
                    if (!_isExiting)
                    {
                        _mainWindow.PreviewPointerEntered -= OnPreviewPointerEntered;
                        _mainWindow.PreviewPointerExited -= OnPreviewPointerExited;
                        _mainWindow.PreviewFlyoutOpened -= OnPreviewFlyoutOpened;
                        _mainWindow.PreviewFlyoutClosed -= OnPreviewFlyoutClosed;
                        _mainWindow = null;
                    }
                };
            }

            _mainWindow.ShowPreview(activate);
        }

        private void HideTrayPreview()
        {
            _hidePreviewTimer.Stop();
            _mainWindow?.HidePreview();
        }

        private void OnIndicatorPointerEntered(object? sender, EventArgs e)
        {
            _isPointerOverIndicator = true;
            _hidePreviewTimer.Stop();
            ShowTrayPreview(activate: false);
        }

        private void OnIndicatorPointerExited(object? sender, EventArgs e)
        {
            _isPointerOverIndicator = false;
            SchedulePreviewHide();
        }

        private void OnPreviewPointerEntered(object? sender, EventArgs e)
        {
            _isPointerOverPreview = true;
            _hidePreviewTimer.Stop();
        }

        private void OnPreviewPointerExited(object? sender, EventArgs e)
        {
            _isPointerOverPreview = false;
            SchedulePreviewHide();
        }

        private void OnPreviewFlyoutOpened(object? sender, EventArgs e)
        {
            _isTrayFlyoutOpen = true;
            _hidePreviewTimer.Stop();
        }

        private void OnPreviewFlyoutClosed(object? sender, EventArgs e)
        {
            _isTrayFlyoutOpen = false;
            SchedulePreviewHide();
        }

        private void SchedulePreviewHide()
        {
            _hidePreviewTimer.Stop();
            _hidePreviewTimer.Start();
        }

        private void HidePreviewIfPointerIsAway()
        {
            _hidePreviewTimer.Stop();

            if (!_isPointerOverIndicator && !_isPointerOverPreview && !_isTrayFlyoutOpen)
            {
                _mainWindow?.HidePreview();
            }
        }

        private void ExitApplication()
        {
            _isExiting = true;
            _hidePreviewTimer.Stop();
            if (_edgeIndicatorService is not null)
            {
                _edgeIndicatorService.IndicatorPointerEntered -= OnIndicatorPointerEntered;
                _edgeIndicatorService.IndicatorPointerExited -= OnIndicatorPointerExited;
            }
            _edgeIndicatorService?.Dispose();
            _edgeIndicatorService = null;
            _trayIconService?.Dispose();
            _trayIconService = null;
            _mainWindow?.Close();
            Exit();
        }
    }
}
