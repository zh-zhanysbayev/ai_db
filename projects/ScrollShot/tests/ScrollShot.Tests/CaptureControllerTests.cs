using ScrollShot.Core.Capture;
using Xunit;

namespace ScrollShot.Tests;

/// <summary>Records what the controller asks of the platform. Frame grabs wait in a queue until the test "lets the settle delay pass".</summary>
internal sealed class FakeHost : ICaptureHost
{
    public List<OverlayState> Overlays { get; } = new();
    public List<ScreenRect> Grabs { get; } = new();
    public Queue<Action> Waiting { get; } = new();
    public bool GrabFails { get; set; }

    public OverlayState Current => Overlays.Count == 0 ? OverlayState.Off : Overlays[^1];

    public void ShowOverlay(OverlayState state) => Overlays.Add(state);

    public Frame? Grab(ScreenRect area)
    {
        Grabs.Add(area);
        if (GrabFails) return null;
        return new Frame(area.Width, area.Height, new byte[area.Width * area.Height * 4]);
    }

    public void RunAfterSettle(Action action) => Waiting.Enqueue(action);

    /// <summary>The settle delay passes: every waiting grab runs.</summary>
    public void Settle()
    {
        while (Waiting.Count > 0) Waiting.Dequeue()();
    }
}

public class CaptureControllerTests
{
    private readonly FakeHost _host = new();
    private readonly CaptureController _c;
    private readonly List<CaptureResult> _results = new();
    private readonly List<string> _log = new();

    public CaptureControllerTests()
    {
        _c = new CaptureController(_host);
        _c.Completed += _results.Add;
        _c.Log += _log.Add;
    }

    /// <summary>F9 down, left button down at (100,100), drag to (300,260): a 200x160 rectangle.</summary>
    private void StartCapture()
    {
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(300, 260);
    }

    // ---- hotkey held = mode ----

    [Fact]
    public void Hotkey_Held_ActivatesMode_AndShowsDim()
    {
        Assert.Equal(CapturePhase.Idle, _c.Phase);
        _c.HotkeyDown();
        Assert.Equal(CapturePhase.Armed, _c.Phase);
        Assert.True(_c.IsActive);
        Assert.Equal(new OverlayState(true, null, false), _host.Current);
    }

    [Fact]
    public void Hotkey_Released_EndsMode_AndRemovesOverlays()
    {
        _c.HotkeyDown();
        _c.HotkeyUp();
        Assert.Equal(CapturePhase.Idle, _c.Phase);
        Assert.False(_c.IsActive);
        Assert.Equal(OverlayState.Off, _host.Current);
    }

    [Fact]
    public void Hotkey_Released_DuringCapture_DiscardsFrames_AndEndsMode()
    {
        StartCapture();
        _c.Wheel();
        _host.Settle();
        Assert.Equal(1, _c.FrameCount);

        _c.HotkeyUp();

        Assert.Equal(CapturePhase.Idle, _c.Phase);
        Assert.Equal(0, _c.FrameCount);
        Assert.Empty(_results);
        Assert.Equal(OverlayState.Off, _host.Current);
    }

    [Fact]
    public void Hotkey_Released_WhileFramesPending_IgnoresTheLateGrab()
    {
        StartCapture();
        _c.Wheel();
        _c.HotkeyUp();
        _host.Settle(); // the delayed grab fires after the mode ended

        Assert.Empty(_host.Grabs);
        Assert.Equal(0, _c.FrameCount);
        Assert.Equal(CapturePhase.Idle, _c.Phase);
    }

    [Fact]
    public void Mouse_And_Wheel_AreIgnored_WhenModeIsOff()
    {
        _c.LeftDown(10, 10);
        _c.Move(200, 200);
        _c.Wheel();
        _c.LeftUp();
        _host.Settle();

        Assert.Equal(CapturePhase.Idle, _c.Phase);
        Assert.Empty(_host.Grabs);
        Assert.Empty(_host.Overlays);
    }

    // ---- rectangle ----

    [Fact]
    public void LeftDown_StartsSelecting_AndRectangleFollowsPointer()
    {
        StartCapture();
        Assert.Equal(CapturePhase.Selecting, _c.Phase);
        Assert.Equal(new ScreenRect(100, 100, 200, 160), _c.Area);
        Assert.Equal(new OverlayState(true, new ScreenRect(100, 100, 200, 160), false), _host.Current);
    }

    [Theory]
    [InlineData(300, 260, 100, 100, 200, 160)] // down-right
    [InlineData(20, 260, 20, 100, 80, 160)]    // down-left
    [InlineData(300, 40, 100, 40, 200, 60)]    // up-right
    [InlineData(20, 40, 20, 40, 80, 60)]       // up-left
    public void Rectangle_CanBeDrawn_InAnyDirection(int toX, int toY, int x, int y, int w, int h)
    {
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(toX, toY);
        Assert.Equal(new ScreenRect(x, y, w, h), _c.Area);
    }

    [Fact]
    public void Rectangle_CanBeAdjusted_WhileLeftButtonIsHeld()
    {
        StartCapture();
        _c.Move(180, 150);
        Assert.Equal(new ScreenRect(100, 100, 80, 50), _c.Area);
        _c.Move(40, 30); // past the anchor: flips to the other side
        Assert.Equal(new ScreenRect(40, 30, 60, 70), _c.Area);
    }

    [Fact]
    public void Rectangle_IsLocked_AfterFirstWheelStep_SoFramesShareOneSize()
    {
        StartCapture();
        _c.Wheel();
        Assert.True(_c.AreaLocked);
        _c.Move(500, 500);
        Assert.Equal(new ScreenRect(100, 100, 200, 160), _c.Area);
    }

    [Fact]
    public void Pointer_Moves_WithoutLeftButton_DoNotDrawARectangle()
    {
        _c.HotkeyDown();
        _c.Move(300, 300);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
        Assert.Equal(new OverlayState(true, null, false), _host.Current);
    }

    // ---- wheel ----

    [Fact]
    public void Wheel_WithoutLeftButton_CapturesNothing()
    {
        _c.HotkeyDown();
        _c.Wheel();
        _c.Wheel();
        _host.Settle();
        Assert.Empty(_host.Grabs);
        Assert.Equal(0, _c.FrameCount);
        Assert.Equal(0, _c.PendingCount);
    }

    [Fact]
    public void Wheel_WithLeftButtonHeld_CapturesOneFramePerStep_OfTheRectangle()
    {
        StartCapture();
        _c.Wheel();
        _host.Settle();
        _c.Wheel();
        _host.Settle();

        Assert.Equal(2, _c.FrameCount);
        Assert.All(_host.Grabs, g => Assert.Equal(new ScreenRect(100, 100, 200, 160), g));
    }

    [Fact]
    public void Frame_IsGrabbed_OnlyAfterTheSettleDelay()
    {
        StartCapture();
        _c.Wheel();
        Assert.Empty(_host.Grabs);
        Assert.Equal(1, _c.PendingCount);
        _host.Settle();
        Assert.Single(_host.Grabs);
        Assert.Equal(0, _c.PendingCount);
    }

    [Fact]
    public void Wheel_IgnoresTinyRectangles_ThatAreAccidentalClicks()
    {
        _c.HotkeyDown();
        _c.LeftDown(100, 100);
        _c.Move(103, 400); // 3 px wide
        _c.Wheel();
        _host.Settle();
        Assert.Empty(_host.Grabs);
        Assert.False(_c.AreaLocked);
    }

    // ---- frame limit ----

    [Fact]
    public void FrameLimit_IsExactlyFive()
    {
        Assert.Equal(5, CaptureController.FrameLimit);
    }

    [Fact]
    public void Exactly_FiveFrames_AreCaptured_AtTheLimit()
    {
        StartCapture();
        for (var i = 0; i < 9; i++) // more steps than the limit
        {
            _c.Wheel();
            _host.Settle();
        }
        Assert.Equal(5, _c.FrameCount);
        Assert.Equal(5, _host.Grabs.Count);
    }

    [Fact]
    public void Limit_IsEnforced_EvenWhenWheelStepsArriveBeforeTheSettleDelayEnds()
    {
        StartCapture();
        for (var i = 0; i < 9; i++) _c.Wheel(); // fast scrolling, nothing settled yet
        Assert.Equal(5, _c.PendingCount);
        _host.Settle();
        Assert.Equal(5, _c.FrameCount);
        Assert.Equal(5, _host.Grabs.Count);
    }

    [Fact]
    public void GreenFrame_AppearsOn_TheFifthFrame_AndNotBefore()
    {
        StartCapture();
        for (var i = 0; i < 4; i++)
        {
            _c.Wheel();
            _host.Settle();
        }
        Assert.False(_host.Current.LimitReached);

        _c.Wheel();
        _host.Settle();
        Assert.True(_host.Current.LimitReached);
        Assert.True(_host.Current.Dim);
        Assert.True(_c.LimitReached);
    }

    [Fact]
    public void AfterTheLimit_FurtherWheelSteps_CaptureNothing()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) { _c.Wheel(); _host.Settle(); }
        var grabsAtLimit = _host.Grabs.Count;

        _c.Wheel();
        _c.Wheel();
        _host.Settle();

        Assert.Equal(grabsAtLimit, _host.Grabs.Count);
        Assert.Equal(5, _c.FrameCount);
        Assert.Equal(CapturePhase.Selecting, _c.Phase); // still in the capture; the wheel keeps scrolling the page
    }

    [Fact]
    public void FailedGrab_DoesNotCountAsAFrame_AndFreesTheSlot()
    {
        StartCapture();
        _host.GrabFails = true;
        _c.Wheel();
        _host.Settle();
        Assert.Equal(0, _c.FrameCount);

        _host.GrabFails = false;
        _c.Wheel();
        _host.Settle();
        Assert.Equal(1, _c.FrameCount);
    }

    // ---- finishing and restarting ----

    [Fact]
    public void LeftUp_FinishesCapture_AndHandsOverTheFrames()
    {
        StartCapture();
        for (var i = 0; i < 3; i++) { _c.Wheel(); _host.Settle(); }

        _c.LeftUp();

        var result = Assert.Single(_results);
        Assert.Equal(3, result.Frames.Count);
        Assert.Equal(new ScreenRect(100, 100, 200, 160), result.Area);
        Assert.All(result.Frames, f => Assert.Equal((200, 160), (f.Width, f.Height)));
        Assert.Equal(CapturePhase.Armed, _c.Phase); // F9 is still held
        Assert.Equal(0, _c.FrameCount);
        Assert.Equal(new OverlayState(true, null, false), _host.Current); // green frame is gone, dim stays
    }

    [Fact]
    public void LeftUp_WithFramesStillWaiting_FinishesAfterTheyAreGrabbed()
    {
        StartCapture();
        _c.Wheel();
        _c.LeftUp(); // released before the settle delay ended

        Assert.Equal(CapturePhase.Draining, _c.Phase);
        Assert.Empty(_results);

        _host.Settle();

        var result = Assert.Single(_results);
        Assert.Single(result.Frames);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
    }

    [Fact]
    public void LeftUp_WithoutFrames_EndsQuietly_WithNoResult()
    {
        StartCapture();
        _c.LeftUp();
        Assert.Empty(_results);
        Assert.Equal(CapturePhase.Armed, _c.Phase);
        Assert.Equal(new OverlayState(true, null, false), _host.Current);
    }

    [Fact]
    public void PressingLeftAgain_WhileHotkeyIsHeld_StartsANewCapture()
    {
        StartCapture();
        for (var i = 0; i < 5; i++) { _c.Wheel(); _host.Settle(); }
        _c.LeftUp();
        Assert.Single(_results);

        _c.LeftDown(400, 50);
        _c.Move(520, 200);
        Assert.Equal(CapturePhase.Selecting, _c.Phase);
        Assert.Equal(new ScreenRect(400, 50, 120, 150), _c.Area);
        Assert.False(_c.AreaLocked);
        Assert.False(_c.LimitReached);
        Assert.Equal(0, _c.FrameCount);

        // the new capture has its own full limit of five
        for (var i = 0; i < 7; i++) { _c.Wheel(); _host.Settle(); }
        Assert.Equal(5, _c.FrameCount);
        _c.LeftUp();
        Assert.Equal(2, _results.Count);
        Assert.Equal(5, _results[1].Frames.Count);
    }

    [Fact]
    public void LeftDown_DuringDraining_IsIgnored()
    {
        StartCapture();
        _c.Wheel();
        _c.LeftUp();
        _c.LeftDown(5, 5);
        Assert.Equal(CapturePhase.Draining, _c.Phase);
        _host.Settle();
        Assert.Single(_results);
    }

    [Fact]
    public void WhenNobodyHandlesCompleted_FramesAreCleared()
    {
        var host = new FakeHost();
        var c = new CaptureController(host); // no Completed subscriber
        c.HotkeyDown();
        c.LeftDown(0, 0);
        c.Move(100, 100);
        c.Wheel();
        host.Settle();
        var grabbed = c.FrameCount;
        Assert.Equal(1, grabbed);
        c.LeftUp(); // must not throw, frames are dropped
        Assert.Equal(0, c.FrameCount);
    }

    // ---- privacy ----

    [Fact]
    public void Log_NeverContainsPixelData_OnlyEvents()
    {
        StartCapture();
        _c.Wheel();
        _host.Settle();
        _c.LeftUp();
        Assert.NotEmpty(_log);
        Assert.All(_log, line => Assert.True(line.Length < 80, line));
    }

    [Fact]
    public void Frame_Clear_ReleasesPixels()
    {
        var f = new Frame(2, 2, new byte[16]);
        Array.Fill(f.Pixels, (byte)0xAB);
        var buffer = f.Pixels;
        f.Clear();
        Assert.True(f.IsCleared);
        Assert.All(buffer, b => Assert.Equal(0, b)); // the old buffer was zeroed, not just dropped
    }

    [Fact]
    public void Frame_Rejects_MismatchedBuffer() =>
        Assert.Throws<ArgumentException>(() => new Frame(2, 2, new byte[15]));
}

public class ScreenRectTests
{
    [Fact]
    public void FromCorners_Normalizes()
    {
        Assert.Equal(new ScreenRect(10, 20, 30, 40), ScreenRect.FromCorners(40, 60, 10, 20));
    }

    [Fact]
    public void Intersect_ClipsToTheOverlap() =>
        Assert.Equal(new ScreenRect(50, 50, 50, 50), new ScreenRect(0, 0, 100, 100).Intersect(new ScreenRect(50, 50, 100, 100)));

    [Fact]
    public void Intersect_OfDisjointRects_IsEmpty() =>
        Assert.True(new ScreenRect(0, 0, 10, 10).Intersect(new ScreenRect(20, 20, 10, 10)).IsEmpty);

    [Fact]
    public void NegativeCoordinates_AreSupported_ForMonitorsLeftOfThePrimary()
    {
        var r = ScreenRect.FromCorners(-300, 100, -100, 50);
        Assert.Equal(new ScreenRect(-300, 50, 200, 50), r);
        Assert.False(r.Intersect(new ScreenRect(-1920, 0, 1920, 1080)).IsEmpty);
    }
}
