using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using System;
using TrayDrop.Services;
using TrayDrop.Views;

namespace TrayDrop
{
    public partial class App : Application
    {
        private TrayIconService? _trayIconService;
        private EdgeIndicatorService? _edgeIndicatorService;
        private SettingsWindow? _settingsWindow;
        private WelcomeWindow? _welcomeWindow;
        private readonly AppSettingsService _settingsService;
        private readonly DispatcherTimer _collapseTimer;
        private bool _isPointerOverSurface;
        private bool _isTrayFlyoutOpen;
        private bool _isExternalDragActive;
        private bool _isInternalReorderActive;
        private bool _isDraggingItemsOut;
        private bool _isDockDragActive;
        private bool _isSearchActive;
        private bool _isSettingsOpen;

        public App()
        {
            InitializeComponent();
            _settingsService = new AppSettingsService();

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
                ShowSettings,
                ExitApplication);

            if (_edgeIndicatorService is null)
            {
                _edgeIndicatorService = new EdgeIndicatorService(_settingsService);
                _edgeIndicatorService.SurfacePointerEntered += OnSurfacePointerEntered;
                _edgeIndicatorService.SurfacePointerExited += OnSurfacePointerExited;
                _edgeIndicatorService.TrayFlyoutOpened += OnTrayFlyoutOpened;
                _edgeIndicatorService.TrayFlyoutClosed += OnTrayFlyoutClosed;
                _edgeIndicatorService.ExternalDragStarted += OnExternalDragStarted;
                _edgeIndicatorService.ExternalDragEnded += OnExternalDragEnded;
                _edgeIndicatorService.InternalReorderStarted += OnInternalReorderStarted;
                _edgeIndicatorService.InternalReorderEnded += OnInternalReorderEnded;
                _edgeIndicatorService.ItemsDragOutStarted += OnItemsDragOutStarted;
                _edgeIndicatorService.ItemsDragOutEnded += OnItemsDragOutEnded;
                _edgeIndicatorService.DockDragStarted += OnDockDragStarted;
                _edgeIndicatorService.DockDragEnded += OnDockDragEnded;
                _edgeIndicatorService.SearchStarted += OnSearchStarted;
                _edgeIndicatorService.SearchEnded += OnSearchEnded;
                _edgeIndicatorService.SettingsRequested += OnSettingsRequested;
            }

            _edgeIndicatorService.Show();
            ShowFirstRunGuideIfNeeded();
        }

        private void ShowFirstRunGuideIfNeeded()
        {
            if (_settingsService.Current.HasSeenFirstRunGuide || _welcomeWindow is not null)
            {
                return;
            }

            _welcomeWindow = new WelcomeWindow();
            _welcomeWindow.Closed += (_, _) =>
            {
                _welcomeWindow = null;
                var updated = _settingsService.Current.Clone();
                updated.HasSeenFirstRunGuide = true;
                _settingsService.Save(updated);
            };
            _welcomeWindow.Activate();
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

        private void ShowSettings()
        {
            _collapseTimer.Stop();
            _isSettingsOpen = true;
            _edgeIndicatorService?.SetSettingsOpen(true);
            if (_settingsWindow is null)
            {
                _settingsWindow = new SettingsWindow(_settingsService);
                _settingsWindow.Closed += (_, _) =>
                {
                    _settingsWindow = null;
                    _isSettingsOpen = false;
                    _edgeIndicatorService?.SetSettingsOpen(false);
                };
            }

            _settingsWindow.Activate();
        }

        private void OnSettingsRequested(object? sender, EventArgs e)
        {
            ShowSettings();
        }

        private void OnInternalReorderStarted(object? sender, EventArgs e)
        {
            _isInternalReorderActive = true;
            _collapseTimer.Stop();
        }

        private void OnInternalReorderEnded(object? sender, EventArgs e)
        {
            _isInternalReorderActive = false;
            ScheduleCollapse();
        }

        private void OnItemsDragOutStarted(object? sender, EventArgs e)
        {
            _isDraggingItemsOut = true;
            _collapseTimer.Stop();
        }

        private void OnItemsDragOutEnded(object? sender, EventArgs e)
        {
            _isDraggingItemsOut = false;
            ScheduleCollapse();
        }

        private void OnDockDragStarted(object? sender, EventArgs e)
        {
            _isDockDragActive = true;
            _collapseTimer.Stop();
        }

        private void OnDockDragEnded(object? sender, EventArgs e)
        {
            _isDockDragActive = false;
            ScheduleCollapse();
        }

        private void OnSearchStarted(object? sender, EventArgs e)
        {
            _isSearchActive = true;
            _collapseTimer.Stop();
        }

        private void OnSearchEnded(object? sender, EventArgs e)
        {
            _isSearchActive = false;
            ScheduleCollapse();
        }

        private void OnSurfacePointerEntered(object? sender, EventArgs e)
        {
            _isPointerOverSurface = true;
            _collapseTimer.Stop();
            if (!_isSettingsOpen && !_isDraggingItemsOut)
            {
                _edgeIndicatorService?.Expand();
            }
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
            if (_isSettingsOpen)
            {
                return;
            }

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

            if (!_isPointerOverSurface && !_isTrayFlyoutOpen && !_isExternalDragActive &&
                !_isInternalReorderActive && !_isDraggingItemsOut && !_isDockDragActive &&
                !_isSearchActive && !_isSettingsOpen)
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
                _edgeIndicatorService.InternalReorderStarted -= OnInternalReorderStarted;
                _edgeIndicatorService.InternalReorderEnded -= OnInternalReorderEnded;
                _edgeIndicatorService.ItemsDragOutStarted -= OnItemsDragOutStarted;
                _edgeIndicatorService.ItemsDragOutEnded -= OnItemsDragOutEnded;
                _edgeIndicatorService.DockDragStarted -= OnDockDragStarted;
                _edgeIndicatorService.DockDragEnded -= OnDockDragEnded;
                _edgeIndicatorService.SearchStarted -= OnSearchStarted;
                _edgeIndicatorService.SearchEnded -= OnSearchEnded;
                _edgeIndicatorService.SettingsRequested -= OnSettingsRequested;
            }

            _welcomeWindow?.Close();
            _welcomeWindow = null;
            _edgeIndicatorService?.Dispose();
            _edgeIndicatorService = null;
            _settingsWindow?.Close();
            _settingsWindow = null;
            _trayIconService?.Dispose();
            _trayIconService = null;
            Exit();
        }
    }
}
