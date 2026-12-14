using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>
/// Shows the controller's <see cref="OverlayState"/> as thin bars: four around the selection rectangle, and four along the edges
/// of every monitor for the limit frame. There is no full-screen window and no dim layer. All bars are click-through and
/// excluded from capture. Bars are created when needed and closed when not needed; when camera mode ends everything is closed,
/// so no window is reused across sessions.
/// </summary>
internal sealed class OverlayManager : IDisposable
{
    /// <summary>Capture exclusion exists from Windows 10 version 2004 (build 19041).</summary>
    public static bool IsExclusionSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    private readonly bool _exclude;
    private readonly bool _suppressed;
    private readonly List<OverlayWindow> _selection = new();
    private readonly List<OverlayWindow> _limit = new();

    /// <param name="excludeFromCapture">Always true in the app. The test turns it off to prove the test can see an overlay.</param>
    /// <param name="suppressed">Diagnostic (DiagnosticNoOverlay): no overlay window is ever created or shown.</param>
    public OverlayManager(bool excludeFromCapture = true, bool suppressed = false)
    {
        _exclude = excludeFromCapture;
        _suppressed = suppressed;
    }

    /// <summary>All bars that exist right now (empty when camera mode is off). For tests.</summary>
    internal IReadOnlyList<OverlayWindow> Windows => _selection.Concat(_limit).ToArray();

    /// <summary>True when every existing bar is confirmed excluded from capture (vacuously true when there are none).</summary>
    public bool AllExcluded => !_exclude || Windows.All(w => w.Excluded);

    /// <summary>True when the handle is one of our bars.</summary>
    public bool IsOverlay(IntPtr hwnd) => hwnd != IntPtr.Zero && Windows.Any(w => w.Handle == hwnd);

    public void Show(OverlayState state)
    {
        if (_suppressed) return;
        if (!state.Dim && state.Selection is null && !state.LimitReached)
        {
            Hide();
            return;
        }

        // state.Dim only says camera mode is on; there is no dim layer any more.
        Sync(_selection, state.Selection is { } sel ? OutlineGeometry.SelectionBars(sel) : Array.Empty<ScreenRect>(),
            "selection", OverlayWindow.SelectionColor);
        Sync(_limit, state.LimitReached ? Screen.AllScreens.SelectMany(s =>
                OutlineGeometry.EdgeBars(new ScreenRect(s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height))).ToArray()
                : Array.Empty<ScreenRect>(),
            "limit", OverlayWindow.LimitColor);
    }

    /// <summary>Camera mode off: closes every bar.</summary>
    public void Hide()
    {
        CloseAll(_selection);
        CloseAll(_limit);
    }

    private static readonly string[] Sides = { "top", "bottom", "left", "right" };

    private void Sync(List<OverlayWindow> windows, IReadOnlyList<ScreenRect> wanted, string kind, System.Windows.Media.Color color)
    {
        if (wanted.Count == 0)
        {
            CloseAll(windows);
            return;
        }
        if (windows.Count != wanted.Count)
        {
            CloseAll(windows);
            for (var i = 0; i < wanted.Count; i++)
                windows.Add(new OverlayWindow($"{kind} {Sides[i % 4]}", wanted[i], color, _exclude));
        }
        for (var i = 0; i < wanted.Count; i++) windows[i].Present(wanted[i]);
    }

    private static void CloseAll(List<OverlayWindow> windows)
    {
        foreach (var w in windows) w.Close();
        windows.Clear();
    }

    public void Dispose() => Hide();
}
