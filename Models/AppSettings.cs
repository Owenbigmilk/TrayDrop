namespace TrayDrop.Models
{
    public sealed class AppSettings
    {
        public string IndicatorSide { get; set; } = "Right";

        public double IndicatorLength { get; set; } = 168;

        public double IndicatorThickness { get; set; } = 12;

        public double IndicatorOpacity { get; set; } = 0.56;

        public double IndicatorOffset { get; set; } = 0.5;

        public int PanelWidth { get; set; } = 320;

        public int PanelHeight { get; set; } = 560;

        public string PanelSizePreset { get; set; } = "Standard";

        public AppSettings Clone()
        {
            return new AppSettings
            {
                IndicatorSide = IndicatorSide,
                IndicatorLength = IndicatorLength,
                IndicatorThickness = IndicatorThickness,
                IndicatorOpacity = IndicatorOpacity,
                IndicatorOffset = IndicatorOffset,
                PanelWidth = PanelWidth,
                PanelHeight = PanelHeight,
                PanelSizePreset = PanelSizePreset
            };
        }
    }
}
