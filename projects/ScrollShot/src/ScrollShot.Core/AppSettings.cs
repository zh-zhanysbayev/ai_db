using System.Text.Json;

namespace ScrollShot.Core;

/// <summary>User settings stored as JSON. The hotkey is never hardcoded in the app; this default only seeds a missing file.</summary>
public sealed class AppSettings
{
    public const string DefaultHotkey = "F9";
    public const int DefaultFrameSettleDelayMs = 200;

    public string Hotkey { get; set; } = DefaultHotkey;

    /// <summary>
    /// Pause between a wheel step and the grab of its frame, so smooth scrolling can finish.
    /// Requires verification on real apps (browsers animate scrolling for ~100-300 ms).
    /// </summary>
    public int FrameSettleDelayMs { get; set; } = DefaultFrameSettleDelayMs;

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
