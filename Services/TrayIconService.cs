using Microsoft.UI.Dispatching;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace TrayDrop.Services
{
    public sealed class TrayIconService : IDisposable
    {
        private readonly DispatcherQueue _dispatcherQueue;
        private readonly ContextMenuStrip _contextMenu;
        private readonly NotifyIcon _notifyIcon;
        private readonly Icon? _trayIcon;
        private bool _disposed;

        public TrayIconService(
            DispatcherQueue dispatcherQueue,
            Action showTrayPreview,
            Action hideTrayPreview,
            Action showSettings,
            Action exitApplication)
        {
            _dispatcherQueue = dispatcherQueue;

            _contextMenu = new ContextMenuStrip();
            _contextMenu.Items.Add(CreateMenuItem(LocalizationService.T("显示 TrayDrop"), showTrayPreview));
            _contextMenu.Items.Add(CreateMenuItem(LocalizationService.T("隐藏 TrayDrop"), hideTrayPreview));
            _contextMenu.Items.Add(CreateMenuItem(LocalizationService.T("设置"), showSettings));
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(CreateMenuItem(LocalizationService.T("退出"), exitApplication));

            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "FileTray.ico");
            _trayIcon = File.Exists(iconPath) ? new Icon(iconPath) : null;

            _notifyIcon = new NotifyIcon
            {
                ContextMenuStrip = _contextMenu,
                Icon = _trayIcon ?? SystemIcons.Application,
                Text = LocalizationService.T("TrayDrop 暂寄"),
                Visible = true
            };

            _notifyIcon.DoubleClick += (_, _) => Enqueue(showTrayPreview);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _trayIcon?.Dispose();
            _contextMenu.Dispose();
            _disposed = true;
        }

        private ToolStripMenuItem CreateMenuItem(string text, Action action)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += (_, _) => Enqueue(action);
            return item;
        }

        private void Enqueue(Action action)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                if (!_disposed)
                {
                    action();
                }
            });
        }
    }
}
