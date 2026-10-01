using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace TrayDrop.Services
{
    public static class LocalizationService
    {
        private static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TrayDrop 暂寄"] = "TrayDrop",
            ["欢迎使用 TrayDrop 暂寄"] = "Welcome to TrayDrop",
            ["设置"] = "Settings",
            ["外观"] = "Appearance", ["快捷键"] = "Keyboard shortcuts", ["局域网访问"] = "LAN access", ["自启动"] = "Startup", ["关于"] = "About",
            ["调整浮标和展开托盘的显示方式"] = "Adjust how the edge handle and expanded tray are displayed.",
            ["浮标位置"] = "Handle position", ["右侧"] = "Right", ["左侧"] = "Left", ["顶部"] = "Top",
            ["位置偏移"] = "Position offset", ["显示位置策略"] = "Display location", ["主显示器"] = "Primary display", ["鼠标所在显示器"] = "Display containing the pointer",
            ["展开面板大小"] = "Expanded tray size", ["紧凑"] = "Compact", ["标准"] = "Standard", ["宽松"] = "Relaxed", ["自定义（拖拽调整）"] = "Custom (resize by dragging)",
            ["通过浏览器和常见文件管理器安全访问暂存文件"] = "Access tray files securely in browsers and common file managers.",
            ["允许局域网通过浏览器或 WebDAV 访问暂存文件"] = "Allow LAN access to tray files through a browser or WebDAV", ["端口"] = "Port", ["访问密码"] = "Access password",
            ["同一局域网内使用 http://电脑局域网 IP:端口/tray/ 访问。浏览器可浏览和下载；文件管理器请选择 WebDAV，并使用任意用户名和上方密码。服务仅提供只读访问。"] = "On the same LAN, use http://computer-LAN-IP:port/tray/. Browsers can browse and download; in a file manager choose WebDAV, use any username, and enter the password above. The service is read-only.",
            ["恢复默认设置"] = "Restore defaults", ["快捷键在 TrayDrop 隐藏时也能使用"] = "Keyboard shortcuts work even when TrayDrop is hidden.",
            ["显示或隐藏托盘与浮标"] = "Show or hide the tray and handle", ["复制托盘全部内容"] = "Copy all tray items",
            ["点击后按下想要的组合键"] = "Click, then press the shortcut you want", ["自动将复制到系统剪贴板的文件加入托盘"] = "Automatically add files copied to the system clipboard", ["关闭"] = "Off", ["开启"] = "On",
            ["开启后，使用 Ctrl+C 复制文件时会自动暂存；TrayDrop 自己写入剪贴板的内容会被忽略。"] = "When enabled, files copied with Ctrl+C are added automatically. Content written by TrayDrop is ignored.",
            ["将文件资源管理器中的选中项目存入托盘"] = "Add selected File Explorer items to the tray", ["开启剪贴板监听后，此快捷键会暂停使用。"] = "This shortcut is disabled while clipboard monitoring is enabled.",
            ["按托盘顺序复制第 1–9 个项目"] = "Copy tray items 1–9 by position", ["点击后按下组合键和数字 1"] = "Click, then press a shortcut plus 1",
            ["点击输入框后，直接按下想使用的组合键。支持 Ctrl、Alt（左/右 Alt 均可）或 Shift 加字母/数字；不支持 Windows 键组合。"] = "Click a field and press the shortcut you want. Ctrl, Alt (left or right), or Shift plus a letter or number are supported; Windows-key combinations are not supported.",
            ["开机时自动启动 TrayDrop"] = "Start TrayDrop when you sign in", ["正在读取系统状态…"] = "Reading system status…",
            ["更新"] = "Updates", ["通过 Microsoft Store 获取正式版本和后续更新。"] = "Get the official release and future updates from Microsoft Store.", ["去 Microsoft Store 更新"] = "Update in Microsoft Store",
            ["搜索"] = "Search", ["筛选和排序"] = "Filter and sort", ["自定义顺序"] = "Custom order", ["最新在前"] = "Newest first", ["最早在前"] = "Oldest first", ["A 到 Z"] = "A to Z", ["按文件类型分组"] = "Group by file type", ["筛选文件类型"] = "Filter by file type",
            ["全部文件"] = "All files", ["图片"] = "Images", ["PDF"] = "PDF", ["文档"] = "Documents", ["音频"] = "Audio", ["视频"] = "Video", ["文件夹"] = "Folders", ["其他"] = "Other",
            ["更多操作"] = "More actions", ["删除所选项目"] = "Delete selected items", ["导出为 ZIP 压缩包"] = "Export as ZIP", ["导出到文件夹"] = "Export to folder",
            ["搜索 TrayDrop 中的文件"] = "Search files in TrayDrop", ["关闭搜索"] = "Close search", ["全选"] = "Select all", ["取消选择"] = "Clear selection", ["清除筛选"] = "Clear filter", ["清除搜索"] = "Clear search",
            ["无内容"] = "No items", ["将文件拖拽至此处以暂存至 TrayDrop"] = "Drag files here to keep them temporarily in TrayDrop.", ["展开或收起此文件类型"] = "Expand or collapse this file type",
            ["预览"] = "Preview", ["打开"] = "Open", ["打开所在位置"] = "Open file location", ["复制路径"] = "Copy path", ["固定"] = "Pin", ["取消固定"] = "Unpin", ["已固定到顶部"] = "Pinned to the top", ["已取消固定"] = "Unpinned", ["拖拽排序"] = "Drag to reorder", ["选择项目"] = "Select item", ["关闭预览"] = "Close preview",
            ["把文件拖到屏幕边缘的浮标，即可临时暂存。\n需要使用时，悬停打开托盘，再拖出到目标位置。"] = "Drag files to the edge handle to keep them temporarily.\nWhen needed, hover to open the tray and drag them to the destination.", ["开始探索"] = "Get started",
            ["显示 TrayDrop"] = "Show TrayDrop", ["隐藏 TrayDrop"] = "Hide TrayDrop", ["退出"] = "Exit",
            ["快捷键已启用"] = "Keyboard shortcuts are enabled", ["列表数据损坏，已自动重置"] = "Tray list data was corrupted and has been reset", ["部分暂存项目无法恢复"] = "Some tray items could not be restored", ["无法恢复暂存列表"] = "Unable to restore the tray list",
            ["选择"] = "Select", ["源文件已移动或删除"] = "Source file was moved or deleted", ["文件"] = "File",
            ["图片类"] = "Images", ["PDF 文档"] = "PDF documents", ["文档类"] = "Documents", ["表格类"] = "Spreadsheets", ["演示文稿"] = "Presentations", ["压缩包"] = "Archives", ["镜像文件"] = "Disk images", ["Windows 应用程序"] = "Windows applications", ["移动应用安装包"] = "Mobile app packages", ["代码与配置文件"] = "Code and configuration", ["数据库文件"] = "Database files", ["字体文件"] = "Fonts", ["设计与三维文件"] = "Design and 3D files", ["电子书"] = "E-books", ["音频类"] = "Audio", ["视频类"] = "Video", ["无扩展名文件"] = "Files without extensions", ["其他文件"] = "Other files",
            ["图像预览"] = "Image preview", ["文本预览"] = "Text preview", ["无法预览此文件"] = "This file cannot be previewed", ["暂不支持预览此类型"] = "Preview is not available for this file type", ["…内容已截断"] = "…content truncated"
            ,["请直接按下想使用的组合键。"] = "Press the shortcut you want to use.", ["不支持 Windows 键组合，以免与系统快捷键冲突。"] = "Windows-key combinations are not supported to avoid system shortcut conflicts.", ["请按住一个修饰键（Ctrl、Alt 或 Shift）后，再按字母或数字。"] = "Hold one modifier key (Ctrl, Alt, or Shift), then press a letter or number.", ["“按顺序复制”请按住修饰键后，再按数字 1 到 9。"] = "For copy by position, hold the modifier key and press a number from 1 to 9.",
            ["显示或隐藏"] = "Show or hide", ["复制全部"] = "Copy all", ["暂存选中项目"] = "Store selected items", ["复制第 {0} 项"] = "Copy item {0}", ["“{0}”与另一项使用了相同的快捷键 {1}"] = "“{0}” uses the same shortcut as another action: {1}", ["使用 {0}+1 到 {0}+9，复制当前托盘顺序中对应的项目。"] = "Use {0}+1 through {0}+9 to copy the corresponding tray item.", ["空格"] = "Space", ["版本 {0}.{1}.{2}.{3}"] = "Version {0}.{1}.{2}.{3}", ["版本 {0}"] = "Version {0}", ["版本未知"] = "Version unknown", ["已启用"] = "Enabled", ["已关闭"] = "Disabled", ["开机启动未被系统允许"] = "Startup is not permitted by the system", ["当前系统不支持此方式"] = "This startup method is not supported on this system",
            ["无法暂存这些项目"] = "Unable to add these items to the tray", ["松开放入 TrayDrop"] = "Release to add to TrayDrop", ["支持文件和文件夹"] = "Files and folders are supported", ["已暂存到 TrayDrop"] = "Added to TrayDrop", ["筛选或搜索时暂不支持拖拽排序"] = "Drag reordering is unavailable while filtering or searching", ["未找到匹配内容"] = "No matching items found", ["当前筛选和搜索没有交集"] = "The current filter and search have no matching items", ["换个关键词试试"] = "Try a different keyword", ["当前筛选无内容"] = "No items in this filter", ["清除筛选可查看全部文件"] = "Clear the filter to view all files", ["请先勾选要删除的项目"] = "Select items to delete first", ["无法复制路径"] = "Unable to copy path", ["无法打开此文件"] = "Unable to open this file", ["源项目不可用，已打开最近的现有文件夹"] = "Source item is unavailable; the nearest existing folder was opened", ["无法打开所在位置"] = "Unable to open file location",
            ["类型：{0}"] = "Type: {0}", ["路径：{0}"] = "Path: {0}", ["加入时间：{0}"] = "Added: {0}", ["拖出失败，请确认源文件仍然存在"] = "Drag out failed. Confirm that the source file still exists.", ["已选择 {0} 项，其中 {1} 项当前可见"] = "{0} items selected; {1} currently visible", ["已选择 {0} 项"] = "{0} items selected", ["当前筛选：{0}"] = "Filter: {0}", ["搜索：\"{0}\""] = "Search: \"{0}\"", ["CDF 文件"] = "CDF file", ["{0} 文件"] = "{0} file", ["托盘中没有可复制的内容"] = "There are no available items to copy", ["已复制 {0} 个项目"] = "Copied {0} items", ["无法复制托盘内容"] = "Unable to copy tray contents", ["ZIP 压缩包"] = "ZIP archive", ["ZIP 压缩包已创建"] = "ZIP archive created", ["创建 ZIP 压缩包失败"] = "Failed to create ZIP archive", ["TrayDrop 导出 {0}"] = "TrayDrop export {0}", ["已导出到 {0}"] = "Exported to {0}", ["导出到文件夹失败"] = "Failed to export to folder", ["项目"] = "Item", ["所选快捷键被其他程序占用，当前使用默认快捷键"] = "The selected shortcut is in use by another app; the default shortcut is active", ["快捷键被其他程序占用，暂时无法启用"] = "The shortcut is in use by another app and cannot be enabled", ["已从剪贴板暂存 {0} 个项目"] = "Added {0} items from the clipboard", ["未找到文件资源管理器中的选中文件"] = "No selected items were found in File Explorer", ["已暂存 {0} 个选中项目"] = "Added {0} selected items", ["选中项目已在托盘中"] = "Selected items are already in the tray", ["第 {0} 个项目已不可用"] = "Item {0} is unavailable", ["已复制第 {0} 个项目"] = "Copied item {0}", ["无法复制该项目"] = "Unable to copy this item", ["已从托盘删除 {0} 个项目"] = "Removed {0} items from the tray"
        };

        public static bool IsEnglish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase);

        public static string T(string text) => IsEnglish && English.TryGetValue(text, out var translated) ? translated : text;

        public static string F(string format, params object[] values) => string.Format(CultureInfo.CurrentCulture, T(format), values);

        public static void Apply(FrameworkElement root)
        {
            if (!IsEnglish) return;
            ApplyElement(root);
        }

        private static void ApplyElement(DependencyObject element)
        {
            if (element is FrameworkElement frameworkElement)
            {
                var toolTip = ToolTipService.GetToolTip(frameworkElement);
                if (toolTip is string text) ToolTipService.SetToolTip(frameworkElement, T(text));
                var automationName = AutomationProperties.GetName(frameworkElement);
                if (!string.IsNullOrWhiteSpace(automationName)) AutomationProperties.SetName(frameworkElement, T(automationName));
                LocalizeFlyout(frameworkElement.ContextFlyout);
            }

            switch (element)
            {
                case TextBlock textBlock: textBlock.Text = T(textBlock.Text); break;
                case Button button:
                    button.Content = TranslateContent(button.Content);
                    LocalizeFlyout(button.Flyout);
                    break;
                case ToggleSwitch toggleSwitch:
                    toggleSwitch.Header = TranslateContent(toggleSwitch.Header);
                    toggleSwitch.OnContent = TranslateContent(toggleSwitch.OnContent);
                    toggleSwitch.OffContent = TranslateContent(toggleSwitch.OffContent);
                    break;
                case ComboBoxItem comboBoxItem: comboBoxItem.Content = TranslateContent(comboBoxItem.Content); break;
                case NavigationViewItem navigationItem: navigationItem.Content = TranslateContent(navigationItem.Content); break;
                case AutoSuggestBox searchBox: searchBox.PlaceholderText = T(searchBox.PlaceholderText); break;
                case TextBox textBox:
                    textBox.PlaceholderText = T(textBox.PlaceholderText);
                    textBox.Header = TranslateContent(textBox.Header);
                    break;
            }

            var count = VisualTreeHelper.GetChildrenCount(element);
            for (var index = 0; index < count; index++) ApplyElement(VisualTreeHelper.GetChild(element, index));
        }

        private static object? TranslateContent(object? content) => content is string text ? T(text) : content;

        private static void LocalizeFlyout(FlyoutBase? flyout)
        {
            if (flyout is not MenuFlyout menuFlyout) return;
            foreach (var item in menuFlyout.Items) LocalizeMenuItem(item);
        }

        private static void LocalizeMenuItem(MenuFlyoutItemBase item)
        {
            switch (item)
            {
                case MenuFlyoutItem menuItem: menuItem.Text = T(menuItem.Text); break;
                case MenuFlyoutSubItem subItem:
                    subItem.Text = T(subItem.Text);
                    foreach (var child in subItem.Items) LocalizeMenuItem(child);
                    break;
            }
        }
    }
}
