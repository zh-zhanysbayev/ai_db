using ScrollShot.Core.Stitching;

namespace ScrollShot.Core.Capture;

public enum CapturePhase
{
    /// <summary>Hotkey not held. Everything behaves normally; nothing is captured.</summary>
    Idle,
    /// <summary>Hotkey held (camera mode), dim layer shown, waiting for the left mouse button.</summary>
    Armed,
    /// <summary>Hotkey and left mouse button held (motor running). Drawing the rectangle, then capturing scroll bursts.</summary>
    Selecting,
    /// <summary>Left button released while a scroll burst was still running. Finishes when the burst ends with a pause.</summary>
    Draining,
    /// <summary>Burst limit reached and the result already copied. Left button still held: the motor idles until release.</summary>
    Limited,
}

/// <summary>
/// Capture mode state machine (spec items 1-10). Pure logic, no Windows calls: input arrives through the methods below,
/// and the platform work goes through <see cref="ICaptureHost"/>. All calls must be made on one thread.
/// Frames live in memory only (inside the stitcher) and are cleared after the copy or on interrupt.
/// </summary>
public sealed class CaptureController
{
    /// <summary>Rectangles smaller than this (either side, in pixels) are treated as an accidental click; no frames are taken.</summary>
    public const int MinAreaSize = 8;

    /// <summary>A grabbed frame with a mean below this per channel is logged as black.</summary>
    public const double BlackMeanThreshold = 2.0;

    private readonly ICaptureHost _host;
    private readonly CaptureOptions _options;
    private readonly FrameStitcher _stitcher;
    private IDisposable? _burstTimer;
    private IDisposable? _sampleTimer;
    private bool _frame1Taken;
    private bool _inBurst;
    private int _session;
    private int _anchorX, _anchorY;
    private double _scale = 1.0;
    private int _samples, _keptInBurst;
    private AddOutcome _worstOutcome;
    private bool _capHit;

    public CaptureController(ICaptureHost host, CaptureOptions? options = null)
    {
        _host = host;
        _options = options ?? new CaptureOptions();
        _stitcher = new FrameStitcher(_options.MinNewFraction, _options.MemoryCapScreens);
    }

    public CapturePhase Phase { get; private set; } = CapturePhase.Idle;
    public bool IsActive => Phase != CapturePhase.Idle;
    public ScreenRect Area { get; private set; }

    /// <summary>The rectangle is adjustable until frame 1 (first wheel movement or LMB release); it is fixed from then on.</summary>
    public bool AreaLocked => _frame1Taken;

    /// <summary>Scroll bursts captured after frame 1 in the current capture.</summary>
    public int BurstCount { get; private set; }

    /// <summary>Samples kept by the stitcher right now (frame 1 included; 0 after a copy or an interrupt).</summary>
    public int KeptFrameCount => _stitcher.KeptCount;

    public bool LimitReached => BurstCount >= _options.BurstLimit;

    /// <summary>Event text for the log. Never contains screen content.</summary>
    public event Action<string>? Log;

    /// <summary>Hotkey pressed: camera mode on. No overlay is shown until a rectangle is drawn.</summary>
    public void HotkeyDown()
    {
        if (Phase != CapturePhase.Idle) return;
        Phase = CapturePhase.Armed;
        _host.ShowOverlay(new OverlayState(true, null, false));
        Log?.Invoke("Camera mode on");
    }

    /// <summary>Hotkey released: camera mode off. A capture that has not been copied yet is interrupted: frames cleared, nothing copied.</summary>
    public void HotkeyUp()
    {
        if (Phase == CapturePhase.Idle) return;
        if (Phase is CapturePhase.Selecting or CapturePhase.Draining)
            Log?.Invoke($"Capture interrupted: hotkey released ({_stitcher.KeptCount} samples discarded, nothing copied)");
        ResetSession();
        Phase = CapturePhase.Idle;
        _host.ShowOverlay(OverlayState.Off);
        Log?.Invoke("Camera mode off");
    }

    /// <summary>Left button pressed (motor on). Starts a new capture only while the hotkey is held and no capture is running.</summary>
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

    /// <summary>Pointer moved. Until frame 1 the rectangle follows it in any direction, however long the pointer rests.</summary>
    public void Move(int x, int y)
    {
        if (Phase != CapturePhase.Selecting || _frame1Taken) return;
        Area = ScreenRect.FromCorners(_anchorX, _anchorY, x, y);
        PushOverlay();
    }

    /// <summary>
    /// Wheel step. Only counts while the left button is held (spec item 10). The first wheel movement takes frame 1 (synchronously,
    /// before the page moves) and fixes the rectangle; then a burst starts: samples every SampleIntervalMs until the pause.
    /// The wheel itself is never consumed.
    /// </summary>
    public void Wheel()
    {
        if (Phase != CapturePhase.Selecting) return;
        if (!TakeFrame1()) return;

        if (!_inBurst) StartBurst();
        _burstTimer?.Dispose();
        var session = _session;
        _burstTimer = _host.StartTimer(_options.BurstPauseMs, () => OnBurstEnd(session));
    }

    /// <summary>Left button released (motor off). Before the limit this ends the capture and copies; after the limit it only stops the motor.</summary>
    public void LeftUp()
    {
        switch (Phase)
        {
            case CapturePhase.Limited:
                Phase = CapturePhase.Armed;
                _host.ShowOverlay(new OverlayState(true, null, false));
                Log?.Invoke("Motor stopped after limit (no second copy)");
                break;
            case CapturePhase.Selecting when _inBurst:
                Phase = CapturePhase.Draining; // the last sample of the running burst is taken at its pause
                break;
            case CapturePhase.Selecting:
                TakeFrame1(); // the wheel never moved: the rectangle itself is the result
                CopyAndEnd();
                break;
        }
    }

    /// <summary>Frame 1: the view inside the rectangle before any scroll. Taken once per capture; the rectangle is fixed from then on.</summary>
    private bool TakeFrame1()
    {
        if (_frame1Taken) return true;
        if (Area.Width < MinAreaSize || Area.Height < MinAreaSize)
        {
            Log?.Invoke("Frame 1 skipped: rectangle too small");
            return false;
        }
        var frame = _host.Grab(Area);
        if (frame == null)
        {
            Log?.Invoke("Frame 1 grab failed");
            return false;
        }
        _scale = Math.Max(0.1, _host.GetScale(Area));
        Log?.Invoke($"Capture area: selection physical {Area.X},{Area.Y} {Area.Width}x{Area.Height}; " +
                    $"logical {Logical(Area.Width)}x{Logical(Area.Height)}; scale factor {Scale2}; frame 1 grabbed {frame.Width}x{frame.Height} physical");
        WarnIfBlack(frame, "frame 1");
        _stitcher.Add(frame);
        _frame1Taken = true;
        Log?.Invoke($"Frame 1 captured ({frame.Width}x{frame.Height})");
        return true;
    }

    private void StartBurst()
    {
        _inBurst = true;
        _samples = 0;
        _keptInBurst = 0;
        _worstOutcome = AddOutcome.Kept;
        ScheduleSample();
    }

    private void ScheduleSample()
    {
        _sampleTimer?.Dispose();
        var session = _session;
        _sampleTimer = _host.StartTimer(_options.SampleIntervalMs, () => OnSample(session));
    }

    private void OnSample(int session)
    {
        if (session != _session || !_inBurst || Phase is not (CapturePhase.Selecting or CapturePhase.Draining)) return; // stale
        _sampleTimer = null;
        TakeSample();
        if (_capHit)
        {
            EndAtLimit("Memory cap reached");
            return;
        }
        ScheduleSample();
    }

    /// <summary>One sample of the rectangle. Kept only if it adds new content; the raw sample is dropped either way. Not logged one by one.</summary>
    private void TakeSample()
    {
        var frame = _host.Grab(Area);
        if (frame == null)
        {
            Log?.Invoke("Sample grab failed");
            return;
        }
        _samples++;
        WarnIfBlack(frame, $"burst {BurstCount + 1} sample {_samples}");
        var outcome = _stitcher.Add(frame);
        if (outcome == AddOutcome.Kept) _keptInBurst++;
        else if (outcome == AddOutcome.MemoryCap) _capHit = true;
        else if (Rank(outcome) > Rank(_worstOutcome)) _worstOutcome = outcome;
    }

    // Which reason to report when a burst kept nothing: a sample that was too small is more telling than one with no overlap.
    private static int Rank(AddOutcome o) => o switch
    {
        AddOutcome.TooLittleNewContent => 3,
        AddOutcome.NoOverlap => 2,
        AddOutcome.SizeMismatch => 2,
        AddOutcome.NoNewContent => 1,
        _ => 0,
    };

    private void OnBurstEnd(int session)
    {
        if (session != _session || Phase is not (CapturePhase.Selecting or CapturePhase.Draining)) return; // stale
        _burstTimer = null;
        _sampleTimer?.Dispose();
        _sampleTimer = null;
        TakeSample(); // the sample at the pause: the page has settled
        _inBurst = false;
        BurstCount++; // a burst with no new content still counts (requires verification)

        var n = BurstCount;
        Log?.Invoke(_keptInBurst > 0
            ? $"Burst {n}/{_options.BurstLimit}: kept {_keptInBurst} of {_samples}"
            : $"Burst {n}/{_options.BurstLimit}: {(_capHit ? AddOutcome.MemoryCap : _worstOutcome)} (kept 0 of {_samples})");

        if (_capHit)
        {
            EndAtLimit("Memory cap reached");
            return;
        }
        if (BurstCount >= _options.BurstLimit)
        {
            EndAtLimit("Burst limit reached");
            return;
        }
        if (Phase == CapturePhase.Draining) CopyAndEnd();
    }

    /// <summary>Limit (5 bursts or the memory cap): copy at once, show the green frame, the motor idles until LMB release.</summary>
    private void EndAtLimit(string reason)
    {
        var wasDraining = Phase == CapturePhase.Draining;
        _burstTimer?.Dispose();
        _burstTimer = null;
        _sampleTimer?.Dispose();
        _sampleTimer = null;
        _inBurst = false;
        Log?.Invoke(reason);
        CopyStitched(notify: false);
        if (wasDraining)
        {
            EndToArmed();
            return;
        }
        Phase = CapturePhase.Limited;
        _host.ShowOverlay(new OverlayState(true, Area, true)); // green frame; motor idles until LMB release
    }

    /// <summary>A black frame means the grab failed quietly (or an overlay was captured). Logs the mean only, never pixels.</summary>
    private void WarnIfBlack(Frame frame, string which)
    {
        var mean = frame.MeanChannel();
        if (mean < BlackMeanThreshold)
            Log?.Invoke($"WARNING: {which} is black (mean {mean:F2} per channel, {frame.Width}x{frame.Height})");
    }

    private void CopyAndEnd()
    {
        CopyStitched(notify: true);
        EndToArmed();
    }

    /// <summary>Stitches, copies the result, and clears everything. The logged size is the size of the image that was copied.</summary>
    private void CopyStitched(bool notify)
    {
        var built = _stitcher.BuildWithCounts();
        _stitcher.Clear();
        if (built == null)
        {
            Log?.Invoke("Capture ended with no frames; nothing copied");
            return;
        }
        var image = built.Image;
        var (w, h) = (image.Width, image.Height);
        var ok = _host.CopyToClipboard(image);
        image.Clear();
        Log?.Invoke(ok
            ? $"Copied to clipboard: stitched {built.Kept} kept + tail {built.TailUsed} into {w}x{h} physical ({Logical(w)}x{Logical(h)} logical, scale {Scale2}); selection was {Area.Width}x{Area.Height} physical"
            : "Clipboard copy failed");
        if (notify) _host.Notify(ok ? $"Screenshot copied to clipboard ({w}x{h})." : "Could not copy the screenshot to the clipboard.");
    }

    private void EndToArmed()
    {
        ResetSession();
        Phase = CapturePhase.Armed; // hotkey still held: a new left press starts a new capture
        _host.ShowOverlay(new OverlayState(true, null, false));
    }

    private void ResetSession()
    {
        _session++; // invalidates timers that already fired into the queue
        _burstTimer?.Dispose();
        _burstTimer = null;
        _sampleTimer?.Dispose();
        _sampleTimer = null;
        _stitcher.Clear();
        _frame1Taken = false;
        _inBurst = false;
        _capHit = false;
        _samples = _keptInBurst = 0;
        BurstCount = 0;
        Area = default;
    }

    private string Scale2 => _scale.ToString("F2", System.Globalization.CultureInfo.InvariantCulture); // log stays machine-independent

    private int Logical(int physical) => (int)Math.Round(physical / _scale);

    private void PushOverlay() =>
        _host.ShowOverlay(new OverlayState(true, Area, Phase == CapturePhase.Limited));
}
