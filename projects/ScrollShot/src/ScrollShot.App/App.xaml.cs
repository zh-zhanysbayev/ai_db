using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using ScrollShot.Core;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

public partial class App : System.Windows.Application
{
    private NotifyIcon? _tray;
    private GlobalHotkey? _hotkey;
    private CaptureHost? _host;
    private CaptureController? _controller;
    private MouseHook? _mouse;
    private DispatcherTimer? _holdTimer;
    private HotkeyCombo? _combo;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsPath = AppSettings.DefaultPath;
        var settings = AppSettings.Load(settingsPath);

        _tray = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "ScrollShot",
            Visible = true,
            ContextMenuStrip = BuildMenu(settingsPath),
        };

        _host = new CaptureHost(new OverlayManager(), settings.FrameSettleDelayMs);
        _controller = new CaptureController(_host);
        _controller.Log += AppLog.Write;
        // Cycle 2 stops at keeping frames in memory. Stitching (cycle 3) and the clipboard (cycle 4) will consume them.
        // Until then the frames are cleared immediately so screen content does not linger.
        _controller.Completed += result =>
        {
            AppLog.Write($"Capture result: {result.Frames.Count} frames, area {result.Area.Width}x{result.Area.Height}");
            foreach (var f in result.Frames) f.Clear();
        };
        _mouse = new MouseHook(_controller);

        // F9 is a held key: RegisterHotKey reports the press, polling detects the release (no keyboard hook needed).
        _holdTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };
        _holdTimer.Tick += (_, _) => { if (_combo != null && !NativeMethods.IsKeyDown(_combo.VirtualKey)) EndCaptureMode(); };

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += BeginCaptureMode;
        RegisterHotkey(settings);
        AppLog.Write("ScrollShot started");
    }

    private void BeginCaptureMode()
    {
        if (_controller == null || _mouse == null || _holdTimer == null || _host == null) return;
        if (_controller.IsActive) return;

        if (!OverlayManager.IsExclusionSupported)
        {
            Notify("Capture needs Windows 10 version 2004 (build 19041) or newer: overlays cannot be hidden from screenshots on this system.");
            return;
        }
        if (!_mouse.Start())
        {
            Notify("Could not start mouse tracking. Capture mode is unavailable.");
            return;
        }

        _controller.HotkeyDown();
        if (!_host.OverlaysExcluded)
        {
            EndCaptureMode();
            Notify("Overlays could not be excluded from screenshots. Capture mode is unavailable.");
            return;
        }
        _holdTimer.Start();
    }

    private void EndCaptureMode()
    {
        _holdTimer?.Stop();
        _controller?.HotkeyUp();
        _mouse?.Stop();
    }

    private ContextMenuStrip BuildMenu(string settingsPath)
    {
        var menu = new ContextMenuStrip();
        // Settings window arrives in cycle 4; until then this opens the settings file.
        menu.Items.Add("Settings", null, (_, _) => OpenSettingsFile(settingsPath));
        menu.Items.Add("Exit", null, (_, _) => Shutdown());
        return menu;
    }

    private void RegisterHotkey(AppSettings settings)
    {
        if (!HotkeyCombo.TryParse(settings.Hotkey, out var combo))
        {
            Notify($"Invalid hotkey \"{settings.Hotkey}\" in settings. Hotkey is disabled.");
            return;
        }
        if (_hotkey!.TryRegister(combo, out var error))
        {
            _combo = combo;
            AppLog.Write($"Hotkey registered: {combo}");
        }
        else
            Notify($"Hotkey {combo} could not be registered (error {error}); it may be used by another app. Change it in Settings.");
    }

    private void Notify(string text)
    {
        AppLog.Write(text);
        _tray?.ShowBalloonTip(5000, "ScrollShot", text, ToolTipIcon.Warning);
    }

    private static void OpenSettingsFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { AppLog.Write($"Cannot open settings: {ex.Message}"); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        EndCaptureMode();
        _mouse?.Dispose();
        _hotkey?.Dispose();
        _host?.Dispose();
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
        base.OnExit(e);
    }
}
