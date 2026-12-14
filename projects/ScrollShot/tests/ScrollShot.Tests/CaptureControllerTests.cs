using ScrollShot.Core.Capture;
using Xunit;

namespace ScrollShot.Tests;

/// <summary>
/// Records what the controller asks of the platform. Grabs render <see cref="TestScene"/> at the current <see cref="Scroll"/>.
/// Timers wait until the test fires them, so the pause thresholds never need real waiting.
/// </summary>
internal sealed class FakeHost : ICaptureHost
{
    public sealed class FakeTimer : IDisposable
    {
        public int DelayMs { get; init; }
        public Action? Action { get; set; }
        public bool Cancelled { get; private set; }
        public void Dispose() { Cancelled = true; Action = null; }
    }

    public List<OverlayState> Overlays { get; } = new();
    public List<ScreenRect> Grabs { get; } = new();
    public List<FakeTimer> Timers { get; } = new();
    public List<Frame> Clipboard { get; } = new();
    public List<int> ClipboardHeights { get; } = new();
    public List<string> Notices { get; } = new();
    public int Scroll { get; set; }
    public bool GrabFails { get; set; }
    public bool ClipboardFails { get; set; }

    public OverlayState Current => Overlays.Count == 0 ? OverlayState.Off : Overlays[^1];
    public IEnumerable<FakeTimer> Live => Timers.Where(t => !t.Cancelled && t.Action != null);

    public void ShowOverlay(OverlayState state) => Overlays.Add(state);

    public Frame? Grab(ScreenRect area)
    {
        Grabs.Add(area);
        return GrabFails ? null : TestScene.Render(Scroll, area.Height);
    }

    public IDisposable StartTimer(int delayMs, Action action)
    {
        var t = new FakeTimer { DelayMs = delayMs, Action = action };
        Timers.Add(t);
        return t;
    }

    public bool CopyToClipboard(Frame image)
    {
        if (ClipboardFails) return false;
        Clipboard.Add(new Frame(image.Width, image.Height, (byte[])image.Pixels.Clone()));
        ClipboardHeights.Add(image.Height);
        return true;
    }

    public void Notify(string text) => Notices.Add(text);

    public double Scale { get; set; } = 1.0;
    public double GetScale(ScreenRect area) => Scale;

    public int PauseMs { get; set; } = 111;
    public int SampleMs { get; set; } = 55;

    private void Fire(int delayMs)
    {
        var t = Live.Single(x => x.DelayMs == delayMs);
        var a = t.Action!;
        t.Action = null;
        a();
    }

    /// <summary>The burst pause passes: the last sample of the burst is taken and the burst ends.</summary>
    public void Pause() => Fire(PauseMs);

    /// <summary>The sample interval passes: one sample of the rectangle is taken.</summary>
    public void Sample() => Fire(SampleMs);

    public FakeTimer BurstTimer => Live.Single(t => t.DelayMs == PauseMs);
}

public class CaptureControllerTests
{
    private const int AreaHeight = 100;

    private readonly FakeHost _host = new();
    private readonly CaptureController _c;
    private readonly List<string> _log = new();

    public CaptureControllerTests()
    {
        _c = new CaptureController(_host, new CaptureOptions(BurstPauseMs: 111, SampleIntervalMs: 55));
        _c.Log += _log.Add;
    }

    /// <summary>F9 down, LMB down at (100,100), drag to (120,200): a 20x100 rectangle. The pointer is then at rest (no drag-end yet).</summary>
    private void StartCapture()
    {
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(120, 100 + AreaHeight);
    }

    /// <summary>One scroll burst: the page scrolls by <paramref name="by"/>, several wheel steps, then the pause.</summary>
    private void Burst(int by, int steps = 3)
    {
        for (var i = 0; i < steps; i++) _c.Wheel();
        _host.Scroll += by;
        _host.Pause();
    }

    // ---- camera mode (F9 held) ----

    [Fact]
    public void Hotkey_Held_ActivatesCameraMode_AndShowsDim()
    {
        _c.HotkeyDown();
        Assert.Equal(CapturePhase.Armed, _c.Phase);
        Assert.Equal(new OverlayState(true, null, false), _host.Current);
    }

    [Fact]
    public void Hotkey_Released_EndsMode_AndRemovesOverlays()
    {
        _c.HotkeyDown();
        _c.HotkeyUp();
        Assert.Equal(CapturePhase.Idle, _c.Phase);
        Assert.Equal(OverlayState.Off, _host.Current);
    }

    [Fact]
    public void LeftButton_WithoutCameraMode_DoesNothing()
    {
        _c.LeftDown(1, 1);
        _c.Wheel();
        Assert.Equal(CapturePhase.Idle, _c.Phase);
        Assert.Empty(_host.Grabs);
    }

    // ---- rectangle ----

    [Theory]
    [InlineData(300, 260, 100, 100, 200, 160)]
    [InlineData(40, 260, 40, 100, 60, 160)]
    [InlineData(300, 20, 100, 20, 200, 80)]
    [InlineData(40, 20, 40, 20, 60, 80)]
    public void Rectangle_FollowsThePointer_InAnyDirection(int px, int py, int x, int y, int w, int h)
    {
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(px, py);
        Assert.Equal(new ScreenRect(x, y, w, h), _c.Area);
        Assert.Equal(new ScreenRect(x, y, w, h), _host.Current.Selection);
    }

    [Fact]
    public void Rectangle_IsLockedAfterFrame1()
    {
        StartCapture();
        _c.Wheel();
        var locked = _c.Area;
        _c.Move(500, 500);
        Assert.True(_c.AreaLocked);
        Assert.Equal(locked, _c.Area);
    }

    // ---- frame 1 ----

    [Fact]
    public void Frame1_IsTakenAtTheFirstWheelEvent_BeforeAnyScroll()
    {
        StartCapture();
        Assert.Empty(_host.Grabs);
        _host.Scroll = 30;
        _c.Wheel();             // the grab happens now, before the page moves
        _host.Scroll = 90;      // the page then scrolls
        Assert.Single(_host.Grabs);
        Assert.Equal(1, _c.KeptFrameCount);
        _host.Pause();
        _c.LeftUp();
        // result starts at the pre-scroll view (document row 30)
        Assert.Equal(TestScene.Pixel(30, 0), TestScene.At(_host.Clipboard[0], 0, 0));
    }

    [Fact]
    public void Rectangle_StaysAdjustable_AfterALongPause_UntilTheFirstWheelMovement()
    {
        StartCapture();                       // 20x100 rectangle, pointer at rest
        // One second (and much more) passes: nothing fires, nothing locks.
        Assert.Empty(_host.Live);
        Assert.False(_c.AreaLocked);
        Assert.Empty(_host.Grabs);

        _c.Move(220, 400);                    // stretch it after the pause
        Assert.Equal(new ScreenRect(100, 100, 120, 300), _c.Area);
        Assert.Equal(new ScreenRect(100, 100, 120, 300), _host.Current.Selection);

        _c.Wheel();                           // frame 1 is taken now, with the new area
        Assert.Equal(new ScreenRect(100, 100, 120, 300), _host.Grabs.Single());
        Assert.True(_c.AreaLocked);

        _c.Move(500, 500);                    // fixed from here on
        Assert.Equal(new ScreenRect(100, 100, 120, 300), _c.Area);
    }

    [Fact]
    public void Frame1_AtLeftRelease_TheRectangleItselfIsCopied()
    {
        StartCapture();
        _c.LeftUp();
        Assert.Single(_host.Clipboard);
        Assert.Equal(AreaHeight, _host.ClipboardHeights[0]);
    }

    [Fact]
    public void Frame1_TooSmallRectangle_CapturesNothing()
    {
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(103, 103);
        _c.Wheel();
        _c.LeftUp();
        Assert.Empty(_host.Grabs);
        Assert.Empty(_host.Clipboard);
    }

    // ---- capture-area diagnostics ----

    [Fact]
    public void Diagnostics_LogSelectionPhysicalAndLogical_WithScale_AndStitchedSize()
    {
        _host.Scale = 1.25;
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(300, 300);            // 200 x 200 physical
        _c.Wheel();
        _host.Scroll += 100;
        _host.Pause();
        _c.LeftUp();

        var area = _log.Single(l => l.StartsWith("Capture area:"));
        Assert.Contains("physical 100,100 200x200", area);
        Assert.Contains("logical 160x160", area);
        Assert.Contains("scale factor 1.25", area);
        Assert.Contains("frame 1 grabbed 20x200", area);   // the fake grabs 20 px wide frames

        var copied = _log.Single(l => l.StartsWith("Copied to clipboard:"));
        Assert.Contains("into 20x300 physical", copied);
        Assert.Contains("(16x240 logical, scale 1.25)", copied);
        Assert.Contains("selection was 200x200 physical", copied);
    }

    [Fact]
    public void Diagnostics_AreLoggedForEveryCapture()
    {
        StartCapture();
        _c.LeftUp();
        _c.LeftDown(100, 100);
        _c.Move(120, 200);
        _c.LeftUp();
        Assert.Equal(2, _log.Count(l => l.StartsWith("Capture area:")));
        Assert.Equal(2, _log.Count(l => l.StartsWith("Copied to clipboard:")));
    }

    // ---- sampling during the wheel movement ----

    [Fact]
    public void Sampling_FastScroll_LargerThanTheSelection_StillStitches_WhenSamplesOverlap()
    {
        StartCapture();                       // selection is 100 rows high
        _c.Wheel();
        for (var i = 0; i < 4; i++)
        {
            _host.Scroll += 60;               // 60 rows per sample interval: samples overlap by 40 rows
            _host.Sample();
            _c.Wheel();                       // the wheel keeps moving
        }
        _host.Scroll += 10;                   // the whole burst scrolled 250 rows: more than the selection height
        _host.Pause();
        _c.LeftUp();

        Assert.Equal(AreaHeight + 250, _host.ClipboardHeights.Single());
        for (var y = 0; y < 350; y += 11)
            Assert.Equal(TestScene.Pixel(y, 3), TestScene.At(_host.Clipboard[0], y, 3));
    }

    [Fact]
    public void Sampling_Off_TheSameScrollAsOneJump_HasNoOverlap_AndOnlyFrame1Remains()
    {
        StartCapture();
        _c.Wheel();
        _host.Scroll += 250;                  // one sample at the pause only: no overlap with frame 1
        _host.Pause();
        _c.LeftUp();
        Assert.Equal(AreaHeight, _host.ClipboardHeights.Single());
        Assert.Contains(_log, l => l.StartsWith("Burst 1/5: NoOverlap (kept 0 of 1)"));
    }

    [Fact]
    public void Sampling_IsLoggedOncePerBurst_NotPerSample()
    {
        StartCapture();
        _c.Wheel();
        for (var i = 0; i < 3; i++) { _host.Scroll += 60; _host.Sample(); }
        _host.Scroll += 5;
        _host.Pause();
        Assert.Single(_log, l => l.StartsWith("Burst "));
        Assert.Contains("Burst 1/5: kept 3 of 4", _log.Single(l => l.StartsWith("Burst ")));  // the last sample (+5) is too small
    }

    [Fact]
    public void Sampling_TimerKeepsRunningWhileTheBurstLasts_AndStopsAtThePause()
    {
        StartCapture();
        _c.Wheel();
        Assert.Contains(_host.Live, t => t.DelayMs == 55);
        _host.Sample();
        Assert.Contains(_host.Live, t => t.DelayMs == 55);   // rescheduled
        _host.Pause();
        Assert.DoesNotContain(_host.Live, t => t.DelayMs == 55);
    }

    // ---- memory cap ----

    [Fact]
    public void MemoryCap_BufferNeverExceedsFiveSelectionHeights_AndTheCaptureEndsLikeTheLimit()
    {
        StartCapture();                       // 20 x 100 rows
        _c.Wheel();
        for (var i = 0; i < 20 && _c.Phase == CapturePhase.Selecting; i++)
        {
            _host.Scroll += 60;
            _host.Sample();
        }
        Assert.Equal(CapturePhase.Limited, _c.Phase);
        Assert.True(_host.Current.LimitReached);
        var height = _host.ClipboardHeights.Single();
        Assert.True(height <= 5 * AreaHeight, $"copied {height} rows");
        Assert.Equal(AreaHeight + 6 * 60, height);            // 7th step would be 520 > 500
        Assert.Contains(_log, l => l.Contains("Memory cap reached"));
        Assert.Equal(0, _c.KeptFrameCount);                   // buffer zeroed after the copy
        _c.LeftUp();
        Assert.Single(_host.Clipboard);                       // release does not copy again
    }

    // ---- kept and tail in the log ----

    [Fact]
    public void Log_CountsKeptAndTailSeparately_AndTheClipboardMatchesTheLoggedSize()
    {
        StartCapture();
        _c.Wheel();
        _host.Scroll += 60; _host.Sample();   // kept
        _host.Scroll += 60; _host.Sample();   // kept
        _host.Scroll += 20;                   // too little: becomes the tail
        _host.Pause();
        _c.LeftUp();

        var copied = _log.Single(l => l.StartsWith("Copied to clipboard:"));
        Assert.Contains("stitched 3 kept + tail 1 into 20x240 physical", copied);   // frame 1 + 2 kept; 100 + 60 + 60 + 20
        Assert.Equal(240, _host.ClipboardHeights.Single());
        Assert.Equal(20, _host.Clipboard[0].Width);
    }

    [Fact]
    public void Log_WithoutATail_SaysTailZero()
    {
        StartCapture();
        _c.Wheel();
        _host.Scroll += 60;
        _host.Pause();
        _c.LeftUp();
        Assert.Contains("stitched 2 kept + tail 0 into 20x160 physical", _log.Single(l => l.StartsWith("Copied to clipboard:")));
    }

    // ---- bursts ----

    [Fact]
    public void Burst_ManyWheelSteps_GiveOneFrame_TakenAtThePause()
    {
        StartCapture();
        _c.Wheel(); _c.Wheel(); _c.Wheel();
        Assert.Single(_host.Grabs);               // frame 1 only: still scrolling
        Assert.Equal(0, _c.BurstCount);
        Assert.Equal(2, _host.Live.Count());      // the sample timer and the pause timer; each wheel step restarted the pause
        Assert.Equal(111, _host.BurstTimer.DelayMs);

        _host.Scroll = 70;
        _host.Pause();
        Assert.Equal(2, _host.Grabs.Count);
        Assert.Equal(1, _c.BurstCount);
        Assert.Equal(2, _c.KeptFrameCount);
    }

    [Fact]
    public void Burst_PauseThreshold_IsInjected()
    {
        var host = new FakeHost();
        var c = new CaptureController(host, new CaptureOptions(BurstPauseMs: 5));
        c.HotkeyDown(); c.LeftDown(0, 0); c.Move(20, 100);
        c.Wheel();
        Assert.Contains(host.Live, t => t.DelayMs == 5);
    }

    [Fact]
    public void Burst_SeparatedByAPause_AreSeparateBursts()
    {
        StartCapture();
        Burst(60);
        Burst(60);
        Assert.Equal(2, _c.BurstCount);
        Assert.Equal(3, _c.KeptFrameCount);
    }

    [Fact]
    public void Burst_WithNoNewContent_StillCountsTowardTheLimit()
    {
        StartCapture();
        Burst(0);
        Assert.Equal(1, _c.BurstCount);
        Assert.Equal(1, _c.KeptFrameCount);
    }

    [Fact]
    public void Wheel_WithoutLeftButton_CapturesNothing()
    {
        _c.HotkeyDown();
        _c.Wheel();
        _c.Wheel();
        Assert.Empty(_host.Grabs);
        Assert.Empty(_host.Timers);
    }

    [Fact]
    public void Burst_FrameGrabFailure_DoesNotCrash()
    {
        StartCapture();
        _c.Wheel();                    // frame 1 is fine
        _host.GrabFails = true;        // the burst frame fails
        _host.Pause();
        Assert.Equal(CapturePhase.Selecting, _c.Phase);
        Assert.Equal(1, _c.BurstCount);
        Assert.Equal(1, _c.KeptFrameCount);

        _c.Wheel();                    // frame 1 grab failure on a fresh capture does not start a burst
        _c.HotkeyUp();
        _host.Timers.Clear();
        _c.HotkeyDown();
        _c.LeftDown(0, 0);
        _c.Move(20, 100);
        _c.Wheel();
        Assert.Empty(_host.Live);
    }

    // ---- limit: 5 bursts, automatic copy ----

    [Fact]
    public void Limit_FifthBurst_CopiesAtOnce_WhileLeftIsHeld_AndShowsGreenFrame()
    {
        StartCapture();
        for (var i = 0; i < 4; i++) Burst(60);
        Assert.Empty(_host.Clipboard);
        Assert.False(_host.Current.LimitReached);

        Burst(60);                                    // 5th burst

        Assert.Single(_host.Clipboard);
        Assert.Equal(AreaHeight + 5 * 60, _host.ClipboardHeights[0]);
        Assert.Equal(0, _c.KeptFrameCount);           // frames cleared right after the copy
        Assert.Equal(CapturePhase.Limited, _c.Phase);
        Assert.True(_host.Current.LimitReached);
        Assert.True(_host.Current.Dim);
    }

    [Fact]
    public void Limit_ResultPixels_AreTheSeamlessDocument()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) Burst(60);
        var r = _host.Clipboard[0];
        for (var y = 0; y < r.Height; y += 7)
            Assert.Equal(TestScene.Pixel(y, 3), TestScene.At(r, y, 3));
    }

    [Fact]
    public void Limit_LeftRelease_OnlyStopsTheMotor_NoSecondCopy()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) Burst(60);
        _host.Notices.Clear();

        _c.LeftUp();

        Assert.Single(_host.Clipboard);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
        Assert.False(_host.Current.LimitReached);
        Assert.Empty(_host.Notices);
    }

    [Fact]
    public void Limit_WheelAfterLimit_CapturesNothingMore()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) Burst(60);
        var grabs = _host.Grabs.Count;
        _c.Wheel();
        Assert.Equal(grabs, _host.Grabs.Count);
        Assert.Empty(_host.Live);
    }

    [Fact]
    public void Limit_FiveBurstsWithNoNewContent_StillEndAtTheLimit()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) Burst(0);
        Assert.Single(_host.Clipboard);
        Assert.Equal(AreaHeight, _host.ClipboardHeights[0]);
        Assert.Equal(CapturePhase.Limited, _c.Phase);
    }

    [Fact]
    public void Limit_FifthBurstDuringDraining_CopiesOnce_AndEndsCapture()
    {
        StartCapture();
        for (var i = 0; i < 4; i++) Burst(60);
        _c.Wheel();
        _host.Scroll += 60;
        _c.LeftUp();                                   // released while the 5th burst is still running
        Assert.Equal(CapturePhase.Draining, _c.Phase);
        _host.Pause();
        Assert.Single(_host.Clipboard);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
    }

    [Fact]
    public void Limit_NewCaptureAfterLimit_StartsFresh()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) Burst(60);
        _c.LeftUp();

        _host.Scroll = 0;
        _c.LeftDown(100, 100);
        _c.Move(120, 200);
        Assert.Equal(CapturePhase.Selecting, _c.Phase);
        Assert.Equal(0, _c.BurstCount);
        Burst(60);
        _c.LeftUp();
        Assert.Equal(2, _host.Clipboard.Count);
        Assert.Equal(AreaHeight + 60, _host.ClipboardHeights[1]);
    }

    // ---- LMB released before the limit ----

    [Fact]
    public void LeftRelease_BeforeLimit_StitchesCopiesClearsAndNotifies()
    {
        StartCapture();
        Burst(60);
        Burst(60);
        _c.LeftUp();

        Assert.Single(_host.Clipboard);
        Assert.Equal(AreaHeight + 120, _host.ClipboardHeights[0]);
        Assert.Equal(0, _c.KeptFrameCount);
        Assert.Single(_host.Notices);
        Assert.Contains("copied", _host.Notices[0]);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
    }

    [Fact]
    public void LeftRelease_DuringABurst_WaitsForThePause_ThenCopies()
    {
        StartCapture();
        _c.Wheel();
        _host.Scroll = 60;
        _c.LeftUp();
        Assert.Equal(CapturePhase.Draining, _c.Phase);
        Assert.Empty(_host.Clipboard);

        _host.Pause();

        Assert.Single(_host.Clipboard);
        Assert.Equal(AreaHeight + 60, _host.ClipboardHeights[0]);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
    }

    [Fact]
    public void LeftRelease_ClipboardFailure_IsReported_AndFramesAreStillCleared()
    {
        StartCapture();
        Burst(60);
        _host.ClipboardFails = true;
        _c.LeftUp();
        Assert.Empty(_host.Clipboard);
        Assert.Equal(0, _c.KeptFrameCount);
        Assert.Contains("Could not", _host.Notices.Single());
    }

    // ---- F9 released: interrupt ----

    [Fact]
    public void HotkeyRelease_DuringCapture_DiscardsFrames_CopiesNothing_EndsMode()
    {
        StartCapture();
        Burst(60);
        _c.Wheel();                    // a burst is running too
        _c.HotkeyUp();

        Assert.Empty(_host.Clipboard);
        Assert.Empty(_host.Notices);
        Assert.Equal(0, _c.KeptFrameCount);
        Assert.Equal(CapturePhase.Idle, _c.Phase);
        Assert.Equal(OverlayState.Off, _host.Current);
        Assert.Empty(_host.Live);
    }

    [Fact]
    public void HotkeyRelease_ClearsTheFramesThatWereHeld()
    {
        var kept = new List<Frame>();
        var host = new RecordingGrabHost(kept);
        var c = new CaptureController(host);
        c.HotkeyDown(); c.LeftDown(0, 0); c.Move(20, 100);
        c.Wheel();
        Assert.Single(kept);
        Assert.False(kept[0].IsCleared);
        c.HotkeyUp();
        Assert.True(kept[0].IsCleared);
    }

    [Fact]
    public void HotkeyRelease_DuringDraining_StillCopiesNothing()
    {
        StartCapture();
        _c.Wheel();
        _c.LeftUp();
        _c.HotkeyUp();
        Assert.Empty(_host.Clipboard);
        Assert.Empty(_host.Live);
    }

    [Fact]
    public void HotkeyRelease_AfterTheLimitCopy_DoesNotCopyAgain()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) Burst(60);
        _c.HotkeyUp();
        Assert.Single(_host.Clipboard);
    }

    [Fact]
    public void HotkeyRelease_StaleTimerFiring_IsIgnored()
    {
        StartCapture();
        _c.Wheel();
        var timer = _host.BurstTimer;
        var action = timer.Action!;
        _c.HotkeyUp();
        action();                       // a timer that was already queued
        Assert.Single(_host.Grabs);
        Assert.Empty(_host.Clipboard);
    }

    [Fact]
    public void LeftPressedAgain_WhileHotkeyHeld_StartsANewCapture()
    {
        StartCapture();
        Burst(60);
        _c.LeftUp();
        Assert.Equal(CapturePhase.Armed, _c.Phase);

        _host.Scroll = 0;
        _c.LeftDown(50, 50);
        Assert.Equal(CapturePhase.Selecting, _c.Phase);
        Assert.Equal(0, _c.KeptFrameCount);
        Assert.Equal(0, _c.BurstCount);
    }

    /// <summary>Host that hands out frames and remembers them, to check they are cleared.</summary>
    private sealed class RecordingGrabHost : ICaptureHost
    {
        private readonly List<Frame> _frames;
        public RecordingGrabHost(List<Frame> frames) => _frames = frames;
        public void ShowOverlay(OverlayState state) { }
        public Frame? Grab(ScreenRect area)
        {
            var f = TestScene.Render(0, area.Height);
            _frames.Add(f);
            return f;
        }
        public IDisposable StartTimer(int delayMs, Action action) => new Handle();
        public bool CopyToClipboard(Frame image) => true;
        public void Notify(string text) { }
        private sealed class Handle : IDisposable { public void Dispose() { } }
    }
}

public class BlackFrameWarningTests
{
    private sealed class BlackHost : ICaptureHost
    {
        public bool Black { get; set; }
        public void ShowOverlay(OverlayState state) { }
        public Frame? Grab(ScreenRect area) => Black
            ? new Frame(20, area.Height, new byte[20 * area.Height * 4])
            : TestScene.Render(0, area.Height);
        public IDisposable StartTimer(int delayMs, Action action) { _action = action; return new H(); }
        public bool CopyToClipboard(Frame image) => true;
        public void Notify(string text) { }
        private Action? _action;
        public void Fire() => _action!();
        private sealed class H : IDisposable { public void Dispose() { } }
    }

    [Fact]
    public void BlackFrames_AreLogged_WithTheirIndex_AndNormalFramesAreNot()
    {
        var host = new BlackHost();
        var c = new CaptureController(host);
        var log = new List<string>();
        c.Log += log.Add;
        c.HotkeyDown(); c.LeftDown(0, 0); c.Move(20, 100);
        c.Wheel();
        Assert.DoesNotContain(log, l => l.Contains("black"));

        host.Black = true;
        host.Fire();
        Assert.Contains(log, l => l.Contains("WARNING: burst 1 sample 1 is black"));
    }

    [Fact]
    public void BlackFrame1_IsLogged()
    {
        var host = new BlackHost { Black = true };
        var c = new CaptureController(host);
        var log = new List<string>();
        c.Log += log.Add;
        c.HotkeyDown(); c.LeftDown(0, 0); c.Move(20, 100);
        c.Wheel();
        Assert.Contains(log, l => l.Contains("WARNING: frame 1 is black"));
    }

    [Fact]
    public void MeanChannel_SeparatesBlackFromContent()
    {
        Assert.True(new Frame(4, 4, new byte[64]).MeanChannel() < CaptureController.BlackMeanThreshold);
        Assert.True(TestScene.Render(0, 50).MeanChannel() > CaptureController.BlackMeanThreshold);
    }
}
