using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TrayDrop.Models
{
    public sealed class TrayItem : INotifyPropertyChanged
    {
        private bool _canMoveUp;
        private bool _canMoveDown;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string DisplayName { get; set; } = string.Empty;

        public string SourcePath { get; set; } = string.Empty;

        public string ItemTypeText { get; set; } = string.Empty;

        public string IconGlyph { get; set; } = "\uE8A5";

        public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

        public bool IsFolder { get; set; }

        public bool IsMissing { get; set; }

        public string AddedAtText => AddedAt.ToLocalTime().ToString("yyyy/M/d HH:mm");

        public bool CanMoveUp
        {
            get => _canMoveUp;
            set => SetField(ref _canMoveUp, value);
        }

        public bool CanMoveDown
        {
            get => _canMoveDown;
            set => SetField(ref _canMoveDown, value);
        }

        private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value))
            {
                return;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
