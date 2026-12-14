using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>
/// One thin solid bar of the selection outline or of the green limit frame. Opaque (not layered, AllowsTransparency stays false:
/// layered windows cannot be excluded from capture), click-through, never activated, and excluded from screen capture
/// (WDA_EXCLUDEFROMCAPTURE), so no bar appears in a captured frame. There is no full-screen window: the centre of the screen
/// stays free so the wheel reaches the page (live test: a full-screen overlay blocked the wheel).
/// </summary>
internal sealed class OverlayWindow : Window
{
    public static readonly Color SelectionColor = Color.FromRgb(0x1E, 0x90, 0xFF);
    public static readonly Color LimitColor = Color.FromRgb(0x00, 0xC8, 0x3C);
    private const long RequiredStyles = NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;

    private readonly bool _exclude;
    private readonly string _kind;
    private ScreenRect _bounds;

    /// <summary>True when the window is confirmed excluded from capture. Always false if exclusion was not requested or failed.</summary>
    public bool Excluded { get; private set; }

    public ScreenRect Bounds => _bounds;

    /// <param name="kind">Name for the log, such as "selection top" or "limit left".</param>
    public OverlayWindow(string kind, ScreenRect bounds, Color color, bool excludeFromCapture)
    {
        _kind = kind;
        _bounds = bounds;
        _exclude = excludeFromCapture;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = false; // must stay false: layered windows cannot be excluded from capture
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Background = brush;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = bounds.X;
        Top = bounds.Y;
        Width = 1;
        Height = 1;
    }

    /// <summary>Window handle, or zero before the window has been shown.</summary>
    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyProtection(Handle);
    }

    // A move between monitors with a different DPI makes WPF resize the window; put it back on the exact rectangle.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyBounds(Handle);
    }

    /// <summary>Click-through styles, exact bounds and capture exclusion. Idempotent.</summary>
    private void ApplyProtection(IntPtr hwnd)
    {
        NativeMethods.AddExtendedStyle(hwnd, RequiredStyles);
        ApplyBounds(hwnd);
        if (!_exclude) return;
        Excluded = NativeMethods.SetWindowDisplayAffinity(hwnd, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        if (!Excluded)
            AppLog.Write($"SetWindowDisplayAffinity failed (error {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}); {_kind} bar is NOT excluded from capture");
    }

    private void ApplyBounds(IntPtr hwnd) =>
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, _bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, NativeMethods.SWP_NOACTIVATE);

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
    /// Shows the bar (if hidden) at <paramref name="bounds"/>, and re-applies the protection when it was lost. Logs each show
    /// (rectangle, WS_EX_TRANSPARENT, display affinity) and every repair; moving a bar while it is visible is not logged.
    /// </summary>
    public void Present(ScreenRect bounds)
    {
        var moved = bounds != _bounds;
        _bounds = bounds;
        var becameVisible = !IsVisible;
        if (becameVisible) Show();

        var before = ReadDiagnostics();
        var intact = before.Transparent && before.NoActivate && before.ToolWindow && (!_exclude || before.Affinity == NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        if (!intact || becameVisible) ApplyProtection(Handle);
        else if (moved) ApplyBounds(Handle);

        if (becameVisible || !intact)
        {
            var d = ReadDiagnostics();
            AppLog.Write($"Overlay {_kind} bar {(becameVisible ? "shown" : "REPAIRED (style or affinity was lost)")}: rectangle {_bounds.X},{_bounds.Y} {_bounds.Width}x{_bounds.Height}; " +
                         $"window {d.Rect.X},{d.Rect.Y} {d.Rect.Width}x{d.Rect.Height}; WS_EX_TRANSPARENT={d.Transparent} WS_EX_NOACTIVATE={d.NoActivate} " +
                         $"WS_EX_TOOLWINDOW={d.ToolWindow}; display affinity=0x{d.Affinity:X}");
        }
    }
}

/// <summary>Window state read back from Windows, for the log and for tests.</summary>
internal readonly record struct OverlayDiagnostics(bool Transparent, bool NoActivate, bool ToolWindow, uint Affinity, ScreenRect Rect);
