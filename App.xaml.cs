using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using TrayDrop.Services;

namespace TrayDrop
{
    public partial class App : Application
    {
        private TrayIconService? _trayIconService;
        private EdgeIndicatorService? _edgeIndicatorService;
        private readonly DispatcherTimer _collapseTimer;
        private bool _isPointerOverSurface;
        private bool _isTrayFlyoutOpen;
        private bool _isExternalDragActive;

        public App()
        {
            InitializeComponent();

            _collapseTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(700)
            };
            _collapseTimer.Tick += (_, _) => CollapseIfPointerIsAway();
        }

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            _trayIconService ??= new TrayIconService(
                DispatcherQueue.GetForCurrentThread(),
                ShowTrayPreview,
                HideTrayPreview,
                ExitApplication);

            if (_edgeIndicatorService is null)
            {
                _edgeIndicatorService = new EdgeIndicatorService();
                _edgeIndicatorService.SurfacePointerEntered += OnSurfacePointerEntered;
                _edgeIndicatorService.SurfacePointerExited += OnSurfacePointerExited;
                _edgeIndicatorService.TrayFlyoutOpened += OnTrayFlyoutOpened;
                _edgeIndicatorService.TrayFlyoutClosed += OnTrayFlyoutClosed;
                _edgeIndicatorService.ExternalDragStarted += OnExternalDragStarted;
                _edgeIndicatorService.ExternalDragEnded += OnExternalDragEnded;
            }

            _edgeIndicatorService.Show();
        }

        private void ShowTrayPreview()
        {
            _collapseTimer.Stop();
            _edgeIndicatorService?.Expand();
        }

        private void HideTrayPreview()
        {
            _collapseTimer.Stop();
            _edgeIndicatorService?.Collapse();
        }

        private void OnSurfacePointerEntered(object? sender, EventArgs e)
        {
            _isPointerOverSurface = true;
            _collapseTimer.Stop();
            _edgeIndicatorService?.Expand();
        }

        private void OnSurfacePointerExited(object? sender, EventArgs e)
        {
            _isPointerOverSurface = false;
            ScheduleCollapse();
        }

        private void OnTrayFlyoutOpened(object? sender, EventArgs e)
        {
            _isTrayFlyoutOpen = true;
            _collapseTimer.Stop();
        }

        private void OnTrayFlyoutClosed(object? sender, EventArgs e)
        {
            _isTrayFlyoutOpen = false;
            ScheduleCollapse();
        }

        private void OnExternalDragStarted(object? sender, EventArgs e)
        {
            _isExternalDragActive = true;
            _collapseTimer.Stop();
            _edgeIndicatorService?.Expand();
        }

        private void OnExternalDragEnded(object? sender, EventArgs e)
        {
            _isExternalDragActive = false;
            ScheduleCollapse();
        }

        private void ScheduleCollapse()
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }

        private void CollapseIfPointerIsAway()
        {
            _collapseTimer.Stop();

            if (!_isPointerOverSurface && !_isTrayFlyoutOpen && !_isExternalDragActive)
            {
                _edgeIndicatorService?.Collapse();
            }
        }

        private void ExitApplication()
        {
            _collapseTimer.Stop();

            if (_edgeIndicatorService is not null)
            {
                _edgeIndicatorService.SurfacePointerEntered -= OnSurfacePointerEntered;
                _edgeIndicatorService.SurfacePointerExited -= OnSurfacePointerExited;
                _edgeIndicatorService.TrayFlyoutOpened -= OnTrayFlyoutOpened;
                _edgeIndicatorService.TrayFlyoutClosed -= OnTrayFlyoutClosed;
                _edgeIndicatorService.ExternalDragStarted -= OnExternalDragStarted;
                _edgeIndicatorService.ExternalDragEnded -= OnExternalDragEnded;
            }

            _edgeIndicatorService?.Dispose();
            _edgeIndicatorService = null;
            _trayIconService?.Dispose();
            _trayIconService = null;
            Exit();
        }
    }
}
