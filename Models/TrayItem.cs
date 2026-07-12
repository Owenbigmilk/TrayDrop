using System;

namespace TrayDrop.Models
{
    public sealed class TrayItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string DisplayName { get; set; } = string.Empty;

        public string SourcePath { get; set; } = string.Empty;

        public string ItemTypeText { get; set; } = string.Empty;

        public string IconGlyph { get; set; } = "\uE8A5";

        public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

        public bool IsFolder { get; set; }

        public bool IsMissing { get; set; }

        public string AddedAtText => AddedAt.ToLocalTime().ToString("yyyy/M/d HH:mm");
    }
}
