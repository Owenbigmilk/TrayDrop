using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop.Views
{
    public sealed partial class EdgeTrayWindow : Window
    {
        private const int CollapsedWidth = 14;
        private const int CollapsedHeight = 168;
        private const int DefaultExpandedWidth = 320;
        private const int DefaultExpandedHeight = 560;
        private const int MinExpandedWidth = 260;
        private const int MinExpandedHeight = 360;
        private const int RightInset = 10;
        private const int ResizeBorderThickness = 8;
        private const int ExpandDurationMs = 230;
        private const int CollapseDurationMs = 170;

        private const int GwlExStyle = -20;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwcpRound = 2;
        private const int WmNcHitTest = 0x0084;
        private const int WmGetMinMaxInfo = 0x0024;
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
        private int _expandedWidth = DefaultExpandedWidth;
        private int _expandedHeight = DefaultExpandedHeight;

        public event EventHandler? SurfacePointerEntered;
        public event EventHandler? SurfacePointerExited;
        public event EventHandler? TrayFlyoutOpened;
        public event EventHandler? TrayFlyoutClosed;
        public event EventHandler? ExternalDragStarted;
        public event EventHandler? ExternalDragEnded;

        public EdgeTrayWindow()
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(null);

            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);

            ConfigurePresenter();
            HideFromTaskbar();
            SetRoundedCorners();
            MoveToCollapsedBounds();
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

            if (_isExpanded)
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
            CollapsedHandle.Opacity = Math.Max(0, 0.56 * (1 - expandedOpacity));
            ExpandedPanel.CornerRadius = new CornerRadius(Lerp(7, 28, expandedOpacity));

            if (rawProgress >= 1)
            {
                _animationTimer.Stop();
                _appWindow.MoveAndResize(_animationTo);
                ExpandedPanel.Opacity = _isExpanding ? 1 : 0;
                CollapsedHandle.Opacity = _isExpanding ? 0 : 0.56;
                ExpandedPanel.CornerRadius = new CornerRadius(_isExpanding ? 28 : 7);
                _isExpanded = _isExpanding;
            }
        }

        private RectInt32 GetExpandedBounds()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var width = Math.Max(MinExpandedWidth, _expandedWidth);
            var height = Math.Max(MinExpandedHeight, _expandedHeight);
            var x = Math.Max(0, screenWidth - width - RightInset);
            var y = Math.Max(0, (screenHeight - height) / 2);
            return new RectInt32(x, y, width, height);
        }

        private RectInt32 GetCollapsedBounds()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var x = Math.Max(0, screenWidth - CollapsedWidth);
            var y = Math.Max(0, (screenHeight - CollapsedHeight) / 2);
            return new RectInt32(x, y, CollapsedWidth, CollapsedHeight);
        }

        private void MoveToCollapsedBounds()
        {
            _appWindow.MoveAndResize(GetCollapsedBounds());
            ExpandedPanel.Opacity = 0;
            CollapsedHandle.Opacity = 0.56;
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

        private void SetRoundedCorners()
        {
            var cornerPreference = DwmwcpRound;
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

        private void OnExternalDragEnter(object sender, DragEventArgs e)
        {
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
            _dragLeaveTimer.Stop();
            _dragLeaveTimer.Start();
        }

        private void OnExternalDrop(object sender, DragEventArgs e)
        {
            _dragLeaveTimer.Stop();

            if (HasStorageItems(e))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                ShowDropReceivedState();
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
                ShowNormalState();
            }

            EndExternalDrag();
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
            StateSubtitle.Text = "将文件拖拽至此处保存到 FileTray";
            StateIcon.Glyph = "\uE8B7";
            DropStateTint.Opacity = 0;
            StateIconSurface.Opacity = 1;
        }

        private void ShowDragOverState()
        {
            StateTitle.Text = "松开放入 FileTray";
            StateSubtitle.Text = "支持文件和文件夹";
            StateIcon.Glyph = "\uE898";
            DropStateTint.Opacity = 0.18;
            StateIconSurface.Opacity = 1;
        }

        private void ShowDropReceivedState()
        {
            StateTitle.Text = "已收到";
            StateSubtitle.Text = "下一阶段将保存文件引用";
            StateIcon.Glyph = "\uE73E";
            DropStateTint.Opacity = 0.12;
            StateIconSurface.Opacity = 0.92;
            _dropConfirmationTimer.Stop();
            _dropConfirmationTimer.Start();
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
