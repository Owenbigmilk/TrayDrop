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
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop.Views
{
    public sealed partial class SettingsWindow : Window
    {
        private readonly AppSettingsService _settingsService;
        private bool _isLoading;
        private bool _isInitialized;
        private readonly AppWindow _appWindow;
        private bool _entranceAnimationPlayed;

        private const uint SpiGetWorkArea = 0x0030;
        private const int MinimumWindowWidth = 460;
        private const int MinimumWindowHeight = 640;

        public SettingsWindow(AppSettingsService settingsService)
        {
            _settingsService = settingsService;
            _isLoading = true;
            InitializeComponent();
            _isInitialized = true;
            Title = "设置";
            var windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);
            RestoreWindowBounds(_settingsService.Current);
            _appWindow.Changed += OnAppWindowChanged;
            LoadSettings(_settingsService.Current);
            Closed += (_, _) => SaveWindowBounds();
        }

        private void LoadSettings(AppSettings settings)
        {
            _isLoading = true;

            SelectSide(settings.IndicatorSide);
            ThicknessSlider.Value = settings.IndicatorThickness;
            OffsetSlider.Value = settings.IndicatorOffset;
            SelectPanelSizePreset(settings.PanelSizePreset);

            _isLoading = false;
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
            LoadSettings(defaults);
            _settingsService.Save(defaults);
        }

        private void SaveCurrentSettings()
        {
            if (SideComboBox is null ||
                ThicknessSlider is null ||
                OffsetSlider is null ||
                PanelSizeComboBox is null)
            {
                return;
            }

            var panelSizePreset = GetSelectedPanelSizePreset();
            var panelSize = GetPanelSize(panelSizePreset);

            var updated = _settingsService.Current.Clone();
            updated.IndicatorSide = GetSelectedSide();
            updated.IndicatorThickness = ThicknessSlider.Value;
            updated.IndicatorOffset = OffsetSlider.Value;
            updated.PanelWidth = panelSize.Width;
            updated.PanelHeight = panelSize.Height;
            updated.PanelSizePreset = panelSizePreset;
            _settingsService.Save(updated);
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
            var width = Math.Clamp(settings.SettingsWindowWidth, MinimumWindowWidth, Math.Max(MinimumWindowWidth, workArea.Width));
            var height = Math.Clamp(settings.SettingsWindowHeight, MinimumWindowHeight, Math.Max(MinimumWindowHeight, workArea.Height));
            var defaultLeft = workArea.Left + Math.Max(0, (workArea.Width - width) / 2);
            var defaultTop = workArea.Top + Math.Max(0, (workArea.Height - height) / 2);
            var left = settings.SettingsWindowLeft < workArea.Left ||
                       settings.SettingsWindowLeft + width > workArea.Right
                ? defaultLeft
                : settings.SettingsWindowLeft;
            var top = settings.SettingsWindowTop < workArea.Top ||
                      settings.SettingsWindowTop + height > workArea.Bottom
                ? defaultTop
                : settings.SettingsWindowTop;

            _appWindow.MoveAndResize(new RectInt32(left, top, width, height));
        }

        private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
        {
            if (!args.DidSizeChange ||
                (sender.Size.Width >= MinimumWindowWidth && sender.Size.Height >= MinimumWindowHeight))
            {
                return;
            }

            sender.Resize(new SizeInt32(
                Math.Max(MinimumWindowWidth, sender.Size.Width),
                Math.Max(MinimumWindowHeight, sender.Size.Height)));
        }

        private void SaveWindowBounds()
        {
            var updated = _settingsService.Current.Clone();
            updated.SettingsWindowLeft = _appWindow.Position.X;
            updated.SettingsWindowTop = _appWindow.Position.Y;
            updated.SettingsWindowWidth = _appWindow.Size.Width;
            updated.SettingsWindowHeight = _appWindow.Size.Height;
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

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(
            uint uiAction,
            uint uiParam,
            out NativeRect pvParam,
            uint fWinIni);
    }
}
