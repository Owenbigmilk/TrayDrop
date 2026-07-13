using Microsoft.UI.Windowing;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
using Windows.System;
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
        private const int EdgeInset = 10;
        private const int ResizeBorderThickness = 8;
        private const int DefaultCollapsedHandleLength = 96;
        private const int CollapsedHitPadding = 8;
        private const double DefaultCollapsedHandleOpacity = 0.56;
        private const int ExpandDurationMs = 220;
        private const int CollapseDurationMs = 180;
        private const int MaxExpandedHeight = 900;
        private const int DwmwaNcRenderingPolicy = 2;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaBorderColor = 34;
        private const int DwmwcpDoNotRound = 1;
        private const int DwmwcpRound = 2;
        private const int DwmncrpEnabled = 2;
        private const uint DwmBbEnable = 0x00000001;
        private const uint DwmBbBlurRegion = 0x00000002;
        private const int DwmColorNone = unchecked((int)0xFFFFFFFE);
        private const uint SpiGetWorkArea = 0x0030;
        private const int DockTargetThreshold = 96;

        private const int GwlStyle = -16;
        private const int GwlExStyle = -20;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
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
        private const int SwpFrameChanged = 0x0020;
        private const long WsThickFrame = 0x00040000L;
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
        private readonly Visual _traySurfaceVisual;
        private readonly Visual _trayContentVisual;
        private readonly Visual _collapsedHandleVisual;
        private readonly DesktopAcrylicController _transparentBackdropController;
        private readonly SystemBackdropConfiguration _transparentBackdropConfiguration;
        private readonly ICompositionSupportsSystemBackdrop _backdropTarget;
        private bool _isExpanded;
        private bool _hasAppliedPostActivationBounds;
        private bool _isExternalDragActive;
        private bool _isDockDragging;
        private bool _isInternalReorderInProgress;
        private bool _isVerticalResizeInProgress;
        private bool _isSettingsOpen;
        private bool _isSearchActive;
        private bool _verticalResizeFromTop;
        private int _verticalResizeStartPointerY;
        private RectInt32 _verticalResizeStartBounds;
        private string _dockDragStartSide = "Right";
        private double _dockDragStartOffset;
        private string? _dockDragTargetSide;
        private NativePoint _dockDragStartPointer;
        private int _morphVersion;
        private bool _collapseAfterExpand;
        private bool _expandAfterCollapse;
        private SurfaceState _surfaceState = SurfaceState.Collapsed;
        private string _sortMode = "Custom";
        private string _filterMode = "All";
        private string _searchQuery = string.Empty;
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
        public event EventHandler? DockDragStarted;
        public event EventHandler? DockDragEnded;
        public event EventHandler? SearchStarted;
        public event EventHandler? SearchEnded;
        public event EventHandler? SettingsRequested;

        public EdgeTrayWindow(AppSettingsService settingsService)
        {
            InitializeComponent();
            _backdropTarget = WinRT.CastExtensions.As<ICompositionSupportsSystemBackdrop>(this);
            _transparentBackdropConfiguration = new SystemBackdropConfiguration
            {
                IsInputActive = true,
                Theme = SystemBackdropTheme.Light
            };
            _transparentBackdropController = new DesktopAcrylicController
            {
                TintColor = Colors.Transparent,
                TintOpacity = 0,
                LuminosityOpacity = 0,
                FallbackColor = Colors.Transparent
            };
            _transparentBackdropController.SetSystemBackdropConfiguration(_transparentBackdropConfiguration);
            _transparentBackdropController.AddSystemBackdropTarget(_backdropTarget);
            _traySurfaceVisual = ElementCompositionPreview.GetElementVisual(TraySurface);
            _trayContentVisual = ElementCompositionPreview.GetElementVisual(TrayContentRoot);
            _collapsedHandleVisual = ElementCompositionPreview.GetElementVisual(CollapsedHandle);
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
            ApplyWindowChromeForState(expanded: false);
            HideFromTaskbar();
            ApplyCollapsedStateImmediately();
            SetAlwaysOnTop();

            _subclassProc = WindowSubclassProc;
            SetWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId, 0);
            Closed += (_, _) =>
            {
                RemoveWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId);
                _transparentBackdropController.RemoveSystemBackdropTarget(_backdropTarget);
                _transparentBackdropController.Dispose();
            };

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
            if (!_hasAppliedPostActivationBounds)
            {
                _hasAppliedPostActivationBounds = true;
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (_isExpanded)
                    {
                        ApplyExpandedStateImmediately();
                    }
                    else
                    {
                        ApplyCollapsedStateImmediately();
                    }

                    SetAlwaysOnTop();
                });
            }
        }

        public void Expand()
        {
            if (_isSettingsOpen || _isDockDragging)
            {
                return;
            }

            if (_surfaceState == SurfaceState.Collapsing)
            {
                CancelActiveMorphAnimation();
                BeginExpandAnimation();
                return;
            }

            if (_surfaceState is SurfaceState.Expanded or SurfaceState.Expanding or
                SurfaceState.UserResizing or SurfaceState.DockDragging or
                SurfaceState.InternalReordering or SurfaceState.SearchActive)
            {
                return;
            }

            BeginExpandAnimation();
        }

        public void Collapse()
        {
            if (_surfaceState == SurfaceState.Expanding)
            {
                CancelActiveMorphAnimation();
                BeginCollapseAnimation();
                return;
            }

            if (_surfaceState is SurfaceState.Collapsed or SurfaceState.Collapsing ||
                _isInternalReorderInProgress || _isDockDragging ||
                _isVerticalResizeInProgress || _isSearchActive)
            {
                return;
            }

            if (_isExpanded && !_isInternalReorderInProgress && !_isDockDragging)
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
                CancelDockDrag(restoreOriginalDock: true);
                _surfaceState = SurfaceState.SettingsOpen;
                CollapseImmediately();
            }
            else if (_surfaceState == SurfaceState.SettingsOpen)
            {
                ApplyCollapsedStateImmediately();
            }
        }

        private void BeginExpandAnimation()
        {
            CancelActiveMorphAnimation();
            _surfaceState = SurfaceState.Expanding;
            _collapseAfterExpand = false;
            _isExpanded = true;
            ApplyWindowChromeForState(expanded: true);
            _appWindow.MoveAndResize(CalculateExpandedWindowBounds(
                _settings.IndicatorSide,
                _settings.IndicatorOffset));
            ResetExpandedContentVisualState();
            TraySurface.Visibility = Visibility.Visible;
            TraySurface.Opacity = 1;
            _trayContentVisual.Opacity = 0;
            CollapsedHandle.Opacity = 0;

            var startScale = GetCollapsedToExpandedScale();
            ConfigurePanelTransformOrigin();
            _traySurfaceVisual.Scale = startScale;
            _traySurfaceVisual.Opacity = (float)DefaultCollapsedHandleOpacity;
            StartPanelMorphAnimation(Vector3.One, 1, 1, ExpandDurationMs, FinishExpandAnimation);
        }

        private void BeginCollapseAnimation()
        {
            CancelActiveMorphAnimation();
            _surfaceState = SurfaceState.Collapsing;
            _expandAfterCollapse = false;
            _isExpanded = true;
            ResetExpandedContentVisualState();
            ConfigurePanelTransformOrigin();
            ApplyHandleVisualSettings();
            CollapsedHandleRoot.Visibility = Visibility.Visible;
            CollapsedHandle.Visibility = Visibility.Visible;
            CollapsedHandle.Opacity = 0;
            StartPanelMorphAnimation(
                GetCollapsedToExpandedScale(),
                (float)DefaultCollapsedHandleOpacity,
                0,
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
            float targetContentOpacity,
            int durationMilliseconds,
            Action completed)
        {
            var version = ++_morphVersion;
            var compositor = _traySurfaceVisual.Compositor;
            var easing = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.1f, 0.9f),
                new Vector2(0.2f, 1.0f));
            var scaleAnimation = compositor.CreateVector3KeyFrameAnimation();
            scaleAnimation.InsertKeyFrame(1, targetScale, easing);
            scaleAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var opacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            opacityAnimation.InsertKeyFrame(1, targetOpacity, easing);
            opacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var contentOpacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            contentOpacityAnimation.InsertKeyFrame(1, targetContentOpacity, easing);
            contentOpacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var handleOpacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            handleOpacityAnimation.InsertKeyFrame(1, targetContentOpacity > 0 ? 0 : (float)DefaultCollapsedHandleOpacity, easing);
            handleOpacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            _traySurfaceVisual.StartAnimation(nameof(_traySurfaceVisual.Scale), scaleAnimation);
            _traySurfaceVisual.StartAnimation(nameof(_traySurfaceVisual.Opacity), opacityAnimation);
            _trayContentVisual.StartAnimation(nameof(_trayContentVisual.Opacity), contentOpacityAnimation);
            _collapsedHandleVisual.StartAnimation(nameof(_collapsedHandleVisual.Opacity), handleOpacityAnimation);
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
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Scale));
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Opacity));
            _trayContentVisual.StopAnimation(nameof(_trayContentVisual.Opacity));
            _collapsedHandleVisual.StopAnimation(nameof(_collapsedHandleVisual.Opacity));
        }

        private void ConfigurePanelTransformOrigin()
        {
            var width = Math.Max(1, _appWindow.Size.Width);
            var height = Math.Max(1, _appWindow.Size.Height);
            _traySurfaceVisual.CenterPoint = _settings.IndicatorSide switch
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
                ? (float)ToPhysicalPixels(GetCollapsedVisibleLength()) / width
                : (float)ToPhysicalPixels(GetCollapsedVisibleThickness()) / width;
            var y = _settings.IndicatorSide == "Top"
                ? (float)ToPhysicalPixels(GetCollapsedVisibleThickness()) / height
                : (float)ToPhysicalPixels(GetCollapsedVisibleLength()) / height;
            return new Vector3(Math.Clamp(x, 0.01f, 1), Math.Clamp(y, 0.01f, 1), 1);
        }

        private RectInt32 GetExpandedBounds()
        {
            return CalculateExpandedWindowBounds(_settings.IndicatorSide, _settings.IndicatorOffset);
        }

        private RectInt32 CalculateExpandedWindowBounds(string side, double offset)
        {
            var workArea = GetPrimaryWorkArea();
            var edgeInset = ToPhysicalPixels(EdgeInset);
            var minimumWidth = ToPhysicalPixels(MinExpandedWidth);
            var minimumHeight = ToPhysicalPixels(MinExpandedHeight);
            var maximumHeight = ToPhysicalPixels(MaxExpandedHeight);
            var width = Math.Clamp(
                ToPhysicalPixels(_expandedWidth),
                minimumWidth,
                Math.Max(minimumWidth, workArea.Width - (2 * edgeInset)));
            var height = Math.Clamp(
                ToPhysicalPixels(_expandedHeight),
                minimumHeight,
                Math.Max(minimumHeight, Math.Min(maximumHeight, workArea.Height - (2 * edgeInset))));

            var x = side switch
            {
                "Left" => workArea.Left,
                "Top" => Lerp(workArea.Left, Math.Max(workArea.Left, workArea.Right - width), offset),
                _ => Math.Max(workArea.Left, workArea.Right - width)
            };

            var y = side switch
            {
                "Top" => workArea.Top,
                _ => Lerp(workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height), offset)
            };

            return new RectInt32(x, y, width, height);
        }

        private RectInt32 CalculateCollapsedWindowBounds(string side, double offset)
        {
            var workArea = GetPrimaryWorkArea();
            var visibleLength = ToPhysicalPixels(GetCollapsedVisibleLength());
            var visibleThickness = ToPhysicalPixels(GetCollapsedVisibleThickness());
            var hitPadding = ToPhysicalPixels(CollapsedHitPadding);

            if (side == "Top")
            {
                var collapsedWidth = visibleLength + (2 * hitPadding);
                var collapsedHeight = visibleThickness + (2 * hitPadding);
                var x = Lerp(workArea.Left, Math.Max(workArea.Left, workArea.Right - collapsedWidth), offset);
                return new RectInt32(x, workArea.Top, collapsedWidth, collapsedHeight);
            }

            var collapsedWindowWidth = visibleThickness + (2 * hitPadding);
            var collapsedWindowHeight = visibleLength + (2 * hitPadding);
            var y = Lerp(workArea.Top, Math.Max(workArea.Top, workArea.Bottom - collapsedWindowHeight), offset);
            var xPosition = side == "Left"
                ? workArea.Left
                : workArea.Right - collapsedWindowWidth;

            return new RectInt32(xPosition, y, collapsedWindowWidth, collapsedWindowHeight);
        }

        private static int GetCollapsedVisibleLength()
        {
            return DefaultCollapsedHandleLength;
        }

        private int GetCollapsedVisibleThickness()
        {
            return (int)Math.Round(Math.Clamp(_settings.IndicatorThickness, 2, 36));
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
            CollapsedHandle.Margin = _settings.IndicatorSide switch
            {
                "Left" => new Thickness(0, CollapsedHitPadding, 0, CollapsedHitPadding),
                "Top" => new Thickness(CollapsedHitPadding, 0, CollapsedHitPadding, 0),
                _ => new Thickness(0, CollapsedHitPadding, 0, CollapsedHitPadding)
            };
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
            ApplyWindowChromeForState(expanded: false);
            ApplyHandleVisualSettings();
            ResetExpandedContentVisualState();

            SurfaceRoot.Background = new SolidColorBrush(Colors.Transparent);
            SurfaceRoot.Opacity = 1;
            TraySurface.Opacity = 0;
            TraySurface.Visibility = Visibility.Collapsed;
            _trayContentVisual.Opacity = 0;
            DockPreviewOverlay.Opacity = 0;
            DropStateTint.Opacity = 0;
            CollapsedHandleRoot.Visibility = Visibility.Visible;
            CollapsedHandleRoot.Opacity = 1;
            CollapsedHandle.Visibility = Visibility.Visible;
            CollapsedHandle.CornerRadius = new CornerRadius(Math.Max(2, GetCollapsedVisibleThickness() / 2.0));
            CollapsedHandle.Opacity = DefaultCollapsedHandleOpacity;

            _appWindow.MoveAndResize(CalculateCollapsedWindowBounds(
                _settings.IndicatorSide,
                _settings.IndicatorOffset));
            ShowNormalState();
        }

        private void ApplyExpandedStateImmediately(bool applyBounds = true)
        {
            CancelActiveMorphAnimation();
            _surfaceState = _isSearchActive ? SurfaceState.SearchActive : SurfaceState.Expanded;
            _isExpanded = true;
            ApplyWindowChromeForState(expanded: true);
            if (applyBounds)
            {
                _appWindow.MoveAndResize(GetExpandedBounds());
            }
            ResetExpandedContentVisualState();
            SurfaceRoot.Opacity = 1;
            TraySurface.Visibility = Visibility.Visible;
            TraySurface.Opacity = 1;
            _trayContentVisual.Opacity = 1;
            DockPreviewOverlay.Opacity = 0;
            CollapsedHandleRoot.Visibility = Visibility.Collapsed;
            CollapsedHandle.Opacity = 0;
            UpdateItemsView();
        }

        private void ResetExpandedContentVisualState()
        {
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Scale));
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Opacity));
            _trayContentVisual.StopAnimation(nameof(_trayContentVisual.Opacity));
            _collapsedHandleVisual.StopAnimation(nameof(_collapsedHandleVisual.Opacity));
            _traySurfaceVisual.Scale = Vector3.One;
            _traySurfaceVisual.Opacity = 1;
            _trayContentVisual.Opacity = 1;
            TraySurface.RenderTransform = null;
            SurfaceRoot.Opacity = 1;
        }

        private void OnSettingsChanged(object? sender, AppSettings settings)
        {
            _settings = settings.Clone();
            ApplyDockEdge(
                _settings.DockEdge,
                _settings.IndicatorOffset,
                save: false,
                applyBounds: false);

            if (_surfaceState == SurfaceState.Collapsed)
            {
                ApplyCollapsedStateImmediately();
            }
            else if (_surfaceState is SurfaceState.Expanded or SurfaceState.SearchActive)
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

        private void ApplyWindowChromeForState(bool expanded)
        {
            ApplyResizableFrameStyle(expanded);
            ApplyTransparentClientArea(!expanded);
            var nonClientRenderingPolicy = DwmncrpEnabled;
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaNcRenderingPolicy,
                ref nonClientRenderingPolicy,
                Marshal.SizeOf<int>());
            var cornerPreference = expanded ? DwmwcpRound : DwmwcpDoNotRound;
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaWindowCornerPreference,
                ref cornerPreference,
                Marshal.SizeOf<int>());
            var borderColor = DwmColorNone;
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaBorderColor,
                ref borderColor,
                Marshal.SizeOf<int>());
        }

        private void ApplyResizableFrameStyle(bool expanded)
        {
            var style = GetWindowLongPtr(_windowHandle, GwlStyle).ToInt64();
            var updatedStyle = expanded ? style | WsThickFrame : style & ~WsThickFrame;
            if (updatedStyle == style)
            {
                return;
            }

            SetWindowLongPtr(_windowHandle, GwlStyle, new nint(updatedStyle));
            SetWindowPos(
                _windowHandle,
                0,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoActivate | SwpFrameChanged);
        }

        private void ApplyTransparentClientArea(bool transparent)
        {
            nint blurRegion = 0;
            try
            {
                if (transparent)
                {
                    blurRegion = CreateRectRgn(-2, -2, -1, -1);
                }

                var blurBehind = new DwmBlurBehind
                {
                    Flags = transparent ? DwmBbEnable | DwmBbBlurRegion : DwmBbEnable,
                    Enable = transparent ? 1 : 0,
                    BlurRegion = blurRegion,
                    TransitionOnMaximized = 0
                };
                DwmEnableBlurBehindWindow(_windowHandle, ref blurBehind);
            }
            finally
            {
                if (blurRegion != 0)
                {
                    DeleteObject(blurRegion);
                }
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
            if (_isExpanded && _surfaceState == SurfaceState.Expanded)
            {
                _surfaceState = SurfaceState.NativeFlyoutOpen;
            }

            TrayFlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        private void OnTrayFlyoutClosed(object sender, object e)
        {
            if (_surfaceState == SurfaceState.NativeFlyoutOpen)
            {
                _surfaceState = SurfaceState.Expanded;
            }

            TrayFlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        private void OnPositionHandlePointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isExpanded || !GetCursorPos(out _dockDragStartPointer))
            {
                return;
            }

            _isDockDragging = true;
            _dockDragStartSide = _settings.IndicatorSide;
            _dockDragStartOffset = _settings.IndicatorOffset;
            _dockDragTargetSide = _settings.IndicatorSide;
            PositionHandle.CapturePointer(e.Pointer);
            CancelActiveMorphAnimation();
            ApplyExpandedStateImmediately(applyBounds: false);
            _surfaceState = SurfaceState.DockDragging;
            DockDragStarted?.Invoke(this, EventArgs.Empty);

            e.Handled = true;
        }

        private void OnPositionHandlePointerMoved(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isDockDragging)
            {
                return;
            }

            if (!GetCursorPos(out var cursor))
            {
                return;
            }

            var targetSide = GetDockTargetSide(cursor);
            _dockDragTargetSide = targetSide;
            if (targetSide is not null)
            {
                var offset = GetOffsetForDockTarget(targetSide, cursor);
                MoveTowardDockTarget(CalculateExpandedWindowBounds(targetSide, offset), 0.42);
                ShowDockPreview(targetSide);
            }
            else
            {
                MoveTowardDockTarget(
                    CalculateExpandedWindowBounds(_dockDragStartSide, _dockDragStartOffset),
                    0.24);
                HideDockPreview();
            }

            ResetExpandedContentVisualState();
            e.Handled = true;
        }

        private void OnPositionHandlePointerReleased(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_isDockDragging)
            {
                return;
            }

            _isDockDragging = false;
            PositionHandle.ReleasePointerCapture(e.Pointer);
            HideDockPreview();

            if (GetCursorPos(out var cursor) && _dockDragTargetSide is not null)
            {
                ApplyDockEdge(
                    _dockDragTargetSide,
                    GetOffsetForDockTarget(_dockDragTargetSide, cursor),
                    save: true,
                    applyBounds: true);
            }
            else
            {
                ApplyDockEdge(
                    _dockDragStartSide,
                    _dockDragStartOffset,
                    save: false,
                    applyBounds: true);
            }

            ApplyExpandedStateImmediately(applyBounds: false);
            DockDragEnded?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        private string? GetDockTargetSide(NativePoint cursor)
        {
            var workArea = GetPrimaryWorkArea();
            var threshold = ToPhysicalPixels(DockTargetThreshold);
            var topDistance = Math.Abs(cursor.Y - workArea.Top);
            var leftDistance = Math.Abs(cursor.X - workArea.Left);
            var rightDistance = Math.Abs(workArea.Right - cursor.X);
            var closestDistance = Math.Min(topDistance, Math.Min(leftDistance, rightDistance));

            if (closestDistance <= threshold)
            {
                if (closestDistance == topDistance)
                {
                    return "Top";
                }

                return closestDistance == leftDistance ? "Left" : "Right";
            }

            var deltaX = cursor.X - _dockDragStartPointer.X;
            var deltaY = cursor.Y - _dockDragStartPointer.Y;
            var intentThreshold = ToPhysicalPixels(48);
            if (deltaY <= -intentThreshold && Math.Abs(deltaY) >= Math.Abs(deltaX) * 0.75)
            {
                return "Top";
            }

            if (deltaX <= -intentThreshold && Math.Abs(deltaX) >= Math.Abs(deltaY) * 0.75)
            {
                return "Left";
            }

            if (deltaX >= intentThreshold && Math.Abs(deltaX) >= Math.Abs(deltaY) * 0.75)
            {
                return "Right";
            }

            return null;
        }

        private double GetOffsetForDockTarget(string side, NativePoint cursor)
        {
            var workArea = GetPrimaryWorkArea();
            return side == "Top"
                ? Math.Clamp((cursor.X - workArea.Left) / Math.Max(1.0, workArea.Width), 0, 1)
                : Math.Clamp((cursor.Y - workArea.Top) / Math.Max(1.0, workArea.Height), 0, 1);
        }

        private void MoveTowardDockTarget(RectInt32 target, double attraction)
        {
            var current = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            _appWindow.MoveAndResize(new RectInt32(
                Lerp(current.X, target.X, attraction),
                Lerp(current.Y, target.Y, attraction),
                Lerp(current.Width, target.Width, attraction),
                Lerp(current.Height, target.Height, attraction)));
        }

        private void ApplyDockEdge(string side, double offset, bool save, bool applyBounds)
        {
            side = side is "Left" or "Right" or "Top" ? side : "Right";
            var updated = _settings.Clone();
            updated.IndicatorSide = side;
            updated.DockEdge = side;
            updated.IndicatorOffset = Math.Clamp(offset, 0, 1);
            _settings = updated;
            ApplyHandleVisualSettings();
            if (applyBounds)
            {
                _appWindow.MoveAndResize(_isExpanded
                    ? CalculateExpandedWindowBounds(side, updated.IndicatorOffset)
                    : CalculateCollapsedWindowBounds(side, updated.IndicatorOffset));
            }

            if (save)
            {
                _settingsService.Save(updated);
            }
        }

        private void CancelDockDrag(bool restoreOriginalDock)
        {
            if (!_isDockDragging)
            {
                return;
            }

            _isDockDragging = false;
            PositionHandle.ReleasePointerCaptures();
            HideDockPreview();
            if (restoreOriginalDock)
            {
                ApplyDockEdge(
                    _dockDragStartSide,
                    _dockDragStartOffset,
                    save: false,
                    applyBounds: true);
            }

            DockDragEnded?.Invoke(this, EventArgs.Empty);
        }

        private void ShowDockPreview(string side)
        {
            DockPreviewOverlay.Opacity = 0.12;
            DockPreviewOverlay.BorderThickness = side switch
            {
                "Left" => new Thickness(3, 0, 0, 0),
                "Top" => new Thickness(0, 3, 0, 0),
                _ => new Thickness(0, 0, 3, 0)
            };
        }

        private void HideDockPreview()
        {
            DockPreviewOverlay.Opacity = 0;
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
            var workArea = GetPrimaryWorkArea();
            var minimumHeight = ToPhysicalPixels(MinExpandedHeight);
            var maximumHeight = ToPhysicalPixels(MaxExpandedHeight);
            int height;
            int y;

            if (_settings.IndicatorSide == "Top")
            {
                height = Math.Clamp(
                    _verticalResizeStartBounds.Height + (_verticalResizeFromTop ? 0 : pointerDelta),
                    minimumHeight,
                    Math.Min(maximumHeight, workArea.Bottom - _verticalResizeStartBounds.Y));
                y = _verticalResizeStartBounds.Y;
            }
            else
            {
                var halfHeightDelta = _verticalResizeFromTop ? -pointerDelta : pointerDelta;
                var centerY = _verticalResizeStartBounds.Y + (_verticalResizeStartBounds.Height / 2);
                var maxHeightForCenter = Math.Max(
                    minimumHeight,
                    2 * Math.Min(centerY - workArea.Top, workArea.Bottom - centerY));
                height = Math.Clamp(
                    _verticalResizeStartBounds.Height + (2 * halfHeightDelta),
                    minimumHeight,
                    Math.Min(maximumHeight, maxHeightForCenter));
                y = centerY - (height / 2);
            }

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
            if (_isInternalReorderInProgress || _isSettingsOpen || _isDockDragging)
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
            if (_isInternalReorderInProgress || _isSettingsOpen || _isDockDragging)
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
            if (_isInternalReorderInProgress || _isDockDragging)
            {
                e.Handled = true;
                return;
            }

            _dragLeaveTimer.Stop();
            _dragLeaveTimer.Start();
        }

        private async void OnExternalDrop(object sender, DragEventArgs e)
        {
            if (_isInternalReorderInProgress || _isDockDragging)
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
            var hasVisibleItems = _visibleTrayItems.Count > 0;
            var hasSearch = HasSearchQuery();
            var hasFilter = _filterMode != "All";
            var canReorder = _sortMode == "Custom" && !hasFilter && !hasSearch;

            TrayItemsList.CanDragItems = canReorder;
            TrayItemsList.CanReorderItems = canReorder;
            TrayItemsList.ReorderMode = canReorder ? ListViewReorderMode.Enabled : ListViewReorderMode.Disabled;
            ToolTipService.SetToolTip(
                TrayItemsList,
                canReorder ? null : "筛选或搜索时暂不支持拖拽排序");

            EmptyStateContainer.Visibility = hasVisibleItems ? Visibility.Collapsed : Visibility.Visible;
            ItemsContainer.Visibility = hasVisibleItems ? Visibility.Visible : Visibility.Collapsed;

            FilterStatusChip.Visibility = hasFilter ? Visibility.Visible : Visibility.Collapsed;
            SearchStatusChip.Visibility = hasSearch ? Visibility.Visible : Visibility.Collapsed;
            StatusChipsPanel.Visibility = hasFilter || hasSearch ? Visibility.Visible : Visibility.Collapsed;
            UpdateFilterStatus();
            UpdateSearchStatus();

            if (!hasItems)
            {
                StateTitle.Text = "无内容";
                StateSubtitle.Text = "将文件拖拽至此处以暂存至 FileTray";
                StateIcon.Glyph = "\uE8B7";
                return;
            }

            if (!hasVisibleItems && hasSearch)
            {
                StateTitle.Text = "未找到匹配内容";
                StateSubtitle.Text = hasFilter ? "当前筛选和搜索没有交集" : "换个关键词试试";
                StateIcon.Glyph = "\uE721";
                return;
            }

            if (!hasVisibleItems && hasFilter)
            {
                StateTitle.Text = "当前筛选无内容";
                StateSubtitle.Text = "清除筛选可查看全部文件";
                StateIcon.Glyph = "\uE71C";
                return;
            }
        }

        private void OnClearItemsClicked(object sender, RoutedEventArgs e)
        {
            _trayItems.Clear();
            UpdateItemsView();
        }

        private void OnRemoveItemClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string id })
            {
                var item = _trayItems.FirstOrDefault(candidate => candidate.Id == id);
                if (item is not null)
                {
                    _trayItems.Remove(item);
                    UpdateItemsView();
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
            if (_sortMode != "Custom" || _filterMode != "All" || HasSearchQuery())
            {
                e.Cancel = true;
                return;
            }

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
            UpdateItemsView();
        }

        private void OnNewestFirstClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Newest";
            UpdateItemsView();
        }

        private void OnOldestFirstClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Oldest";
            UpdateItemsView();
        }

        private void OnAlphabeticalClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Alphabetical";
            UpdateItemsView();
        }

        private void OnGroupByTypeClicked(object sender, RoutedEventArgs e)
        {
            _sortMode = "Type";
            UpdateItemsView();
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

        private void OnSearchClicked(object sender, RoutedEventArgs e)
        {
            OpenSearchMode();
        }

        private void OpenSearchMode()
        {
            if (_isSearchActive)
            {
                SearchBox.Focus(FocusState.Programmatic);
                return;
            }

            _isSearchActive = true;
            _surfaceState = SurfaceState.SearchActive;
            NormalToolbar.Visibility = Visibility.Collapsed;
            SearchPanel.Visibility = Visibility.Visible;
            SearchStarted?.Invoke(this, EventArgs.Empty);
            SearchBox.Focus(FocusState.Programmatic);
        }

        private void CloseSearchMode(bool clearQuery)
        {
            if (clearQuery)
            {
                _searchQuery = string.Empty;
                SearchBox.Text = string.Empty;
            }

            if (_isSearchActive)
            {
                _isSearchActive = false;
                SearchPanel.Visibility = Visibility.Collapsed;
                NormalToolbar.Visibility = Visibility.Visible;
                _surfaceState = _isExpanded ? SurfaceState.Expanded : SurfaceState.Collapsed;
                SearchEnded?.Invoke(this, EventArgs.Empty);
            }

            UpdateItemsView();
        }

        private void OnCloseSearchClicked(object sender, RoutedEventArgs e)
        {
            CloseSearchMode(clearQuery: false);
        }

        private void OnClearSearchClicked(object sender, RoutedEventArgs e)
        {
            _searchQuery = string.Empty;
            SearchBox.Text = string.Empty;
            UpdateItemsView();
        }

        private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            _searchQuery = sender.Text.Trim();
            UpdateItemsView();
        }

        private void OnSearchBoxKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                CloseSearchMode(clearQuery: true);
                e.Handled = true;
            }
        }

        private void OnSearchBoxLostFocus(object sender, RoutedEventArgs e)
        {
            // Search stays active until Escape or the close button so results can be reviewed.
        }

        private void UpdateFilterStatus()
        {
            FilterStatusText.Text = $"当前筛选：{GetFilterDisplayName(_filterMode)}";
        }

        private void UpdateSearchStatus()
        {
            if (HasSearchQuery())
            {
                SearchStatusText.Text = $"搜索：\"{_searchQuery}\"";
            }
        }

        private void RefreshVisibleItems()
        {
            var visible = ApplyCurrentSort(_trayItems
                .Where(MatchesCurrentFilter)
                .Where(MatchesCurrentSearch));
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

        private bool MatchesCurrentSearch(TrayItem item)
        {
            if (!HasSearchQuery())
            {
                return true;
            }

            var extension = Path.GetExtension(item.SourcePath);
            return ContainsSearchText(item.DisplayName) ||
                   ContainsSearchText(item.SourcePath) ||
                   ContainsSearchText(item.ItemTypeText) ||
                   ContainsSearchText(extension);
        }

        private bool ContainsSearchText(string? value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                   CultureInfo.CurrentCulture.CompareInfo.IndexOf(
                       value,
                       _searchQuery,
                       CompareOptions.IgnoreCase | CompareOptions.IgnoreWidth) >= 0;
        }

        private bool HasSearchQuery()
        {
            return !string.IsNullOrWhiteSpace(_searchQuery);
        }

        private List<TrayItem> ApplyCurrentSort(IEnumerable<TrayItem> items)
        {
            return _sortMode switch
            {
                "Newest" => items.OrderByDescending(item => item.AddedAt).ToList(),
                "Oldest" => items.OrderBy(item => item.AddedAt).ToList(),
                "Type" => items
                    .OrderBy(item => item.ItemTypeText, StringComparer.CurrentCulture)
                    .ThenByDescending(item => item.AddedAt)
                    .ToList(),
                "Alphabetical" => items.OrderBy(item => item, TrayItemNameComparer.Instance).ToList(),
                _ => items.ToList()
            };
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
            if (_sortMode == "Custom" && _filterMode == "All" && !HasSearchQuery())
            {
                var ordered = _visibleTrayItems.ToList();
                _trayItems.Clear();
                foreach (var item in ordered)
                {
                    _trayItems.Add(item);
                }
                return;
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

        private nint HitTestResizeBorder(nint lParam)
        {
            var pointerX = unchecked((short)((long)lParam & 0xFFFF));
            var pointerY = unchecked((short)(((long)lParam >> 16) & 0xFFFF));

            if (!GetWindowRect(_windowHandle, out var rect))
            {
                return HtClient;
            }

            var resizeBorder = ToPhysicalPixels(ResizeBorderThickness);
            var onLeft = pointerX >= rect.Left && pointerX < rect.Left + resizeBorder;
            var onRight = pointerX <= rect.Right && pointerX > rect.Right - resizeBorder;
            if (onLeft && _settings.IndicatorSide != "Left")
            {
                return HtLeft;
            }

            if (onRight && _settings.IndicatorSide != "Right")
            {
                return HtRight;
            }

            return HtClient;
        }

        private void SaveCurrentPanelGeometry()
        {
            _expandedWidth = Math.Max(MinExpandedWidth, ToEffectivePixels(_appWindow.Size.Width));
            _expandedHeight = Math.Max(MinExpandedHeight, ToEffectivePixels(_appWindow.Size.Height));
            var updated = _settings.Clone();
            updated.PanelWidth = _expandedWidth;
            updated.PanelHeight = _expandedHeight;
            updated.DockEdge = updated.IndicatorSide;
            _settings = updated;
            _settingsService.Save(updated);
        }

        private void ApplyMinimumTrackSize(nint lParam)
        {
            var minMaxInfo = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            if (_isExpanded)
            {
                var minimumWidth = ToPhysicalPixels(MinExpandedWidth);
                var minimumHeight = ToPhysicalPixels(MinExpandedHeight);
                minMaxInfo.MinimumTrackSize.X = minimumWidth;
                minMaxInfo.MinimumTrackSize.Y = minimumHeight;
                minMaxInfo.MaximumTrackSize.X = Math.Max(
                    minimumWidth,
                    GetSystemMetrics(SmCxScreen) - ToPhysicalPixels(20));
                minMaxInfo.MaximumTrackSize.Y = Math.Min(
                    ToPhysicalPixels(MaxExpandedHeight),
                    Math.Max(minimumHeight, GetSystemMetrics(SmCyScreen)));
            }
            else
            {
                // Collapsed MoveAndResize calls must not inherit the expanded 260x360 track minimum.
                minMaxInfo.MinimumTrackSize.X = 1;
                minMaxInfo.MinimumTrackSize.Y = 1;
                minMaxInfo.MaximumTrackSize.X = GetSystemMetrics(SmCxScreen);
                minMaxInfo.MaximumTrackSize.Y = GetSystemMetrics(SmCyScreen);
            }

            Marshal.StructureToPtr(minMaxInfo, lParam, false);
        }

        private int ToPhysicalPixels(double effectivePixels)
        {
            return Math.Max(1, (int)Math.Round(effectivePixels * GetDpiForWindow(_windowHandle) / 96.0));
        }

        private int ToEffectivePixels(int physicalPixels)
        {
            return Math.Max(1, (int)Math.Round(physicalPixels * 96.0 / GetDpiForWindow(_windowHandle)));
        }

        private static NativeRect GetPrimaryWorkArea()
        {
            if (SystemParametersInfo(SpiGetWorkArea, 0, out var workArea, 0))
            {
                return workArea;
            }

            return new NativeRect
            {
                Left = 0,
                Top = 0,
                Right = GetSystemMetrics(SmCxScreen),
                Bottom = GetSystemMetrics(SmCyScreen)
            };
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
            DockDragging,
            ExternalDragOver,
            InternalReordering,
            SearchActive,
            NativeFlyoutOpen,
            SettingsOpen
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
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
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

        [StructLayout(LayoutKind.Sequential)]
        private struct DwmBlurBehind
        {
            public uint Flags;
            public int Enable;
            public nint BlurRegion;
            public int TransitionOnMaximized;
        }

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(
            uint uiAction,
            uint uiParam,
            out NativeRect pvParam,
            uint fWinIni);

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

        [DllImport("dwmapi.dll", SetLastError = true)]
        private static extern int DwmEnableBlurBehindWindow(
            nint hwnd,
            ref DwmBlurBehind blurBehind);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool DeleteObject(nint objectHandle);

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
