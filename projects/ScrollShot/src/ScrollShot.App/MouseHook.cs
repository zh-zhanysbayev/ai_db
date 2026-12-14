using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>
/// Low-level mouse hook, installed only while capture mode is on (F9 held). It forwards pointer moves, the left button
/// and wheel steps to the controller. The left button is consumed while the mode is on, so the page underneath does not
/// start a selection or drag. Moves and the wheel are never consumed; a wheel step that an overlay would swallow is also posted to the window below it.
/// The hook records no keystrokes and no screen content. It must run on the UI thread (it needs a message loop).
/// </summary>
internal sealed class MouseHook : IDisposable
{
    private readonly CaptureController _controller;
    private readonly NativeMethods.LowLevelProc _proc; // kept in a field so the delegate is not garbage collected
    private IntPtr _hook = IntPtr.Zero;
    private bool _leftConsumed;
    private bool _stopPending;

    private readonly Func<IntPtr, bool> _isOverlay;

    public MouseHook(CaptureController controller, Func<IntPtr, bool> isOverlay)
    {
        _controller = controller;
        _isOverlay = isOverlay;
        _proc = HookProc;
    }

    public bool IsInstalled => _hook != IntPtr.Zero;

    public bool Start()
    {
        _stopPending = false;
        if (IsInstalled) return true;
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _proc, NativeMethods.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            AppLog.Write($"Mouse hook failed (error {Marshal.GetLastWin32Error()})");
            return false;
        }
        return true;
    }

    /// <summary>Removes the hook. If the left button was consumed and is still down, waits for its release first so the click pair stays matched.</summary>
    public void Stop()
    {
        if (!IsInstalled) return;
        if (_leftConsumed) { _stopPending = true; return; }
        Unhook();
    }

    private void Unhook()
    {
        NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _stopPending = false;
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                switch ((int)wParam)
                {
                    case NativeMethods.WM_MOUSEMOVE:
                        _controller.Move(data.X, data.Y);
                        break;
                    case NativeMethods.WM_LBUTTONDOWN:
                        if (_controller.IsActive)
                        {
                            _leftConsumed = true;
                            _controller.LeftDown(data.X, data.Y);
                            return (IntPtr)1;
                        }
                        break;
                    case NativeMethods.WM_LBUTTONUP:
                        if (_leftConsumed)
                        {
                            _leftConsumed = false;
                            _controller.LeftUp();
                            if (_stopPending) Unhook();
                            return (IntPtr)1;
                        }
                        break;
                    case NativeMethods.WM_MOUSEWHEEL:
                        _controller.Wheel();
                        ForwardWheel(data);  // the original is not consumed; this only reaches the page when an overlay swallowed it
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write($"Mouse hook error: {ex.GetType().Name}");
            }
        }
        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    /// <summary>
    /// Step 4: when the topmost window under the cursor is an overlay, post the same wheel step to the first window below it.
    /// Windows 10 does not let wheel messages of other processes pass through our click-through overlay.
    /// </summary>
    private void ForwardWheel(NativeMethods.MSLLHOOKSTRUCT data)
    {
        var windows = new List<WindowInfo>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd)) return true;
            if (!NativeMethods.GetWindowRect(hwnd, out var r)) return true;
            var cloaked = NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out var c, sizeof(int)) == 0 && c != 0;
            var clickThrough = (NativeMethods.GetExtendedStyle(hwnd) & NativeMethods.WS_EX_TRANSPARENT) != 0;
            windows.Add(new WindowInfo(hwnd, new ScreenRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                true, NativeMethods.IsIconic(hwnd), cloaked, clickThrough));
            return true;
        }, IntPtr.Zero);

        var route = WheelRouting.Choose(windows, data.X, data.Y, _isOverlay);
        if (!route.Forward) return;
        if (route.Target == IntPtr.Zero)
        {
            AppLog.Write("Wheel: overlay is under the cursor but no window below it was found; not forwarded");
            return;
        }
        var ok = NativeMethods.PostMessage(route.Target, NativeMethods.WM_MOUSEWHEEL,
            WheelRouting.WheelWParam(data.MouseData), WheelRouting.WheelLParam(data.X, data.Y));
        AppLog.Write($"Wheel forwarded past overlay to {Describe(route.Target)} (post {(ok ? "ok" : "failed, error " + Marshal.GetLastWin32Error())})");
    }

    private static string Describe(IntPtr hwnd)
    {
        var sb = new System.Text.StringBuilder(64);
        NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        return $"0x{hwnd.ToInt64():X} ({sb})";
    }

    public void Dispose()
    {
        if (IsInstalled) Unhook();
    }
}
