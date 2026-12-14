using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Forms;
using ScrollShot.Core;

namespace ScrollShot.App;

public partial class App : System.Windows.Application
{
    private NotifyIcon? _tray;
    private GlobalHotkey? _hotkey;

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

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += () => AppLog.Write("Hotkey pressed");
        RegisterHotkey(settings);
        AppLog.Write("ScrollShot started");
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
            AppLog.Write($"Hotkey registered: {combo}");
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
        _hotkey?.Dispose();
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
        base.OnExit(e);
    }
}
