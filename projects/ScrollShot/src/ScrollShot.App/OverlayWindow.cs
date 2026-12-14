using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>
/// Full-monitor overlay: dim layer with a bright hole for the capture rectangle, plus the green limit frame.
/// Click-through, never activated, and excluded from screen capture (WDA_EXCLUDEFROMCAPTURE), so none of it
/// appears in a captured frame. One instance per monitor, so each keeps a stable DPI.
/// Translucency comes from DWM (glass extended over the whole client area), NOT from AllowsTransparency: that makes a
/// layered window, and SetWindowDisplayAffinity fails on those (error 8, verified on Windows 10 build 19045).
/// </summary>
internal sealed class OverlayWindow : Window
{
    private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x73, 0, 0, 0)));
    private static readonly Brush OutlineBrush = Freeze(new SolidColorBrush(Colors.White));
    public static readonly Color LimitColor = Color.FromRgb(0x00, 0xC8, 0x3C);
    private static readonly Brush LimitBrush = Freeze(new SolidColorBrush(LimitColor));
    private const double LimitThicknessDip = 6;

    private readonly ScreenRect _bounds;
    private readonly bool _exclude;
    private readonly Path _dim = new() { Fill = DimBrush, IsHitTestVisible = false };
    private readonly Rectangle _outline = new() { Stroke = OutlineBrush, StrokeThickness = 1.5, Visibility = Visibility.Collapsed };
    private readonly Rectangle _limit = new() { Stroke = LimitBrush, StrokeThickness = LimitThicknessDip, Visibility = Visibility.Collapsed };
    private OverlayState _state = OverlayState.Off;

    /// <summary>True when the window is confirmed excluded from capture. Always false if exclusion was not requested or failed.</summary>
    public bool Excluded { get; private set; }

    public ScreenRect Bounds => _bounds;

    public OverlayWindow(ScreenRect bounds, bool excludeFromCapture)
    {
        _bounds = bounds;
        _exclude = excludeFromCapture;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = false; // must stay false: layered windows cannot be excluded from capture
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = bounds.X;
        Top = bounds.Y;
        Width = 1;
        Height = 1;

        var canvas = new Canvas { IsHitTestVisible = false };
        canvas.Children.Add(_dim);
        canvas.Children.Add(_outline);
        canvas.Children.Add(_limit);
        Content = canvas;
    }

    private const long RequiredStyles = NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;

    /// <summary>Window handle, or zero before the window has been shown.</summary>
    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = Handle;
        EnablePerPixelAlpha(hwnd);
        ApplyProtection(hwnd);
    }

    /// <summary>
    /// Click-through styles, exact bounds and capture exclusion. Idempotent: safe to call as often as wanted.
    /// Called when the window is created and on every show, so a style or affinity that was lost is put back.
    /// </summary>
    private void ApplyProtection(IntPtr hwnd)
    {
        NativeMethods.AddExtendedStyle(hwnd, RequiredStyles);
        ApplyBounds(hwnd);
        if (!_exclude) return;
        Excluded = NativeMethods.SetWindowDisplayAffinity(hwnd, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        if (!Excluded)
            AppLog.Write($"SetWindowDisplayAffinity failed (error {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}); overlay is NOT excluded from capture");
    }

    /// <summary>What the window really has right now, read back from Windows.</summary>
    public OverlayDiagnostics ReadDiagnostics()
    {
        var hwnd = Handle;
        if (hwnd == IntPtr.Zero) return new OverlayDiagnostics(false, false, false, 0, default);
        var style = NativeMethods.GetExtendedStyle(hwnd);
        NativeMethods.GetWindowDisplayAffinity(hwnd, out var affinity);
        var rect = NativeMethods.GetWindowRect(hwnd, out var r) ? new ScreenRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : default;
        return new OverlayDiagnostics(
            (style & NativeMethods.WS_EX_TRANSPARENT) != 0, (style & NativeMethods.WS_EX_NOACTIVATE) != 0,
            (style & NativeMethods.WS_EX_TOOLWINDOW) != 0, affinity, rect);
    }

    /// <summary>
    /// Shows the window (if hidden), re-applies the protection, and logs what Windows reports. Styles are checked on every call;
    /// the log line is written when the window becomes visible, or when something had to be repaired.
    /// </summary>
    public void Present(OverlayState state)
    {
        var becameVisible = !IsVisible;
        SetState(state);
        if (becameVisible) Show();

        var before = ReadDiagnostics();
        var intact = before.Transparent && before.NoActivate && before.ToolWindow && (!_exclude || before.Affinity == NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        if (!intact || becameVisible) ApplyProtection(Handle);

        if (becameVisible || !intact)
        {
            var d = ReadDiagnostics();
            AppLog.Write($"Overlay {(becameVisible ? "shown" : "REPAIRED (style or affinity was lost)")}: monitor {_bounds.X},{_bounds.Y} {_bounds.Width}x{_bounds.Height}; " +
                         $"window {d.Rect.X},{d.Rect.Y} {d.Rect.Width}x{d.Rect.Height}; WS_EX_TRANSPARENT={d.Transparent} WS_EX_NOACTIVATE={d.NoActivate} " +
                         $"WS_EX_TOOLWINDOW={d.ToolWindow}; display affinity=0x{d.Affinity:X}");
        }
    }

    private static void EnablePerPixelAlpha(IntPtr hwnd)
    {
        var source = HwndSource.FromHwnd(hwnd);
        if (source?.CompositionTarget != null) source.CompositionTarget.BackgroundColor = Colors.Transparent;
        var margins = new NativeMethods.MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        var hr = NativeMethods.DwmExtendFrameIntoClientArea(hwnd, ref margins);
        if (hr != 0) AppLog.Write($"DwmExtendFrameIntoClientArea failed (0x{hr:X8}); overlay may be opaque");
    }

    // A move between monitors with a different DPI makes WPF resize the window; put it back on the exact monitor rectangle.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyBounds(new WindowInteropHelper(this).Handle);
        Render();
    }

    private void ApplyBounds(IntPtr hwnd) =>
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, _bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, NativeMethods.SWP_NOACTIVATE);

    public void SetState(OverlayState state)
    {
        _state = state;
        Render();
    }

    private void Render()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        double w = _bounds.Width / sx, h = _bounds.Height / sy;

        Geometry geometry = new RectangleGeometry(new Rect(0, 0, w, h));
        _outline.Visibility = Visibility.Collapsed;

        if (_state.Selection is { } sel)
        {
            var local = sel.Intersect(_bounds);
            if (!local.IsEmpty)
            {
                var hole = new Rect((local.X - _bounds.X) / sx, (local.Y - _bounds.Y) / sy, local.Width / sx, local.Height / sy);
                geometry = new CombinedGeometry(GeometryCombineMode.Exclude, geometry, new RectangleGeometry(hole));
                _outline.Width = hole.Width;
                _outline.Height = hole.Height;
                Canvas.SetLeft(_outline, hole.X);
                Canvas.SetTop(_outline, hole.Y);
                _outline.Visibility = Visibility.Visible;
            }
        }
        geometry.Freeze();
        _dim.Data = geometry;
        _dim.Visibility = _state.Dim ? Visibility.Visible : Visibility.Collapsed;

        // Green frame along the monitor edges; the stroke is centred on the shape, so inset by half its thickness.
        var half = LimitThicknessDip / 2;
        _limit.Width = Math.Max(0, w - LimitThicknessDip);
        _limit.Height = Math.Max(0, h - LimitThicknessDip);
        Canvas.SetLeft(_limit, half);
        Canvas.SetTop(_limit, half);
        _limit.Visibility = _state.LimitReached ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Render();
    }

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }
}

/// <summary>Window state read back from Windows, for the log and for tests.</summary>
internal readonly record struct OverlayDiagnostics(bool Transparent, bool NoActivate, bool ToolWindow, uint Affinity, ScreenRect Rect);
