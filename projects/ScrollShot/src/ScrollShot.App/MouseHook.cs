using System;
using System.Runtime.InteropServices;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>
/// Low-level mouse hook, installed only while capture mode is on (F9 held). It forwards pointer moves, the left button
/// and wheel steps to the controller. The left button is consumed while the mode is on, so the page underneath does not
/// start a selection or drag. Moves and the wheel are never consumed: scrolling stays normal.
/// The hook records no keystrokes and no screen content. It must run on the UI thread (it needs a message loop).
/// </summary>
internal sealed class MouseHook : IDisposable
{
    private readonly CaptureController _controller;
    private readonly NativeMethods.LowLevelProc _proc; // kept in a field so the delegate is not garbage collected
    private IntPtr _hook = IntPtr.Zero;
    private bool _leftConsumed;
    private bool _stopPending;

    public MouseHook(CaptureController controller)
    {
        _controller = controller;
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
                        _controller.Wheel(); // not consumed: the page scrolls as usual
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

    public void Dispose()
    {
        if (IsInstalled) Unhook();
    }
}
