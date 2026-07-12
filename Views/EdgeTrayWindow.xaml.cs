using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using WinRT.Interop;
using TrayDrop.Models;
using TrayDrop.Services;

namespace TrayDrop.Views
{
    public sealed partial class EdgeTrayWindow : Window
    {
        private const int DefaultExpandedWidth = 320;
        private const int DefaultExpandedHeight = 560;
        private const int MinExpandedWidth = 260;
        private const int MinExpandedHeight = 360;
        private const int RightInset = 10;
        private const int ResizeBorderThickness = 8;
        private const int CollapsedHitPaddingAlongEdge = 20;
        private const int CollapsedHitPaddingAcrossEdge = 16;
        private const int ExpandDurationMs = 230;
        private const int CollapseDurationMs = 170;

        private const int GwlExStyle = -20;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwcpDoNotRound = 1;
        private const int WmNcHitTest = 0x0084;
        private const int WmGetMinMaxInfo = 0x0024;
        private const int WmEnterSizeMove = 0x0231;
        private const int WmExitSizeMove = 0x0232;
        private const int HtClient = 1;
        private const int HtLeft = 10;
        private const int HtRight = 11;
        private const int HtTop = 12;
        private const int HtTopLeft = 13;
        private const int HtTopRight = 14;
        private const int HtBottom = 15;
        private const int HtBottomLeft = 16;
        private const int HtBottomRight = 17;
        private const int SwpNoMove = 0x0002;
        private const int SwpNoSize = 0x0001;
        private const int SwpNoActivate = 0x0010;
        private const int SwpShowWindow = 0x0040;
        private const long WsExToolWindow = 0x00000080L;
        private const long WsExAppWindow = 0x00040000L;
        private const long HwndTopmostValue = -1;

        private static readonly nint HwndTopmost = new(HwndTopmostValue);
        private static readonly nuint ResizeSubclassId = 2;

        private readonly AppWindow _appWindow;
        private readonly AppSettingsService _settingsService;
        private readonly ObservableCollection<TrayItem> _trayItems = new();
        private readonly ObservableCollection<TrayItem> _visibleTrayItems = new();
        private readonly nint _windowHandle;
        private readonly DispatcherTimer _animationTimer;
        private readonly DispatcherTimer _dragLeaveTimer;
        private readonly DispatcherTimer _dropConfirmationTimer;
        private readonly SubclassProc _subclassProc;
        private DateTimeOffset _animationStartedAt;
        private RectInt32 _animationFrom;
        private RectInt32 _animationTo;
        private bool _isExpanded;
        private bool _isExpanding;
        private bool _isExternalDragActive;
        private bool _isDraggingPositionHandle;
        private bool _isInternalReorderInProgress;
        private string _sortMode = "Custom";
        private string _filterMode = "All";
        private int _expandedWidth = DefaultExpandedWidth;
        private int _expandedHeight = DefaultExpandedHeight;
        private AppSettings _settings;

        public event EventHandler? SurfacePointerEntered;
        public event EventHandler? SurfacePointerExited;
        public event EventHandler? TrayFlyoutOpened;
        public event EventHandler? TrayFlyoutClosed;
        public event EventHandler? ExternalDragStarted;
        public event EventHandler? ExternalDragEnded;
        public event EventHandler? InternalReorderStarted;
        public event EventHandler? InternalReorderEnded;
        public event EventHandler? SettingsRequested;

        public EdgeTrayWindow(AppSettingsService settingsService)
        {
            InitializeComponent();
            _settingsService = settingsService;
            _settings = _settingsService.Current.Clone();
            _expandedWidth = _settings.PanelWidth;
            _expandedHeight = _settings.PanelHeight;
            TrayItemsList.ItemsSource = _visibleTrayItems;

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(null);

            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);

            ConfigurePresenter();
            HideFromTaskbar();
            DisableWindowCornerFrame();
            ApplyCollapsedHandleVisualState(moveWindow: true);
            SetAlwaysOnTop();

            _subclassProc = WindowSubclassProc;
            SetWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId, 0);
            Closed += (_, _) => RemoveWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId);

            SurfaceRoot.PointerEntered += (_, _) => SurfacePointerEntered?.Invoke(this, EventArgs.Empty);
            SurfaceRoot.PointerExited += (_, _) => SurfacePointerExited?.Invoke(this, EventArgs.Empty);
            SurfaceRoot.DragEnter += OnExternalDragEnter;
            SurfaceRoot.DragOver += OnExternalDragOver;
            SurfaceRoot.DragLeave += OnExternalDragLeave;
            SurfaceRoot.Drop += OnExternalDrop;
            PositionHandle.PointerPressed += OnPositionHandlePointerPressed;
            PositionHandle.PointerMoved += OnPositionHandlePointerMoved;
            PositionHandle.PointerReleased += OnPositionHandlePointerReleased;
            PositionHandle.PointerCanceled += OnPositionHandlePointerReleased;
            _settingsService.SettingsChanged += OnSettingsChanged;

            _animationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _animationTimer.Tick += OnAnimationTick;

            _dragLeaveTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(250)
            };
            _dragLeaveTimer.Tick += (_, _) => CompleteExternalDrag();

            _dropConfirmationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1300)
            };
            _dropConfirmationTimer.Tick += (_, _) =>
            {
                _dropConfirmationTimer.Stop();
                ShowNormalState();
            };
        }

        public void ShowSurface()
        {
            Activate();
            SetAlwaysOnTop();
        }

        public void Expand()
        {
            if (_isExpanded && !_animationTimer.IsEnabled)
            {
                return;
            }

            var target = GetExpandedBounds();
            StartMorph(_appWindow.Position, _appWindow.Size, target, expanding: true);
        }

        public void Collapse()
        {
            if (!_isExpanded && !_animationTimer.IsEnabled)
            {
                return;
            }

            if (_isExpanded && !_isInternalReorderInProgress && !_isDraggingPositionHandle)
            {
                _expandedWidth = Math.Max(MinExpandedWidth, _appWindow.Size.Width);
                _expandedHeight = Math.Max(MinExpandedHeight, _appWindow.Size.Height);
            }

            var target = GetCollapsedBounds();
            StartMorph(_appWindow.Position, _appWindow.Size, target, expanding: false);
        }

        private void StartMorph(PointInt32 fromPosition, SizeInt32 fromSize, RectInt32 target, bool expanding)
        {
            _animationTimer.Stop();
            _animationStartedAt = DateTimeOffset.Now;
            _animationFrom = new RectInt32(fromPosition.X, fromPosition.Y, fromSize.Width, fromSize.Height);
            _animationTo = target;
            _isExpanding = expanding;

            if (expanding)
            {
                _isExpanded = true;
                ExpandedPanel.Visibility = Visibility.Visible;
                ExpandedPanel.Opacity = 0;
                SurfaceRoot.Opacity = 1;
            }

            _animationTimer.Start();
        }

        private void OnAnimationTick(object? sender, object e)
        {
            var duration = _isExpanding ? ExpandDurationMs : CollapseDurationMs;
            var elapsed = (DateTimeOffset.Now - _animationStartedAt).TotalMilliseconds;
            var rawProgress = Math.Clamp(elapsed / duration, 0, 1);
            var progress = EaseOutCubic(rawProgress);

            var current = new RectInt32(
                Lerp(_animationFrom.X, _animationTo.X, progress),
                Lerp(_animationFrom.Y, _animationTo.Y, progress),
                Lerp(_animationFrom.Width, _animationTo.Width, progress),
                Lerp(_animationFrom.Height, _animationTo.Height, progress));

            _appWindow.MoveAndResize(current);

            var expandedOpacity = _isExpanding ? progress : 1 - progress;
            ExpandedPanel.Opacity = expandedOpacity;
            CollapsedHandle.Opacity = Math.Max(0, _settings.IndicatorOpacity * (1 - expandedOpacity));
            ExpandedPanel.CornerRadius = new CornerRadius(Lerp(7, 28, expandedOpacity));

            if (rawProgress >= 1)
            {
                _animationTimer.Stop();
                _appWindow.MoveAndResize(_animationTo);
                _isExpanded = _isExpanding;
                if (_isExpanding)
                {
                    EnsureExpandedVisualState();
                }
                else
                {
                    ApplyCollapsedHandleVisualState(moveWindow: true);
                }
            }
        }

        private RectInt32 GetExpandedBounds()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var width = Math.Max(MinExpandedWidth, _expandedWidth);
            var height = Math.Max(MinExpandedHeight, _expandedHeight);

            var x = _settings.IndicatorSide switch
            {
                "Left" => RightInset,
                "Top" => Lerp(0, Math.Max(0, screenWidth - width), _settings.IndicatorOffset),
                _ => Math.Max(0, screenWidth - width - RightInset)
            };

            var y = _settings.IndicatorSide switch
            {
                "Top" => RightInset,
                _ => Lerp(0, Math.Max(0, screenHeight - height), _settings.IndicatorOffset)
            };

            return new RectInt32(x, y, width, height);
        }

        private RectInt32 GetCollapsedBounds()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var visibleLength = GetCollapsedVisibleLength();
            var visibleThickness = GetCollapsedVisibleThickness();
            var hitThickness = GetCollapsedHitThickness(visibleThickness);
            var hitLength = GetCollapsedHitLength(visibleLength);

            if (_settings.IndicatorSide == "Top")
            {
                var visibleX = Lerp(0, Math.Max(0, screenWidth - visibleLength), _settings.IndicatorOffset);
                var x = ClampToScreen(visibleX - ((hitLength - visibleLength) / 2), screenWidth - hitLength);
                return new RectInt32(x, 0, hitLength, hitThickness);
            }

            var visibleY = Lerp(0, Math.Max(0, screenHeight - visibleLength), _settings.IndicatorOffset);
            var y = ClampToScreen(visibleY - ((hitLength - visibleLength) / 2), screenHeight - hitLength);
            var xPosition = _settings.IndicatorSide == "Left"
                ? 0
                : Math.Max(0, screenWidth - hitThickness);

            return new RectInt32(xPosition, y, hitThickness, hitLength);
        }

        private void MoveToCollapsedBounds()
        {
            _appWindow.MoveAndResize(GetCollapsedBounds());
            EnsureCollapsedVisualState();
        }

        private static int GetCollapsedHitThickness(int visibleThickness)
        {
            return Math.Max(28, visibleThickness + CollapsedHitPaddingAcrossEdge);
        }

        private static int GetCollapsedHitLength(int visibleLength)
        {
            return Math.Max(80, visibleLength + CollapsedHitPaddingAlongEdge);
        }

        private int GetCollapsedVisibleLength()
        {
            return (int)Math.Round(Math.Clamp(_settings.IndicatorLength, 60, 260));
        }

        private int GetCollapsedVisibleThickness()
        {
            return (int)Math.Round(Math.Clamp(_settings.IndicatorThickness, 3, 32));
        }

        private static int ClampToScreen(int value, int max)
        {
            return Math.Clamp(value, 0, Math.Max(0, max));
        }

        private void ApplySettingsToVisuals()
        {
            _settings = _settingsService.Current.Clone();
            _expandedWidth = _settings.PanelWidth;
            _expandedHeight = _settings.PanelHeight;

            CollapsedHandle.Width = _settings.IndicatorSide == "Top"
                ? GetCollapsedVisibleLength()
                : GetCollapsedVisibleThickness();
            CollapsedHandle.Height = _settings.IndicatorSide == "Top"
                ? GetCollapsedVisibleThickness()
                : GetCollapsedVisibleLength();
            CollapsedHandle.Opacity = _settings.IndicatorOpacity;
            CollapsedHandle.HorizontalAlignment = _settings.IndicatorSide == "Left"
                ? HorizontalAlignment.Left
                : _settings.IndicatorSide == "Right"
                    ? HorizontalAlignment.Right
                    : HorizontalAlignment.Center;
            CollapsedHandle.VerticalAlignment = _settings.IndicatorSide == "Top"
                ? VerticalAlignment.Top
                : VerticalAlignment.Center;
        }

        private void ApplyCollapsedHandleVisualState(bool moveWindow)
        {
            _animationTimer?.Stop();
            _isExpanded = false;
            _isExpanding = false;
            _isExternalDragActive = false;
            ApplySettingsToVisuals();

            SurfaceRoot.Opacity = 1;
            ExpandedPanel.Opacity = 0;
            ExpandedPanel.Visibility = Visibility.Collapsed;
            ExpandedPanel.CornerRadius = new CornerRadius(28);
            DropStateTint.Opacity = 0;
            CollapsedHandle.Visibility = Visibility.Visible;
            CollapsedHandle.CornerRadius = new CornerRadius(Math.Max(2, GetCollapsedVisibleThickness() / 2.0));
            CollapsedHandle.Opacity = _settings.IndicatorOpacity;

            if (moveWindow)
            {
                _appWindow.MoveAndResize(GetCollapsedBounds());
            }

            ShowNormalState();
        }

        private void OnSettingsChanged(object? sender, AppSettings settings)
        {
            _settings = settings.Clone();
            ApplySettingsToVisuals();

            if (_isExpanded)
            {
                _appWindow.MoveAndResize(GetExpandedBounds());
                EnsureExpandedVisualState();
            }
            else
            {
                ApplyCollapsedHandleVisualState(moveWindow: true);
            }
        }

        private static double EaseOutCubic(double value)
        {
            return 1 - Math.Pow(1 - value, 3);
        }

        private static int Lerp(int from, int to, double progress)
        {
            return (int)Math.Round(from + ((to - from) * progress));
        }

        private static double Lerp(double from, double to, double progress)
        {
            return from + ((to - from) * progress);
        }

        private void ConfigurePresenter()
        {
            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.IsResizable = true;
            }
        }

        private void SetAlwaysOnTop()
        {
            SetWindowPos(
                _windowHandle,
                HwndTopmost,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow);
        }

        private void HideFromTaskbar()
        {
            var extendedStyle = GetWindowLongPtr(_windowHandle, GwlExStyle).ToInt64();
            extendedStyle &= ~WsExAppWindow;
            extendedStyle |= WsExToolWindow;
            SetWindowLongPtr(_windowHandle, GwlExStyle, new nint(extendedStyle));
        }

        private void DisableWindowCornerFrame()
        {
            var cornerPreference = DwmwcpDoNotRound;
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaWindowCornerPreference,
                ref cornerPreference,
                sizeof(int));
        }

        private void OnTrayFlyoutOpened(object sender, object e)
        {
            TrayFlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        private void OnTrayFlyoutClosed(object sender, object e)
        {
            TrayFlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        private void OnPositionHandlePointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            _isDraggingPositionHandle = true;
            PositionHandle.CapturePointer(e.Pointer);
            _animationTimer.Stop();
            if (_isExpanded)
            {
                EnsureExpandedVisualState();
            }

            e.Handled = true;
        }

        private void OnPositionHandlePointerMoved(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isDraggingPositionHandle)
            {
                return;
            }

            if (!GetCursorPos(out var cursor))
            {
                return;
            }

            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var width = _isExpanded ? _appWindow.Size.Width : GetCollapsedBounds().Width;
            var height = _isExpanded ? _appWindow.Size.Height : GetCollapsedBounds().Height;

            var offset = _settings.IndicatorSide == "Top"
                ? (cursor.X - (width / 2.0)) / Math.Max(1, screenWidth - width)
                : (cursor.Y - (height / 2.0)) / Math.Max(1, screenHeight - height);

            var updated = _settings.Clone();
            updated.IndicatorOffset = Math.Clamp(offset, 0, 1);
            _settings = updated;
            _appWindow.MoveAndResize(_isExpanded ? GetExpandedBounds() : GetCollapsedBounds());
            EnsureExpandedVisualState();
            e.Handled = true;
        }

        private void OnPositionHandlePointerReleased(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isDraggingPositionHandle)
            {
                return;
            }

            _isDraggingPositionHandle = false;
            PositionHandle.ReleasePointerCapture(e.Pointer);
            _settingsService.Save(_settings);
            EnsureExpandedVisualState();
            e.Handled = true;
        }

        private void OnExternalDragEnter(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress)
            {
                e.Handled = true;
                return;
            }

            if (!HasStorageItems(e))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            e.AcceptedOperation = DataPackageOperation.Copy;
            _dragLeaveTimer.Stop();
            _dropConfirmationTimer.Stop();

            if (!_isExternalDragActive)
            {
                _isExternalDragActive = true;
                ExternalDragStarted?.Invoke(this, EventArgs.Empty);
            }

            Expand();
            ShowDragOverState();
        }

        private void OnExternalDragOver(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress)
            {
                e.Handled = true;
                return;
            }

            if (!HasStorageItems(e))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            e.AcceptedOperation = DataPackageOperation.Copy;
            _dragLeaveTimer.Stop();
            ShowDragOverState();
        }

        private void OnExternalDragLeave(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress)
            {
                e.Handled = true;
                return;
            }

            _dragLeaveTimer.Stop();
            _dragLeaveTimer.Start();
        }

        private async void OnExternalDrop(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress)
            {
                e.Handled = true;
                return;
            }

            _dragLeaveTimer.Stop();

            if (HasStorageItems(e))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                await AddDroppedItemsAsync(e);
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
                ShowNormalState();
            }

            EndExternalDrag();
        }

        private async Task AddDroppedItemsAsync(DragEventArgs e)
        {
            try
            {
                var storageItems = await e.DataView.GetStorageItemsAsync();
                var addedCount = 0;

                foreach (var storageItem in storageItems)
                {
                    var sourcePath = storageItem.Path;
                    if (string.IsNullOrWhiteSpace(sourcePath) ||
                        _trayItems.Any(item => string.Equals(item.SourcePath, sourcePath, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    var isFolder = storageItem is StorageFolder;
                    _trayItems.Add(new TrayItem
                    {
                        DisplayName = storageItem.Name,
                        SourcePath = sourcePath,
                        IsFolder = isFolder,
                        ItemTypeText = isFolder ? "文件夹" : "文件",
                        IconGlyph = isFolder ? "\uE8B7" : GetFileGlyph(sourcePath),
                        AddedAt = DateTimeOffset.Now,
                        IsMissing = false
                    });
                    addedCount++;
                }

                ApplyCurrentSort();
                UpdateItemsView();

                if (addedCount > 0)
                {
                    ShowDropReceivedState();
                }
                else
                {
                    ShowNormalState();
                }
            }
            catch
            {
                ShowNormalState();
            }
        }

        private static string GetFileGlyph(string path)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            return extension switch
            {
                ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" => "\uEB9F",
                ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" => "\uEC4F",
                ".pdf" => "\uE8A5",
                _ => "\uE8A5"
            };
        }

        private static bool HasStorageItems(DragEventArgs e)
        {
            return e.DataView.Contains(StandardDataFormats.StorageItems);
        }

        private void CompleteExternalDrag()
        {
            _dragLeaveTimer.Stop();
            ShowNormalState();
            EndExternalDrag();
            if (!_isExpanded)
            {
                ApplyCollapsedHandleVisualState(moveWindow: true);
            }
        }

        private void EndExternalDrag()
        {
            if (!_isExternalDragActive)
            {
                return;
            }

            _isExternalDragActive = false;
            ExternalDragEnded?.Invoke(this, EventArgs.Empty);
        }

        private void ShowNormalState()
        {
            StateTitle.Text = "无内容";
            StateSubtitle.Text = "将文件拖拽至此处以暂存至 FileTray";
            StateIcon.Glyph = "\uE8B7";
            DropStateTint.Opacity = 0;
            StateIconSurface.Opacity = 1;
            UpdateItemsView();
        }

        private void ShowDragOverState()
        {
            EmptyStateContainer.Visibility = Visibility.Visible;
            ItemsContainer.Visibility = Visibility.Collapsed;
            StateTitle.Text = "松开放入 FileTray";
            StateSubtitle.Text = "支持文件和文件夹";
            StateIcon.Glyph = "\uE898";
            DropStateTint.Opacity = 0.08;
            StateIconSurface.Opacity = 1;
        }

        private void ShowDropReceivedState()
        {
            StateTitle.Text = "已暂存到 FileTray";
            StateSubtitle.Text = string.Empty;
            StateIcon.Glyph = "\uE73E";
            DropStateTint.Opacity = 0.06;
            StateIconSurface.Opacity = 0.92;
            _dropConfirmationTimer.Stop();
            _dropConfirmationTimer.Start();
        }

        private void UpdateItemsView()
        {
            RefreshVisibleItems();
            var hasItems = _trayItems.Count > 0;
            EmptyStateContainer.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
            ItemsContainer.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
            FilterStatusChip.Visibility = _filterMode == "All" || !hasItems
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void OnClearItemsClicked(object sender, RoutedEventArgs e)
        {
            _trayItems.Clear();
            ShowNormalState();
        }

        private void OnRemoveItemClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string id })
            {
                var item = _trayItems.FirstOrDefault(candidate => candidate.Id == id);
                if (item is not null)
                {
                    _trayItems.Remove(item);
                    ShowNormalState();
                }
            }
        }

        private void OnPreviewItemClicked(object sender, RoutedEventArgs e)
        {
            // Preview will become a real detail surface in a later sprint.
        }

        private void OnCopyPathClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is null || string.IsNullOrWhiteSpace(item.SourcePath))
            {
                return;
            }

            var dataPackage = new DataPackage();
            dataPackage.SetText(item.SourcePath);
            Clipboard.SetContent(dataPackage);
            Clipboard.Flush();
        }

        private void OnOpenLocationClicked(object sender, RoutedEventArgs e)
        {
            // Opening Explorer is intentionally deferred until item actions are hardened.
        }

        private void OnTrayItemClicked(object sender, ItemClickEventArgs e)
        {
            // Single-click is reserved for future preview. It should not open files.
        }

        private void OnTrayItemsDragStarting(object sender, DragItemsStartingEventArgs e)
        {
            _sortMode = "Custom";
            _isInternalReorderInProgress = true;
            _dragLeaveTimer.Stop();
            EndExternalDrag();
            ShowNormalState();
            InternalReorderStarted?.Invoke(this, EventArgs.Empty);
        }

        private void OnTrayItemsDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            CommitVisibleOrderToMaster();
            _isInternalReorderInProgress = false;
            InternalReorderEnded?.Invoke(this, EventArgs.Empty);
        }

        private TrayItem? GetItemFromSender(object sender)
        {
            if (sender is not FrameworkElement { Tag: string id })
            {
                return null;
            }

            return _trayItems.FirstOrDefault(candidate => candidate.Id == id);
        }

        private void OnCustomOrderClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Custom";
        }

        private void OnNewestFirstClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Newest";
            ReplaceItems(_trayItems.OrderByDescending(item => item.AddedAt).ToList());
        }

        private void OnOldestFirstClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Oldest";
            ReplaceItems(_trayItems.OrderBy(item => item.AddedAt).ToList());
        }

        private void OnAlphabeticalClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Alphabetical";
            ReplaceItems(_trayItems.OrderBy(item => item, TrayItemNameComparer.Instance).ToList());
        }

        private void OnGroupByTypeClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Type";
            ReplaceItems(_trayItems
                .OrderBy(item => item.ItemTypeText, StringComparer.CurrentCulture)
                .ThenByDescending(item => item.AddedAt)
                .ToList());
        }

        private void ApplyCurrentSort()
        {
            if (_sortMode == "Newest")
            {
                ReplaceItems(_trayItems.OrderByDescending(item => item.AddedAt).ToList());
            }
            else if (_sortMode == "Oldest")
            {
                ReplaceItems(_trayItems.OrderBy(item => item.AddedAt).ToList());
            }
            else if (_sortMode == "Type")
            {
                ReplaceItems(_trayItems
                    .OrderBy(item => item.ItemTypeText, StringComparer.CurrentCulture)
                    .ThenByDescending(item => item.AddedAt)
                    .ToList());
            }
            else if (_sortMode == "Alphabetical")
            {
                ReplaceItems(_trayItems.OrderBy(item => item, TrayItemNameComparer.Instance).ToList());
            }
        }

        private void ReplaceItems(System.Collections.Generic.IReadOnlyList<TrayItem> orderedItems)
        {
            _trayItems.Clear();
            foreach (var item in orderedItems)
            {
                _trayItems.Add(item);
            }

            RefreshVisibleItems();
        }

        private void OnFilterClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string filter })
            {
                _filterMode = filter;
                UpdateFilterStatus();
                UpdateItemsView();
            }
        }

        private void OnClearFilterClicked(object sender, RoutedEventArgs e)
        {
            _filterMode = "All";
            UpdateFilterStatus();
            UpdateItemsView();
        }

        private void UpdateFilterStatus()
        {
            FilterStatusText.Text = $"当前筛选：{GetFilterDisplayName(_filterMode)}";
        }

        private void RefreshVisibleItems()
        {
            var visible = _trayItems.Where(MatchesCurrentFilter).ToList();
            if (_visibleTrayItems.SequenceEqual(visible))
            {
                return;
            }

            _visibleTrayItems.Clear();
            foreach (var item in visible)
            {
                _visibleTrayItems.Add(item);
            }
        }

        private bool MatchesCurrentFilter(TrayItem item)
        {
            return _filterMode == "All" || GetItemCategory(item) == _filterMode;
        }

        private static string GetItemCategory(TrayItem item)
        {
            if (item.IsFolder)
            {
                return "Folder";
            }

            var extension = Path.GetExtension(item.SourcePath).ToLowerInvariant();
            if (extension is ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" or ".heic") return "Image";
            if (extension == ".pdf") return "Pdf";
            if (extension is ".doc" or ".docx" or ".xls" or ".xlsx" or ".ppt" or ".pptx" or ".txt" or ".rtf") return "Document";
            if (extension is ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" or ".ogg") return "Audio";
            if (extension is ".mp4" or ".mkv" or ".avi" or ".mov" or ".wmv" or ".webm") return "Video";
            return "Other";
        }

        private static string GetFilterDisplayName(string filter)
        {
            return filter switch
            {
                "Image" => "图片",
                "Pdf" => "PDF",
                "Document" => "文档",
                "Audio" => "音频",
                "Video" => "视频",
                "Folder" => "文件夹",
                "Other" => "其他",
                _ => "全部文件"
            };
        }

        private void CommitVisibleOrderToMaster()
        {
            if (_filterMode == "All")
            {
                var ordered = _visibleTrayItems.ToList();
                _trayItems.Clear();
                foreach (var item in ordered)
                {
                    _trayItems.Add(item);
                }
                return;
            }

            var visibleQueue = new Queue<TrayItem>(_visibleTrayItems);
            for (var index = 0; index < _trayItems.Count; index++)
            {
                if (MatchesCurrentFilter(_trayItems[index]) && visibleQueue.Count > 0)
                {
                    _trayItems[index] = visibleQueue.Dequeue();
                }
            }
        }

        private void OnSettingsClicked(object sender, RoutedEventArgs e)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private void EnsureExpandedVisualState()
        {
            _animationTimer.Stop();
            _isExpanded = true;
            SurfaceRoot.Opacity = 1;
            ExpandedPanel.Visibility = Visibility.Visible;
            ExpandedPanel.Opacity = 1;
            ExpandedPanel.CornerRadius = new CornerRadius(28);
            ExpandedPanel.RenderTransform = null;
            CollapsedHandle.Opacity = 0;
            CollapsedHandle.Visibility = Visibility.Visible;
            DropStateTint.Opacity = _isExternalDragActive ? DropStateTint.Opacity : 0;
        }

        private void EnsureCollapsedVisualState()
        {
            ApplyCollapsedHandleVisualState(moveWindow: true);
        }

        private sealed class TrayItemNameComparer : IComparer<TrayItem>
        {
            private static readonly CompareInfo ChineseCompareInfo =
                CultureInfo.GetCultureInfo("zh-CN").CompareInfo;

            public static TrayItemNameComparer Instance { get; } = new();

            public int Compare(TrayItem? x, TrayItem? y)
            {
                if (ReferenceEquals(x, y)) return 0;
                if (x is null) return -1;
                if (y is null) return 1;

                var xStartsWithNumber = StartsWithNumber(x.DisplayName);
                var yStartsWithNumber = StartsWithNumber(y.DisplayName);
                if (xStartsWithNumber != yStartsWithNumber)
                {
                    return xStartsWithNumber ? 1 : -1;
                }

                return ChineseCompareInfo.Compare(
                    x.DisplayName,
                    y.DisplayName,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreWidth);
            }

            private static bool StartsWithNumber(string value)
            {
                return !string.IsNullOrWhiteSpace(value) && char.IsDigit(value.TrimStart()[0]);
            }
        }

        private nint WindowSubclassProc(
            nint hWnd,
            uint message,
            nuint wParam,
            nint lParam,
            nuint subclassId,
            nuint refData)
        {
            if (message == WmNcHitTest && _isExpanded)
            {
                var hitTest = HitTestResizeBorder(lParam);
                if (hitTest != HtClient)
                {
                    return hitTest;
                }
            }

            if (message == WmGetMinMaxInfo)
            {
                ApplyMinimumTrackSize(lParam);
            }

            if (message == WmEnterSizeMove && _isExpanded)
            {
                _animationTimer.Stop();
                EnsureExpandedVisualState();
            }

            if (message == WmExitSizeMove && _isExpanded)
            {
                EnsureExpandedVisualState();
                _expandedWidth = Math.Max(MinExpandedWidth, _appWindow.Size.Width);
                _expandedHeight = Math.Max(MinExpandedHeight, _appWindow.Size.Height);
                var updated = _settings.Clone();
                updated.PanelWidth = _expandedWidth;
                updated.PanelHeight = _expandedHeight;
                _settingsService.Save(updated);
            }

            return DefSubclassProc(hWnd, message, wParam, lParam);
        }

        private nint HitTestResizeBorder(nint lParam)
        {
            var pointerX = unchecked((short)((long)lParam & 0xFFFF));
            var pointerY = unchecked((short)(((long)lParam >> 16) & 0xFFFF));

            if (!GetWindowRect(_windowHandle, out var rect))
            {
                return HtClient;
            }

            var onLeft = pointerX >= rect.Left && pointerX < rect.Left + ResizeBorderThickness;
            var onRight = pointerX <= rect.Right && pointerX > rect.Right - ResizeBorderThickness;
            var onTop = pointerY >= rect.Top && pointerY < rect.Top + ResizeBorderThickness;
            var onBottom = pointerY <= rect.Bottom && pointerY > rect.Bottom - ResizeBorderThickness;

            if (onTop && onLeft)
            {
                return HtTopLeft;
            }

            if (onTop && onRight)
            {
                return HtTopRight;
            }

            if (onBottom && onLeft)
            {
                return HtBottomLeft;
            }

            if (onBottom && onRight)
            {
                return HtBottomRight;
            }

            if (onLeft)
            {
                return HtLeft;
            }

            if (onRight)
            {
                return HtRight;
            }

            if (onTop)
            {
                return HtTop;
            }

            if (onBottom)
            {
                return HtBottom;
            }

            return HtClient;
        }

        private static void ApplyMinimumTrackSize(nint lParam)
        {
            var minMaxInfo = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            minMaxInfo.MinimumTrackSize.X = MinExpandedWidth;
            minMaxInfo.MinimumTrackSize.Y = MinExpandedHeight;
            Marshal.StructureToPtr(minMaxInfo, lParam, false);
        }

        private delegate nint SubclassProc(
            nint hWnd,
            uint message,
            nuint wParam,
            nint lParam,
            nuint subclassId,
            nuint refData);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinimumTrackSize;
            public NativePoint MaximumTrackSize;
        }

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(
            nint hWnd,
            nint hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(nint hWnd, out Rect lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetCursorPos(out NativePoint lpPoint);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

        [DllImport("dwmapi.dll", SetLastError = true)]
        private static extern int DwmSetWindowAttribute(
            nint hwnd,
            int dwAttribute,
            ref int pvAttribute,
            int cbAttribute);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool SetWindowSubclass(
            nint hWnd,
            SubclassProc pfnSubclass,
            nuint uIdSubclass,
            nuint dwRefData);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool RemoveWindowSubclass(
            nint hWnd,
            SubclassProc pfnSubclass,
            nuint uIdSubclass);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern nint DefSubclassProc(
            nint hWnd,
            uint uMsg,
            nuint wParam,
            nint lParam);
    }
}
