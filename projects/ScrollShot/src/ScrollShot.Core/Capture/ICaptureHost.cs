namespace ScrollShot.Core.Capture;

/// <summary>What the overlays must show right now. Overlays are never part of a captured frame.</summary>
/// <param name="Dim">Dim layer over the screen (capture mode is on).</param>
/// <param name="Selection">Capture rectangle, drawn as a bright hole in the dim layer with an outline. Null when not drawing.</param>
/// <param name="LimitReached">Green frame at the monitor edges (frame limit hit).</param>
public readonly record struct OverlayState(bool Dim, ScreenRect? Selection, bool LimitReached)
{
    public static OverlayState Off => new(false, null, false);
}

/// <summary>Everything platform-specific the capture controller needs. Implemented by the WPF app; faked in tests.</summary>
public interface ICaptureHost
{
    void ShowOverlay(OverlayState state);

    /// <summary>Grabs the screen rectangle. Must not contain any overlay. Returns null on failure.</summary>
    Frame? Grab(ScreenRect area);

    /// <summary>Starts a one-shot timer that runs <paramref name="action"/> on the controller's thread. Disposing the handle cancels it.</summary>
    IDisposable StartTimer(int delayMs, Action action);

    /// <summary>Puts the image on the clipboard (Clipboard.SetImage). Returns false on failure. The caller clears the image afterwards.</summary>
    bool CopyToClipboard(Frame image);

    /// <summary>Display scale factor (1.0 = 96 dpi, 1.25 = 120 dpi) of the monitor under the area. For the log only.</summary>
    double GetScale(ScreenRect area) => 1.0;

    /// <summary>Tray notification for the user.</summary>
    void Notify(string text);
}

/// <summary>Timing and limits of a capture. Pause values are injectable so tests do not wait.</summary>
/// <param name="BurstPauseMs">Pause with no wheel events that ends a scroll burst; the last sample is taken then. Requires verification in live test.</param>
/// <param name="SampleIntervalMs">Interval between samples of the rectangle while the wheel moves (default 100). Requires verification in live test.</param>
/// <param name="BurstLimit">Scroll bursts after frame 1. Fixed at 5 for now.</param>
/// <param name="MinNewFraction">Share of a screen a sample must add to be kept.</param>
/// <param name="MemoryCapScreens">The stitched buffer holds at most this many selection heights; reaching it ends the capture like the burst limit.</param>
public sealed record CaptureOptions(
    int BurstPauseMs = 350,
    int SampleIntervalMs = 100,
    int BurstLimit = 5,
    double MinNewFraction = ScrollShot.Core.Stitching.FrameStitcher.DefaultMinNewFraction,
    int MemoryCapScreens = ScrollShot.Core.Stitching.FrameStitcher.DefaultCapScreens);
