using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Composition;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Reflection;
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
            LocalizationService.Apply(SettingsContent);
            _isInitialized = true;
            Title = LocalizationService.IsEnglish ? "TrayDrop Settings" : "TrayDrop 暂寄 设置";
            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);
            WindowIconService.Apply(_appWindow);
            _subclassProc = WindowSubclassProc;
            SetWindowSubclass(_windowHandle, _subclassProc, SettingsSubclassId, 0);
            RestoreWindowBounds(_settingsService.Current);
            LoadSettings(_settingsService.Current);
            AppVersionText.Text = GetAppVersionText();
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
            OffsetSlider.Value = settings.IndicatorOffset;
            SelectPanelSizePreset(settings.PanelSizePreset);
            SelectDisplayStrategy(settings.DisplayStrategy);
            ToggleHotkeyTextBox.Text = FormatGesture(settings.ToggleHotkeyModifiers, settings.ToggleHotkeyKey);
            CopyAllHotkeyTextBox.Text = FormatGesture(settings.CopyAllHotkeyModifiers, settings.CopyAllHotkeyKey);
            MonitorFileClipboardToggle.IsOn = settings.MonitorFileClipboard;
            CaptureHotkeyTextBox.Text = FormatGesture(settings.CaptureSelectionHotkeyModifiers, settings.CaptureSelectionHotkeyKey);
            CopyByIndexHotkeyTextBox.Text = FormatGesture(settings.CopyByIndexHotkeyModifiers, "1");
            LanWebDavToggle.IsOn = settings.EnableLanWebDav;
            LanWebDavPortTextBox.Text = settings.LanWebDavPort.ToString();
            LanWebDavPasswordTextBox.Text = settings.LanWebDavPassword;
            UpdateLanWebDavUi();
            UpdateClipboardMonitorUi();
            UpdateIndexHotkeyPreview(settings);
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
            updated.IndicatorOffset = OffsetSlider.Value;
            updated.PanelWidth = panelSize.Width;
            updated.PanelHeight = panelSize.Height;
            updated.PanelSizePreset = panelSizePreset;
            updated.DisplayStrategy = GetSelectedDisplayStrategy();
            updated.MonitorFileClipboard = MonitorFileClipboardToggle.IsOn;
            updated.EnableLanWebDav = LanWebDavToggle.IsOn;
            updated.LanWebDavPort = int.TryParse(LanWebDavPortTextBox.Text, out var port) ? port : 17880;
            updated.LanWebDavPassword = LanWebDavPasswordTextBox.Text;
            _settingsService.Save(updated);
        }

        private void OnLanWebDavToggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _isLoading)
            {
                return;
            }

            UpdateLanWebDavUi();
            SaveCurrentSettings();
        }

        private void UpdateLanWebDavUi()
        {
            if (LanWebDavPortTextBox is null || LanWebDavPasswordTextBox is null || LanWebDavHintText is null)
            {
                return;
            }

            var enabled = LanWebDavToggle.IsOn;
            LanWebDavPortTextBox.IsEnabled = enabled;
            LanWebDavPasswordTextBox.IsEnabled = enabled;
            LanWebDavHintText.Opacity = enabled ? 1 : 0.55;
        }

        private void OnHotkeyCaptureGotFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                textBox.SelectAll();
            }

            HotkeyStatusInfoBar.Severity = InfoBarSeverity.Informational;
            HotkeyStatusInfoBar.Message = LocalizationService.T("请直接按下想使用的组合键。");
        }

        private void OnHotkeyCaptureKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (!_isInitialized || _isLoading || sender is not TextBox textBox)
            {
                return;
            }

            e.Handled = true;
            if (IsModifierKey(e.Key))
            {
                return;
            }

            if (IsWindowsKeyDown())
            {
                HotkeyStatusInfoBar.Severity = InfoBarSeverity.Error;
                HotkeyStatusInfoBar.Message = LocalizationService.T("不支持 Windows 键组合，以免与系统快捷键冲突。");
                return;
            }

            var modifiers = GetPressedModifiers();
            if (string.IsNullOrEmpty(modifiers))
            {
                HotkeyStatusInfoBar.Severity = InfoBarSeverity.Error;
                HotkeyStatusInfoBar.Message = LocalizationService.T("请按住一个修饰键（Ctrl、Alt 或 Shift）后，再按字母或数字。");
                return;
            }

            if (textBox == CopyByIndexHotkeyTextBox && !TryGetIndexDigit(e.Key, out _))
            {
                HotkeyStatusInfoBar.Severity = InfoBarSeverity.Error;
                HotkeyStatusInfoBar.Message = LocalizationService.T("“按顺序复制”请按住修饰键后，再按数字 1 到 9。");
                return;
            }

            ApplyCapturedHotkey(textBox, modifiers, textBox == CopyByIndexHotkeyTextBox ? "1" : e.Key.ToString());
        }

        private void OnClipboardMonitorToggled(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _isLoading)
            {
                return;
            }

            UpdateClipboardMonitorUi();
            var updated = _settingsService.Current.Clone();
            updated.MonitorFileClipboard = MonitorFileClipboardToggle.IsOn;
            _settingsService.Save(updated);
            UpdateHotkeyStatus();
        }

        private void ApplyCapturedHotkey(TextBox textBox, string modifiers, string key)
        {
            var updated = _settingsService.Current.Clone();
            if (textBox == ToggleHotkeyTextBox)
            {
                updated.ToggleHotkeyModifiers = modifiers;
                updated.ToggleHotkeyKey = key;
            }
            else if (textBox == CopyAllHotkeyTextBox)
            {
                updated.CopyAllHotkeyModifiers = modifiers;
                updated.CopyAllHotkeyKey = key;
            }
            else if (textBox == CaptureHotkeyTextBox)
            {
                updated.CaptureSelectionHotkeyModifiers = modifiers;
                updated.CaptureSelectionHotkeyKey = key;
            }
            else if (textBox == CopyByIndexHotkeyTextBox)
            {
                updated.CopyByIndexHotkeyModifiers = modifiers;
            }

            if (!ValidateHotkeyRules(updated, out var validationMessage))
            {
                HotkeyStatusInfoBar.Severity = InfoBarSeverity.Error;
                HotkeyStatusInfoBar.Message = validationMessage;
                return;
            }

            _settingsService.Save(updated);
            LoadHotkeyCaptureFields(updated);
            UpdateIndexHotkeyPreview();
            UpdateHotkeyStatus();
        }

        private static bool ValidateHotkeyRules(AppSettings settings, out string message)
        {
            var gestures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var configuredGestures = new List<(string Name, string Gesture)>
            {
                (LocalizationService.T("显示或隐藏"), FormatGesture(settings.ToggleHotkeyModifiers, settings.ToggleHotkeyKey)),
                (LocalizationService.T("复制全部"), FormatGesture(settings.CopyAllHotkeyModifiers, settings.CopyAllHotkeyKey)),
                (LocalizationService.T("暂存选中项目"), FormatGesture(settings.CaptureSelectionHotkeyModifiers, settings.CaptureSelectionHotkeyKey))
            };

            for (var index = 1; index <= 9; index++)
            {
                configuredGestures.Add((
                    LocalizationService.F("复制第 {0} 项", index),
                    FormatGesture(settings.CopyByIndexHotkeyModifiers, index.ToString())));
            }

            foreach (var (name, gesture) in configuredGestures)
            {
                if (!gestures.Add(gesture))
                {
                    message = LocalizationService.F("“{0}”与另一项使用了相同的快捷键 {1}", name, gesture);
                    return false;
                }
            }

            message = string.Empty;
            return true;
        }

        private void UpdateClipboardMonitorUi()
        {
            if (CaptureSelectionHotkeyPanel is not null)
            {
                CaptureHotkeyTextBox.IsEnabled = !MonitorFileClipboardToggle.IsOn;
                CaptureSelectionHotkeyPanel.Opacity = MonitorFileClipboardToggle.IsOn ? 0.55 : 1;
            }
        }

        private void UpdateIndexHotkeyPreview(AppSettings? settings = null)
        {
            if (CopyByIndexPreviewText is null)
            {
                return;
            }

            var modifiers = (settings ?? _settingsService.Current).CopyByIndexHotkeyModifiers;
            CopyByIndexPreviewText.Text = LocalizationService.F("使用 {0}+1 到 {0}+9，复制当前托盘顺序中对应的项目。", modifiers);
        }

        private void UpdateHotkeyStatus()
        {
            if (HotkeyStatusInfoBar is null)
            {
                return;
            }

            var message = _settingsService.HotkeyStatusMessage;
            HotkeyStatusInfoBar.Message = message;
            HotkeyStatusInfoBar.Severity = message == LocalizationService.T("快捷键已启用")
                ? InfoBarSeverity.Success
                : InfoBarSeverity.Warning;
        }

        private void LoadHotkeyCaptureFields(AppSettings settings)
        {
            ToggleHotkeyTextBox.Text = FormatGesture(settings.ToggleHotkeyModifiers, settings.ToggleHotkeyKey);
            CopyAllHotkeyTextBox.Text = FormatGesture(settings.CopyAllHotkeyModifiers, settings.CopyAllHotkeyKey);
            CaptureHotkeyTextBox.Text = FormatGesture(settings.CaptureSelectionHotkeyModifiers, settings.CaptureSelectionHotkeyKey);
            CopyByIndexHotkeyTextBox.Text = FormatGesture(settings.CopyByIndexHotkeyModifiers, "1");
        }

        private static string FormatGesture(string modifiers, string key)
        {
            return $"{modifiers}+{FormatKey(key)}";
        }

        private static string FormatKey(string key)
        {
            return key switch
            {
                "Number0" => "0", "Number1" => "1", "Number2" => "2", "Number3" => "3", "Number4" => "4",
                "Number5" => "5", "Number6" => "6", "Number7" => "7", "Number8" => "8", "Number9" => "9",
                "OemPlus" => "+", "OemMinus" => "-", "Space" => LocalizationService.T("空格"), "Escape" => "Esc",
                _ => key
            };
        }

        private static bool IsModifierKey(VirtualKey key)
        {
            return key is VirtualKey.Control or VirtualKey.Shift or VirtualKey.Menu or VirtualKey.LeftWindows or VirtualKey.RightWindows;
        }

        private static string GetPressedModifiers()
        {
            var modifiers = new List<string>();
            if (IsKeyDown(0x11)) modifiers.Add("Ctrl");
            if (IsKeyDown(0x12)) modifiers.Add("Alt");
            if (IsKeyDown(0x10)) modifiers.Add("Shift");
            return string.Join('+', modifiers);
        }

        private static bool IsWindowsKeyDown() => IsKeyDown(0x5B) || IsKeyDown(0x5C);

        private static bool IsKeyDown(int virtualKey) => (GetKeyState(virtualKey) & 0x8000) != 0;

        private static bool TryGetIndexDigit(VirtualKey key, out int digit)
        {
            var value = (uint)key;
            if (value is >= 0x31 and <= 0x39)
            {
                digit = (int)(value - 0x30);
                return true;
            }

            digit = 0;
            return false;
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
            LanAccessPage.Visibility = page == "LanAccess" ? Visibility.Visible : Visibility.Collapsed;
            StartupPage.Visibility = page == "Startup" ? Visibility.Visible : Visibility.Collapsed;
            AboutPage.Visibility = page == "About" ? Visibility.Visible : Visibility.Collapsed;
            if (page == "Hotkeys") UpdateHotkeyStatus();
        }

        private async void OnOpenStoreClicked(object sender, RoutedEventArgs e)
        {
            await Launcher.LaunchUriAsync(
                new Uri("ms-windows-store://pdp/?ProductId=9NV3DFQ8D914"));
        }

        private static string GetAppVersionText()
        {
            try
            {
                var version = Package.Current.Id.Version;
            return LocalizationService.F("版本 {0}.{1}.{2}.{3}", version.Major, version.Minor, version.Build, version.Revision);
            }
            catch
            {
                var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version is null ? LocalizationService.T("版本未知") : LocalizationService.F("版本 {0}", version);
            }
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
                StartupTaskState.Enabled => LocalizationService.T("已启用"),
                StartupTaskState.Disabled => LocalizationService.T("已关闭"),
                StartupTaskState.DisabledByUser => LocalizationService.T("开机启动未被系统允许"),
                StartupTaskState.DisabledByPolicy => LocalizationService.T("开机启动未被系统允许"),
                _ => LocalizationService.T("当前系统不支持此方式")
                };
                StartupToggle.IsEnabled = startupTask.State is StartupTaskState.Enabled or StartupTaskState.Disabled;
            }
            catch
            {
                StartupToggle.IsOn = false;
                StartupToggle.IsEnabled = false;
                StartupStatusText.Text = LocalizationService.T("当前系统不支持此方式");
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
            // NavigationView realizes its menu items during loading; localize them after realization.
            LocalizationService.Apply(SettingsContent);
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

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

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
