using System;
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
    private SettingsWindow? _settingsWindow;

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

        _host = new CaptureHost(new OverlayManager(suppressed: settings.DiagnosticNoOverlay), text => Notify(text, ToolTipIcon.Info));
        _controller = new CaptureController(_host, new CaptureOptions(settings.BurstPauseMs, settings.SampleIntervalMs));
        _controller.Log += AppLog.Write;
        _mouse = new MouseHook(_controller, hwnd => _host!.IsOverlay(hwnd), forwardWheel: !settings.DiagnosticNoForward);

        // F9 is a held key: RegisterHotKey reports the press, polling detects the release (no keyboard hook needed).
        _holdTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };
        _holdTimer.Tick += (_, _) => { if (_combo != null && !NativeMethods.IsKeyDown(_combo.VirtualKey)) EndCaptureMode(); };

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += BeginCaptureMode;
        RegisterHotkey(settings);
        var diagnostics = settings.ActiveDiagnostics();
        AppLog.Write(diagnostics.Count == 0
            ? "Diagnostic keys: none (normal run)"
            : "Diagnostic keys ON: " + string.Join(", ", diagnostics) + " (this is NOT a normal run)");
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
        menu.Items.Add("Settings", null, (_, _) => OpenSettings(settingsPath));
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

    private void Notify(string text, ToolTipIcon icon = ToolTipIcon.Warning)
    {
        AppLog.Write(text);
        _tray?.ShowBalloonTip(5000, "ScrollShot", text, icon);
    }

    private void OpenSettings(string path)
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(path, AppSettings.Load(path));
        _settingsWindow.Saved += _ => Notify("Settings saved. Restart ScrollShot to apply them.", ToolTipIcon.Info);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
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
