using Microsoft.UI.Windowing;
using Microsoft.UI.Composition;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Numerics;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.ViewManagement;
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
        private const int DefaultCollapsedHandleLength = 128;
        private const int DefaultCollapsedHandleThickness = 24;
        private const int CollapsedHandleCornerRadius = 12;
        private const int CollapsedHitPadding = 0;
        private const int TopCollapsedHitPadding = 0;
        private const double DefaultCollapsedHandleOpacity = 1;
        private const int ExpandDurationMs = 260;
        private const int CollapseDurationMs = 240;
        private const int DockSnapDurationMs = 200;
        private const int MaxExpandedHeight = 900;
        private const int DwmwaNcRenderingPolicy = 2;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaBorderColor = 34;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private const int DwmwcpDoNotRound = 1;
        private const int DwmwcpRound = 2;
        private const int DwmncrpDisabled = 1;
        private const int DwmncrpEnabled = 2;
        private const uint DwmBbEnable = 0x00000001;
        private const uint DwmBbBlurRegion = 0x00000002;
        private const int DwmColorNone = unchecked((int)0xFFFFFFFE);
        private const uint SpiGetWorkArea = 0x0030;
        private const int DockTargetThreshold = 72;
        private const int DragOutCollapseDistance = 150;
        private const uint ShgfiIcon = 0x000000100;
        private const uint ShgfiSmallIcon = 0x000000001;
        private const uint ShgfiUseFileAttributes = 0x000000010;

        private const int GwlStyle = -16;
        private const int GwlExStyle = -20;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
        private const int WmNcHitTest = 0x0084;
        private const int WmGetMinMaxInfo = 0x0024;
        private const int WmEnterSizeMove = 0x0231;
        private const int WmExitSizeMove = 0x0232;
        private const int WmHotkey = 0x0312;
        private const int WmClipboardUpdate = 0x031D;
        private const uint MonitorDefaultToPrimary = 0x00000001;
        private const uint MonitorDefaultToNearest = 0x00000002;
        private const int ToggleHotkeyId = 0x5101;
        private const int CopyAllHotkeyId = 0x5102;
        private const int CaptureSelectionHotkeyId = 0x5103;
        private const int CopyByIndexHotkeyBaseId = 0x5110;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModNoRepeat = 0x4000;
        private const int ShowWindowHide = 0;
        private const int ShowWindowNoActivate = 4;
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
        private const long WsCaption = 0x00C00000L;
        private const long WsExToolWindow = 0x00000080L;
        private const long WsExAppWindow = 0x00040000L;
        private const long HwndTopmostValue = -1;

        private static readonly nint HwndTopmost = new(HwndTopmostValue);
        private static readonly nuint ResizeSubclassId = 2;

        private readonly AppWindow _appWindow;
        private readonly AppSettingsService _settingsService;
        private readonly TrayItemPersistenceService _itemPersistenceService = new();
        private readonly ObservableCollection<TrayItem> _trayItems = new();
        private readonly ObservableCollection<TrayItem> _visibleTrayItems = new();
        private readonly ObservableCollection<object> _visibleTrayRows = new();
        private readonly HashSet<string> _collapsedTypeGroups = new(StringComparer.Ordinal);
        private readonly nint _windowHandle;
        private readonly DispatcherTimer _dragLeaveTimer;
        private readonly DispatcherTimer _dropConfirmationTimer;
        private readonly DispatcherTimer _dragOutDistanceTimer;
        private DispatcherTimer? _pointerMonitorTimer;
        private readonly SubclassProc _subclassProc;
        private readonly Visual _traySurfaceVisual;
        private readonly Visual _trayContentVisual;
        private readonly Visual _collapsedHandleVisual;
        private readonly UISettings _uiSettings = new();
        private bool _isDarkTheme;
        private bool _isExpanded;
        private bool _hasAppliedPostActivationBounds;
        private bool _isExternalDragActive;
        private bool _isDockDragging;
        private bool _isInternalReorderInProgress;
        private bool _isReorderArmed;
        private bool _canUseInternalReorder;
        private bool _isDraggingItemsOut;
        private bool _isVerticalResizeInProgress;
        private bool _isUserResizing;
        private bool _isApplyingResizeSettings;
        private bool _isSearchActive;
        private bool _itemsLoadStarted;
        private Task? _itemsLoadTask;
        private bool _isSurfaceHidden;
        private bool _clipboardListenerRegistered;
        private bool _isProcessingClipboardUpdate;
        private bool _clipboardUpdatePending;
        private DateTimeOffset _ignoreClipboardUntil;
        private HashSet<string>? _lastAppClipboardPaths;
        private bool _verticalResizeFromTop;
        private int _verticalResizeStartPointerY;
        private RectInt32 _initialResizeBounds;
        private RectInt32 _currentResizeBounds;
        private ResizeKind _activeResizeKind;
        private string _dockDragStartSide = "Right";
        private double _dockDragStartOffset;
        private string? _dockDragTargetSide;
        private NativePoint _dockDragStartPointer;
        private RectInt32 _dockDragStartWindowBounds;
        private NativePoint _dockDragGrabOffsetInWindow;
        private int _morphVersion;
        private int _boundsAnimationVersion;
        private EventHandler<object>? _boundsAnimationHandler;
        private EventHandler<object>? _morphRegionAnimationHandler;
        private bool _collapseAfterExpand;
        private bool _expandAfterCollapse;
        private RectInt32 _morphCollapsedBounds;
        private RectInt32 _morphExpandedBounds;
        private SurfaceState _surfaceState = SurfaceState.Collapsed;
        private string _sortMode = "Custom";
        private string _filterMode = "All";
        private string _searchQuery = string.Empty;
        private string? _previewItemId;
        private int _expandedWidth = DefaultExpandedWidth;
        private int _expandedHeight = DefaultExpandedHeight;
        private AppSettings _settings;
        private NativeRect? _targetWorkArea;

        public event EventHandler? SurfacePointerEntered;
        public event EventHandler? SurfacePointerExited;
        public event EventHandler? TrayFlyoutOpened;
        public event EventHandler? TrayFlyoutClosed;
        public event EventHandler? ExternalDragStarted;
        public event EventHandler? ExternalDragEnded;
        public event EventHandler? InternalReorderStarted;
        public event EventHandler? InternalReorderEnded;
        public event EventHandler? ItemsDragOutStarted;
        public event EventHandler? ItemsDragOutEnded;
        public event EventHandler? DockDragStarted;
        public event EventHandler? DockDragEnded;
        public event EventHandler? SearchStarted;
        public event EventHandler? SearchEnded;
        public event EventHandler? SettingsRequested;

        public EdgeTrayWindow(AppSettingsService settingsService)
        {
            InitializeComponent();
            LocalizationService.Apply(SurfaceRoot);
            Title = LocalizationService.T(Title);
            _traySurfaceVisual = ElementCompositionPreview.GetElementVisual(TraySurface);
            _trayContentVisual = ElementCompositionPreview.GetElementVisual(TrayContentRoot);
            _collapsedHandleVisual = ElementCompositionPreview.GetElementVisual(CollapsedHandlePill);
            ElementCompositionPreview.SetIsTranslationEnabled(TraySurface, true);
            _settingsService = settingsService;
            _settings = _settingsService.Current.Clone();
            _expandedWidth = _settings.PanelWidth;
            _expandedHeight = _settings.PanelHeight;
            TrayItemsList.ItemsSource = _visibleTrayRows;

            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);
            _appWindow.Changed += OnAppWindowChanged;
            SystemBackdrop = new DesktopAcrylicBackdrop();
            WindowIconService.Apply(_appWindow);
            ApplySystemTheme();
            _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;

            ConfigurePresenter();
            ApplyWindowChromeForState(expanded: false);
            HideFromTaskbar();
            ApplyCollapsedStateImmediately();
            SetAlwaysOnTop();

            _subclassProc = WindowSubclassProc;
            SetWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId, 0);
            RegisterConfiguredHotkeys();
            Closed += (_, _) =>
            {
                CancelBoundsAnimation();
                _pointerMonitorTimer?.Stop();
                UnregisterHotKey(_windowHandle, ToggleHotkeyId);
                UnregisterHotKey(_windowHandle, CopyAllHotkeyId);
                UnregisterConfiguredActionHotkeys();
                UpdateClipboardListener(enable: false);
                _appWindow.Changed -= OnAppWindowChanged;
                _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;
                _settingsService.SettingsChanged -= OnSettingsChanged;
                RemoveWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId);
            };

            SurfaceRoot.PointerEntered += (_, _) => SurfacePointerEntered?.Invoke(this, EventArgs.Empty);
            SurfaceRoot.PointerExited += (_, _) => SurfacePointerExited?.Invoke(this, EventArgs.Empty);
            SurfaceRoot.DragEnter += OnExternalDragEnter;
            SurfaceRoot.DragOver += OnExternalDragOver;
            SurfaceRoot.DragLeave += OnExternalDragLeave;
            SurfaceRoot.Drop += OnExternalDrop;
            TopDockHandle.PointerPressed += OnPositionHandlePointerPressed;
            TopDockHandle.PointerMoved += OnPositionHandlePointerMoved;
            TopDockHandle.PointerReleased += OnPositionHandlePointerReleased;
            TopDockHandle.PointerCanceled += OnPositionHandlePointerCanceled;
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

            _dragOutDistanceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _dragOutDistanceTimer.Tick += (_, _) => MonitorDragOutDistance();

            // The collapsed edge handle is the entry point on each display. Keep
            // it on the monitor currently under the pointer, including monitors
            // with negative coordinates or a different DPI scale.
            _pointerMonitorTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(120)
            };
            _pointerMonitorTimer.Tick += (_, _) => SyncPointerDisplayWhileCollapsed();
        }

        private void OnSystemColorValuesChanged(UISettings sender, object args)
        {
            DispatcherQueue.TryEnqueue(ApplySystemTheme);
        }

        private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
        {
            if (!args.DidSizeChange || !_isExpanded ||
                _surfaceState is SurfaceState.Expanding or SurfaceState.Collapsing)
            {
                return;
            }

            // A window region does not resize with its HWND. Keep the outer clip
            // synchronized during both native and XAML-driven live resizing so
            // the newly exposed area never becomes transparent.
            ApplyExpandedWindowRegion();
        }

        private void ApplySystemTheme()
        {
            var background = _uiSettings.GetColorValue(UIColorType.Background);
            _isDarkTheme = background.R < 128 && background.G < 128 && background.B < 128;
            SurfaceRoot.RequestedTheme = _isDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
            SurfaceRoot.Background = new SolidColorBrush(Colors.Transparent);
            ApplyTitleBarTheme();
        }

        private void ApplyTitleBarTheme()
        {
            var fill = _isExpanded
                ? GetExpandedSurfaceColor()
                : GetCollapsedHandleColor();
            var foreground = ColorHelper.FromArgb(255, 247, 247, 247);
            var transparent = Colors.Transparent;
            _appWindow.TitleBar.BackgroundColor = fill;
            _appWindow.TitleBar.InactiveBackgroundColor = fill;
            _appWindow.TitleBar.ButtonBackgroundColor = transparent;
            _appWindow.TitleBar.ButtonInactiveBackgroundColor = transparent;

            var captionColor = ToColorRef(fill);
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaCaptionColor,
                ref captionColor,
                Marshal.SizeOf<int>());
            var textColor = ToColorRef(foreground);
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaTextColor,
                ref textColor,
                Marshal.SizeOf<int>());
        }

        public void ShowSurface()
        {
            _isSurfaceHidden = false;
            _pointerMonitorTimer?.Start();
            Activate();
            SetAlwaysOnTop();
            CaptureTargetWorkArea();
            if (!_itemsLoadStarted)
            {
                _itemsLoadStarted = true;
                _itemsLoadTask = RestoreTrayItemsAsync();
            }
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

        private async Task RestoreTrayItemsAsync()
        {
            var restoredItems = await _itemPersistenceService.LoadAsync();
            foreach (var item in restoredItems)
            {
                item.ItemTypeText = GetTypeGroupDisplayName(GetItemCategory(item));
                item.PropertyChanged += OnTrayItemPropertyChanged;
                _trayItems.Add(item);
                _ = LoadThumbnailAsync(item);
            }

            NormalizeCustomOrder();
            UpdateItemsView();
            await SaveTrayItemsAsync();
            if (!string.IsNullOrWhiteSpace(_itemPersistenceService.LastLoadMessage))
            {
                ShowUserMessage(_itemPersistenceService.LastLoadMessage, InfoBarSeverity.Warning);
            }
        }

        public void Expand()
        {
            if (_isDockDragging)
            {
                return;
            }

            if (_surfaceState == SurfaceState.Collapsing)
            {
                _expandAfterCollapse = true;
                _collapseAfterExpand = false;
                return;
            }

            if (_surfaceState == SurfaceState.Expanding)
            {
                _collapseAfterExpand = false;
                return;
            }

            if (_surfaceState is SurfaceState.Expanded or
                SurfaceState.UserResizing or SurfaceState.DockDragging or
                SurfaceState.InternalReordering or SurfaceState.SearchActive)
            {
                return;
            }

            // Resolve once for this presentation. Re-querying the cursor while
            // animation/layout is running can switch monitors mid-transition.
            CaptureTargetWorkArea();
            BeginExpandAnimation();
        }

        public void Collapse()
        {
            if (_surfaceState == SurfaceState.Expanding)
            {
                _collapseAfterExpand = true;
                _expandAfterCollapse = false;
                return;
            }

            if (_surfaceState == SurfaceState.Collapsing)
            {
                _expandAfterCollapse = false;
                return;
            }

            if (_surfaceState is SurfaceState.Collapsed ||
                _isInternalReorderInProgress || _isDockDragging ||
                _isUserResizing || _isVerticalResizeInProgress || _isSearchActive)
            {
                return;
            }

            if (_isExpanded && !_isInternalReorderInProgress && !_isDockDragging)
            {
                _expandedWidth = Math.Max(MinExpandedWidth, ToEffectivePixels(_appWindow.Size.Width));
                _expandedHeight = Math.Max(MinExpandedHeight, ToEffectivePixels(_appWindow.Size.Height));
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
            // Settings is intentionally non-modal: the edge tray remains usable
            // while the settings window is open.
        }

        private void BeginExpandAnimation()
        {
            CancelActiveMorphAnimation();
            CancelBoundsAnimation();
            _surfaceState = SurfaceState.Expanding;
            _collapseAfterExpand = false;
            _expandAfterCollapse = false;
            _morphCollapsedBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            _morphExpandedBounds = CalculateExpandedWindowBounds(
                _settings.IndicatorSide,
                _settings.IndicatorOffset);
            var startScale = GetMorphScale(_morphCollapsedBounds, _morphExpandedBounds);
            var startTranslation = GetMorphTranslation(_morphCollapsedBounds, _morphExpandedBounds);

            SurfaceRoot.Background = new SolidColorBrush(Colors.Transparent);
            _isExpanded = true;
            ApplyMorphWindowRegion(GetCollapsedMorphLocalBounds(), CollapsedHandleCornerRadius);
            ApplyWindowChromeForMorph();
            _appWindow.MoveAndResize(_morphExpandedBounds);
            ResetExpandedContentVisualState();
            ConfigureCollapsedHandleForMorph(_morphCollapsedBounds, _morphExpandedBounds);
            TraySurface.Visibility = Visibility.Visible;
            TraySurface.Opacity = 1;
            CollapsedHandleRoot.Visibility = Visibility.Visible;
            CollapsedHandlePill.Visibility = Visibility.Visible;
            CollapsedHandlePill.Opacity = DefaultCollapsedHandleOpacity;

            _traySurfaceVisual.CenterPoint = Vector3.Zero;
            _traySurfaceVisual.Scale = startScale;
            TraySurface.Translation = startTranslation;
            _traySurfaceVisual.Opacity = 1;
            _trayContentVisual.Opacity = 0;
            _collapsedHandleVisual.Opacity = 1;
            StartPanelMorphAnimation(
                Vector3.One,
                Vector3.Zero,
                expanding: true,
                ExpandDurationMs,
                FinishExpandAnimation);
        }

        private void BeginCollapseAnimation()
        {
            CancelActiveMorphAnimation();
            CancelBoundsAnimation();
            _surfaceState = SurfaceState.Collapsing;
            _expandAfterCollapse = false;
            _collapseAfterExpand = false;
            _isExpanded = true;
            _morphExpandedBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            _morphCollapsedBounds = CalculateCollapsedWindowBounds(
                _settings.IndicatorSide,
                _settings.IndicatorOffset);
            var targetScale = GetMorphScale(_morphCollapsedBounds, _morphExpandedBounds);
            var targetTranslation = GetMorphTranslation(_morphCollapsedBounds, _morphExpandedBounds);

            SurfaceRoot.Background = new SolidColorBrush(Colors.Transparent);
            ApplyMorphWindowRegion(GetExpandedMorphLocalBounds(), TraySurface.CornerRadius.TopLeft);
            ApplyWindowChromeForMorph();
            ResetExpandedContentVisualState();
            ConfigureCollapsedHandleForMorph(_morphCollapsedBounds, _morphExpandedBounds);
            TraySurface.Visibility = Visibility.Visible;
            TraySurface.Opacity = 1;
            CollapsedHandleRoot.Visibility = Visibility.Visible;
            CollapsedHandlePill.Visibility = Visibility.Visible;
            CollapsedHandlePill.Opacity = DefaultCollapsedHandleOpacity;
            _traySurfaceVisual.CenterPoint = Vector3.Zero;
            _traySurfaceVisual.Scale = Vector3.One;
            TraySurface.Translation = Vector3.Zero;
            _trayContentVisual.Opacity = 1;
            _collapsedHandleVisual.Opacity = 0;
            StartPanelMorphAnimation(
                targetScale,
                targetTranslation,
                expanding: false,
                CollapseDurationMs,
                FinishCollapseAnimation);
        }

        private void FinishExpandAnimation()
        {
            // Match the base values to the animated endpoint before stopping the
            // animations, so Composition cannot reveal the start transform again.
            _traySurfaceVisual.Scale = Vector3.One;
            TraySurface.Translation = Vector3.Zero;
            _traySurfaceVisual.Opacity = 1;
            _trayContentVisual.Opacity = 1;
            _collapsedHandleVisual.Opacity = 0;
            ApplyExpandedStateImmediately();
            if (_collapseAfterExpand)
            {
                _collapseAfterExpand = false;
                BeginCollapseAnimation();
            }
        }

        private void FinishCollapseAnimation()
        {
            var expandAfterCollapse = _expandAfterCollapse;
            _expandAfterCollapse = false;

            // Keep the last composition frame visible while the HWND adopts the
            // same screen-space bounds. Resetting first causes a one-frame flash.
            _collapsedHandleVisual.Opacity = 1;
            _traySurfaceVisual.Opacity = 0;
            _trayContentVisual.Opacity = 0;
            TraySurface.Opacity = 0;
            TraySurface.Visibility = Visibility.Collapsed;
            _isExpanded = false;
            ApplyWindowChromeForState(expanded: false);
            _appWindow.MoveAndResize(_morphCollapsedBounds);
            ApplyHandleVisualSettings();
            CollapsedHandlePill.CornerRadius = GetCollapsedHandleCornerRadius();
            SurfaceRoot.Background = new SolidColorBrush(Colors.Transparent);
            ApplyCollapsedWindowRegion();
            CancelActiveMorphAnimation();
            ResetExpandedContentVisualState();
            CollapsedHandleRoot.Visibility = Visibility.Visible;
            CollapsedHandleRoot.Opacity = 1;
            CollapsedHandlePill.Visibility = Visibility.Visible;
            CollapsedHandlePill.Opacity = DefaultCollapsedHandleOpacity;
            _collapsedHandleVisual.Opacity = 1;
            _surfaceState = SurfaceState.Collapsed;
            ShowNormalState();

            if (expandAfterCollapse)
            {
                BeginExpandAnimation();
            }
        }

        private void StartPanelMorphAnimation(
            Vector3 targetScale,
            Vector3 targetTranslation,
            bool expanding,
            int durationMilliseconds,
            Action completed)
        {
            var version = ++_morphVersion;
            var compositor = _traySurfaceVisual.Compositor;
            var easing = compositor.CreateCubicBezierEasingFunction(
                new Vector2(0.4f, 0.0f),
                new Vector2(0.2f, 1.0f));
            var scaleAnimation = compositor.CreateVector3KeyFrameAnimation();
            scaleAnimation.InsertKeyFrame(1, targetScale, easing);
            scaleAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var translationAnimation = compositor.CreateVector3KeyFrameAnimation();
            translationAnimation.InsertKeyFrame(1, targetTranslation, easing);
            translationAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var contentOpacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            var handleOpacityAnimation = compositor.CreateScalarKeyFrameAnimation();
            if (expanding)
            {
                contentOpacityAnimation.InsertKeyFrame(0.22f, 0);
                contentOpacityAnimation.InsertKeyFrame(1, 1, easing);
                handleOpacityAnimation.InsertKeyFrame(0.16f, 1);
                handleOpacityAnimation.InsertKeyFrame(0.56f, 0, easing);
                handleOpacityAnimation.InsertKeyFrame(1, 0);
            }
            else
            {
                contentOpacityAnimation.InsertKeyFrame(0.38f, 1);
                contentOpacityAnimation.InsertKeyFrame(0.72f, 0, easing);
                contentOpacityAnimation.InsertKeyFrame(1, 0);
                handleOpacityAnimation.InsertKeyFrame(0.42f, 0);
                handleOpacityAnimation.InsertKeyFrame(0.82f, 1, easing);
                handleOpacityAnimation.InsertKeyFrame(1, 1);
            }

            contentOpacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            handleOpacityAnimation.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            _traySurfaceVisual.StartAnimation(nameof(_traySurfaceVisual.Scale), scaleAnimation);
            _traySurfaceVisual.Properties.StartAnimation("Translation", translationAnimation);
            _trayContentVisual.StartAnimation(nameof(_trayContentVisual.Opacity), contentOpacityAnimation);
            _collapsedHandleVisual.StartAnimation(
                nameof(_collapsedHandleVisual.Opacity),
                handleOpacityAnimation);
            batch.End();
            StartMorphWindowRegionAnimation(version, expanding, durationMilliseconds);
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
            _traySurfaceVisual.Properties.StopAnimation("Translation");
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Opacity));
            _trayContentVisual.StopAnimation(nameof(_trayContentVisual.Opacity));
            _collapsedHandleVisual.StopAnimation(nameof(_collapsedHandleVisual.Opacity));
            CancelMorphWindowRegionAnimation();
        }

        private Vector3 GetMorphScale(RectInt32 collapsedBounds, RectInt32 expandedBounds)
        {
            return new Vector3(
                Math.Clamp((float)collapsedBounds.Width / Math.Max(1, expandedBounds.Width), 0.01f, 1),
                Math.Clamp((float)collapsedBounds.Height / Math.Max(1, expandedBounds.Height), 0.01f, 1),
                1);
        }

        private Vector3 GetMorphTranslation(RectInt32 collapsedBounds, RectInt32 expandedBounds)
        {
            return new Vector3(
                ToEffectiveOffset(collapsedBounds.X - expandedBounds.X),
                ToEffectiveOffset(collapsedBounds.Y - expandedBounds.Y),
                0);
        }

        private RectInt32 GetCollapsedMorphLocalBounds()
        {
            return new RectInt32(
                _morphCollapsedBounds.X - _morphExpandedBounds.X,
                _morphCollapsedBounds.Y - _morphExpandedBounds.Y,
                _morphCollapsedBounds.Width,
                _morphCollapsedBounds.Height);
        }

        private RectInt32 GetExpandedMorphLocalBounds()
        {
            return new RectInt32(0, 0, _morphExpandedBounds.Width, _morphExpandedBounds.Height);
        }

        private void ConfigureCollapsedHandleForMorph(
            RectInt32 collapsedBounds,
            RectInt32 expandedBounds)
        {
            CollapsedHandlePill.Width = ToEffectivePixels(collapsedBounds.Width);
            CollapsedHandlePill.Height = ToEffectivePixels(collapsedBounds.Height);
            CollapsedHandlePill.HorizontalAlignment = HorizontalAlignment.Left;
            CollapsedHandlePill.VerticalAlignment = VerticalAlignment.Top;
            CollapsedHandlePill.Margin = new Thickness(
                ToEffectiveOffset(collapsedBounds.X - expandedBounds.X),
                ToEffectiveOffset(collapsedBounds.Y - expandedBounds.Y),
                0,
                0);
        }

        private RectInt32 GetExpandedBounds()
        {
            return CalculateExpandedWindowBounds(_settings.IndicatorSide, _settings.IndicatorOffset);
        }

        private RectInt32 CalculateExpandedWindowBounds(string side, double offset)
        {
            var workArea = GetTargetWorkArea();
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
            var workArea = GetTargetWorkArea();
            var visibleLength = ToPhysicalPixels(GetCollapsedVisibleLength());
            var visibleThickness = ToPhysicalPixels(GetCollapsedVisibleThickness());
            var hitPadding = ToPhysicalPixels(side == "Top" ? TopCollapsedHitPadding : CollapsedHitPadding);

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

        private static int GetCollapsedVisibleThickness()
        {
            return DefaultCollapsedHandleThickness;
        }

        private static int GetCollapsedPillLength()
        {
            return GetCollapsedVisibleLength();
        }

        private int GetCollapsedPillThickness()
        {
            return GetCollapsedVisibleThickness();
        }

        private CornerRadius GetCollapsedHandleCornerRadius()
        {
            return new CornerRadius(CollapsedHandleCornerRadius);
        }

        private Windows.UI.Color GetExpandedSurfaceColor()
        {
            return _isDarkTheme
                ? ColorHelper.FromArgb(255, 36, 36, 36)
                : ColorHelper.FromArgb(255, 247, 247, 247);
        }

        private Windows.UI.Color GetCollapsedHandleColor()
        {
            return _isDarkTheme
                ? ColorHelper.FromArgb(255, 44, 44, 46)
                : ColorHelper.FromArgb(255, 247, 248, 250);
        }

        private Windows.UI.Color GetCollapsedHandleGlyphColor()
        {
            return _isDarkTheme
                ? ColorHelper.FromArgb(255, 242, 242, 243)
                : ColorHelper.FromArgb(255, 74, 85, 99);
        }

        private Brush GetSurfaceFillBrush()
        {
            return new SolidColorBrush(GetExpandedSurfaceColor());
        }

        private static int ToColorRef(Windows.UI.Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

        private void ApplyHandleVisualSettings()
        {
            _expandedWidth = _settings.PanelWidth;
            _expandedHeight = _settings.PanelHeight;

            CollapsedHandlePill.Width = _settings.IndicatorSide == "Top"
                ? GetCollapsedPillLength()
                : GetCollapsedPillThickness();
            CollapsedHandlePill.Height = _settings.IndicatorSide == "Top"
                ? GetCollapsedPillThickness()
                : GetCollapsedPillLength();
            // Keep the pill as one opaque, antialiased surface. A translucent
            // fill plus a second XAML stroke was visually stacking with the HWND
            // region edge and produced the double-outline seen on some desktops.
            CollapsedHandlePill.Background = new SolidColorBrush(GetCollapsedHandleColor());
            CollapsedHandlePill.BorderThickness = new Thickness(0);
            CollapsedHandleIcon.Foreground = new SolidColorBrush(GetCollapsedHandleGlyphColor());
            CollapsedHandlePill.Opacity = DefaultCollapsedHandleOpacity;
            CollapsedHandlePill.HorizontalAlignment = _settings.IndicatorSide == "Left"
                ? HorizontalAlignment.Left
                : _settings.IndicatorSide == "Right"
                    ? HorizontalAlignment.Right
                    : HorizontalAlignment.Center;
            CollapsedHandlePill.VerticalAlignment = _settings.IndicatorSide == "Top"
                ? VerticalAlignment.Top
                : VerticalAlignment.Center;
            CollapsedHandlePill.Margin = new Thickness(0);
            CollapsedHandleIcon.Glyph = _settings.IndicatorSide switch
            {
                "Left" => "\uE76C",
                "Top" => "\uE70D",
                _ => "\uE76B"
            };
        }

        private void ApplyCollapsedStateImmediately()
        {
            CancelActiveMorphAnimation();
            CancelBoundsAnimation();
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
            _trayContentVisual.Opacity = 1;
            DockPreviewOverlay.Opacity = 0;
            DropStateTint.Opacity = 0;
            CollapsedHandleRoot.Visibility = Visibility.Visible;
            CollapsedHandleRoot.Opacity = 1;
            CollapsedHandlePill.Visibility = Visibility.Visible;
            CollapsedHandlePill.CornerRadius = GetCollapsedHandleCornerRadius();
            CollapsedHandlePill.Opacity = DefaultCollapsedHandleOpacity;

            _appWindow.MoveAndResize(CalculateCollapsedWindowBounds(
                _settings.IndicatorSide,
                _settings.IndicatorOffset));
            ApplyCollapsedWindowRegion();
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
            ApplyExpandedWindowRegion();
            ResetExpandedContentVisualState();
            SurfaceRoot.Background = new SolidColorBrush(Colors.Transparent);
            SurfaceRoot.Opacity = 1;
            TraySurface.Visibility = Visibility.Visible;
            TraySurface.Opacity = 1;
            _trayContentVisual.Opacity = 1;
            DockPreviewOverlay.Opacity = 0;
            CollapsedHandleRoot.Visibility = Visibility.Collapsed;
            CollapsedHandlePill.Opacity = 0;
            UpdateItemsView();
        }

        private void ResetExpandedContentVisualState()
        {
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Scale));
            _traySurfaceVisual.Properties.StopAnimation("Translation");
            _traySurfaceVisual.StopAnimation(nameof(_traySurfaceVisual.Opacity));
            _trayContentVisual.StopAnimation(nameof(_trayContentVisual.Opacity));
            _collapsedHandleVisual.StopAnimation(nameof(_collapsedHandleVisual.Opacity));
            _traySurfaceVisual.Scale = Vector3.One;
            TraySurface.Translation = Vector3.Zero;
            _traySurfaceVisual.Opacity = 1;
            _trayContentVisual.Opacity = 1;
            _collapsedHandleVisual.Scale = Vector3.One;
            _collapsedHandleVisual.Offset = Vector3.Zero;
            _collapsedHandleVisual.CenterPoint = Vector3.Zero;
            _collapsedHandleVisual.RotationAngle = 0;
            _collapsedHandleVisual.Clip = null;
            CollapsedHandlePill.RenderTransform = null;
            TraySurface.RenderTransform = null;
            SurfaceRoot.Opacity = 1;
        }

        private void OnSettingsChanged(object? sender, AppSettings settings)
        {
            _settings = settings.Clone();
            _targetWorkArea = null;
            RegisterConfiguredHotkeys();
            if (_isUserResizing || _isApplyingResizeSettings)
            {
                return;
            }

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
                presenter.IsResizable = false;
            }
        }

        private void ApplyWindowChromeForState(bool expanded)
        {
            if (expanded)
            {
                SetWindowRgn(_windowHandle, 0, true);
            }

            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = expanded;
            }

            ApplyResizableFrameStyle(expanded);
            ApplyTransparentClientArea(transparent: false);
            var nonClientRenderingPolicy = expanded ? DwmncrpEnabled : DwmncrpDisabled;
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

        private void ApplyWindowChromeForMorph()
        {
            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsResizable = false;
            }

            ApplyResizableFrameStyle(expanded: false);
            ApplyTransparentClientArea(transparent: false);
            var nonClientRenderingPolicy = DwmncrpDisabled;
            DwmSetWindowAttribute(
                _windowHandle,
                DwmwaNcRenderingPolicy,
                ref nonClientRenderingPolicy,
                Marshal.SizeOf<int>());
            var cornerPreference = DwmwcpDoNotRound;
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

        private void StartMorphWindowRegionAnimation(
            int version,
            bool expanding,
            int durationMilliseconds)
        {
            CancelMorphWindowRegionAnimation();
            var collapsed = GetCollapsedMorphLocalBounds();
            var expanded = GetExpandedMorphLocalBounds();
            var startBounds = expanding ? collapsed : expanded;
            var targetBounds = expanding ? expanded : collapsed;
            var startRadius = expanding
                ? (double)CollapsedHandleCornerRadius
                : TraySurface.CornerRadius.TopLeft;
            var targetRadius = expanding
                ? TraySurface.CornerRadius.TopLeft
                : (double)CollapsedHandleCornerRadius;
            var startedAt = DateTimeOffset.UtcNow;
            EventHandler<object>? handler = null;
            handler = (_, _) =>
            {
                if (version != _morphVersion)
                {
                    return;
                }

                var elapsed = (DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;
                var progress = Math.Clamp(elapsed / Math.Max(1, durationMilliseconds), 0, 1);
                var eased = MaterialEase(progress);
                ApplyMorphWindowRegion(
                    BlendBounds(startBounds, targetBounds, eased),
                    Lerp(startRadius, targetRadius, eased));

                if (progress < 1)
                {
                    return;
                }

                CompositionTarget.Rendering -= handler;
                if (ReferenceEquals(_morphRegionAnimationHandler, handler))
                {
                    _morphRegionAnimationHandler = null;
                }
            };
            _morphRegionAnimationHandler = handler;
            CompositionTarget.Rendering += handler;
        }

        private void CancelMorphWindowRegionAnimation()
        {
            if (_morphRegionAnimationHandler is null)
            {
                return;
            }

            CompositionTarget.Rendering -= _morphRegionAnimationHandler;
            _morphRegionAnimationHandler = null;
        }

        private void ApplyMorphWindowRegion(RectInt32 bounds, double cornerRadius)
        {
            var cornerDiameter = Math.Max(1, 2 * ToPhysicalPixels(cornerRadius));
            var region = CreateRoundRectRgn(
                bounds.X,
                bounds.Y,
                bounds.X + Math.Max(1, bounds.Width) + 1,
                bounds.Y + Math.Max(1, bounds.Height) + 1,
                cornerDiameter,
                cornerDiameter);
            if (region == 0)
            {
                return;
            }

            if (SetWindowRgn(_windowHandle, region, true) == 0)
            {
                DeleteObject(region);
            }
        }

        private static double MaterialEase(double progress)
        {
            // Match cubic-bezier(0.4, 0, 0.2, 1) used by the Composition animation.
            var low = 0.0;
            var high = 1.0;
            for (var iteration = 0; iteration < 12; iteration++)
            {
                var middle = (low + high) / 2;
                if (CubicBezierCoordinate(middle, 0.4, 0.2) < progress)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return CubicBezierCoordinate((low + high) / 2, 0, 1);
        }

        private static double CubicBezierCoordinate(double progress, double first, double second)
        {
            var inverse = 1 - progress;
            return (3 * inverse * inverse * progress * first) +
                   (3 * inverse * progress * progress * second) +
                   (progress * progress * progress);
        }

        private void ApplyCollapsedWindowRegion()
        {
            var width = Math.Max(1, _appWindow.Size.Width);
            var height = Math.Max(1, _appWindow.Size.Height);
            var cornerDiameter = Math.Max(1, 2 * ToPhysicalPixels(CollapsedHandleCornerRadius));
            var region = CreateRoundRectRgn(
                0,
                0,
                width,
                height,
                cornerDiameter,
                cornerDiameter);
            if (region == 0)
            {
                return;
            }

            if (SetWindowRgn(_windowHandle, region, true) == 0)
            {
                DeleteObject(region);
            }
        }

        private void ApplyExpandedWindowRegion()
        {
            var width = Math.Max(1, _appWindow.Size.Width);
            var height = Math.Max(1, _appWindow.Size.Height);
            var cornerDiameter = Math.Max(
                1,
                2 * ToPhysicalPixels(TraySurface.CornerRadius.TopLeft));
            var region = CreateRoundRectRgn(
                0,
                0,
                width + 1,
                height + 1,
                cornerDiameter,
                cornerDiameter);
            if (region == 0)
            {
                return;
            }

            if (SetWindowRgn(_windowHandle, region, true) == 0)
            {
                DeleteObject(region);
            }
        }

        private void ApplyResizableFrameStyle(bool expanded)
        {
            var style = GetWindowLongPtr(_windowHandle, GwlStyle).ToInt64();
            var updatedStyle = expanded ? style | WsThickFrame : style & ~WsThickFrame;
            updatedStyle &= ~WsCaption;
            if (updatedStyle == style)
            {
                ApplyTitleBarTheme();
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
            ApplyTitleBarTheme();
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
            if (!_isExpanded || _isUserResizing || _isInternalReorderInProgress ||
                _isExternalDragActive || !GetCursorPos(out _dockDragStartPointer))
            {
                return;
            }

            _isDockDragging = true;
            _dockDragStartSide = _settings.IndicatorSide;
            _dockDragStartOffset = _settings.IndicatorOffset;
            _dockDragTargetSide = _settings.IndicatorSide;
            _dockDragStartWindowBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            _dockDragGrabOffsetInWindow = new NativePoint
            {
                X = _dockDragStartPointer.X - _dockDragStartWindowBounds.X,
                Y = _dockDragStartPointer.Y - _dockDragStartWindowBounds.Y
            };
            TopDockHandle.CapturePointer(e.Pointer);
            CancelActiveMorphAnimation();
            CancelBoundsAnimation();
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
            var anchoredBounds = CalculatePointerAnchoredDockDragBounds(cursor);
            if (targetSide is not null)
            {
                var offset = GetOffsetForDockTarget(targetSide, anchoredBounds);
                var dockedBounds = CalculateExpandedWindowBounds(targetSide, offset);
                var magneticStrength = GetDockMagneticStrength(targetSide, cursor);
                _appWindow.MoveAndResize(BlendBounds(anchoredBounds, dockedBounds, magneticStrength));
                ShowDockPreview(targetSide);
            }
            else
            {
                _appWindow.MoveAndResize(anchoredBounds);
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

            TopDockHandle.ReleasePointerCapture(e.Pointer);
            HideDockPreview();

            if (GetCursorPos(out var cursor) && _dockDragTargetSide is not null)
            {
                CaptureTargetWorkArea(cursor);
                var anchoredBounds = CalculatePointerAnchoredDockDragBounds(cursor);
                FinishDockDrag(
                    _dockDragTargetSide,
                    GetOffsetForDockTarget(_dockDragTargetSide, anchoredBounds),
                    save: true);
            }
            else
            {
                FinishDockDrag(
                    _dockDragStartSide,
                    _dockDragStartOffset,
                    save: false);
            }

            e.Handled = true;
        }

        private void OnPositionHandlePointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (!_isDockDragging)
            {
                return;
            }

            TopDockHandle.ReleasePointerCapture(e.Pointer);
            HideDockPreview();
            FinishDockDrag(_dockDragStartSide, _dockDragStartOffset, save: false);
            e.Handled = true;
        }

        private string? GetDockTargetSide(NativePoint cursor)
        {
            var workArea = CaptureTargetWorkArea(cursor);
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

            return null;
        }

        private RectInt32 CalculatePointerAnchoredDockDragBounds(NativePoint cursor)
        {
            var workArea = GetTargetWorkArea();
            var x = cursor.X - _dockDragGrabOffsetInWindow.X;
            var y = cursor.Y - _dockDragGrabOffsetInWindow.Y;
            x = Math.Clamp(x, workArea.Left - _dockDragStartWindowBounds.Width + 32, workArea.Right - 32);
            y = Math.Clamp(y, workArea.Top, workArea.Bottom - 32);
            return new RectInt32(
                x,
                y,
                _dockDragStartWindowBounds.Width,
                _dockDragStartWindowBounds.Height);
        }

        private double GetOffsetForDockTarget(string side, RectInt32 anchoredBounds)
        {
            var workArea = GetTargetWorkArea();
            return side == "Top"
                ? Math.Clamp(
                    (anchoredBounds.X - workArea.Left) /
                    Math.Max(1.0, workArea.Width - anchoredBounds.Width),
                    0,
                    1)
                : Math.Clamp(
                    (anchoredBounds.Y - workArea.Top) /
                    Math.Max(1.0, workArea.Height - anchoredBounds.Height),
                    0,
                    1);
        }

        private double GetDockMagneticStrength(string side, NativePoint cursor)
        {
            var workArea = GetTargetWorkArea();
            var distance = side switch
            {
                "Left" => Math.Abs(cursor.X - workArea.Left),
                "Top" => Math.Abs(cursor.Y - workArea.Top),
                _ => Math.Abs(workArea.Right - cursor.X)
            };
            var threshold = ToPhysicalPixels(DockTargetThreshold);
            if (distance > threshold) return 0;

            var proximity = 1 - Math.Clamp(distance / Math.Max(1.0, threshold), 0, 1);
            // Keep the pointer anchored to the window while dragging. The edge
            // becomes noticeably magnetic only at close range; release still
            // performs the final, exact dock.
            return 0.08 + (0.52 * proximity * proximity * proximity);
        }

        private static RectInt32 BlendBounds(RectInt32 from, RectInt32 to, double progress)
        {
            return new RectInt32(
                Lerp(from.X, to.X, progress),
                Lerp(from.Y, to.Y, progress),
                Lerp(from.Width, to.Width, progress),
                Lerp(from.Height, to.Height, progress));
        }

        private void AnimateWindowBounds(RectInt32 target, int durationMilliseconds, Action? completed = null)
        {
            CancelBoundsAnimation();
            var version = ++_boundsAnimationVersion;
            var start = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            var startedAt = DateTimeOffset.UtcNow;
            EventHandler<object>? handler = null;
            handler = (_, _) =>
            {
                if (version != _boundsAnimationVersion)
                {
                    return;
                }

                var elapsed = (DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;
                var progress = Math.Clamp(elapsed / Math.Max(1, durationMilliseconds), 0, 1);
                var eased = 1 - Math.Pow(1 - progress, 3);
                _appWindow.MoveAndResize(new RectInt32(
                    Lerp(start.X, target.X, eased),
                    Lerp(start.Y, target.Y, eased),
                    Lerp(start.Width, target.Width, eased),
                    Lerp(start.Height, target.Height, eased)));

                if (progress < 1)
                {
                    return;
                }

                CompositionTarget.Rendering -= handler;
                if (ReferenceEquals(_boundsAnimationHandler, handler))
                {
                    _boundsAnimationHandler = null;
                }

                _appWindow.MoveAndResize(target);
                completed?.Invoke();
            };
            _boundsAnimationHandler = handler;
            CompositionTarget.Rendering += handler;
        }

        private void CancelBoundsAnimation()
        {
            _boundsAnimationVersion++;
            if (_boundsAnimationHandler is not null)
            {
                CompositionTarget.Rendering -= _boundsAnimationHandler;
                _boundsAnimationHandler = null;
            }
        }

        private void FinishDockDrag(string side, double offset, bool save)
        {
            var target = CalculateExpandedWindowBounds(side, offset);
            AnimateWindowBounds(target, DockSnapDurationMs, () =>
            {
                _isDockDragging = false;
                ApplyDockEdge(side, offset, save: false, applyBounds: false);
                ApplyExpandedStateImmediately(applyBounds: false);
                if (save)
                {
                    _settingsService.Save(_settings);
                }

                DockDragEnded?.Invoke(this, EventArgs.Empty);
            });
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
            TopDockHandle.ReleasePointerCaptures();
            HideDockPreview();
            CancelBoundsAnimation();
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
            if (!_isExpanded || _isDockDragging || !GetCursorPos(out var cursor))
            {
                return;
            }

            _isVerticalResizeInProgress = true;
            _verticalResizeFromTop = ReferenceEquals(sender, TopResizeZone);
            _verticalResizeStartPointerY = cursor.Y;
            _initialResizeBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            BeginUserResize(_verticalResizeFromTop ? ResizeKind.Top : ResizeKind.Bottom);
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
            var workArea = GetTargetWorkArea();
            var minimumHeight = ToPhysicalPixels(MinExpandedHeight);
            var maximumHeight = ToPhysicalPixels(MaxExpandedHeight);
            int height;
            int y;

            if (_settings.IndicatorSide == "Top")
            {
                height = Math.Clamp(
                    _initialResizeBounds.Height + (_verticalResizeFromTop ? 0 : pointerDelta),
                    minimumHeight,
                    Math.Min(maximumHeight, workArea.Bottom - _initialResizeBounds.Y));
                y = _initialResizeBounds.Y;
            }
            else
            {
                var halfHeightDelta = _verticalResizeFromTop ? -pointerDelta : pointerDelta;
                var centerY = _initialResizeBounds.Y + (_initialResizeBounds.Height / 2);
                var maxHeightForCenter = Math.Max(
                    minimumHeight,
                    2 * Math.Min(centerY - workArea.Top, workArea.Bottom - centerY));
                height = Math.Clamp(
                    _initialResizeBounds.Height + (2 * halfHeightDelta),
                    minimumHeight,
                    Math.Min(maximumHeight, maxHeightForCenter));
                y = centerY - (height / 2);
            }

            _currentResizeBounds = new RectInt32(
                _initialResizeBounds.X,
                y,
                _initialResizeBounds.Width,
                height);
            _appWindow.MoveAndResize(_currentResizeBounds);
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
            FinalizeUserResize();
            e.Handled = true;
        }

        private void BeginUserResize(ResizeKind resizeKind)
        {
            CancelActiveMorphAnimation();
            CancelBoundsAnimation();
            _isUserResizing = true;
            _activeResizeKind = resizeKind;
            _initialResizeBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            _currentResizeBounds = _initialResizeBounds;
            _surfaceState = SurfaceState.UserResizing;
            ResetExpandedContentVisualState();
            TraySurface.Visibility = Visibility.Visible;
            TraySurface.Opacity = 1;
            CollapsedHandleRoot.Visibility = Visibility.Collapsed;
        }

        private void FinalizeUserResize()
        {
            if (!_isUserResizing)
            {
                return;
            }

            _currentResizeBounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            _expandedWidth = Math.Max(MinExpandedWidth, ToEffectivePixels(_currentResizeBounds.Width));
            _expandedHeight = Math.Max(MinExpandedHeight, ToEffectivePixels(_currentResizeBounds.Height));

            _isUserResizing = false;
            _isVerticalResizeInProgress = false;
            _activeResizeKind = ResizeKind.None;
            _surfaceState = _isSearchActive ? SurfaceState.SearchActive : SurfaceState.Expanded;

            var updated = _settings.Clone();
            updated.PanelWidth = _expandedWidth;
            updated.PanelHeight = _expandedHeight;
            updated.PanelSizePreset = "Custom";
            updated.DockEdge = updated.IndicatorSide;
            _settings = updated;
            _isApplyingResizeSettings = true;
            try
            {
                _settingsService.Save(updated);
            }
            finally
            {
                _isApplyingResizeSettings = false;
            }

            ApplyExpandedStateImmediately(applyBounds: false);
        }

        private void OnExternalDragEnter(object sender, DragEventArgs e)
        {
            if (_isDraggingItemsOut || _isInternalReorderInProgress || _isDockDragging)
            {
                e.AcceptedOperation = DataPackageOperation.None;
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
            if (_isDraggingItemsOut || _isInternalReorderInProgress || _isDockDragging)
            {
                e.AcceptedOperation = DataPackageOperation.None;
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
            if (_isDraggingItemsOut || _isInternalReorderInProgress || _isDockDragging)
            {
                e.Handled = true;
                return;
            }

            _dragLeaveTimer.Stop();
            _dragLeaveTimer.Start();
        }

        private async void OnExternalDrop(object sender, DragEventArgs e)
        {
            if (_isDraggingItemsOut || _isInternalReorderInProgress || _isDockDragging)
            {
                e.AcceptedOperation = DataPackageOperation.None;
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
                var addedCount = await AddStorageItemsToTrayAsync(storageItems);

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
                ShowUserMessage("无法暂存这些项目", InfoBarSeverity.Error);
            }
        }

        private async Task<int> AddStorageItemsToTrayAsync(IEnumerable<IStorageItem> storageItems)
        {
            var addedCount = 0;
            foreach (var storageItem in storageItems)
            {
                var sourcePath = storageItem.Path;
                if (string.IsNullOrWhiteSpace(sourcePath) ||
                    _trayItems.Any(item => string.Equals(
                        item.SourcePath,
                        sourcePath,
                        StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var isFolder = storageItem is StorageFolder;
                var trayItem = new TrayItem
                {
                    DisplayName = storageItem.Name,
                    SourcePath = sourcePath,
                    IsFolder = isFolder,
                    ItemTypeText = GetTypeGroupDisplayName(GetFileCategory(sourcePath, isFolder)),
                    IconGlyph = isFolder ? "\uE8B7" : GetFileGlyph(sourcePath),
                    AddedAt = DateTimeOffset.Now,
                    CustomOrderIndex = _trayItems.Count,
                    IsMissing = false
                };
                trayItem.PropertyChanged += OnTrayItemPropertyChanged;
                _trayItems.Add(trayItem);
                _ = LoadThumbnailAsync(trayItem);
                addedCount++;
            }

            if (addedCount > 0)
            {
                UpdateItemsView();
                await SaveTrayItemsAsync();
            }

            return addedCount;
        }

        private static string GetFileGlyph(string path)
        {
            return GetFileCategory(path, isFolder: false) switch
            {
                "Image" => "\uEB9F",
                "Audio" => "\uEC4F",
                "Video" => "\uE714",
                "Archive" => "\uF012",
                "DiskImage" => "\uE958",
                "Application" or "MobileApp" => "\uE8FC",
                "Code" => "\uE943",
                "Database" => "\uE74C",
                "Font" => "\uE8D2",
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

        private void ShowUserMessage(string message, InfoBarSeverity severity)
        {
            OperationInfoBar.Message = LocalizationService.T(message);
            OperationInfoBar.Severity = severity;
            OperationInfoBar.IsOpen = true;
        }

        private void ShowDragOverState()
        {
            EmptyStateContainer.Visibility = Visibility.Visible;
            ItemsContainer.Visibility = Visibility.Collapsed;
            StateTitle.Text = LocalizationService.T("松开放入 TrayDrop");
            StateSubtitle.Text = LocalizationService.T("支持文件和文件夹");
            StateLogoImage.Visibility = Visibility.Collapsed;
            StateIcon.Visibility = Visibility.Visible;
            StateIcon.Glyph = "\uE898";
            DropStateTint.Opacity = 0.08;
            StateIconSurface.Opacity = 1;
        }

        private void ShowDropReceivedState()
        {
            StateTitle.Text = LocalizationService.T("已暂存到 TrayDrop");
            StateSubtitle.Text = string.Empty;
            StateLogoImage.Visibility = Visibility.Collapsed;
            StateIcon.Visibility = Visibility.Visible;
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
            var hasSelection = _trayItems.Any(item => item.IsSelected);
            var canReorder = _sortMode == "Custom" && !hasFilter && !hasSearch;

            _canUseInternalReorder = canReorder;
            ApplyInternalReorderAvailability(canReorder && _isReorderArmed);
            ToolTipService.SetToolTip(
                TrayItemsList,
                canReorder ? null : LocalizationService.T("筛选或搜索时暂不支持拖拽排序"));

            EmptyStateContainer.Visibility = hasVisibleItems ? Visibility.Collapsed : Visibility.Visible;
            ItemsContainer.Visibility = hasVisibleItems ? Visibility.Visible : Visibility.Collapsed;

            FilterStatusChip.Visibility = hasFilter ? Visibility.Visible : Visibility.Collapsed;
            SearchStatusChip.Visibility = hasSearch ? Visibility.Visible : Visibility.Collapsed;
            StatusChipsPanel.Visibility = hasSelection || hasFilter || hasSearch
                ? Visibility.Visible
                : Visibility.Collapsed;
            UpdateSelectionStatus();
            UpdateFilterStatus();
            UpdateSearchStatus();

            if (!hasItems)
            {
                StateTitle.Text = LocalizationService.T("无内容");
                StateSubtitle.Text = LocalizationService.T("将文件拖拽至此处以暂存至 TrayDrop");
                StateLogoImage.Visibility = Visibility.Visible;
                StateIcon.Visibility = Visibility.Collapsed;
                return;
            }

            if (!hasVisibleItems && hasSearch)
            {
                StateTitle.Text = LocalizationService.T("未找到匹配内容");
                StateSubtitle.Text = hasFilter ? LocalizationService.T("当前筛选和搜索没有交集") : LocalizationService.T("换个关键词试试");
                StateLogoImage.Visibility = Visibility.Collapsed;
                StateIcon.Visibility = Visibility.Visible;
                StateIcon.Glyph = "\uE721";
                return;
            }

            if (!hasVisibleItems && hasFilter)
            {
                StateTitle.Text = LocalizationService.T("当前筛选无内容");
                StateSubtitle.Text = LocalizationService.T("清除筛选可查看全部文件");
                StateLogoImage.Visibility = Visibility.Collapsed;
                StateIcon.Visibility = Visibility.Visible;
                StateIcon.Glyph = "\uE71C";
                return;
            }
        }

        private async void OnDeleteSelectedItemsClicked(object sender, RoutedEventArgs e)
        {
            var selectedItems = _trayItems.Where(item => item.IsSelected).ToList();
            if (selectedItems.Count == 0)
            {
                ShowUserMessage("请先勾选要删除的项目", InfoBarSeverity.Warning);
                return;
            }

            foreach (var item in selectedItems)
            {
                item.PropertyChanged -= OnTrayItemPropertyChanged;
                _trayItems.Remove(item);
            }

            if (selectedItems.Any(item => item.Id == _previewItemId)) ClosePreview();
            NormalizeCustomOrder();
            UpdateItemsView();
            await SaveTrayItemsAsync();
            ShowUserMessage(LocalizationService.F("已从托盘删除 {0} 个项目", selectedItems.Count), InfoBarSeverity.Success);
        }

        private async void OnTogglePinClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is null)
            {
                return;
            }

            item.IsPinned = !item.IsPinned;
            UpdateItemsView();
            await SaveTrayItemsAsync();
            ShowUserMessage(
                item.IsPinned ? LocalizationService.T("已固定到顶部") : LocalizationService.T("已取消固定"),
                InfoBarSeverity.Success);
        }

        private async void OnPreviewItemClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is not null)
            {
                await ShowPreviewAsync(item);
            }
        }

        private void OnCopyPathClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is null || string.IsNullOrWhiteSpace(item.SourcePath))
            {
                return;
            }

            try
            {
                var dataPackage = new DataPackage();
                dataPackage.SetText(item.SourcePath);
                Clipboard.SetContent(dataPackage);
                Clipboard.Flush();
            }
            catch
            {
                ShowUserMessage("无法复制路径", InfoBarSeverity.Error);
            }
        }

        private async void OnOpenItemClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is null)
            {
                return;
            }

            if (!SourceExists(item))
            {
                item.IsMissing = true;
                await ShowPreviewAsync(item);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(item.SourcePath) { UseShellExecute = true });
            }
            catch
            {
            await ShowPreviewAsync(item, LocalizationService.T("无法打开此文件"));
            }
        }

        private async void OnOpenLocationClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is null)
            {
                return;
            }

            try
            {
                if (item.IsFolder && Directory.Exists(item.SourcePath))
                {
                    Process.Start(new ProcessStartInfo(item.SourcePath) { UseShellExecute = true });
                    item.IsMissing = false;
                    return;
                }

                if (!item.IsFolder && File.Exists(item.SourcePath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe")
                    {
                        Arguments = $"/select,\"{item.SourcePath}\"",
                        UseShellExecute = true
                    });
                    item.IsMissing = false;
                    return;
                }

                item.IsMissing = true;
                var existingParent = FindNearestExistingParent(item.SourcePath, item.IsFolder);
                if (existingParent is not null)
                {
                    Process.Start(new ProcessStartInfo(existingParent) { UseShellExecute = true });
            await ShowPreviewAsync(item, LocalizationService.T("源项目不可用，已打开最近的现有文件夹"));
                }
                else
                {
                    await ShowPreviewAsync(item);
                }
            }
            catch
            {
            await ShowPreviewAsync(item, LocalizationService.T("无法打开所在位置"));
            }
        }

        private async void OnTrayItemClicked(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is TrayItem item)
            {
                await ShowPreviewAsync(item);
            }
        }

        private void OnClosePreviewClicked(object sender, RoutedEventArgs e)
        {
            ClosePreview();
        }

        private async Task ShowPreviewAsync(TrayItem item, string? statusOverride = null)
        {
            _previewItemId = item.Id;
            PreviewPanel.Visibility = Visibility.Visible;
            PreviewTitle.Text = item.DisplayName;
            PreviewTypeText.Text = LocalizationService.F("类型：{0}", item.IsFolder ? LocalizationService.T("文件夹") : item.ItemTypeText);
            PreviewPathText.Text = LocalizationService.F("路径：{0}", item.SourcePath);
            PreviewAddedText.Text = LocalizationService.F("加入时间：{0}", item.AddedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
            PreviewImage.Source = null;
            PreviewImage.Visibility = Visibility.Collapsed;
            PreviewTextContent.Text = string.Empty;
            PreviewTextContent.Visibility = Visibility.Collapsed;

            item.IsMissing = !SourceExists(item);
            if (item.IsMissing)
            {
            PreviewStatusText.Text = statusOverride ?? LocalizationService.T("源文件已移动或删除");
                return;
            }

            if (!string.IsNullOrWhiteSpace(statusOverride))
            {
                PreviewStatusText.Text = statusOverride;
                return;
            }

            if (item.IsFolder)
            {
            PreviewStatusText.Text = LocalizationService.T("文件夹");
                return;
            }

            var extension = Path.GetExtension(item.SourcePath).ToLowerInvariant();
            if (extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp")
            {
                try
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.SourcePath);
                    using var stream = await file.OpenReadAsync();
                    var bitmap = new BitmapImage();
                    await bitmap.SetSourceAsync(stream);
                    if (_previewItemId != item.Id)
                    {
                        return;
                    }

                    PreviewImage.Source = bitmap;
                    PreviewImage.Visibility = Visibility.Visible;
            PreviewStatusText.Text = LocalizationService.T("图像预览");
                }
                catch
                {
            PreviewStatusText.Text = LocalizationService.T("无法预览此文件");
                }

                return;
            }

            if (extension is ".txt" or ".md" or ".csv" or ".json" or ".xml" or ".log" or ".cs" or ".xaml")
            {
                try
                {
                    var (content, truncated) = await ReadTextPreviewAsync(item.SourcePath);
                    if (_previewItemId != item.Id)
                    {
                        return;
                    }

            PreviewTextContent.Text = truncated ? content + "\n\n" + LocalizationService.T("…内容已截断") : content;
                    PreviewTextContent.Visibility = Visibility.Visible;
            PreviewStatusText.Text = LocalizationService.T("文本预览");
                }
                catch
                {
            PreviewStatusText.Text = LocalizationService.T("无法预览此文件");
                }

                return;
            }

            PreviewStatusText.Text = LocalizationService.T("暂不支持预览此类型");
        }

        private static async Task<(string Content, bool Truncated)> ReadTextPreviewAsync(string path)
        {
            const int maximumCharacters = 12000;
            await using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 4096,
                useAsync: true);
            using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
            var buffer = new char[maximumCharacters];
            var count = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
            var trailingCharacter = new char[1];
            var truncated = count == buffer.Length && await reader.ReadAsync(trailingCharacter, 0, 1) > 0;
            return (new string(buffer, 0, count), truncated);
        }

        private void ClosePreview()
        {
            _previewItemId = null;
            PreviewImage.Source = null;
            PreviewImage.Visibility = Visibility.Collapsed;
            PreviewTextContent.Text = string.Empty;
            PreviewTextContent.Visibility = Visibility.Collapsed;
            PreviewPanel.Visibility = Visibility.Collapsed;
        }

        private static bool SourceExists(TrayItem item)
        {
            return item.IsFolder ? Directory.Exists(item.SourcePath) : File.Exists(item.SourcePath);
        }

        private static string? FindNearestExistingParent(string path, bool isFolder)
        {
            try
            {
                var candidate = isFolder ? Directory.GetParent(path)?.FullName : Path.GetDirectoryName(path);
                while (!string.IsNullOrWhiteSpace(candidate))
                {
                    if (Directory.Exists(candidate))
                    {
                        return candidate;
                    }

                    candidate = Directory.GetParent(candidate)?.FullName;
                }
            }
            catch
            {
                // Invalid or unavailable paths simply have no usable parent.
            }

            return null;
        }

        private void OnTrayItemsDragStarting(object sender, DragItemsStartingEventArgs e)
        {
            if (!_isReorderArmed || _isDraggingItemsOut || _sortMode != "Custom" ||
                _filterMode != "All" || HasSearchQuery())
            {
                e.Cancel = true;
                DisarmInternalReorder();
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

        private async void OnTrayItemsDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            CommitVisibleOrderToMaster();
            UpdateItemsView();
            NormalizeCustomOrder();
            _isInternalReorderInProgress = false;
            DisarmInternalReorder();
            _surfaceState = SurfaceState.Expanded;
            ApplyExpandedStateImmediately(applyBounds: false);
            InternalReorderEnded?.Invoke(this, EventArgs.Empty);
            await SaveTrayItemsAsync();
        }

        private async void OnTrayItemDragOutStarting(UIElement sender, DragStartingEventArgs args)
        {
            if (_isInternalReorderInProgress || _isDockDragging ||
                sender is not FrameworkElement { DataContext: TrayItem draggedItem })
            {
                args.Cancel = true;
                return;
            }

            var candidates = draggedItem.IsSelected
                ? _visibleTrayItems.Where(item => item.IsSelected).ToList()
                : new List<TrayItem> { draggedItem };
            if (candidates.Count == 0)
            {
                candidates.Add(draggedItem);
            }

            var deferral = args.GetDeferral();
            try
            {
                var storageItems = new List<IStorageItem>();
                foreach (var item in candidates)
                {
                    var storageItem = await TryGetStorageItemAsync(item);
                    if (storageItem is not null)
                    {
                        storageItems.Add(storageItem);
                    }
                }

                if (storageItems.Count == 0)
                {
                    args.Cancel = true;
                    ShowUserMessage("拖出失败，请确认源文件仍然存在", InfoBarSeverity.Warning);
                    return;
                }

                args.Data.SetStorageItems(storageItems);
                args.Data.RequestedOperation = DataPackageOperation.Copy;
                args.AllowedOperations = DataPackageOperation.Copy;
                _isDraggingItemsOut = true;
                _surfaceState = SurfaceState.DraggingItemsOut;
                ItemsDragOutStarted?.Invoke(this, EventArgs.Empty);
                _dragLeaveTimer.Stop();
                EndExternalDrag();
                ShowNormalState();
                _dragOutDistanceTimer.Stop();
                _dragOutDistanceTimer.Start();
            }
            catch
            {
                args.Cancel = true;
                ShowUserMessage("拖出失败，请确认源文件仍然存在", InfoBarSeverity.Error);
            }
            finally
            {
                deferral.Complete();
            }
        }

        private void OnTrayItemDragOutCompleted(UIElement sender, DropCompletedEventArgs args)
        {
            _dragOutDistanceTimer.Stop();
            var wasDraggingItemsOut = _isDraggingItemsOut;
            _isDraggingItemsOut = false;
            if (_isExpanded)
            {
                _surfaceState = _isSearchActive ? SurfaceState.SearchActive : SurfaceState.Expanded;
            }

            if (wasDraggingItemsOut)
            {
                ItemsDragOutEnded?.Invoke(this, EventArgs.Empty);
            }
        }

        private static async Task<IStorageItem?> TryGetStorageItemAsync(TrayItem item)
        {
            try
            {
                if (item.IsFolder && Directory.Exists(item.SourcePath))
                {
                    var folder = await StorageFolder.GetFolderFromPathAsync(item.SourcePath);
                    item.IsMissing = false;
                    return folder;
                }

                if (!item.IsFolder && File.Exists(item.SourcePath))
                {
                    var file = await StorageFile.GetFileFromPathAsync(item.SourcePath);
                    item.IsMissing = false;
                    return file;
                }
            }
            catch
            {
                // An inaccessible or deleted source is skipped without affecting other drag items.
            }

            item.IsMissing = true;
            return null;
        }

        private async Task LoadThumbnailAsync(TrayItem item)
        {
            item.ThumbnailSource = null;
            var iconBytes = await Task.Run(() => GetSystemFileIconPng(item.SourcePath, item.IsFolder));
            if (iconBytes is { Length: > 0 })
            {
                var icon = new BitmapImage();
                using var iconStream = new MemoryStream(iconBytes);
                await icon.SetSourceAsync(iconStream.AsRandomAccessStream());
                item.ThumbnailSource = icon;
                return;
            }

            if (item.IsFolder || item.IsMissing || GetItemCategory(item) != "Image") return;

            try
            {
                var file = await StorageFile.GetFileFromPathAsync(item.SourcePath);
                using var thumbnail = await file.GetThumbnailAsync(
                    ThumbnailMode.SingleItem,
                    96,
                    ThumbnailOptions.UseCurrentScale);
                if (thumbnail.Size == 0)
                {
                    return;
                }

                var bitmap = new BitmapImage();
                await bitmap.SetSourceAsync(thumbnail);
                item.ThumbnailSource = bitmap;
            }
            catch
            {
                // The stable file-type glyph remains visible when no thumbnail is available.
            }
        }

        private static byte[]? GetSystemFileIconPng(string path, bool isFolder)
        {
            var iconPath = path;
            var attributes = isFolder ? 0x00000010u : 0x00000080u;
            var flags = ShgfiIcon | ShgfiSmallIcon;
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                iconPath = isFolder ? "folder" : Path.GetExtension(path);
                flags |= ShgfiUseFileAttributes;
            }

            var result = SHGetFileInfo(iconPath, attributes, out var fileInfo, (uint)Marshal.SizeOf<ShFileInfo>(), flags);
            if (result == nint.Zero || fileInfo.IconHandle == nint.Zero) return null;

            try
            {
                using var icon = System.Drawing.Icon.FromHandle(fileInfo.IconHandle);
                using var bitmap = icon.ToBitmap();
                using var stream = new MemoryStream();
                bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                return stream.ToArray();
            }
            catch
            {
                return null;
            }
            finally
            {
                DestroyIcon(fileInfo.IconHandle);
            }
        }

        private void OnReorderHandlePointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!_canUseInternalReorder || _isDraggingItemsOut || _isExternalDragActive ||
                _isDockDragging)
            {
                return;
            }

            _isReorderArmed = true;
            ApplyInternalReorderAvailability(enabled: true);
        }

        private void OnReorderHandlePointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_isInternalReorderInProgress)
            {
                DisarmInternalReorder();
            }
        }

        private void DisarmInternalReorder()
        {
            _isReorderArmed = false;
            ApplyInternalReorderAvailability(enabled: false);
        }

        private void ApplyInternalReorderAvailability(bool enabled)
        {
            TrayItemsList.CanDragItems = enabled;
            TrayItemsList.CanReorderItems = enabled;
            TrayItemsList.ReorderMode = enabled
                ? ListViewReorderMode.Enabled
                : ListViewReorderMode.Disabled;
        }

        private void MonitorDragOutDistance()
        {
            if (!_isDraggingItemsOut)
            {
                _dragOutDistanceTimer.Stop();
                return;
            }

            if (!_isExpanded || !GetCursorPos(out var cursor))
            {
                return;
            }

            var bounds = new RectInt32(
                _appWindow.Position.X,
                _appWindow.Position.Y,
                _appWindow.Size.Width,
                _appWindow.Size.Height);
            var horizontalDistance = cursor.X < bounds.X
                ? bounds.X - cursor.X
                : cursor.X > bounds.X + bounds.Width
                    ? cursor.X - (bounds.X + bounds.Width)
                    : 0;
            var verticalDistance = cursor.Y < bounds.Y
                ? bounds.Y - cursor.Y
                : cursor.Y > bounds.Y + bounds.Height
                    ? cursor.Y - (bounds.Y + bounds.Height)
                    : 0;

            if (Math.Max(horizontalDistance, verticalDistance) > ToPhysicalPixels(DragOutCollapseDistance))
            {
                _dragOutDistanceTimer.Stop();
                CollapseImmediately();
            }
        }

        private void OnTrayItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TrayItem.IsSelected))
            {
                UpdateSelectionStatus();
            }
        }

        private void UpdateSelectionStatus()
        {
            var selectedCount = _trayItems.Count(item => item.IsSelected);
            var visibleSelectedCount = _visibleTrayItems.Count(item => item.IsSelected);
            SelectionStatusText.Text = selectedCount > visibleSelectedCount &&
                                       (_filterMode != "All" || HasSearchQuery())
                ? LocalizationService.F("已选择 {0} 项，其中 {1} 项当前可见", selectedCount, visibleSelectedCount)
                : LocalizationService.F("已选择 {0} 项", selectedCount);
            SelectionStatusChip.Visibility = selectedCount > 0 ? Visibility.Visible : Visibility.Collapsed;

            var hasFilter = _filterMode != "All";
            var hasSearch = HasSearchQuery();
            StatusChipsPanel.Visibility = selectedCount > 0 || hasFilter || hasSearch
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void OnSelectAllClicked(object sender, RoutedEventArgs e)
        {
            foreach (var item in _visibleTrayItems)
            {
                item.IsSelected = true;
            }

            UpdateSelectionStatus();
        }

        private void OnClearSelectionClicked(object sender, RoutedEventArgs e)
        {
            foreach (var item in _trayItems)
            {
                item.IsSelected = false;
            }

            UpdateSelectionStatus();
        }

        private void OnToggleSelectionClicked(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromSender(sender);
            if (item is not null)
            {
                item.IsSelected = !item.IsSelected;
            }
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

        private void OnTypeGroupHeaderClicked(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { Tag: string groupKey })
            {
                return;
            }

            if (!_collapsedTypeGroups.Add(groupKey))
            {
                _collapsedTypeGroups.Remove(groupKey);
            }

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
            FilterStatusText.Text = LocalizationService.F("当前筛选：{0}", GetFilterDisplayName(_filterMode));
        }

        private void UpdateSearchStatus()
        {
            if (HasSearchQuery())
            {
                SearchStatusText.Text = LocalizationService.F("搜索：\"{0}\"", _searchQuery);
            }
        }

        private void RefreshVisibleItems()
        {
            var visible = ApplyCurrentSort(_trayItems
                .Where(MatchesCurrentFilter)
                .Where(MatchesCurrentSearch));
            if (!_visibleTrayItems.SequenceEqual(visible))
            {
                _visibleTrayItems.Clear();
                foreach (var item in visible)
                {
                    _visibleTrayItems.Add(item);
                }
            }

            var rows = new List<object>();
            if (_sortMode == "Type")
            {
                rows.AddRange(visible.Where(item => item.IsPinned));
                foreach (var group in visible
                    .Where(item => !item.IsPinned)
                    .GroupBy(GetItemCategory)
                    .OrderBy(group => GetTypeGroupDisplayName(group.Key), StringComparer.CurrentCulture))
                {
                    var isExpanded = !_collapsedTypeGroups.Contains(group.Key);
                    rows.Add(new TrayItemGroupHeader(
                        group.Key,
                        GetTypeGroupDisplayName(group.Key),
                        group.Count(),
                        isExpanded));
                    if (isExpanded)
                    {
                        rows.AddRange(group);
                    }
                }
            }
            else
            {
                rows.AddRange(visible);
            }

            if (_visibleTrayRows.SequenceEqual(rows))
            {
                return;
            }

            _visibleTrayRows.Clear();
            foreach (var row in rows)
            {
                _visibleTrayRows.Add(row);
            }
        }

        private bool MatchesCurrentFilter(TrayItem item)
        {
            if (_filterMode == "All") return true;

            var category = GetItemCategory(item);
            return _filterMode == "Other"
                ? category.StartsWith("Extension:", StringComparison.Ordinal) || category == "NoExtension"
                : category == _filterMode;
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
            var sorted = _sortMode switch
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

            return sorted.OrderByDescending(item => item.IsPinned).ToList();
        }

        private static string GetItemCategory(TrayItem item)
        {
            return GetFileCategory(item.SourcePath, item.IsFolder);
        }

        private static string GetFileCategory(string path, bool isFolder)
        {
            if (isFolder) return "Folder";

            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" or ".heic" or ".tif" or ".tiff" or ".ico" or ".avif" or ".svg" or ".raw" or ".cr2" or ".nef" or ".dng") return "Image";
            if (extension == ".pdf") return "Pdf";
            if (extension is ".doc" or ".docx" or ".docm" or ".dotx" or ".odt" or ".pages" or ".rtf" or ".wps" or ".txt" or ".md" or ".log" or ".tex") return "Document";
            if (extension is ".xls" or ".xlsx" or ".xlsm" or ".xlsb" or ".ods" or ".csv" or ".tsv" or ".numbers") return "Spreadsheet";
            if (extension is ".ppt" or ".pptx" or ".pptm" or ".odp" or ".key") return "Presentation";
            if (extension is ".zip" or ".rar" or ".7z" or ".tar" or ".gz" or ".bz2" or ".xz" or ".zst" or ".cab" or ".arj" or ".lzh" or ".isozip") return "Archive";
            if (extension is ".iso" or ".img" or ".vhd" or ".vhdx" or ".dmg" or ".nrg" or ".mdf" or ".mds" or ".bin" or ".cue" or ".toast") return "DiskImage";
            if (extension is ".exe" or ".msi" or ".msix" or ".msixbundle" or ".appx" or ".appxbundle" or ".bat" or ".cmd" or ".com" or ".scr" or ".jar" or ".appimage") return "Application";
            if (extension is ".apk" or ".aab" or ".xapk" or ".ipa") return "MobileApp";
            if (extension is ".c" or ".h" or ".cpp" or ".cxx" or ".cs" or ".java" or ".kt" or ".kts" or ".py" or ".js" or ".jsx" or ".ts" or ".tsx" or ".go" or ".rs" or ".php" or ".rb" or ".swift" or ".m" or ".mm" or ".scala" or ".sh" or ".ps1" or ".html" or ".htm" or ".css" or ".scss" or ".less" or ".json" or ".xml" or ".yaml" or ".yml" or ".toml" or ".sql" or ".vb" or ".fs" or ".r" or ".lua" or ".dart" or ".vue") return "Code";
            if (extension is ".db" or ".sqlite" or ".sqlite3" or ".mdb" or ".accdb" or ".dbf" or ".bak") return "Database";
            if (extension is ".ttf" or ".otf" or ".woff" or ".woff2" or ".fon") return "Font";
            if (extension is ".psd" or ".ai" or ".eps" or ".indd" or ".xd" or ".fig" or ".sketch" or ".blend" or ".fbx" or ".obj" or ".stl" or ".dwg" or ".dxf") return "Design";
            if (extension is ".epub" or ".mobi" or ".azw" or ".azw3" or ".cbz" or ".cbr") return "Ebook";
            if (extension is ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" or ".ogg" or ".wma" or ".aiff" or ".opus") return "Audio";
            if (extension is ".mp4" or ".mkv" or ".avi" or ".mov" or ".wmv" or ".webm" or ".flv" or ".m4v" or ".mpeg" or ".mpg" or ".3gp") return "Video";
            return string.IsNullOrWhiteSpace(extension) ? "NoExtension" : $"Extension:{extension}";
        }

        private static string GetFilterDisplayName(string filter)
        {
            return filter switch
            {
                "Image" => LocalizationService.T("图片"),
                "Pdf" => "PDF",
                "Document" => LocalizationService.T("文档"),
                "Audio" => LocalizationService.T("音频"),
                "Video" => LocalizationService.T("视频"),
                "Folder" => LocalizationService.T("文件夹"),
                "Other" => LocalizationService.T("其他"),
                _ => LocalizationService.T("全部文件")
            };
        }

        private static string GetTypeGroupDisplayName(string category)
        {
            if (category.StartsWith("Extension:", StringComparison.Ordinal))
            {
                return LocalizationService.F("{0} 文件", category["Extension:".Length..].TrimStart('.').ToUpperInvariant());
            }

            return category switch
            {
                "Image" => LocalizationService.T("图片类"), "Pdf" => LocalizationService.T("PDF 文档"), "Document" => LocalizationService.T("文档类"), "Spreadsheet" => LocalizationService.T("表格类"), "Presentation" => LocalizationService.T("演示文稿"), "Archive" => LocalizationService.T("压缩包"), "DiskImage" => LocalizationService.T("镜像文件"), "Application" => LocalizationService.T("Windows 应用程序"), "MobileApp" => LocalizationService.T("移动应用安装包"), "Code" => LocalizationService.T("代码与配置文件"), "Database" => LocalizationService.T("数据库文件"), "Font" => LocalizationService.T("字体文件"), "Design" => LocalizationService.T("设计与三维文件"), "Ebook" => LocalizationService.T("电子书"), "Audio" => LocalizationService.T("音频类"), "Video" => LocalizationService.T("视频类"), "Folder" => LocalizationService.T("文件夹"), "NoExtension" => LocalizationService.T("无扩展名文件"), _ => LocalizationService.T("其他文件")
            };
        }

        private void CommitVisibleOrderToMaster()
        {
            if (_sortMode == "Custom" && _filterMode == "All" && !HasSearchQuery())
            {
                var ordered = _visibleTrayItems.ToList();
                _trayItems.Clear();
                foreach (var item in ordered.OrderByDescending(item => item.IsPinned))
                {
                    _trayItems.Add(item);
                }
                return;
            }
        }

        private void NormalizeCustomOrder()
        {
            for (var index = 0; index < _trayItems.Count; index++)
            {
                _trayItems[index].CustomOrderIndex = index;
            }
        }

        private Task SaveTrayItemsAsync()
        {
            NormalizeCustomOrder();
            return _itemPersistenceService.SaveAsync(_trayItems);
        }

        private void OnSettingsClicked(object sender, RoutedEventArgs e)
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private async void OnCopyAllClicked(object sender, RoutedEventArgs e)
        {
            await CopyAllItemsToClipboardAsync();
        }

        private async Task CopyAllItemsToClipboardAsync()
        {
            if (_itemsLoadTask is not null) await _itemsLoadTask;
            var storageItems = new List<IStorageItem>();
            foreach (var item in _trayItems.Where(SourceExists))
            {
                try
                {
                    storageItems.Add(item.IsFolder
                        ? await StorageFolder.GetFolderFromPathAsync(item.SourcePath)
                        : await StorageFile.GetFileFromPathAsync(item.SourcePath));
                }
                catch
                {
                    // Continue copying the remaining available items.
                }
            }

            if (storageItems.Count == 0)
            {
                ShowUserMessage("托盘中没有可复制的内容", InfoBarSeverity.Warning);
                return;
            }

            try
            {
                var dataPackage = new DataPackage();
                dataPackage.SetStorageItems(storageItems, readOnly: false);
                dataPackage.RequestedOperation = DataPackageOperation.Copy;
                MarkAppClipboardWrite(storageItems.Select(item => item.Path));
                Clipboard.SetContent(dataPackage);
                Clipboard.Flush();
            ShowUserMessage(LocalizationService.F("已复制 {0} 个项目", storageItems.Count), InfoBarSeverity.Success);
            }
            catch
            {
                ShowUserMessage("无法复制托盘内容", InfoBarSeverity.Error);
            }
        }

        private async void OnExportZipClicked(object sender, RoutedEventArgs e)
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = $"TrayDrop-{DateTime.Now:yyyyMMdd-HHmmss}"
            };
            picker.FileTypeChoices.Add(LocalizationService.T("ZIP 压缩包"), new List<string> { ".zip" });
            InitializeWithWindow.Initialize(picker, _windowHandle);
            var targetFile = await picker.PickSaveFileAsync();
            if (targetFile is null)
            {
                return;
            }

            try
            {
                using var output = new FileStream(targetFile.Path, FileMode.Create, FileAccess.Write, FileShare.None);
                using var archive = new ZipArchive(output, ZipArchiveMode.Create);
                var usedRootNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in _trayItems.Where(SourceExists))
                {
                    var rootName = GetUniqueExportName(
                        Path.GetFileName(item.SourcePath.TrimEnd(Path.DirectorySeparatorChar)),
                        usedRootNames);
                    AddPathToArchive(archive, item.SourcePath, rootName, targetFile.Path);
                }

                ShowUserMessage("ZIP 压缩包已创建", InfoBarSeverity.Success);
            }
            catch
            {
                ShowUserMessage("创建 ZIP 压缩包失败", InfoBarSeverity.Error);
            }
        }

        private async void OnExportFolderClicked(object sender, RoutedEventArgs e)
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, _windowHandle);
            var parentFolder = await picker.PickSingleFolderAsync();
            if (parentFolder is null)
            {
                return;
            }

            try
            {
                var destination = GetUniqueDirectoryPath(
                    parentFolder.Path,
                LocalizationService.F("TrayDrop 导出 {0}", DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)));
                Directory.CreateDirectory(destination);
                var usedRootNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in _trayItems.Where(SourceExists))
                {
                    var rootName = GetUniqueExportName(
                        Path.GetFileName(item.SourcePath.TrimEnd(Path.DirectorySeparatorChar)),
                        usedRootNames);
                    CopyPathToDirectory(item.SourcePath, Path.Combine(destination, rootName), destination);
                }

            ShowUserMessage(LocalizationService.F("已导出到 {0}", destination), InfoBarSeverity.Success);
            }
            catch
            {
                ShowUserMessage("导出到文件夹失败", InfoBarSeverity.Error);
            }
        }

        private static string GetUniqueExportName(string requestedName, ISet<string> usedNames)
        {
            var name = string.IsNullOrWhiteSpace(requestedName) ? LocalizationService.T("项目") : requestedName;
            var candidate = name;
            var suffix = 2;
            while (!usedNames.Add(candidate))
            {
                var extension = Path.GetExtension(name);
                var stem = Path.GetFileNameWithoutExtension(name);
                candidate = $"{stem} ({suffix++}){extension}";
            }

            return candidate;
        }

        private static string GetUniqueDirectoryPath(string parent, string name)
        {
            var candidate = Path.Combine(parent, name);
            var suffix = 2;
            while (Directory.Exists(candidate) || File.Exists(candidate))
            {
                candidate = Path.Combine(parent, $"{name} ({suffix++})");
            }

            return candidate;
        }

        private static void AddPathToArchive(
            ZipArchive archive,
            string sourcePath,
            string entryName,
            string excludedPath)
        {
            if (File.Exists(sourcePath))
            {
                if (!string.Equals(sourcePath, excludedPath, StringComparison.OrdinalIgnoreCase))
                {
                    archive.CreateEntryFromFile(sourcePath, entryName, CompressionLevel.Optimal);
                }
                return;
            }

            archive.CreateEntry(entryName.TrimEnd('/') + "/");
            foreach (var file in Directory.EnumerateFiles(sourcePath))
            {
                AddPathToArchive(
                    archive,
                    file,
                    entryName + "/" + Path.GetFileName(file),
                    excludedPath);
            }

            foreach (var directory in Directory.EnumerateDirectories(sourcePath))
            {
                if ((File.GetAttributes(directory) & System.IO.FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }
                AddPathToArchive(
                    archive,
                    directory,
                    entryName + "/" + Path.GetFileName(directory),
                    excludedPath);
            }
        }

        private static void CopyPathToDirectory(string sourcePath, string destinationPath, string exportRoot)
        {
            if (File.Exists(sourcePath))
            {
                File.Copy(sourcePath, destinationPath, overwrite: false);
                return;
            }

            Directory.CreateDirectory(destinationPath);
            foreach (var file in Directory.EnumerateFiles(sourcePath))
            {
                File.Copy(file, Path.Combine(destinationPath, Path.GetFileName(file)), overwrite: false);
            }

            foreach (var directory in Directory.EnumerateDirectories(sourcePath))
            {
                if (string.Equals(directory, exportRoot, StringComparison.OrdinalIgnoreCase) ||
                    (File.GetAttributes(directory) & System.IO.FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }
                CopyPathToDirectory(
                    directory,
                    Path.Combine(destinationPath, Path.GetFileName(directory)),
                    exportRoot);
            }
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
            if (message == WmHotkey)
            {
                if ((int)wParam == ToggleHotkeyId)
                {
                    DispatcherQueue.TryEnqueue(ToggleSurfaceVisibility);
                    return 0;
                }

                if ((int)wParam == CopyAllHotkeyId)
                {
                    DispatcherQueue.TryEnqueue(async () => await CopyAllItemsToClipboardAsync());
                    return 0;
                }

                if ((int)wParam == CaptureSelectionHotkeyId)
                {
                    DispatcherQueue.TryEnqueue(async () => await CaptureExplorerSelectionAsync());
                    return 0;
                }

                var itemIndex = (int)wParam - CopyByIndexHotkeyBaseId;
                if (itemIndex is >= 0 and < 9)
                {
                    DispatcherQueue.TryEnqueue(async () => await CopyTrayItemByIndexAsync(itemIndex));
                    return 0;
                }
            }

            if (message == WmClipboardUpdate && _settings.MonitorFileClipboard)
            {
                DispatcherQueue.TryEnqueue(async () => await ProcessClipboardFilesAsync());
                return 0;
            }

            if (message == WmNcHitTest && !_isExpanded)
            {
                // Keep the thin top-edge HWND a client surface. Letting DWM classify its
                // upper pixels as non-client makes XAML hover and OLE drag-over unreliable.
                return HtClient;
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
                BeginUserResize(ResizeKind.Native);
            }

            if (message == WmExitSizeMove && _isExpanded)
            {
                DispatcherQueue.TryEnqueue(FinalizeUserResize);
            }

            return DefSubclassProc(hWnd, message, wParam, lParam);
        }

        private void RegisterConfiguredHotkeys()
        {
            UnregisterHotKey(_windowHandle, ToggleHotkeyId);
            UnregisterHotKey(_windowHandle, CopyAllHotkeyId);
            UnregisterConfiguredActionHotkeys();
            UpdateClipboardListener(_settings.MonitorFileClipboard);

            var toggleRegistered = TryRegisterHotkey(
                ToggleHotkeyId,
                _settings.ToggleHotkeyModifiers,
                _settings.ToggleHotkeyKey);
            var copyRegistered = TryRegisterHotkey(
                CopyAllHotkeyId,
                _settings.CopyAllHotkeyModifiers,
                _settings.CopyAllHotkeyKey);
            var captureRegistered = _settings.MonitorFileClipboard || TryRegisterHotkey(
                CaptureSelectionHotkeyId,
                _settings.CaptureSelectionHotkeyModifiers,
                _settings.CaptureSelectionHotkeyKey);
            var indexRegistered = true;
            for (var index = 1; index <= 9; index++)
            {
                indexRegistered &= TryRegisterHotkey(
                    CopyByIndexHotkeyBaseId + index - 1,
                    _settings.CopyByIndexHotkeyModifiers,
                    index.ToString(CultureInfo.InvariantCulture));
            }

            var clipboardListenerReady = !_settings.MonitorFileClipboard || _clipboardListenerRegistered;
            if (toggleRegistered && copyRegistered && captureRegistered && indexRegistered && clipboardListenerReady)
            {
            _settingsService.ReportHotkeyStatus(LocalizationService.T("快捷键已启用"));
                return;
            }

            UnregisterHotKey(_windowHandle, ToggleHotkeyId);
            UnregisterHotKey(_windowHandle, CopyAllHotkeyId);
            UnregisterConfiguredActionHotkeys();
            var fallbackToggle = TryRegisterHotkey(ToggleHotkeyId, "Ctrl+Alt", "T");
            var fallbackCopy = TryRegisterHotkey(CopyAllHotkeyId, "Ctrl+Alt", "C");
            var fallbackCapture = _settings.MonitorFileClipboard ||
                                  TryRegisterHotkey(CaptureSelectionHotkeyId, "Ctrl+Alt", "S");
            var fallbackIndex = true;
            for (var index = 1; index <= 9; index++)
            {
                fallbackIndex &= TryRegisterHotkey(
                    CopyByIndexHotkeyBaseId + index - 1,
                    "Ctrl+Alt",
                    index.ToString(CultureInfo.InvariantCulture));
            }
            _settingsService.ReportHotkeyStatus(
                fallbackToggle && fallbackCopy && fallbackCapture && fallbackIndex && clipboardListenerReady
                ? LocalizationService.T("所选快捷键被其他程序占用，当前使用默认快捷键")
                : LocalizationService.T("快捷键被其他程序占用，暂时无法启用"));
        }

        private bool TryRegisterHotkey(int id, string modifiers, string key)
        {
            var modifierFlags = ModNoRepeat;
            if (modifiers.Contains("Ctrl", StringComparison.Ordinal)) modifierFlags |= ModControl;
            if (modifiers.Contains("Alt", StringComparison.Ordinal)) modifierFlags |= ModAlt;
            if (modifiers.Contains("Shift", StringComparison.Ordinal)) modifierFlags |= ModShift;

            uint virtualKey;
            if (key.Length == 1 && key[0] is >= 'A' and <= 'Z')
            {
                virtualKey = key[0];
            }
            else if (key.Length == 1 && key[0] is >= '0' and <= '9')
            {
                virtualKey = key[0];
            }
            else if (key.StartsWith('F') && int.TryParse(key[1..], out var functionKey) &&
                     functionKey is >= 1 and <= 12)
            {
                virtualKey = (uint)(0x70 + functionKey - 1);
            }
            else if (Enum.TryParse<VirtualKey>(key, true, out var parsedKey) &&
                     parsedKey is not VirtualKey.Control and not VirtualKey.Shift and not VirtualKey.Menu and
                     not VirtualKey.LeftWindows and not VirtualKey.RightWindows)
            {
                virtualKey = (uint)parsedKey;
            }
            else
            {
                return false;
            }

            return RegisterHotKey(_windowHandle, id, modifierFlags, virtualKey);
        }

        private void UnregisterConfiguredActionHotkeys()
        {
            UnregisterHotKey(_windowHandle, CaptureSelectionHotkeyId);
            for (var index = 0; index < 9; index++)
            {
                UnregisterHotKey(_windowHandle, CopyByIndexHotkeyBaseId + index);
            }
        }

        private void UpdateClipboardListener(bool enable)
        {
            if (enable && !_clipboardListenerRegistered)
            {
                _clipboardListenerRegistered = AddClipboardFormatListener(_windowHandle);
            }
            else if (!enable && _clipboardListenerRegistered)
            {
                RemoveClipboardFormatListener(_windowHandle);
                _clipboardListenerRegistered = false;
            }
        }

        private void ToggleSurfaceVisibility()
        {
            if (_isSurfaceHidden)
            {
                _isSurfaceHidden = false;
                CaptureTargetWorkArea();
                ApplyCollapsedStateImmediately();
                ShowWindow(_windowHandle, ShowWindowNoActivate);
                SetAlwaysOnTop();
                return;
            }

            CancelDockDrag(restoreOriginalDock: true);
            ApplyCollapsedStateImmediately();
            _isSurfaceHidden = true;
            ShowWindow(_windowHandle, ShowWindowHide);
        }

        private async Task ProcessClipboardFilesAsync()
        {
            if (_isProcessingClipboardUpdate)
            {
                _clipboardUpdatePending = true;
                return;
            }

            _isProcessingClipboardUpdate = true;
            try
            {
                if (_itemsLoadTask is not null) await _itemsLoadTask;
                var content = Clipboard.GetContent();
                if (!content.Contains(StandardDataFormats.StorageItems))
                {
                    return;
                }

                var items = await content.GetStorageItemsAsync();
                var paths = items
                    .Select(item => item.Path)
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (ShouldIgnoreClipboardPaths(paths))
                {
                    return;
                }

                var addedCount = await AddStorageItemsToTrayAsync(items);
                if (addedCount > 0 && !_isSurfaceHidden)
                {
            ShowUserMessage(LocalizationService.F("已从剪贴板暂存 {0} 个项目", addedCount), InfoBarSeverity.Success);
                }
            }
            catch
            {
                // Clipboard ownership can change while it is being read. The next
                // clipboard notification will retry naturally.
            }
            finally
            {
                _isProcessingClipboardUpdate = false;
                if (_clipboardUpdatePending)
                {
                    _clipboardUpdatePending = false;
                    DispatcherQueue.TryEnqueue(async () => await ProcessClipboardFilesAsync());
                }
            }
        }

        private void MarkAppClipboardWrite(IEnumerable<string> paths)
        {
            _lastAppClipboardPaths = paths
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            _ignoreClipboardUntil = DateTimeOffset.UtcNow.AddSeconds(2);
        }

        private bool ShouldIgnoreClipboardPaths(ISet<string> paths)
        {
            if (_lastAppClipboardPaths is null || DateTimeOffset.UtcNow > _ignoreClipboardUntil)
            {
                _lastAppClipboardPaths = null;
                return false;
            }

            var matchesAppWrite = _lastAppClipboardPaths.SetEquals(paths);
            if (matchesAppWrite)
            {
                _lastAppClipboardPaths = null;
            }

            return matchesAppWrite;
        }

        private async Task CaptureExplorerSelectionAsync()
        {
            if (_itemsLoadTask is not null) await _itemsLoadTask;
            var selectedPaths = GetSelectedExplorerPaths();
            if (selectedPaths.Count == 0)
            {
                ShowUserMessage("未找到文件资源管理器中的选中文件", InfoBarSeverity.Warning);
                return;
            }

            var storageItems = new List<IStorageItem>();
            foreach (var path in selectedPaths)
            {
                try
                {
                    storageItems.Add(Directory.Exists(path)
                        ? await StorageFolder.GetFolderFromPathAsync(path)
                        : await StorageFile.GetFileFromPathAsync(path));
                }
                catch
                {
                    // Continue with the remaining Explorer selection.
                }
            }

            var addedCount = await AddStorageItemsToTrayAsync(storageItems);
            ShowUserMessage(
                addedCount > 0 ? LocalizationService.F("已暂存 {0} 个选中项目", addedCount) : LocalizationService.T("选中项目已在托盘中"),
                addedCount > 0 ? InfoBarSeverity.Success : InfoBarSeverity.Informational);
        }

        private static IReadOnlyList<string> GetSelectedExplorerPaths()
        {
            var result = new List<string>();
            object? shell = null;
            object? windows = null;
            try
            {
                var shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType is null || Activator.CreateInstance(shellType) is not object shellInstance)
                {
                    return result;
                }

                shell = shellInstance;
                windows = ((dynamic)shell).Windows();
                var foregroundWindow = GetForegroundWindow();
                var count = (int)((dynamic)windows).Count;
                for (var index = 0; index < count; index++)
                {
                    object? shellWindow = null;
                    object? selectedItems = null;
                    try
                    {
                        shellWindow = ((dynamic)windows).Item(index);
                        if (shellWindow is null ||
                            new nint(Convert.ToInt64(((dynamic)shellWindow).HWND)) != foregroundWindow)
                        {
                            continue;
                        }

                        selectedItems = ((dynamic)shellWindow).Document.SelectedItems();
                        var selectedCount = (int)((dynamic)selectedItems).Count;
                        for (var selectedIndex = 0; selectedIndex < selectedCount; selectedIndex++)
                        {
                            object? selectedItem = null;
                            try
                            {
                                selectedItem = ((dynamic)selectedItems).Item(selectedIndex);
                                var path = Convert.ToString(((dynamic)selectedItem).Path);
                                if (!string.IsNullOrWhiteSpace(path)) result.Add(path);
                            }
                            finally
                            {
                                ReleaseComObject(selectedItem);
                            }
                        }

                        break;
                    }
                    catch
                    {
                        // Some shell windows do not expose a file selection document.
                    }
                    finally
                    {
                        ReleaseComObject(selectedItems);
                        ReleaseComObject(shellWindow);
                    }
                }
            }
            catch
            {
                // The foreground application is not an Explorer window.
            }
            finally
            {
                ReleaseComObject(windows);
                ReleaseComObject(shell);
            }

            return result;
        }

        private static void ReleaseComObject(object? value)
        {
            if (value is not null && Marshal.IsComObject(value))
            {
                Marshal.FinalReleaseComObject(value);
            }
        }

        private async Task CopyTrayItemByIndexAsync(int index)
        {
            if (_itemsLoadTask is not null) await _itemsLoadTask;
            if (index < 0 || index >= _visibleTrayItems.Count)
            {
                return;
            }

            var trayItem = _visibleTrayItems[index];
            var storageItem = await TryGetStorageItemAsync(trayItem);
            if (storageItem is null)
            {
            ShowUserMessage(LocalizationService.F("第 {0} 个项目已不可用", index + 1), InfoBarSeverity.Warning);
                return;
            }

            try
            {
                var dataPackage = new DataPackage();
                dataPackage.SetStorageItems(new[] { storageItem }, readOnly: false);
                dataPackage.RequestedOperation = DataPackageOperation.Copy;
                MarkAppClipboardWrite(new[] { storageItem.Path });
                Clipboard.SetContent(dataPackage);
                Clipboard.Flush();
            ShowUserMessage(LocalizationService.F("已复制第 {0} 个项目", index + 1), InfoBarSeverity.Success);
            }
            catch
            {
                ShowUserMessage("无法复制该项目", InfoBarSeverity.Error);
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

            if (_isDockDragging || IsPointOverTopDockHandle(pointerX, pointerY, rect))
            {
                return HtClient;
            }

            var resizeBorder = ToPhysicalPixels(ResizeBorderThickness);
            var onLeft = _settings.IndicatorSide != "Left" &&
                         pointerX >= rect.Left && pointerX < rect.Left + resizeBorder;
            var onRight = _settings.IndicatorSide != "Right" &&
                          pointerX <= rect.Right && pointerX > rect.Right - resizeBorder;
            var onTop = _settings.IndicatorSide != "Top" &&
                        pointerY >= rect.Top && pointerY < rect.Top + resizeBorder;
            var onBottom = pointerY <= rect.Bottom && pointerY > rect.Bottom - resizeBorder;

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

            if (onLeft) return HtLeft;
            if (onRight) return HtRight;
            return HtClient;
        }

        private bool IsPointOverTopDockHandle(int pointerX, int pointerY, Rect windowRect)
        {
            if (!_isExpanded || TopDockHandle.ActualWidth <= 0 || TopDockHandle.ActualHeight <= 0)
            {
                return false;
            }

            try
            {
                var origin = TopDockHandle.TransformToVisual(SurfaceRoot)
                    .TransformPoint(new Windows.Foundation.Point(0, 0));
                var left = windowRect.Left + ToPhysicalPixels(origin.X);
                var top = windowRect.Top + ToPhysicalPixels(origin.Y);
                var right = left + ToPhysicalPixels(TopDockHandle.ActualWidth);
                var bottom = top + ToPhysicalPixels(TopDockHandle.ActualHeight);
                return pointerX >= left && pointerX <= right && pointerY >= top && pointerY <= bottom;
            }
            catch
            {
                return false;
            }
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

        private float ToEffectiveOffset(int physicalPixels)
        {
            return (float)(physicalPixels * 96.0 / GetDpiForWindow(_windowHandle));
        }

        private NativeRect GetTargetWorkArea()
        {
            if (_targetWorkArea is NativeRect targetWorkArea)
            {
                return targetWorkArea;
            }

            return CaptureTargetWorkArea();
        }

        private void SyncPointerDisplayWhileCollapsed()
        {
            if (_settings.DisplayStrategy != "Pointer" || _isSurfaceHidden ||
                _surfaceState != SurfaceState.Collapsed || _isDockDragging ||
                _isExternalDragActive || !GetCursorPos(out var cursor) ||
                !TryGetWorkAreaFromPoint(cursor, out var pointerWorkArea))
            {
                return;
            }

            if (_targetWorkArea is NativeRect currentWorkArea &&
                WorkAreasEqual(currentWorkArea, pointerWorkArea))
            {
                return;
            }

            _targetWorkArea = pointerWorkArea;
            ApplyCollapsedStateImmediately();
            SetAlwaysOnTop();
        }

        private NativeRect CaptureTargetWorkArea()
        {
            return _settings.DisplayStrategy == "Pointer" && GetCursorPos(out var cursor)
                ? CaptureTargetWorkArea(cursor)
                : CapturePrimaryWorkArea();
        }

        private NativeRect CaptureTargetWorkArea(NativePoint cursor)
        {
            if (TryGetWorkAreaFromPoint(cursor, out var workArea))
            {
                _targetWorkArea = workArea;
                return workArea;
            }

            return CapturePrimaryWorkArea();
        }

        private NativeRect CapturePrimaryWorkArea()
        {
            if (TryGetPrimaryWorkArea(out var workArea))
            {
                _targetWorkArea = workArea;
                return workArea;
            }

            workArea = GetPrimaryWorkAreaFallback();
            _targetWorkArea = workArea;
            return workArea;
        }

        private static bool TryGetPrimaryWorkArea(out NativeRect workArea)
        {
            var monitor = MonitorFromPoint(default, MonitorDefaultToPrimary);
            return TryGetMonitorWorkArea(monitor, out workArea);
        }

        private static bool TryGetWorkAreaFromPoint(NativePoint point, out NativeRect workArea)
        {
            var monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
            return TryGetMonitorWorkArea(monitor, out workArea);
        }

        private static bool TryGetMonitorWorkArea(nint monitor, out NativeRect workArea)
        {
            var monitorInfo = new MonitorInfo
            {
                Size = Marshal.SizeOf<MonitorInfo>()
            };

            if (monitor != 0 && GetMonitorInfo(monitor, ref monitorInfo))
            {
                workArea = monitorInfo.WorkArea;
                return true;
            }

            workArea = default;
            return false;
        }

        private static bool WorkAreasEqual(NativeRect first, NativeRect second)
        {
            return first.Left == second.Left && first.Top == second.Top &&
                   first.Right == second.Right && first.Bottom == second.Bottom;
        }

        private static NativeRect GetPrimaryWorkAreaFallback()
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
            SettingsOpen,
            DraggingItemsOut
        }

        private enum ResizeKind
        {
            None,
            Native,
            Top,
            Bottom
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
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect WorkArea;
            public uint Flags;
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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShFileInfo
        {
            public nint IconHandle;
            public int IconIndex;
            public uint Attributes;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string DisplayName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string TypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern nint SHGetFileInfo(
            string path,
            uint fileAttributes,
            out ShFileInfo fileInfo,
            uint fileInfoSize,
            uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(nint iconHandle);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(nint hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern nint GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool AddClipboardFormatListener(nint hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RemoveClipboardFormatListener(nint hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(
            nint hWnd,
            int id,
            uint fsModifiers,
            uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(nint hWnd, int id);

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
        private static extern int SetWindowRgn(nint hWnd, nint hRgn, bool redraw);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(nint hWnd, out Rect lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetCursorPos(out NativePoint lpPoint);

        [DllImport("user32.dll")]
        private static extern nint MonitorFromPoint(NativePoint point, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo monitorInfo);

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
        private static extern nint CreateRoundRectRgn(
            int left,
            int top,
            int right,
            int bottom,
            int widthEllipse,
            int heightEllipse);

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
