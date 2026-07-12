using Microsoft.UI.Windowing;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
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
        private const int DefaultCollapsedHandleLength = 168;
        private const double DefaultCollapsedHandleOpacity = 0.56;
        private const int ExpandedPanelCornerRadius = 30;
        private const int ExpandDurationMs = 220;
        private const int CollapseDurationMs = 180;
        private const int MaxExpandedHeight = 900;

        private const int GwlExStyle = -20;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
        private const int WmNcHitTest = 0x0084;
        private const int WmSize = 0x0005;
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
        private readonly DispatcherTimer _dragLeaveTimer;
        private readonly DispatcherTimer _dropConfirmationTimer;
        private readonly SubclassProc _subclassProc;
        private readonly Visual _expandedPanelVisual;
        private bool _isExpanded;
        private bool _isExternalDragActive;
        private bool _isDraggingPositionHandle;
        private bool _isInternalReorderInProgress;
        private bool _isVerticalResizeInProgress;
        private bool _isSettingsOpen;
        private bool _verticalResizeFromTop;
        private int _verticalResizeStartPointerY;
        private RectInt32 _verticalResizeStartBounds;
        private int _morphVersion;
        private bool _collapseAfterExpand;
        private bool _expandAfterCollapse;
        private SurfaceState _surfaceState = SurfaceState.Collapsed;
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
            _expandedPanelVisual = ElementCompositionPreview.GetElementVisual(ExpandedPanel);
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
            ApplyCollapsedStateImmediately();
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
            if (_isSettingsOpen)
            {
                return;
            }

            if (_surfaceState == SurfaceState.Collapsing)
            {
                _expandAfterCollapse = true;
                return;
            }

            if (_surfaceState is SurfaceState.Expanded or SurfaceState.Expanding or
                SurfaceState.UserResizing or SurfaceState.UserMovingAlongEdge or
                SurfaceState.InternalReordering)
            {
                return;
            }

            BeginExpandAnimation();
        }

        public void Collapse()
        {
            if (_surfaceState == SurfaceState.Expanding)
            {
                _collapseAfterExpand = true;
                return;
            }

            if (_surfaceState is SurfaceState.Collapsed or SurfaceState.Collapsing ||
                _isInternalReorderInProgress || _isDraggingPositionHandle ||
                _isVerticalResizeInProgress)
            {
                return;
            }

            if (_isExpanded && !_isInternalReorderInProgress && !_isDraggingPositionHandle)
            {
                _expandedWidth = Math.Max(MinExpandedWidth, _appWindow.Size.Width);
                _expandedHeight = Math.Max(MinExpandedHeight, _appWindow.Size.Height);
            }

            BeginCollapseAnimation();
        }

        public void CollapseImmediately()
        {
            CancelActiveMorphAnimation();
            ApplyCollapsedStateImmediately();
        }

        public void SetSettingsOpen(bool isOpen)
        {
            _isSettingsOpen = isOpen;
            if (isOpen)
            {
                CollapseImmediately();
            }
        }

        private void BeginExpandAnimation()
        {
            CancelActiveMorphAnimation();
            _surfaceState = SurfaceState.Expanding;
            _collapseAfterExpand = false;
            _isExpanded = true;
            _appWindow.MoveAndResize(GetExpandedBounds());
            ResetExpandedContentVisualState();
            ExpandedPanel.Visibility = Visibility.Visible;
            ExpandedPanel.Opacity = 1;
            CollapsedHandle.Opacity = 0;

            var startScale = GetCollapsedToExpandedScale();
            ConfigurePanelTransformOrigin();
            _expandedPanelVisual.Scale = startScale;
            _expandedPanelVisual.Opacity = (float)DefaultCollapsedHandleOpacity;
            StartPanelMorphAnimation(Vector3.One, 1, ExpandDurationMs, FinishExpandAnimation);
        }

        private void BeginCollapseAnimation()
        {
            CancelActiveMorphAnimation();
            _surfaceState = SurfaceState.Collapsing;
            _expandAfterCollapse = false;
            _isExpanded = true;
            ResetExpandedContentVisualState();
            ConfigurePanelTransformOrigin();
            StartPanelMorphAnimation(
                GetCollapsedToExpandedScale(),
                (float)DefaultCollapsedHandleOpacity,
                CollapseDurationMs,
                FinishCollapseAnimation);
        }

        private void FinishExpandAnimation()
        {
            ApplyExpandedStateImmediately();
            if (_collapseAfterExpand)
            {
                _collapseAfterExpand = false;
                BeginCollapseAnimation();
            }
        }

        private void FinishCollapseAnimation()
        {
            ApplyCollapsedStateImmediately();
            if (_expandAfterCollapse)
            {
                _expandAfterCollapse = false;
                BeginExpandAnimation();
            }
        }

        private void StartPanelMorphAnimation(
            Vector3 targetScale,
            float targetOpacity,
            int durationMilliseconds,
            Action completed)
        {
            var version = ++_morphVersion;
            var compositor = _expandedPanelVisual.Compositor;
            var easing = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.1f, 0.9f),
                new Vector2(0.2f, 1.0f));
            var scaleAnimation = compositor.CreateVector3KeyFrameAnimation();
            scaleAnimation.InsertKeyFrame(1, targetScale, easing);
            scaleAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var opacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            opacityAnimation.InsertKeyFrame(1, targetOpacity, easing);
            opacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            _expandedPanelVisual.StartAnimation(nameof(_expandedPanelVisual.Scale), scaleAnimation);
            _expandedPanelVisual.StartAnimation(nameof(_expandedPanelVisual.Opacity), opacityAnimation);
            batch.End();
            batch.Completed += (_, _) =>
            {
                if (version == _morphVersion)
                {
                    completed();
                }
            };
        }

        private void CancelActiveMorphAnimation()
        {
            _morphVersion++;
            _expandedPanelVisual.StopAnimation(nameof(_expandedPanelVisual.Scale));
            _expandedPanelVisual.StopAnimation(nameof(_expandedPanelVisual.Opacity));
        }

        private void ConfigurePanelTransformOrigin()
        {
            var width = Math.Max(1, _appWindow.Size.Width);
            var height = Math.Max(1, _appWindow.Size.Height);
            _expandedPanelVisual.CenterPoint = _settings.IndicatorSide switch
            {
                "Left" => new Vector3(0, height / 2f, 0),
                "Top" => new Vector3(width / 2f, 0, 0),
                _ => new Vector3(width, height / 2f, 0)
            };
        }

        private Vector3 GetCollapsedToExpandedScale()
        {
            var width = Math.Max(1, _appWindow.Size.Width);
            var height = Math.Max(1, _appWindow.Size.Height);
            var x = _settings.IndicatorSide == "Top"
                ? (float)GetCollapsedVisibleLength() / width
                : (float)GetCollapsedVisibleThickness() / width;
            var y = _settings.IndicatorSide == "Top"
                ? (float)GetCollapsedVisibleThickness() / height
                : (float)GetCollapsedVisibleLength() / height;
            return new Vector3(Math.Clamp(x, 0.01f, 1), Math.Clamp(y, 0.01f, 1), 1);
        }

        private RectInt32 GetExpandedBounds()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var width = Math.Clamp(
                _expandedWidth,
                MinExpandedWidth,
                Math.Max(MinExpandedWidth, screenWidth - 20));
            var height = Math.Clamp(
                _expandedHeight,
                MinExpandedHeight,
                Math.Max(MinExpandedHeight, Math.Min(MaxExpandedHeight, screenHeight - 20)));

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
                var centerX = Math.Clamp(
                    Lerp(0, screenWidth, _settings.IndicatorOffset),
                    visibleLength / 2,
                    screenWidth - (visibleLength / 2));
                var x = ClampToScreen(centerX - (hitLength / 2), screenWidth - hitLength);
                return new RectInt32(x, 0, hitLength, hitThickness);
            }

            var centerY = Math.Clamp(
                Lerp(0, screenHeight, _settings.IndicatorOffset),
                visibleLength / 2,
                screenHeight - (visibleLength / 2));
            var y = ClampToScreen(centerY - (hitLength / 2), screenHeight - hitLength);
            var xPosition = _settings.IndicatorSide == "Left"
                ? 0
                : Math.Max(0, screenWidth - hitThickness);

            return new RectInt32(xPosition, y, hitThickness, hitLength);
        }

        private static int GetCollapsedHitThickness(int visibleThickness)
        {
            return Math.Max(28, visibleThickness + CollapsedHitPaddingAcrossEdge);
        }

        private static int GetCollapsedHitLength(int visibleLength)
        {
            return Math.Max(80, visibleLength + CollapsedHitPaddingAlongEdge);
        }

        private static int GetCollapsedVisibleLength()
        {
            return DefaultCollapsedHandleLength;
        }

        private int GetCollapsedVisibleThickness()
        {
            return (int)Math.Round(Math.Clamp(_settings.IndicatorThickness, 2, 36));
        }

        private static int ClampToScreen(int value, int max)
        {
            return Math.Clamp(value, 0, Math.Max(0, max));
        }

        private void ApplyHandleVisualSettings()
        {
            _expandedWidth = _settings.PanelWidth;
            _expandedHeight = _settings.PanelHeight;

            CollapsedHandle.Width = _settings.IndicatorSide == "Top"
                ? GetCollapsedVisibleLength()
                : GetCollapsedVisibleThickness();
            CollapsedHandle.Height = _settings.IndicatorSide == "Top"
                ? GetCollapsedVisibleThickness()
                : GetCollapsedVisibleLength();
            CollapsedHandle.Opacity = DefaultCollapsedHandleOpacity;
            CollapsedHandle.HorizontalAlignment = _settings.IndicatorSide == "Left"
                ? HorizontalAlignment.Left
                : _settings.IndicatorSide == "Right"
                    ? HorizontalAlignment.Right
                    : HorizontalAlignment.Center;
            CollapsedHandle.VerticalAlignment = _settings.IndicatorSide == "Top"
                ? VerticalAlignment.Top
                : VerticalAlignment.Center;
        }

        private void ApplyCollapsedStateImmediately()
        {
            CancelActiveMorphAnimation();
            if (_isExternalDragActive)
            {
                _isExternalDragActive = false;
                ExternalDragEnded?.Invoke(this, EventArgs.Empty);
            }
            _surfaceState = SurfaceState.Collapsed;
            _isExpanded = false;
            ApplyHandleVisualSettings();
            ResetExpandedContentVisualState();

            SurfaceRoot.Opacity = 1;
            ExpandedPanel.Opacity = 0;
            ExpandedPanel.Visibility = Visibility.Collapsed;
            ExpandedPanel.CornerRadius = new CornerRadius(ExpandedPanelCornerRadius);
            DropStateTint.Opacity = 0;
            CollapsedHandle.Visibility = Visibility.Visible;
            CollapsedHandle.CornerRadius = new CornerRadius(Math.Max(2, GetCollapsedVisibleThickness() / 2.0));
            CollapsedHandle.Opacity = DefaultCollapsedHandleOpacity;

            _appWindow.MoveAndResize(GetCollapsedBounds());
            ApplyWindowRegion(GetCollapsedBounds().Width, GetCollapsedBounds().Height, expanded: false);
            ShowNormalState();
        }

        private void ApplyExpandedStateImmediately(bool applyBounds = true)
        {
            CancelActiveMorphAnimation();
            _surfaceState = SurfaceState.Expanded;
            _isExpanded = true;
            if (applyBounds)
            {
                _appWindow.MoveAndResize(GetExpandedBounds());
            }
            ResetExpandedContentVisualState();
            SurfaceRoot.Opacity = 1;
            ExpandedPanel.Visibility = Visibility.Visible;
            ExpandedPanel.Opacity = 1;
            ExpandedPanel.CornerRadius = new CornerRadius(ExpandedPanelCornerRadius);
            CollapsedHandle.Opacity = 0;
            ApplyWindowRegion(_appWindow.Size.Width, _appWindow.Size.Height, expanded: true);
            UpdateItemsView();
        }

        private void ResetExpandedContentVisualState()
        {
            _expandedPanelVisual.StopAnimation(nameof(_expandedPanelVisual.Scale));
            _expandedPanelVisual.StopAnimation(nameof(_expandedPanelVisual.Opacity));
            _expandedPanelVisual.Scale = Vector3.One;
            _expandedPanelVisual.Opacity = 1;
            ExpandedPanel.RenderTransform = null;
            SurfaceRoot.Opacity = 1;
        }

        private void OnSettingsChanged(object? sender, AppSettings settings)
        {
            _settings = settings.Clone();
            ApplyHandleVisualSettings();

            if (_surfaceState == SurfaceState.Collapsed)
            {
                ApplyCollapsedStateImmediately();
            }
            else if (_surfaceState == SurfaceState.Expanded)
            {
                ApplyExpandedStateImmediately();
            }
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
            CancelActiveMorphAnimation();
            if (_isExpanded)
            {
                ApplyExpandedStateImmediately(applyBounds: false);
                _surfaceState = SurfaceState.UserMovingAlongEdge;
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
            ResetExpandedContentVisualState();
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
            _surfaceState = SurfaceState.Expanded;
            ApplyExpandedStateImmediately(applyBounds: false);
            e.Handled = true;
        }

        private void OnVerticalResizePointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isExpanded || !GetCursorPos(out var cursor))
            {
                return;
            }

            CancelActiveMorphAnimation();
            ApplyExpandedStateImmediately(applyBounds: false);
            _surfaceState = SurfaceState.UserResizing;
            _isVerticalResizeInProgress = true;
            _verticalResizeFromTop = ReferenceEquals(sender, TopResizeZone);
            _verticalResizeStartPointerY = cursor.Y;
            _verticalResizeStartBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            ((UIElement)sender).CapturePointer(e.Pointer);
            e.Handled = true;
        }

        private void OnVerticalResizePointerMoved(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isVerticalResizeInProgress || !GetCursorPos(out var cursor))
            {
                return;
            }

            var pointerDelta = cursor.Y - _verticalResizeStartPointerY;
            var halfHeightDelta = _verticalResizeFromTop ? -pointerDelta : pointerDelta;
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var centerY = _verticalResizeStartBounds.Y + (_verticalResizeStartBounds.Height / 2);
            var maxHeightForCenter = Math.Max(
                MinExpandedHeight,
                2 * Math.Min(centerY, screenHeight - centerY));
            var height = Math.Clamp(
                _verticalResizeStartBounds.Height + (2 * halfHeightDelta),
                MinExpandedHeight,
                Math.Min(MaxExpandedHeight, maxHeightForCenter));
            var y = centerY - (height / 2);

            _appWindow.MoveAndResize(new RectInt32(
                _verticalResizeStartBounds.X,
                y,
                _verticalResizeStartBounds.Width,
                height));
            ResetExpandedContentVisualState();
            e.Handled = true;
        }

        private void OnVerticalResizePointerReleased(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isVerticalResizeInProgress)
            {
                return;
            }

            _isVerticalResizeInProgress = false;
            ((UIElement)sender).ReleasePointerCapture(e.Pointer);
            SaveCurrentPanelGeometry();
            _surfaceState = SurfaceState.Expanded;
            ApplyExpandedStateImmediately(applyBounds: false);
            e.Handled = true;
        }

        private void OnExternalDragEnter(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress || _isSettingsOpen)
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
                _surfaceState = SurfaceState.ExternalDragOver;
                ExternalDragStarted?.Invoke(this, EventArgs.Empty);
            }

            Expand();
            ShowDragOverState();
        }

        private void OnExternalDragOver(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress || _isSettingsOpen)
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
                ApplyCollapsedStateImmediately();
            }
        }

        private void EndExternalDrag()
        {
            if (!_isExternalDragActive)
            {
                return;
            }

            _isExternalDragActive = false;
            if (_isExpanded && _surfaceState is SurfaceState.Expanded or SurfaceState.ExternalDragOver)
            {
                _surfaceState = SurfaceState.Expanded;
            }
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
            _surfaceState = SurfaceState.InternalReordering;
            _dragLeaveTimer.Stop();
            EndExternalDrag();
            ShowNormalState();
            InternalReorderStarted?.Invoke(this, EventArgs.Empty);
        }

        private void OnTrayItemsDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            CommitVisibleOrderToMaster();
            _isInternalReorderInProgress = false;
            _surfaceState = SurfaceState.Expanded;
            ApplyExpandedStateImmediately(applyBounds: false);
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
            if (message == WmSize)
            {
                var width = unchecked((ushort)((long)lParam & 0xFFFF));
                var height = unchecked((ushort)(((long)lParam >> 16) & 0xFFFF));
                if (width > 0 && height > 0)
                {
                    ApplyWindowRegion(width, height, _surfaceState != SurfaceState.Collapsed);
                }
            }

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
                CancelActiveMorphAnimation();
                ApplyExpandedStateImmediately(applyBounds: false);
                _surfaceState = SurfaceState.UserResizing;
            }

            if (message == WmExitSizeMove && _isExpanded)
            {
                SaveCurrentPanelGeometry();
                _surfaceState = SurfaceState.Expanded;
                ApplyExpandedStateImmediately(applyBounds: false);
            }

            return DefSubclassProc(hWnd, message, wParam, lParam);
        }

        private void ApplyWindowRegion(int width, int height, bool expanded)
        {
            var radius = expanded
                ? Math.Max(1, (int)Math.Round(
                    ExpandedPanelCornerRadius * (GetDpiForWindow(_windowHandle) / 96.0)))
                : Math.Max(1, GetCollapsedHitThickness(GetCollapsedVisibleThickness()) / 2);
            var region = CreateRoundRectRgn(0, 0, width + 1, height + 1, radius * 2, radius * 2);
            if (region == 0)
            {
                return;
            }

            if (SetWindowRgn(_windowHandle, region, true) == 0)
            {
                DeleteObject(region);
            }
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
            if (onLeft)
            {
                return HtLeft;
            }

            if (onRight)
            {
                return HtRight;
            }

            return HtClient;
        }

        private void SaveCurrentPanelGeometry()
        {
            _expandedWidth = Math.Max(MinExpandedWidth, _appWindow.Size.Width);
            _expandedHeight = Math.Max(MinExpandedHeight, _appWindow.Size.Height);
            var updated = _settings.Clone();
            updated.PanelWidth = _expandedWidth;
            updated.PanelHeight = _expandedHeight;
            _settings = updated;
            _settingsService.Save(updated);
        }

        private static void ApplyMinimumTrackSize(nint lParam)
        {
            var minMaxInfo = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            minMaxInfo.MinimumTrackSize.X = MinExpandedWidth;
            minMaxInfo.MinimumTrackSize.Y = MinExpandedHeight;
            minMaxInfo.MaximumTrackSize.X = Math.Max(MinExpandedWidth, GetSystemMetrics(SmCxScreen) - 20);
            minMaxInfo.MaximumTrackSize.Y = Math.Min(MaxExpandedHeight, Math.Max(MinExpandedHeight, GetSystemMetrics(SmCyScreen)));
            Marshal.StructureToPtr(minMaxInfo, lParam, false);
        }

        private delegate nint SubclassProc(
            nint hWnd,
            uint message,
            nuint wParam,
            nint lParam,
            nuint subclassId,
            nuint refData);

        private enum SurfaceState
        {
            Collapsed,
            Expanding,
            Expanded,
            Collapsing,
            UserResizing,
            UserMovingAlongEdge,
            ExternalDragOver,
            InternalReordering
        }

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

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern nint CreateRoundRectRgn(
            int left,
            int top,
            int right,
            int bottom,
            int widthEllipse,
            int heightEllipse);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowRgn(nint hWnd, nint hRgn, bool redraw);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint hWnd);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool DeleteObject(nint hObject);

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
