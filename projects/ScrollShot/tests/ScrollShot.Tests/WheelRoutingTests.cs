using ScrollShot.App;
using ScrollShot.Core.Capture;
using Xunit;

namespace ScrollShot.Tests;

/// <summary>Forwarding target choice. Pure logic: no windows, no display.</summary>
public class WheelRoutingTests
{
    private static readonly IntPtr Overlay1 = new(1), Overlay2 = new(2), Firefox = new(10), Desktop = new(11), Ghost = new(12), Taskbar = new(13);
    private static readonly ScreenRect Screen = new(0, 0, 1920, 1080);

    private static WindowInfo W(IntPtr h, ScreenRect? r = null, bool visible = true, bool min = false, bool cloaked = false, bool clickThrough = false) =>
        new(h, r ?? Screen, visible, min, cloaked, clickThrough);

    private static bool IsOverlay(IntPtr h) => h == Overlay1 || h == Overlay2;

    [Fact]
    public void OverlayOnTop_ForwardsToTheFirstRealWindowBelow()
    {
        var route = WheelRouting.Choose(new[] { W(Overlay1), W(Firefox), W(Desktop) }, 500, 500, IsOverlay);
        Assert.Equal(new WheelRoute(true, Firefox), route);
    }

    [Fact]
    public void NoOverlayOnTop_NothingIsForwarded()
    {
        var route = WheelRouting.Choose(new[] { W(Firefox), W(Overlay1), W(Desktop) }, 500, 500, IsOverlay);
        Assert.False(route.Forward);
        Assert.Equal(IntPtr.Zero, route.Target);
    }

    [Fact]
    public void WindowsNotContainingThePoint_AreSkipped()
    {
        var route = WheelRouting.Choose(new[]
        {
            W(Overlay1),
            W(Taskbar, new ScreenRect(0, 1040, 1920, 40)),          // does not contain y=500
            W(Firefox, new ScreenRect(0, 0, 1920, 1040)),
        }, 500, 500, IsOverlay);
        Assert.Equal(Firefox, route.Target);
    }

    [Fact]
    public void PointOnTheEdge_UsesHalfOpenBounds()
    {
        var firefox = W(Firefox, new ScreenRect(0, 0, 100, 100));
        Assert.Equal(Firefox, WheelRouting.Choose(new[] { W(Overlay1), firefox }, 99, 99, IsOverlay).Target);
        Assert.Equal(IntPtr.Zero, WheelRouting.Choose(new[] { W(Overlay1), firefox }, 100, 50, IsOverlay).Target);
    }

    [Fact]
    public void Hidden_Minimized_Cloaked_AndClickThroughWindows_NeverBecomeTheTarget()
    {
        var route = WheelRouting.Choose(new[]
        {
            W(Overlay1),
            W(new IntPtr(20), visible: false),
            W(new IntPtr(21), min: true),
            W(new IntPtr(22), cloaked: true),
            W(Ghost, clickThrough: true),
            W(Firefox),
        }, 500, 500, IsOverlay);
        Assert.Equal(Firefox, route.Target);
    }

    [Fact]
    public void SeveralOverlays_AreAllSkipped()
    {
        var route = WheelRouting.Choose(new[] { W(Overlay1), W(Overlay2), W(Firefox) }, 500, 500, IsOverlay);
        Assert.Equal(new WheelRoute(true, Firefox), route);
    }

    [Fact]
    public void OverlayWithNothingBelow_ForwardsToNobody()
    {
        var route = WheelRouting.Choose(new[] { W(Overlay1) }, 500, 500, IsOverlay);
        Assert.True(route.Forward);
        Assert.Equal(IntPtr.Zero, route.Target);
    }

    [Fact]
    public void EmptyZOrder_NothingHappens() =>
        Assert.Equal(new WheelRoute(false, IntPtr.Zero), WheelRouting.Choose(Array.Empty<WindowInfo>(), 5, 5, IsOverlay));

    [Theory]
    [InlineData(0x00780000u, 120L << 16)]   // delta +120 in the high word of MouseData
    [InlineData(0xFF880000u, -120L << 16)]   // delta -120 in the high word of MouseData
    public void WheelWParam_CarriesTheSignedDeltaInTheHighWord(uint mouseData, long expected) =>
        Assert.Equal(expected, WheelRouting.WheelWParam(mouseData).ToInt64());

    [Fact]
    public void WheelLParam_PacksScreenCoordinates()
    {
        var lp = WheelRouting.WheelLParam(300, 200).ToInt64();
        Assert.Equal(300, (int)(lp & 0xFFFF));
        Assert.Equal(200, (int)((lp >> 16) & 0xFFFF));
    }

    [Fact]
    public void WheelLParam_NegativeCoordinates_KeepTheirLowSixteenBits()
    {
        // A monitor left of the primary has negative x; the message still carries the 16-bit two's complement.
        var lp = WheelRouting.WheelLParam(-100, 50).ToInt64();
        Assert.Equal(-100, (short)(lp & 0xFFFF));
    }
}

public class DeepestChildTests
{
    private static Func<IntPtr, int, int, IntPtr> Tree(params (long parent, long child)[] edges) =>
        (p, _, _) => edges.Where(e => e.parent == p.ToInt64()).Select(e => new IntPtr(e.child)).FirstOrDefault();

    [Fact]
    public void WalksDownToTheDeepestChild() =>
        Assert.Equal(new IntPtr(4), WheelRouting.DeepestChild(new IntPtr(1), 5, 5, Tree((1, 2), (2, 3), (3, 4))));

    [Fact]
    public void NoChild_ReturnsTheTopLevelItself() =>
        Assert.Equal(new IntPtr(1), WheelRouting.DeepestChild(new IntPtr(1), 5, 5, Tree()));

    [Fact]
    public void ChildThatIsTheParentItself_StopsThere() =>
        Assert.Equal(new IntPtr(2), WheelRouting.DeepestChild(new IntPtr(1), 5, 5, Tree((1, 2), (2, 2))));

    [Fact]
    public void Cycle_DoesNotLoopForever() =>
        Assert.Equal(new IntPtr(2), WheelRouting.DeepestChild(new IntPtr(1), 5, 5, Tree((1, 2), (2, 1))));

    [Fact]
    public void ScreenPoint_IsPassedToEveryLevel()
    {
        var points = new List<(int, int)>();
        WheelRouting.DeepestChild(new IntPtr(1), 7, 9, (p, x, y) => { points.Add((x, y)); return p.ToInt64() < 3 ? p + 1 : IntPtr.Zero; });
        Assert.All(points, pt => Assert.Equal((7, 9), pt));
        Assert.Equal(3, points.Count);
    }
}
