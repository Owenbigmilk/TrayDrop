using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Composition;
using System;
using System.Numerics;
using System.Runtime.InteropServices;
using TrayDrop.Models;
using TrayDrop.Services;
using Windows.ApplicationModel;
using Windows.Graphics;
using Windows.System;
using WinRT.Interop;

namespace TrayDrop.Views
{
    public sealed partial class SettingsWindow : Window
    {
        private readonly AppSettingsService _settingsService;
        private bool _isLoading;
        private bool _isInitialized;
        private readonly AppWindow _appWindow;
        private readonly nint _windowHandle;
        private readonly SubclassProc _subclassProc;
        private bool _entranceAnimationPlayed;
        private bool _isUpdatingStartup;

        private const uint SpiGetWorkArea = 0x0030;
        private const int MinimumWindowWidth = 700;
        private const int MinimumWindowHeight = 640;
        private const int WmGetMinMaxInfo = 0x0024;
        private static readonly nuint SettingsSubclassId = 3;

        public SettingsWindow(AppSettingsService settingsService)
        {
            _settingsService = settingsService;
            _isLoading = true;
            InitializeComponent();
            InitializeHotkeyOptions();
            _isInitialized = true;
            Title = "设置";
            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);
            WindowIconService.Apply(_appWindow);
            _subclassProc = WindowSubclassProc;
            SetWindowSubclass(_windowHandle, _subclassProc, SettingsSubclassId, 0);
            RestoreWindowBounds(_settingsService.Current);
            LoadSettings(_settingsService.Current);
            Closed += (_, _) =>
            {
                RemoveWindowSubclass(_windowHandle, _subclassProc, SettingsSubclassId);
                SaveWindowBounds();
            };
        }

        private void LoadSettings(AppSettings settings)
        {
            _isLoading = true;

            SelectSide(settings.DockEdge);
            ThicknessSlider.Value = settings.IndicatorThickness;
            OffsetSlider.Value = settings.IndicatorOffset;
            SelectPanelSizePreset(settings.PanelSizePreset);
            SelectDisplayStrategy(settings.DisplayStrategy);
            SelectComboValue(ToggleModifiersComboBox, settings.ToggleHotkeyModifiers);
            SelectComboValue(ToggleKeyComboBox, settings.ToggleHotkeyKey);
            SelectComboValue(CopyAllModifiersComboBox, settings.CopyAllHotkeyModifiers);
            SelectComboValue(CopyAllKeyComboBox, settings.CopyAllHotkeyKey);
            UpdateHotkeyStatus();

            _isLoading = false;
            _ = RefreshStartupStatusAsync();
        }

        private void OnSettingChanged(object sender, object e)
        {
            if (!_isInitialized || _isLoading)
            {
                return;
            }

            SaveCurrentSettings();
        }

        private void OnResetClicked(object sender, RoutedEventArgs e)
        {
            var defaults = new AppSettings();
            defaults.SettingsWindowLeft = _settingsService.Current.SettingsWindowLeft;
            defaults.SettingsWindowTop = _settingsService.Current.SettingsWindowTop;
            defaults.SettingsWindowWidth = _settingsService.Current.SettingsWindowWidth;
            defaults.SettingsWindowHeight = _settingsService.Current.SettingsWindowHeight;
            defaults.HasSeenFirstRunGuide = _settingsService.Current.HasSeenFirstRunGuide;
            LoadSettings(defaults);
            _settingsService.Save(defaults);
        }

        private void SaveCurrentSettings()
        {
            if (SideComboBox is null ||
                ThicknessSlider is null ||
                OffsetSlider is null ||
                PanelSizeComboBox is null ||
                DisplayStrategyComboBox is null)
            {
                return;
            }

            var panelSizePreset = GetSelectedPanelSizePreset();
            // A manual tray resize must survive unrelated settings changes.
            // Only a named preset is allowed to replace its saved dimensions.
            var panelSize = panelSizePreset == "Custom"
                ? (Width: _settingsService.Current.PanelWidth, Height: _settingsService.Current.PanelHeight)
                : GetPanelSize(panelSizePreset);

            var updated = _settingsService.Current.Clone();
            updated.IndicatorSide = GetSelectedSide();
            updated.DockEdge = updated.IndicatorSide;
            updated.IndicatorThickness = ThicknessSlider.Value;
            updated.IndicatorOffset = OffsetSlider.Value;
            updated.PanelWidth = panelSize.Width;
            updated.PanelHeight = panelSize.Height;
            updated.PanelSizePreset = panelSizePreset;
            updated.DisplayStrategy = GetSelectedDisplayStrategy();
            updated.ToggleHotkeyModifiers = GetSelectedComboValue(ToggleModifiersComboBox, "Ctrl+Alt");
            updated.ToggleHotkeyKey = GetSelectedComboValue(ToggleKeyComboBox, "T");
            updated.CopyAllHotkeyModifiers = GetSelectedComboValue(CopyAllModifiersComboBox, "Ctrl+Alt");
            updated.CopyAllHotkeyKey = GetSelectedComboValue(CopyAllKeyComboBox, "C");
            _settingsService.Save(updated);
        }

        private void InitializeHotkeyOptions()
        {
            var modifiers = new[] { "Ctrl+Alt", "Ctrl+Shift", "Alt+Shift", "Ctrl+Alt+Shift" };
            foreach (var modifier in modifiers)
            {
                ToggleModifiersComboBox.Items.Add(modifier);
                CopyAllModifiersComboBox.Items.Add(modifier);
            }

            for (var key = 'A'; key <= 'Z'; key++)
            {
                ToggleKeyComboBox.Items.Add(key.ToString());
                CopyAllKeyComboBox.Items.Add(key.ToString());
            }

            for (var key = 1; key <= 12; key++)
            {
                ToggleKeyComboBox.Items.Add($"F{key}");
                CopyAllKeyComboBox.Items.Add($"F{key}");
            }
        }

        private void OnHotkeySettingChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _isLoading ||
                ToggleModifiersComboBox.SelectedItem is null || ToggleKeyComboBox.SelectedItem is null ||
                CopyAllModifiersComboBox.SelectedItem is null || CopyAllKeyComboBox.SelectedItem is null)
            {
                return;
            }

            var toggleGesture = $"{ToggleModifiersComboBox.SelectedItem}+{ToggleKeyComboBox.SelectedItem}";
            var copyGesture = $"{CopyAllModifiersComboBox.SelectedItem}+{CopyAllKeyComboBox.SelectedItem}";
            if (string.Equals(toggleGesture, copyGesture, StringComparison.OrdinalIgnoreCase))
            {
                HotkeyStatusInfoBar.Severity = InfoBarSeverity.Error;
                HotkeyStatusInfoBar.Message = "两个功能不能使用同一组快捷键";
                return;
            }

            SaveCurrentSettings();
            UpdateHotkeyStatus();
        }

        private void UpdateHotkeyStatus()
        {
            if (HotkeyStatusInfoBar is null)
            {
                return;
            }

            var message = _settingsService.HotkeyStatusMessage;
            HotkeyStatusInfoBar.Message = message;
            HotkeyStatusInfoBar.Severity = message == "快捷键已启用"
                ? InfoBarSeverity.Success
                : InfoBarSeverity.Warning;
        }

        private static string GetSelectedComboValue(ComboBox comboBox, string fallback)
        {
            return comboBox.SelectedItem?.ToString() ?? fallback;
        }

        private static void SelectComboValue(ComboBox comboBox, string value)
        {
            comboBox.SelectedItem = value;
            if (comboBox.SelectedIndex < 0)
            {
                comboBox.SelectedIndex = 0;
            }
        }

        private void OnNavigationSelectionChanged(
            NavigationView sender,
            NavigationViewSelectionChangedEventArgs args)
        {
            if (AppearancePage is null || args.SelectedItemContainer?.Tag is not string page)
            {
                return;
            }

            AppearancePage.Visibility = page == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
            HotkeysPage.Visibility = page == "Hotkeys" ? Visibility.Visible : Visibility.Collapsed;
            StartupPage.Visibility = page == "Startup" ? Visibility.Visible : Visibility.Collapsed;
            UpdatesPage.Visibility = page == "Updates" ? Visibility.Visible : Visibility.Collapsed;
            if (page == "Hotkeys") UpdateHotkeyStatus();
        }

        private async void OnOpenStoreClicked(object sender, RoutedEventArgs e)
        {
            await Launcher.LaunchUriAsync(
                new Uri("ms-windows-store://pdp/?ProductId=9NV3DFQ8D914"));
        }

        private string GetSelectedDisplayStrategy()
        {
            return DisplayStrategyComboBox.SelectedItem is ComboBoxItem { Tag: string strategy }
                ? strategy
                : "Primary";
        }

        private void SelectDisplayStrategy(string strategy)
        {
            for (var index = 0; index < DisplayStrategyComboBox.Items.Count; index++)
            {
                if (DisplayStrategyComboBox.Items[index] is ComboBoxItem { Tag: string tag } && tag == strategy)
                {
                    DisplayStrategyComboBox.SelectedIndex = index;
                    return;
                }
            }

            DisplayStrategyComboBox.SelectedIndex = 0;
        }

        private async void OnStartupToggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _isLoading || _isUpdatingStartup)
            {
                return;
            }

            _isUpdatingStartup = true;
            try
            {
                var startupTask = await StartupTask.GetAsync("FileTrayStartup");
                if (StartupToggle.IsOn)
                {
                    if (startupTask.State == StartupTaskState.Disabled)
                    {
                        await startupTask.RequestEnableAsync();
                    }
                }
                else if (startupTask.State == StartupTaskState.Enabled)
                {
                    startupTask.Disable();
                }
            }
            catch
            {
                // The status refresh below reports unsupported configurations honestly.
            }
            finally
            {
                _isUpdatingStartup = false;
                await RefreshStartupStatusAsync();
            }
        }

        private async System.Threading.Tasks.Task RefreshStartupStatusAsync()
        {
            _isUpdatingStartup = true;
            try
            {
                var startupTask = await StartupTask.GetAsync("FileTrayStartup");
                StartupToggle.IsOn = startupTask.State == StartupTaskState.Enabled;
                StartupStatusText.Text = startupTask.State switch
                {
                    StartupTaskState.Enabled => "已启用",
                    StartupTaskState.Disabled => "已关闭",
                    StartupTaskState.DisabledByUser => "开机启动未被系统允许",
                    StartupTaskState.DisabledByPolicy => "开机启动未被系统允许",
                    _ => "当前系统不支持此方式"
                };
                StartupToggle.IsEnabled = startupTask.State is StartupTaskState.Enabled or StartupTaskState.Disabled;
            }
            catch
            {
                StartupToggle.IsOn = false;
                StartupToggle.IsEnabled = false;
                StartupStatusText.Text = "当前系统不支持此方式";
            }
            finally
            {
                _isUpdatingStartup = false;
            }
        }

        private string GetSelectedSide()
        {
            if (SideComboBox.SelectedItem is ComboBoxItem item &&
                item.Tag is string side)
            {
                return side;
            }

            return "Right";
        }

        private void SelectSide(string side)
        {
            for (var index = 0; index < SideComboBox.Items.Count; index++)
            {
                if (SideComboBox.Items[index] is ComboBoxItem item &&
                    item.Tag is string tag &&
                    tag == side)
                {
                    SideComboBox.SelectedIndex = index;
                    return;
                }
            }

            SideComboBox.SelectedIndex = 0;
        }

        private string GetSelectedPanelSizePreset()
        {
            if (PanelSizeComboBox.SelectedItem is ComboBoxItem item &&
                item.Tag is string preset)
            {
                return preset;
            }

            return "Standard";
        }

        private void SelectPanelSizePreset(string preset)
        {
            for (var index = 0; index < PanelSizeComboBox.Items.Count; index++)
            {
                if (PanelSizeComboBox.Items[index] is ComboBoxItem item &&
                    item.Tag is string tag &&
                    tag == preset)
                {
                    PanelSizeComboBox.SelectedIndex = index;
                    return;
                }
            }

            PanelSizeComboBox.SelectedIndex = 1;
        }

        private static (int Width, int Height) GetPanelSize(string preset)
        {
            return preset switch
            {
                "Compact" => (300, 480),
                "Relaxed" => (360, 640),
                _ => (320, 560)
            };
        }

        private void RestoreWindowBounds(AppSettings settings)
        {
            var workArea = GetPrimaryWorkArea();
            var minimumWidth = GetMinimumWindowWidthInPhysicalPixels();
            var minimumHeight = GetMinimumWindowHeightInPhysicalPixels();
            var width = Math.Clamp(settings.SettingsWindowWidth, minimumWidth, Math.Max(minimumWidth, workArea.Width));
            var height = Math.Clamp(settings.SettingsWindowHeight, minimumHeight, Math.Max(minimumHeight, workArea.Height));
            var defaultLeft = workArea.Left + Math.Max(0, (workArea.Width - width) / 2);
            var defaultTop = workArea.Top + Math.Max(0, (workArea.Height - height) / 2);
            var left = ClampRestoredOrigin(
                settings.SettingsWindowLeft,
                defaultLeft,
                workArea.Left,
                workArea.Right,
                width);
            var top = ClampRestoredOrigin(
                settings.SettingsWindowTop,
                defaultTop,
                workArea.Top,
                workArea.Bottom,
                height);

            _appWindow.MoveAndResize(new RectInt32(left, top, width, height));
            if (settings.SettingsWindowLeft != left ||
                settings.SettingsWindowTop != top ||
                settings.SettingsWindowWidth != width ||
                settings.SettingsWindowHeight != height)
            {
                SaveWindowBounds(left, top, width, height);
            }
        }

        private void SaveWindowBounds()
        {
            SaveWindowBounds(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                Math.Max(GetMinimumWindowWidthInPhysicalPixels(), _appWindow.Size.Width),
                Math.Max(GetMinimumWindowHeightInPhysicalPixels(), _appWindow.Size.Height));
        }

        private void SaveWindowBounds(int left, int top, int width, int height)
        {
            var minimumWidth = GetMinimumWindowWidthInPhysicalPixels();
            var minimumHeight = GetMinimumWindowHeightInPhysicalPixels();
            var updated = _settingsService.Current.Clone();
            updated.SettingsWindowLeft = left;
            updated.SettingsWindowTop = top;
            updated.SettingsWindowWidth = Math.Max(minimumWidth, width);
            updated.SettingsWindowHeight = Math.Max(minimumHeight, height);
            _settingsService.Save(updated);
        }

        private void OnSettingsContentLoaded(object sender, RoutedEventArgs e)
        {
            if (_entranceAnimationPlayed)
            {
                return;
            }

            _entranceAnimationPlayed = true;
            var visual = ElementCompositionPreview.GetElementVisual(SettingsContent);
            var compositor = visual.Compositor;
            visual.CenterPoint = new Vector3(
                (float)(SettingsContent.ActualWidth / 2),
                (float)(SettingsContent.ActualHeight / 2),
                0);
            visual.Opacity = 0;
            visual.Scale = new Vector3(0.98f, 0.98f, 1);

            var easing = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.1f, 0.9f),
                new Vector2(0.2f, 1.0f));
            var opacity = compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(1, 1, easing);
            opacity.Duration = TimeSpan.FromMilliseconds(180);
            var scale = compositor.CreateVector3KeyFrameAnimation();
            scale.InsertKeyFrame(1, Vector3.One, easing);
            scale.Duration = TimeSpan.FromMilliseconds(180);

            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            visual.StartAnimation(nameof(visual.Opacity), opacity);
            visual.StartAnimation(nameof(visual.Scale), scale);
            batch.End();
            batch.Completed += (_, _) =>
            {
                visual.StopAnimation(nameof(visual.Opacity));
                visual.StopAnimation(nameof(visual.Scale));
                visual.Opacity = 1;
                visual.Scale = Vector3.One;
            };
        }

        private static NativeRect GetPrimaryWorkArea()
        {
            if (SystemParametersInfo(SpiGetWorkArea, 0, out var workArea, 0))
            {
                return workArea;
            }

            return new NativeRect { Left = 0, Top = 0, Right = 1280, Bottom = 720 };
        }

        private nint WindowSubclassProc(
            nint hWnd,
            uint message,
            nuint wParam,
            nint lParam,
            nuint subclassId,
            nuint refData)
        {
            if (message == WmGetMinMaxInfo)
            {
                ApplyMinimumTrackSize(lParam);
                return 0;
            }

            return DefSubclassProc(hWnd, message, wParam, lParam);
        }

        private void ApplyMinimumTrackSize(nint lParam)
        {
            var minMaxInfo = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            minMaxInfo.MinimumTrackSize.X = EffectivePixelsToPhysicalPixels(MinimumWindowWidth);
            minMaxInfo.MinimumTrackSize.Y = EffectivePixelsToPhysicalPixels(MinimumWindowHeight);
            Marshal.StructureToPtr(minMaxInfo, lParam, false);
        }

        private int GetMinimumWindowWidthInPhysicalPixels()
        {
            return EffectivePixelsToPhysicalPixels(MinimumWindowWidth);
        }

        private int GetMinimumWindowHeightInPhysicalPixels()
        {
            return EffectivePixelsToPhysicalPixels(MinimumWindowHeight);
        }

        private int EffectivePixelsToPhysicalPixels(int effectivePixels)
        {
            var dpi = Math.Max(96, GetDpiForWindow(_windowHandle));
            return (int)Math.Ceiling(effectivePixels * (dpi / 96.0));
        }

        private static int ClampRestoredOrigin(
            int restoredOrigin,
            int defaultOrigin,
            int workAreaStart,
            int workAreaEnd,
            int size)
        {
            var maxOrigin = workAreaEnd - size;
            if (maxOrigin < workAreaStart)
            {
                return workAreaStart;
            }

            if (restoredOrigin < workAreaStart || restoredOrigin > maxOrigin)
            {
                return Math.Clamp(defaultOrigin, workAreaStart, maxOrigin);
            }

            return restoredOrigin;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinimumTrackSize;
            public NativePoint MaximumTrackSize;
        }

        private delegate nint SubclassProc(
            nint hWnd,
            uint message,
            nuint wParam,
            nint lParam,
            nuint subclassId,
            nuint refData);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(
            uint uiAction,
            uint uiParam,
            out NativeRect pvParam,
            uint fWinIni);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint hWnd);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool SetWindowSubclass(
            nint hWnd,
            SubclassProc pfnSubclass,
            nuint uIdSubclass,
            nuint dwRefData);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool RemoveWindowSubclass(
            nint hWnd,
            SubclassProc pfnSubclass,
            nuint uIdSubclass);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern nint DefSubclassProc(
            nint hWnd,
            uint uMsg,
            nuint wParam,
            nint lParam);
    }
}
