using System;
using TrayDrop.Views;

namespace TrayDrop.Services
{
    public sealed class EdgeIndicatorService : IDisposable
    {
        private EdgeIndicatorWindow? _indicatorWindow;
        private bool _disposed;

        public void Show()
        {
            if (_disposed)
            {
                return;
            }

            _indicatorWindow ??= new EdgeIndicatorWindow();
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
