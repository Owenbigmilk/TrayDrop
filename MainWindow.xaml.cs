using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Windowing;
using System;
using System.Runtime.InteropServices;
using TrayDrop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace TrayDrop
{
    public sealed partial class MainWindow : Window
    {
        private const int ShowWindowHide = 0;
        private const int ShowWindowNoActivate = 4;
        private const int ShowWindowShow = 5;
        private const int PreviewWidth = 320;
        private const int PreviewHeight = 560;
        private const int PreviewMinWidth = 260;
        private const int PreviewMinHeight = 360;
        private const int RightEdgeGap = 18;
        private const int ResizeBorderThickness = 8;
        private const double ShowScaleStart = 0.97;
        private const double ShowTranslateXStart = 14;
        private const double HideScaleEnd = 0.985;
        private const double HideTranslateXEnd = 8;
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
        private const long WsExToolWindow = 0x00000080L;
        private const long WsExAppWindow = 0x00040000L;
        private const long HwndTopmostValue = -1;

        private static readonly nint HwndTopmost = new(HwndTopmostValue);
        private static readonly nuint ResizeSubclassId = 1;

        private readonly AppWindow _appWindow;
        private readonly nint _windowHandle;
        private readonly SubclassProc _subclassProc;
        private readonly Storyboard _showStoryboard;
        private readonly Storyboard _hideStoryboard;
        private bool _hideWhenAnimationCompletes;

        public event System.EventHandler? PreviewPointerEntered;
        public event System.EventHandler? PreviewPointerExited;
        public event System.EventHandler? PreviewFlyoutOpened;
        public event System.EventHandler? PreviewFlyoutClosed;

        public MainWindow()
        {
            InitializeComponent();
            Title = "TrayDrop 暂寄";
            _windowHandle = WindowNative.GetWindowHandle(this);
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_windowHandle);
            _appWindow = AppWindow.GetFromWindowId(windowId);
            WindowIconService.Apply(_appWindow);

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(null);
            ConfigureFloatingPresenter();
            HideFromTaskbar();
            SetRoundedCorners();
            _subclassProc = WindowSubclassProc;
            SetWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId, 0);
            Closed += (_, _) => RemoveWindowSubclass(_windowHandle, _subclassProc, ResizeSubclassId);

            if (Content is FrameworkElement root)
            {
                root.PointerEntered += (_, _) => PreviewPointerEntered?.Invoke(this, System.EventArgs.Empty);
                root.PointerExited += (_, _) => PreviewPointerExited?.Invoke(this, System.EventArgs.Empty);
            }

            _showStoryboard = CreateTrayAnimation(
                opacityTo: 1,
                scaleTo: 1,
                translateXTo: 0,
                milliseconds: 180);
            _hideStoryboard = CreateTrayAnimation(
                opacityTo: 0,
                scaleTo: HideScaleEnd,
                translateXTo: HideTranslateXEnd,
                milliseconds: 120);
            _hideStoryboard.Completed += (_, _) =>
            {
                if (_hideWhenAnimationCompletes)
                {
                    ShowWindow(_windowHandle, ShowWindowHide);
                    _hideWhenAnimationCompletes = false;
                }
            };

            SetInitialWindowSize();
        }

        public void ShowPreview(bool activate = true)
        {
            PositionNearRightEdge();
            _hideWhenAnimationCompletes = false;
            _hideStoryboard.Stop();
            PrepareShowAnimationStart();
            ShowWindow(_windowHandle, activate ? ShowWindowShow : ShowWindowNoActivate);
            SetAlwaysOnTop();
            _showStoryboard.Begin();

            if (activate)
            {
                Activate();
            }
        }

        public void HidePreview()
        {
            _showStoryboard.Stop();
            _hideStoryboard.Stop();
            _hideWhenAnimationCompletes = true;
            _hideStoryboard.Begin();
        }

        private Storyboard CreateTrayAnimation(
            double opacityTo,
            double scaleTo,
            double translateXTo,
            double milliseconds)
        {
            var storyboard = new Storyboard();
            var duration = new Duration(TimeSpan.FromMilliseconds(milliseconds));
            var easing = new ExponentialEase
            {
                EasingMode = EasingMode.EaseOut,
                Exponent = 5
            };

            storyboard.Children.Add(CreateDoubleAnimation(TrayRoot, "Opacity", opacityTo, duration, easing));
            storyboard.Children.Add(CreateDoubleAnimation(TrayTransform, "ScaleX", scaleTo, duration, easing));
            storyboard.Children.Add(CreateDoubleAnimation(TrayTransform, "ScaleY", scaleTo, duration, easing));
            storyboard.Children.Add(CreateDoubleAnimation(TrayTransform, "TranslateX", translateXTo, duration, easing));

            return storyboard;
        }

        private static DoubleAnimation CreateDoubleAnimation(
            DependencyObject target,
            string property,
            double to,
            Duration duration,
            EasingFunctionBase easing)
        {
            var animation = new DoubleAnimation
            {
                To = to,
                Duration = duration,
                EasingFunction = easing,
                EnableDependentAnimation = true
            };

            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            return animation;
        }

        private void PrepareShowAnimationStart()
        {
            TrayRoot.Opacity = 0;
            TrayTransform.ScaleX = ShowScaleStart;
            TrayTransform.ScaleY = ShowScaleStart;
            TrayTransform.TranslateX = ShowTranslateXStart;
        }

        private void SetInitialWindowSize()
        {
            _appWindow.Resize(new SizeInt32(PreviewWidth, PreviewHeight));
        }

        private void ConfigureFloatingPresenter()
        {
            if (_appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.SetBorderAndTitleBar(false, false);
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.IsResizable = true;
            }
        }

        private void PositionNearRightEdge()
        {
            var screenWidth = GetSystemMetrics(SmCxScreen);
            var screenHeight = GetSystemMetrics(SmCyScreen);
            var width = System.Math.Max(PreviewMinWidth, _appWindow.Size.Width);
            var height = System.Math.Max(PreviewMinHeight, _appWindow.Size.Height);
            var x = System.Math.Max(0, screenWidth - width - RightEdgeGap);
            var y = System.Math.Max(0, (screenHeight - height) / 2);

            _appWindow.Move(new PointInt32(x, y));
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
                SwpNoMove | SwpNoSize | SwpNoActivate);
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
            PreviewFlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        private void OnTrayFlyoutClosed(object sender, object e)
        {
            PreviewFlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        private nint WindowSubclassProc(
            nint hWnd,
            uint message,
            nuint wParam,
            nint lParam,
            nuint subclassId,
            nuint refData)
        {
            if (message == WmNcHitTest)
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
            minMaxInfo.MinimumTrackSize.X = PreviewMinWidth;
            minMaxInfo.MinimumTrackSize.Y = PreviewMinHeight;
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
        private static extern bool ShowWindow(nint hWnd, int nCmdShow);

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
