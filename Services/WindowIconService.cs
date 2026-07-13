using Microsoft.UI.Windowing;
using System;
using System.IO;

namespace TrayDrop.Services
{
    internal static class WindowIconService
    {
        public static void Apply(AppWindow appWindow)
        {
            try
            {
                var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "FileTray.ico");
                if (File.Exists(iconPath))
                {
                    appWindow.SetIcon(iconPath);
                }
            }
            catch
            {
                // A missing or unsupported icon must not prevent a window from opening.
            }
        }
    }
}
