using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Media;
using TrayDrop.Services;

namespace TrayDrop.Models
{
    public sealed class TrayItem : INotifyPropertyChanged
    {
        private bool _canMoveUp;
        private bool _canMoveDown;
        private bool _isMissing;
        private bool _isPinned;
        private bool _isSelected;
        private ImageSource? _thumbnailSource;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string DisplayName { get; set; } = string.Empty;

        public string SourcePath { get; set; } = string.Empty;

        public string ItemTypeText { get; set; } = string.Empty;

        public string IconGlyph { get; set; } = "\uE8A5";

        public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.Now;

        public int CustomOrderIndex { get; set; }

        public bool IsFolder { get; set; }

        public bool IsPinned
        {
            get => _isPinned;
            set
            {
                if (SetField(ref _isPinned, value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PinActionText)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanBeAutomaticallyCleaned)));
                }
            }
        }

        public string PinActionText => LocalizationService.T(IsPinned ? "取消固定" : "固定");

        // Automatic retention policies must always leave pinned items untouched.
        public bool CanBeAutomaticallyCleaned => !IsPinned;

        public bool IsMissing
        {
            get => _isMissing;
            set
            {
                if (SetField(ref _isMissing, value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MissingStatusText)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SourceOpacity)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayIconGlyph)));
                }
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (SetField(ref _isSelected, value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionActionText)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionOverlayOpacity)));
                }
            }
        }

        public string SelectionActionText => IsSelected ? LocalizationService.T("取消选择") : LocalizationService.T("选择");

        public ImageSource? ThumbnailSource
        {
            get => _thumbnailSource;
            set => SetField(ref _thumbnailSource, value);
        }

        public string DisplayIconGlyph => IsMissing ? "\uE783" : IconGlyph;

        public string MissingStatusText => IsMissing ? LocalizationService.T("源文件已移动或删除") : string.Empty;

        public bool IsGroupHeader => false;

        public bool IsItemRow => true;

        public double SourceOpacity => IsMissing ? 0.52 : 1.0;

        public double SelectionOverlayOpacity => IsSelected ? 0.10 : 0.0;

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
