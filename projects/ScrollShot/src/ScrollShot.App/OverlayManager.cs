using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>Owns one <see cref="OverlayWindow"/> per monitor and shows the controller's <see cref="OverlayState"/> on them.</summary>
internal sealed class OverlayManager : IDisposable
{
    /// <summary>Capture exclusion exists from Windows 10 version 2004 (build 19041).</summary>
    public static bool IsExclusionSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    private readonly bool _exclude;
    private readonly List<OverlayWindow> _windows = new();
    private string _signature = "";

    /// <param name="excludeFromCapture">Always true in the app. The test turns it off to prove the test can see an overlay.</param>
    /// <param name="suppressed">Diagnostic (DiagnosticNoOverlay): no overlay window is ever created or shown.</param>
    public OverlayManager(bool excludeFromCapture = true, bool suppressed = false)
    {
        _exclude = excludeFromCapture;
        _suppressed = suppressed;
    }

    private readonly bool _suppressed;

    /// <summary>True when every overlay window is confirmed excluded from capture (vacuously true before the first show).</summary>
    public bool AllExcluded => !_exclude || _windows.All(w => w.Excluded);

    /// <summary>Windows of the current camera-mode session (empty when camera mode is off). For tests.</summary>
    internal IReadOnlyList<OverlayWindow> Windows => _windows;

    /// <summary>True when the handle is one of the overlay windows of the current session.</summary>
    public bool IsOverlay(IntPtr hwnd) => hwnd != IntPtr.Zero && _windows.Any(w => w.Handle == hwnd);

    /// <summary>
    /// Camera mode on: windows are created fresh for the session. Camera mode off: they are closed.
    /// Windows are never reused across sessions.
    /// </summary>
    public void Show(OverlayState state)
    {
        if (_suppressed) return;
        if (!state.Dim && state.Selection is null && !state.LimitReached)
        {
            Hide();
            return;
        }
        EnsureWindows();
        foreach (var w in _windows) w.Present(state);
    }

    /// <summary>Camera mode off: closes and forgets every overlay window.</summary>
    public void Hide() => CloseWindows();

    private void EnsureWindows()
    {
        var screens = Screen.AllScreens;
        var signature = string.Join("|", screens.Select(s => s.Bounds));
        if (signature == _signature && _windows.Count > 0) return;

        CloseWindows();
        foreach (var s in screens)
            _windows.Add(new OverlayWindow(new ScreenRect(s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height), _exclude));
        _signature = signature;
    }

    private void CloseWindows()
    {
        foreach (var w in _windows) w.Close();
        _windows.Clear();
        _signature = "";
    }

    public void Dispose() => CloseWindows();
}
