using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using TrayDrop.Services;

namespace TrayDrop
{
    public partial class App : Application
    {
        private MainWindow? _mainWindow;
        private TrayIconService? _trayIconService;
        private EdgeIndicatorService? _edgeIndicatorService;
        private bool _isExiting;

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            _trayIconService ??= new TrayIconService(
                DispatcherQueue.GetForCurrentThread(),
                ShowTrayPreview,
                HideTrayPreview,
                ExitApplication);

            _edgeIndicatorService ??= new EdgeIndicatorService();
            _edgeIndicatorService.Show();
        }

        private void ShowTrayPreview()
        {
            if (_mainWindow is null)
            {
                _mainWindow = new MainWindow();
                _mainWindow.Closed += (_, _) =>
                {
                    if (!_isExiting)
                    {
                        _mainWindow = null;
                    }
                };
            }

            _mainWindow.ShowPreview();
        }

        private void HideTrayPreview()
        {
            _mainWindow?.HidePreview();
        }

        private void ExitApplication()
        {
            _isExiting = true;
            _edgeIndicatorService?.Dispose();
            _edgeIndicatorService = null;
            _trayIconService?.Dispose();
            _trayIconService = null;
            _mainWindow?.Close();
            Exit();
        }
    }
}
