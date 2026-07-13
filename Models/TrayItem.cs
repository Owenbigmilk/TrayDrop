using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TrayDrop.Models
{
    public sealed class TrayItem : INotifyPropertyChanged
    {
        private bool _canMoveUp;
        private bool _canMoveDown;
        private bool _isMissing;
        private bool _isSelected;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string DisplayName { get; set; } = string.Empty;

        public string SourcePath { get; set; } = string.Empty;

        public string ItemTypeText { get; set; } = string.Empty;

        public string IconGlyph { get; set; } = "\uE8A5";

        public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

        public bool IsFolder { get; set; }

        public bool IsMissing
        {
            get => _isMissing;
            set => SetField(ref _isMissing, value);
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (SetField(ref _isSelected, value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionActionText)));
                }
            }
        }

        public string SelectionActionText => IsSelected ? "取消选择" : "选择";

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

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value))
            {
                return false;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }
    }
}
