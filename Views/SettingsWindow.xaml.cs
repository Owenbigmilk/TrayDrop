using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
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

        public SettingsWindow(AppSettingsService settingsService)
        {
            _settingsService = settingsService;
            _isLoading = true;
            InitializeComponent();
            _isInitialized = true;
            Title = "设置";
            ResizeWindow();
            LoadSettings(_settingsService.Current);
        }

        private void LoadSettings(AppSettings settings)
        {
            _isLoading = true;

            SelectSide(settings.IndicatorSide);
            LengthSlider.Value = settings.IndicatorLength;
            ThicknessSlider.Value = settings.IndicatorThickness;
            OpacitySlider.Value = settings.IndicatorOpacity;
            OffsetSlider.Value = settings.IndicatorOffset;
            PanelWidthBox.Value = settings.PanelWidth;
            PanelHeightBox.Value = settings.PanelHeight;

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
            LoadSettings(defaults);
            _settingsService.Save(defaults);
        }

        private void SaveCurrentSettings()
        {
            if (SideComboBox is null ||
                LengthSlider is null ||
                ThicknessSlider is null ||
                OpacitySlider is null ||
                OffsetSlider is null ||
                PanelWidthBox is null ||
                PanelHeightBox is null)
            {
                return;
            }

            _settingsService.Save(new AppSettings
            {
                IndicatorSide = GetSelectedSide(),
                IndicatorLength = LengthSlider.Value,
                IndicatorThickness = ThicknessSlider.Value,
                IndicatorOpacity = OpacitySlider.Value,
                IndicatorOffset = OffsetSlider.Value,
                PanelWidth = ToIntOrDefault(PanelWidthBox.Value, _settingsService.Current.PanelWidth),
                PanelHeight = ToIntOrDefault(PanelHeightBox.Value, _settingsService.Current.PanelHeight)
            });
        }

        private static int ToIntOrDefault(double value, int fallback)
        {
            return double.IsNaN(value) ? fallback : (int)Math.Round(value);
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

        private void ResizeWindow()
        {
            var windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(windowHandle);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            appWindow.Resize(new SizeInt32(460, 680));
        }
    }
}
