using ScrollShot.Core.Capture;
using ScrollShot.Core.Stitching;
using Xunit;

namespace ScrollShot.Tests;

public class StitcherTests
{
    private const int View = 100;

    private static void AssertRows(Frame result, Func<int, int, uint> expected)
    {
        for (var y = 0; y < result.Height; y++)
            for (var x = 0; x < result.Width; x++)
                Assert.Equal(expected(y, x), TestScene.At(result, y, x));
    }

    private static Frame Stitch(FrameStitcher s) => s.Build()!;

    [Fact]
    public void ScrollDown_FindsOverlap_AndStitchesSeamless()
    {
        var s = new FrameStitcher();
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(0, View)));
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(70, View)));
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(140, View)));
        Assert.Equal(new[] { 0, 70, 140 }, s.KeptOffsets);

        var r = Stitch(s);
        Assert.Equal(240, r.Height);
        AssertRows(r, (y, x) => TestScene.Pixel(y, x));
    }

    [Fact]
    public void ScrollUp_IsOrderedByOverlap_NotByWheelDirection()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(300, View));
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(230, View)));
        Assert.Equal(new[] { 0, -70 }, s.KeptOffsets);

        var r = Stitch(s);
        Assert.Equal(170, r.Height);
        AssertRows(r, (y, x) => TestScene.Pixel(230 + y, x));
    }

    [Fact]
    public void DownThenUp_FrameWithNoOverlapWithTheLastKept_IsDropped()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(200, View));
        s.Add(TestScene.Render(270, View));   // down
        s.Add(TestScene.Render(130, View));   // up past the first frame: compared with the last kept frame (270)? overlap is 0 here
        var r = Stitch(s);
        // 130 does not overlap 270 (140 apart), so it is dropped; the result is the first two frames
        Assert.Equal(170, r.Height);
        AssertRows(r, (y, x) => TestScene.Pixel(200 + y, x));
    }

    [Fact]
    public void ScrollBackOverSeenContent_AddsNothing()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View));
        s.Add(TestScene.Render(70, View));
        Assert.Equal(AddOutcome.NoNewContent, s.Add(TestScene.Render(20, View)));
        Assert.Equal(2, s.KeptCount);
    }

    [Fact]
    public void NoScroll_AddsNothing()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(10, View));
        Assert.Equal(AddOutcome.NoNewContent, s.Add(TestScene.Render(10, View)));
        Assert.Equal(1, s.KeptCount);
    }

    [Fact]
    public void FrameSelection_SmallScroll_IsHeldAsTail_AndKeptOnlyWhenNothingBetterArrives()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View));
        Assert.Equal(AddOutcome.TooLittleNewContent, s.Add(TestScene.Render(20, View)));
        Assert.Equal(1, s.KeptCount);
        Assert.True(s.HasTail);

        // A later frame that adds about a screen replaces the tail and is compared with the last kept frame.
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(60, View)));
        Assert.False(s.HasTail);
        Assert.Equal(new[] { 0, 60 }, s.KeptOffsets);
    }

    [Fact]
    public void FrameSelection_TailIsUsedAtTheEnd()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View));
        s.Add(TestScene.Render(30, View)); // adds 30 < 50
        var r = Stitch(s);
        Assert.Equal(130, r.Height);
        AssertRows(r, (y, x) => TestScene.Pixel(y, x));
    }

    [Fact]
    public void NoOverlap_FrameIsDropped()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View));
        Assert.Equal(AddOutcome.NoOverlap, s.Add(TestScene.Render(500, View)));
        Assert.Equal(1, s.KeptCount);
    }

    [Fact]
    public void SizeMismatch_FrameIsDropped()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View));
        Assert.Equal(AddOutcome.SizeMismatch, s.Add(TestScene.Render(50, View + 10)));
    }

    [Fact]
    public void StickyHeader_IsDrawnOnce_NotRepeatedInTheMiddle()
    {
        const int header = 10;
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View, header));
        s.Add(TestScene.Render(60, View, header));
        s.Add(TestScene.Render(120, View, header));

        var r = Stitch(s);
        Assert.Equal(220, r.Height);
        AssertRows(r, (y, x) => y < header ? TestScene.HeaderPixel(y, x) : TestScene.Pixel(y, x));
    }

    [Fact]
    public void StickyHeader_WhenScrollingUp_StaysOnTop()
    {
        const int header = 10;
        var s = new FrameStitcher();
        s.Add(TestScene.Render(400, View, header));
        s.Add(TestScene.Render(340, View, header));

        var r = Stitch(s);
        Assert.Equal(160, r.Height);
        AssertRows(r, (y, x) => y < header ? TestScene.HeaderPixel(y, x) : TestScene.Pixel(340 + y, x));
    }

    [Fact]
    public void StickyFooter_IsDrawnOnceAtTheBottom()
    {
        const int footer = 8;
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View, 0, footer));
        s.Add(TestScene.Render(60, View, 0, footer));

        var r = Stitch(s);
        Assert.Equal(160, r.Height);
        AssertRows(r, (y, x) => y >= 160 - footer ? TestScene.FooterPixel(y - (160 - footer), x) : TestScene.Pixel(y, x));
    }

    [Fact]
    public void HeaderAndFooter_Together()
    {
        const int header = 10, footer = 8;
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View, header, footer));
        s.Add(TestScene.Render(60, View, header, footer));
        var r = Stitch(s);
        Assert.Equal(160, r.Height);
        AssertRows(r, (y, x) =>
            y < header ? TestScene.HeaderPixel(y, x)
            : y >= 160 - footer ? TestScene.FooterPixel(y - (160 - footer), x)
            : TestScene.Pixel(y, x));
    }

    [Fact]
    public void LazyLoading_ChangedRowsInTheOverlap_DoNotBreakTheMatch()
    {
        // In the second frame, document rows 80-82 (inside the overlap with the first frame) have "loaded" and look different.
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View));
        var second = TestScene.Render(60, View, patch: (doc, x) => doc is >= 80 and <= 82 ? 0xFF00FF00u + (uint)(x * 7) : null);
        Assert.Equal(AddOutcome.Kept, s.Add(second));
        Assert.Equal(new[] { 0, 60 }, s.KeptOffsets);
        Assert.Equal(160, Stitch(s).Height);
    }

    [Fact]
    public void RepeatedContent_BlockAppearsTwice_StillStitchesCorrectly()
    {
        // Rows 0-19 and 100-119 are the same block (a repeated banner); the rest is unique.
        static int Map(int doc) => doc is >= 100 and < 120 ? doc - 100 : doc;
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View, docRow: Map));
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(70, View, docRow: Map)));
        Assert.Equal(AddOutcome.Kept, s.Add(TestScene.Render(140, View, docRow: Map)));
        var r = Stitch(s);
        Assert.Equal(240, r.Height);
        AssertRows(r, (y, x) => TestScene.Pixel(Map(y), x));
    }

    [Fact]
    public void RepeatedContent_FullyPeriodic_IsDeterministic_AndPrefersTheSmallestShift()
    {
        static int Map(int doc) => doc % 10;
        var s = new FrameStitcher();
        s.Add(TestScene.Render(0, View, docRow: Map));
        // A scroll by a whole period gives an identical frame: nothing new can be told.
        Assert.Equal(AddOutcome.NoNewContent, s.Add(TestScene.Render(40, View, docRow: Map)));
        // Real scroll 43 is indistinguishable from 3, 13, 23, 33: the smallest shift (3) wins, which adds too little to keep.
        Assert.Equal(AddOutcome.TooLittleNewContent, s.Add(TestScene.Render(43, View, docRow: Map)));
    }

    [Fact]
    public void BlankPage_DoesNotProduceAFalseMatch()
    {
        var blank = new byte[TestScene.Width * View * 4];
        Array.Fill(blank, (byte)0xFF);
        var s = new FrameStitcher();
        s.Add(new Frame(TestScene.Width, View, (byte[])blank.Clone()));
        Assert.Equal(AddOutcome.NoNewContent, s.Add(new Frame(TestScene.Width, View, (byte[])blank.Clone())));
    }

    [Fact]
    public void SingleFrame_IsReturnedAsIs()
    {
        var s = new FrameStitcher();
        s.Add(TestScene.Render(5, View));
        var r = Stitch(s);
        Assert.Equal(View, r.Height);
        AssertRows(r, (y, x) => TestScene.Pixel(5 + y, x));
    }

    [Fact]
    public void Build_WithNoFrames_ReturnsNull() => Assert.Null(new FrameStitcher().Build());

    [Fact]
    public void Clear_ZeroesEveryFrameHeld()
    {
        var f1 = TestScene.Render(0, View);
        var f2 = TestScene.Render(70, View);
        var tail = TestScene.Render(90, View);
        var s = new FrameStitcher();
        s.Add(f1); s.Add(f2); s.Add(tail);
        s.Clear();
        Assert.True(f1.IsCleared);
        Assert.True(f2.IsCleared);
        Assert.True(tail.IsCleared);
        Assert.Equal(0, s.KeptCount);
        Assert.False(s.HasTail);
    }
}
