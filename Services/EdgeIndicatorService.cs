using System;
using TrayDrop.Views;

namespace TrayDrop.Services
{
    public sealed class EdgeIndicatorService : IDisposable
    {
        private EdgeIndicatorWindow? _indicatorWindow;
        private bool _disposed;

        public event EventHandler? IndicatorPointerEntered;
        public event EventHandler? IndicatorPointerExited;

        public void Show()
        {
            if (_disposed)
            {
                return;
            }

            if (_indicatorWindow is null)
            {
                _indicatorWindow = new EdgeIndicatorWindow();
                _indicatorWindow.IndicatorPointerEntered += (_, _) =>
                    IndicatorPointerEntered?.Invoke(this, EventArgs.Empty);
                _indicatorWindow.IndicatorPointerExited += (_, _) =>
                    IndicatorPointerExited?.Invoke(this, EventArgs.Empty);
            }

            _indicatorWindow.ShowIndicator();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _indicatorWindow?.Close();
            _indicatorWindow = null;
            _disposed = true;
        }
    }
}
