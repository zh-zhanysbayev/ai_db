using System;
using System.Collections.Generic;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>One top-level window as seen in Z-order, reduced to the facts the routing decision needs.</summary>
internal readonly record struct WindowInfo(IntPtr Handle, ScreenRect Bounds, bool Visible, bool Minimized, bool Cloaked, bool ClickThrough);

/// <summary>What to do with a wheel step at a screen point.</summary>
/// <param name="Forward">True when the window under the cursor is one of our overlays, so the wheel must be forwarded.</param>
/// <param name="Target">The first non-overlay window under the cursor (top-level). Zero when Forward is false or nothing was found.</param>
internal readonly record struct WheelRoute(bool Forward, IntPtr Target);

/// <summary>
/// Wheel passthrough. A window with WS_EX_TRANSPARENT is still the hit-test target for wheel messages of other processes on
/// current Windows 10 builds, so with the dim layer up the page below never sees the wheel (live test, Firefox maximized).
/// The hook does not consume the wheel; when the window under the cursor is an overlay it posts the same wheel step to the
/// first window below it. The choice is pure logic (no Windows calls) so it can be tested without a display.
/// </summary>
internal static class WheelRouting
{
    /// <summary>
    /// <paramref name="zOrder"/> is top to bottom. The topmost window that contains the point and is really on screen is "under the
    /// cursor". If that is an overlay, the target is the next real window below it; windows that are hidden, minimized, cloaked or
    /// click-through (invisible shell helpers) never count.
    /// </summary>
    public static WheelRoute Choose(IEnumerable<WindowInfo> zOrder, int x, int y, Func<IntPtr, bool> isOverlay)
    {
        var overlayOnTop = false;
        foreach (var w in zOrder)
        {
            if (!w.Visible || w.Minimized || w.Cloaked || !Contains(w.Bounds, x, y)) continue;
            if (isOverlay(w.Handle))
            {
                overlayOnTop = true;
                continue;
            }
            if (w.ClickThrough) continue;
            return new WheelRoute(overlayOnTop, overlayOnTop ? w.Handle : IntPtr.Zero);
        }
        return new WheelRoute(overlayOnTop, IntPtr.Zero);
    }

    private static bool Contains(ScreenRect r, int x, int y) => x >= r.X && x < r.Right && y >= r.Y && y < r.Bottom;

    /// <summary>The wParam of WM_MOUSEWHEEL: wheel delta in the high word, key flags (none: the left button is consumed) in the low word.</summary>
    public static IntPtr WheelWParam(uint mouseData) => new((long)(short)(mouseData >> 16) << 16);

    /// <summary>The lParam of WM_MOUSEWHEEL: screen coordinates, x in the low word.</summary>
    public static IntPtr WheelLParam(int x, int y) => new(((y & 0xFFFF) << 16) | (x & 0xFFFF));
}
