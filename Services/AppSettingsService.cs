using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using TrayDrop.Models;
using Windows.Storage;
using Windows.System;

namespace TrayDrop.Services
{
    public sealed class AppSettingsService
    {
        private readonly string _settingsPath;

        public AppSettingsService()
        {
            var settingsDirectory = ApplicationData.Current.LocalFolder.Path;
            Directory.CreateDirectory(settingsDirectory);
            _settingsPath = Path.Combine(settingsDirectory, "settings.json");
            TryMigrateLegacySettings(_settingsPath);
            Current = Load();
        }

        public event EventHandler<AppSettings>? SettingsChanged;

        public AppSettings Current { get; private set; }

        public string HotkeyStatusMessage { get; private set; } = LocalizationService.T("快捷键已启用");

        public void ReportHotkeyStatus(string message)
        {
            HotkeyStatusMessage = message;
        }

        public void Save(AppSettings settings)
        {
            Current = Sanitize(settings);

            try
            {
                var json = JsonSerializer.Serialize(
                    Current,
                    new JsonSerializerOptions { WriteIndented = true });
                // Do not expose a partially written settings file if the process is
                // interrupted while a resize is being persisted.
                var temporaryPath = _settingsPath + ".tmp";
                File.WriteAllText(temporaryPath, json);
                File.Move(temporaryPath, _settingsPath, overwrite: true);
            }
            catch
            {
                // Settings persistence should never break the tray.
            }

            SettingsChanged?.Invoke(this, Current.Clone());
        }

        private AppSettings Load()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    var json = File.ReadAllText(_settingsPath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (settings is not null)
                    {
                        return Sanitize(settings);
                    }
                }
            }
            catch
            {
                // Fall back to defaults if the file is missing, invalid, or inaccessible.
            }

            return new AppSettings();
        }

        private static void TryMigrateLegacySettings(string destinationPath)
        {
            try
            {
                if (File.Exists(destinationPath))
                {
                    return;
                }

                var legacyDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TrayDrop");
                var legacyPath = Path.Combine(legacyDirectory, "settings.json");
                if (!string.Equals(legacyPath, destinationPath, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(legacyPath))
                {
                    File.Copy(legacyPath, destinationPath, overwrite: false);
                }
            }
            catch
            {
                // Migration failure falls back to the current packaged settings location.
            }
        }

        private static AppSettings Sanitize(AppSettings settings)
        {
            var side = settings.DockEdge is "Left" or "Right" or "Top"
                ? settings.DockEdge
                : settings.IndicatorSide is "Left" or "Right" or "Top"
                    ? settings.IndicatorSide
                    : "Right";
            var preset = settings.PanelSizePreset is "Compact" or "Standard" or "Relaxed" or "Custom"
                ? settings.PanelSizePreset
                : "Standard";
            var displayStrategy = settings.DisplayStrategy is "Primary" or "Pointer"
                ? settings.DisplayStrategy
                : "Primary";

            return new AppSettings
            {
                IndicatorSide = side,
                DockEdge = side,
                // The indicator now has a fixed system-style thickness; ignore legacy custom values.
                IndicatorThickness = 12,
                IndicatorOffset = Math.Clamp(settings.IndicatorOffset, 0.0, 1.0),
                PanelWidth = Math.Clamp(settings.PanelWidth, 260, 1600),
                PanelHeight = Math.Clamp(settings.PanelHeight, 360, 900),
                PanelSizePreset = preset,
                DisplayStrategy = displayStrategy,
                ToggleHotkeyModifiers = SanitizeHotkeyModifiers(settings.ToggleHotkeyModifiers),
                ToggleHotkeyKey = SanitizeHotkeyKey(settings.ToggleHotkeyKey, "T"),
                CopyAllHotkeyModifiers = SanitizeHotkeyModifiers(settings.CopyAllHotkeyModifiers),
                CopyAllHotkeyKey = SanitizeHotkeyKey(settings.CopyAllHotkeyKey, "C"),
                MonitorFileClipboard = settings.MonitorFileClipboard,
                CaptureSelectionHotkeyModifiers = SanitizeHotkeyModifiers(settings.CaptureSelectionHotkeyModifiers),
                CaptureSelectionHotkeyKey = SanitizeHotkeyKey(settings.CaptureSelectionHotkeyKey, "S"),
                CopyByIndexHotkeyModifiers = SanitizeHotkeyModifiers(settings.CopyByIndexHotkeyModifiers),
                EnableLanWebDav = settings.EnableLanWebDav,
                LanWebDavPort = Math.Clamp(settings.LanWebDavPort, 1024, 65535),
                LanWebDavPassword = string.IsNullOrWhiteSpace(settings.LanWebDavPassword)
                    ? Convert.ToHexString(RandomNumberGenerator.GetBytes(8))
                    : settings.LanWebDavPassword.Trim(),
                HasSeenFirstRunGuide = settings.HasSeenFirstRunGuide,
                SettingsWindowLeft = settings.SettingsWindowLeft,
                SettingsWindowTop = settings.SettingsWindowTop,
                SettingsWindowWidth = Math.Clamp(settings.SettingsWindowWidth, 700, 4096),
                SettingsWindowHeight = Math.Clamp(settings.SettingsWindowHeight, 640, 4096)
            };
        }

        private static string SanitizeHotkeyModifiers(string value)
        {
            return value is "Ctrl" or "Alt" or "Shift" or
                "Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift" or "Ctrl+Alt+Shift"
                ? value
                : "Ctrl+Alt";
        }

        private static string SanitizeHotkeyKey(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return fallback;
            }

            var normalized = value.Trim();
            if (normalized.Length == 1 && (char.IsLetterOrDigit(normalized[0])))
            {
                return normalized.ToUpperInvariant();
            }

            if (Enum.TryParse<VirtualKey>(normalized, true, out var key) &&
                key is not VirtualKey.Control and not VirtualKey.Shift and not VirtualKey.Menu and
                not VirtualKey.LeftWindows and not VirtualKey.RightWindows)
            {
                return key.ToString();
            }

            return fallback;
        }
    }
}
