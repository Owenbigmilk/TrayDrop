namespace TrayDrop.Models
{
    public sealed class AppSettings
    {
        public string IndicatorSide { get; set; } = "Right";

        public string DockEdge { get; set; } = string.Empty;

        public double IndicatorThickness { get; set; } = 12;

        public double IndicatorOffset { get; set; } = 0.5;

        public int PanelWidth { get; set; } = 320;

        public int PanelHeight { get; set; } = 560;

        // "Custom" is used after the user resizes the tray directly.
        public string PanelSizePreset { get; set; } = "Standard";

        public string DisplayStrategy { get; set; } = "Primary";

        public string ToggleHotkeyModifiers { get; set; } = "Ctrl+Alt";

        public string ToggleHotkeyKey { get; set; } = "T";

        public string CopyAllHotkeyModifiers { get; set; } = "Ctrl+Alt";

        public string CopyAllHotkeyKey { get; set; } = "C";

        public bool MonitorFileClipboard { get; set; }

        public string CaptureSelectionHotkeyModifiers { get; set; } = "Ctrl+Alt";

        public string CaptureSelectionHotkeyKey { get; set; } = "S";

        public string CopyByIndexHotkeyModifiers { get; set; } = "Ctrl+Alt";

        public bool EnableLanWebDav { get; set; }

        public int LanWebDavPort { get; set; } = 17880;

        public string LanWebDavPassword { get; set; } = string.Empty;

        public bool HasSeenFirstRunGuide { get; set; }

        public int SettingsWindowLeft { get; set; } = -1;

        public int SettingsWindowTop { get; set; } = -1;

        public int SettingsWindowWidth { get; set; } = 760;

        public int SettingsWindowHeight { get; set; } = 720;

        public AppSettings Clone()
        {
            return new AppSettings
            {
                IndicatorSide = IndicatorSide,
                DockEdge = DockEdge,
                IndicatorThickness = IndicatorThickness,
                IndicatorOffset = IndicatorOffset,
                PanelWidth = PanelWidth,
                PanelHeight = PanelHeight,
                PanelSizePreset = PanelSizePreset,
                DisplayStrategy = DisplayStrategy,
                ToggleHotkeyModifiers = ToggleHotkeyModifiers,
                ToggleHotkeyKey = ToggleHotkeyKey,
                CopyAllHotkeyModifiers = CopyAllHotkeyModifiers,
                CopyAllHotkeyKey = CopyAllHotkeyKey,
                MonitorFileClipboard = MonitorFileClipboard,
                CaptureSelectionHotkeyModifiers = CaptureSelectionHotkeyModifiers,
                CaptureSelectionHotkeyKey = CaptureSelectionHotkeyKey,
                CopyByIndexHotkeyModifiers = CopyByIndexHotkeyModifiers,
                EnableLanWebDav = EnableLanWebDav,
                LanWebDavPort = LanWebDavPort,
                LanWebDavPassword = LanWebDavPassword,
                HasSeenFirstRunGuide = HasSeenFirstRunGuide,
                SettingsWindowLeft = SettingsWindowLeft,
                SettingsWindowTop = SettingsWindowTop,
                SettingsWindowWidth = SettingsWindowWidth,
                SettingsWindowHeight = SettingsWindowHeight
            };
        }
    }
}
