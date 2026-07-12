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
                PanelSizeComboBox is null)
            {
                return;
            }

            var panelSizePreset = GetSelectedPanelSizePreset();
            var panelSize = GetPanelSize(panelSizePreset);

            _settingsService.Save(new AppSettings
            {
                IndicatorSide = GetSelectedSide(),
                IndicatorLength = LengthSlider.Value,
                IndicatorThickness = ThicknessSlider.Value,
                IndicatorOpacity = OpacitySlider.Value,
                IndicatorOffset = OffsetSlider.Value,
                PanelWidth = panelSize.Width,
                PanelHeight = panelSize.Height,
                PanelSizePreset = panelSizePreset
            });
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

        private void ResizeWindow()
        {
            var windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(windowHandle);
            var appWindow = AppWindow.GetFromWindowId(windowId);
            appWindow.Resize(new SizeInt32(460, 680));
        }
    }
}
