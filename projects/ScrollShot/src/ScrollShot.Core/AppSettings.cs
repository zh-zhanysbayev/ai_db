using System.Text.Json;

namespace ScrollShot.Core;

/// <summary>User settings stored as JSON. The hotkey is never hardcoded in the app; this default only seeds a missing file.</summary>
public sealed class AppSettings
{
    public const string DefaultHotkey = "F9";
    public const int DefaultBurstPauseMs = 350;
    public const int DefaultDragEndPauseMs = 600;
    public const int DefaultSampleIntervalMs = 100;

    public string Hotkey { get; set; } = DefaultHotkey;

    /// <summary>
    /// Pause with no wheel events that ends a scroll burst; the frame is taken then. Browsers animate scrolling for ~100-300 ms,
    /// so the pause must outlast it. Requires verification in live test.
    /// </summary>
    public int BurstPauseMs { get; set; } = DefaultBurstPauseMs;

    /// <summary>Not used for locking any more (cycle 6: the rectangle stays adjustable until the first wheel movement). Kept because the settings window still shows it.</summary>
    public int DragEndPauseMs { get; set; } = DefaultDragEndPauseMs;

    /// <summary>Interval between samples of the rectangle while the wheel moves, 50-300 ms. In settings.json only, not in the settings window. Requires verification in live test.</summary>
    public int SampleIntervalMs { get; set; } = DefaultSampleIntervalMs;

    public const int MinBurstPauseMs = 100, MaxBurstPauseMs = 2000;
    public const int MinSampleIntervalMs = 50, MaxSampleIntervalMs = 300;
    public const int MinDragEndPauseMs = 200, MaxDragEndPauseMs = 3000;

    /// <summary>Burst limit shown in the settings window. Fixed at 5 for now; not stored in the file.</summary>
    public const int BurstLimit = 5;

    /// <summary>
    /// Checks the values. The hotkey must parse and must not use Ctrl, Shift or Alt (they change wheel behaviour: zoom,
    /// horizontal scroll, browser back and forward). Returns one message per problem; empty when valid.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!HotkeyCombo.TryParse(Hotkey, out var combo))
            errors.Add("Hotkey is not valid. Use a function key such as F9.");
        else if ((combo.Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Alt)) != 0)
            errors.Add("Hotkey must not use Ctrl, Shift or Alt: they change what the mouse wheel does.");
        if (BurstPauseMs is < MinBurstPauseMs or > MaxBurstPauseMs)
            errors.Add($"Burst pause must be {MinBurstPauseMs}-{MaxBurstPauseMs} ms.");
        if (DragEndPauseMs is < MinDragEndPauseMs or > MaxDragEndPauseMs)
            errors.Add($"Drag-end pause must be {MinDragEndPauseMs}-{MaxDragEndPauseMs} ms.");
        if (SampleIntervalMs is < MinSampleIntervalMs or > MaxSampleIntervalMs)
            errors.Add($"Sample interval must be {MinSampleIntervalMs}-{MaxSampleIntervalMs} ms.");
        return errors;
    }

    /// <summary>
    /// Diagnostic only, off by default, not in the settings window. Camera mode runs (hook, LMB, frames) but no overlay window is shown.
    /// Tests whether the overlay blocks the wheel.
    /// </summary>
    public bool DiagnosticNoOverlay { get; set; }

    /// <summary>Diagnostic only, off by default, not in the settings window. The wheel is not forwarded. Tests whether the hook alone blocks the wheel.</summary>
    public bool DiagnosticNoForward { get; set; }

    /// <summary>Names of the diagnostic keys that are on, for the startup log. Empty in a normal run.</summary>
    public IReadOnlyList<string> ActiveDiagnostics()
    {
        var on = new List<string>();
        if (DiagnosticNoOverlay) on.Add(nameof(DiagnosticNoOverlay));
        if (DiagnosticNoForward) on.Add(nameof(DiagnosticNoForward));
        return on;
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScrollShot", "settings.json");

    /// <summary>Loads settings; writes a default file if none exists. A corrupt file yields defaults.</summary>
    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }

        var settings = new AppSettings();
        try { settings.Save(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return settings;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
    }
}
