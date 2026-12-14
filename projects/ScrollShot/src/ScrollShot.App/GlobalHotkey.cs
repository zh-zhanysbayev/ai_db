using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using ScrollShot.Core;

namespace ScrollShot.App;

/// <summary>Registers one global hotkey via RegisterHotKey on a message-only window (no visible window).</summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;
    private const int HWND_MESSAGE = -3;
    private const int Id = 0x5353;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly HwndSource _source;
    private bool _registered;

    public event Action? Pressed;

    public GlobalHotkey()
    {
        var p = new HwndSourceParameters("ScrollShotHotkeyWindow") { ParentWindow = new IntPtr(HWND_MESSAGE) };
        _source = new HwndSource(p);
        _source.AddHook(WndProc);
    }

    /// <summary>Returns false (with the Win32 error code) when registration fails, e.g. combo already taken.</summary>
    public bool TryRegister(HotkeyCombo combo, out int error)
    {
        Unregister();
        _registered = RegisterHotKey(_source.Handle, Id, (uint)combo.Modifiers | MOD_NOREPEAT, combo.VirtualKey);
        error = _registered ? 0 : Marshal.GetLastWin32Error();
        return _registered;
    }

    public void Unregister()
    {
        if (_registered) UnregisterHotKey(_source.Handle, Id);
        _registered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == Id)
        {
            Pressed?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _source.Dispose();
    }
}
