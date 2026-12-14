using ScrollShot.Core.Capture;
using Xunit;

namespace ScrollShot.Tests;

public class OutlineGeometryTests
{
    [Fact]
    public void SelectionBars_SurroundTheRectangleOutside_AndNeverCoverIt()
    {
        var sel = new ScreenRect(100, 200, 300, 150);
        var bars = OutlineGeometry.SelectionBars(sel);
        Assert.Equal(4, bars.Count);
        foreach (var b in bars) Assert.True(b.Intersect(sel).IsEmpty, $"bar {b} covers the selection");
        Assert.Equal(new ScreenRect(98, 198, 304, 2), bars[0]);   // top
        Assert.Equal(new ScreenRect(98, 350, 304, 2), bars[1]);   // bottom
        Assert.Equal(new ScreenRect(98, 200, 2, 150), bars[2]);   // left
        Assert.Equal(new ScreenRect(400, 200, 2, 150), bars[3]);  // right
    }

    [Fact]
    public void SelectionBars_AreThin_SoTheCentreStaysFree()
    {
        var sel = new ScreenRect(0, 0, 1000, 800);
        var area = OutlineGeometry.SelectionBars(sel).Sum(b => (long)b.Width * b.Height);
        Assert.True(area < 0.02 * sel.Width * sel.Height);
    }

    [Fact]
    public void SelectionBars_EmptySelection_GivesNothing() =>
        Assert.Empty(OutlineGeometry.SelectionBars(new ScreenRect(5, 5, 0, 0)));

    [Fact]
    public void EdgeBars_AlongTheMonitorEdges_WithAFreeCentre_AndNoOverlap()
    {
        var mon = new ScreenRect(-1920, 0, 1920, 1080);
        var bars = OutlineGeometry.EdgeBars(mon);
        Assert.Equal(4, bars.Count);
        long covered = 0;
        for (var i = 0; i < bars.Count; i++)
        {
            Assert.Equal(bars[i], bars[i].Intersect(mon));          // inside the monitor
            covered += (long)bars[i].Width * bars[i].Height;
            for (var j = i + 1; j < bars.Count; j++) Assert.True(bars[i].Intersect(bars[j]).IsEmpty);
        }
        Assert.True(covered < 0.03 * mon.Width * mon.Height);
        var centre = new ScreenRect(mon.X + mon.Width / 2, mon.Y + mon.Height / 2, 1, 1);
        Assert.All(bars, b => Assert.True(b.Intersect(centre).IsEmpty));
    }
}
