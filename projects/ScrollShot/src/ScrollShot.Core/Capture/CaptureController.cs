namespace ScrollShot.Core.Capture;

public enum CapturePhase
{
    /// <summary>Hotkey not held. Everything behaves normally; nothing is captured.</summary>
    Idle,
    /// <summary>Hotkey held, dim layer shown, waiting for the left mouse button.</summary>
    Armed,
    /// <summary>Hotkey and left mouse button held. Drawing the rectangle, then capturing frames on wheel steps.</summary>
    Selecting,
    /// <summary>Left button released while frames were still waiting for the settle delay. Finishes when they are grabbed.</summary>
    Draining,
}

/// <summary>
/// Capture mode state machine (spec items 1-5, 7-9). Pure logic, no Windows calls: input arrives through the
/// methods below, and the platform work goes through <see cref="ICaptureHost"/>. All calls must be made on one thread.
/// Stitching (spec item 6) is not part of this class; a finished capture is handed out through <see cref="Completed"/>.
/// </summary>
public sealed class CaptureController
{
    /// <summary>Exactly 5 frames per capture. The 5th frame stops capturing and shows the green frame.</summary>
    public const int FrameLimit = 5;

    /// <summary>Rectangles smaller than this (either side, in pixels) are treated as an accidental click; no frames are taken.</summary>
    public const int MinAreaSize = 8;

    private readonly ICaptureHost _host;
    private readonly List<Frame> _frames = new();
    private int _pending;
    private int _session;
    private int _anchorX, _anchorY;

    public CaptureController(ICaptureHost host) => _host = host;

    public CapturePhase Phase { get; private set; } = CapturePhase.Idle;
    public bool IsActive => Phase != CapturePhase.Idle;
    public int FrameCount => _frames.Count;
    public int PendingCount => _pending;
    public ScreenRect Area { get; private set; }

    /// <summary>The rectangle is fixed after the first wheel step, so every frame has the same size for stitching.</summary>
    public bool AreaLocked { get; private set; }

    public bool LimitReached => _frames.Count >= FrameLimit;

    /// <summary>A capture finished (left button released, at least one frame). The receiver owns the frames and must clear them.</summary>
    public event Action<CaptureResult>? Completed;

    /// <summary>Event text for the log. Never contains screen content.</summary>
    public event Action<string>? Log;

    /// <summary>Hotkey pressed: capture mode on, dim layer shown.</summary>
    public void HotkeyDown()
    {
        if (Phase != CapturePhase.Idle) return;
        Phase = CapturePhase.Armed;
        _host.ShowOverlay(new OverlayState(true, null, false));
        Log?.Invoke("Capture mode on");
    }

    /// <summary>Hotkey released: capture mode off. A capture still in progress is discarded and its frames cleared.</summary>
    public void HotkeyUp()
    {
        if (Phase == CapturePhase.Idle) return;
        if (Phase != CapturePhase.Armed)
            Log?.Invoke($"Capture cancelled: hotkey released ({_frames.Count} frames discarded)");
        ResetSession();
        Phase = CapturePhase.Idle;
        _host.ShowOverlay(OverlayState.Off);
        Log?.Invoke("Capture mode off");
    }

    /// <summary>Left button pressed. Starts a new capture only while the hotkey is held and no capture is running.</summary>
    public void LeftDown(int x, int y)
    {
        if (Phase != CapturePhase.Armed) return;
        ResetSession();
        _anchorX = x;
        _anchorY = y;
        Area = ScreenRect.FromCorners(x, y, x, y);
        Phase = CapturePhase.Selecting;
        PushOverlay();
        Log?.Invoke("Capture started");
    }

    /// <summary>Pointer moved. While the left button is held and before the first frame, the rectangle follows it in any direction.</summary>
    public void Move(int x, int y)
    {
        if (Phase != CapturePhase.Selecting || AreaLocked) return;
        Area = ScreenRect.FromCorners(_anchorX, _anchorY, x, y);
        PushOverlay();
    }

    /// <summary>
    /// Wheel step. Captures one frame, but only while the left button is held (spec item 9: otherwise nothing happens).
    /// The wheel itself is never consumed, so the page scrolls as usual.
    /// </summary>
    public void Wheel()
    {
        if (Phase != CapturePhase.Selecting) return;
        if (Area.Width < MinAreaSize || Area.Height < MinAreaSize)
        {
            Log?.Invoke("Wheel ignored: rectangle too small");
            return;
        }
        if (_frames.Count + _pending >= FrameLimit) return;

        AreaLocked = true;
        _pending++;
        var session = _session;
        _host.RunAfterSettle(() => GrabFrame(session));
    }

    /// <summary>Left button released: the capture ends. If frames are still waiting for the settle delay, it ends once they are grabbed.</summary>
    public void LeftUp()
    {
        if (Phase != CapturePhase.Selecting) return;
        if (_pending > 0)
            Phase = CapturePhase.Draining;
        else
            Finish();
    }

    private void GrabFrame(int session)
    {
        if (session != _session || Phase is not (CapturePhase.Selecting or CapturePhase.Draining)) return; // stale: cancelled meanwhile
        _pending--;

        var frame = _host.Grab(Area);
        if (frame == null)
            Log?.Invoke("Frame grab failed");
        else
        {
            _frames.Add(frame);
            Log?.Invoke($"Frame {_frames.Count}/{FrameLimit} captured ({frame.Width}x{frame.Height})");
            if (_frames.Count == FrameLimit)
            {
                PushOverlay();
                Log?.Invoke("Frame limit reached");
            }
        }

        if (Phase == CapturePhase.Draining && _pending == 0) Finish();
    }

    private void Finish()
    {
        var frames = _frames.ToArray();
        var area = Area;
        _frames.Clear(); // ownership of the frames moves to the receiver
        _session++;
        AreaLocked = false;
        Phase = CapturePhase.Armed; // hotkey is still held: a new left press starts a new capture
        _host.ShowOverlay(new OverlayState(true, null, false));

        if (frames.Length == 0)
        {
            Log?.Invoke("Capture ended with no frames");
            return;
        }
        Log?.Invoke($"Capture finished: {frames.Length} frames");
        var handler = Completed;
        if (handler == null)
            foreach (var f in frames) f.Clear();
        else
            handler(new CaptureResult(area, frames));
    }

    private void ResetSession()
    {
        _session++; // invalidates callbacks that are still waiting for the settle delay
        _pending = 0;
        AreaLocked = false;
        foreach (var f in _frames) f.Clear();
        _frames.Clear();
        Area = default;
    }

    private void PushOverlay() =>
        _host.ShowOverlay(new OverlayState(true, Area, LimitReached));
}
