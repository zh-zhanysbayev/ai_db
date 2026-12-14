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

    /// <summary>Runs <paramref name="action"/> once, on the controller's thread, after the frame settle delay.</summary>
    void RunAfterSettle(Action action);
}

/// <summary>Frames of one finished capture. Ownership passes to the receiver, who must clear the frames when done.</summary>
public sealed record CaptureResult(ScreenRect Area, IReadOnlyList<Frame> Frames);
