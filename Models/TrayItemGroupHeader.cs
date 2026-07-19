namespace TrayDrop.Models
{
    public sealed class TrayItemGroupHeader
    {
        public TrayItemGroupHeader(string key, string title, int count, bool isExpanded)
        {
            Key = key;
            Title = title;
            Count = count;
            IsExpanded = isExpanded;
        }

        public string Key { get; }

        public string Title { get; }

        public int Count { get; }

        public bool IsExpanded { get; }

        public bool IsGroupHeader => true;

        public bool IsItemRow => false;

        public string ChevronGlyph => IsExpanded ? "\uE70D" : "\uE76C";
    }
}
