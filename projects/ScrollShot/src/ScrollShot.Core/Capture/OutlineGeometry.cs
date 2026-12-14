namespace ScrollShot.Core.Capture;

/// <summary>
/// Where the thin outline windows go. The selection outline sits just outside the rectangle (so it never covers the captured
/// content); the limit frame sits along the monitor edges. Every bar is a small window, so the centre of the screen stays free
/// and the wheel reaches the page underneath.
/// </summary>
public static class OutlineGeometry
{
    public const int SelectionThickness = 2;
    public const int LimitThickness = 6;

    /// <summary>Top, bottom, left, right bars around <paramref name="selection"/>, outside it. Empty for an empty selection.</summary>
    public static IReadOnlyList<ScreenRect> SelectionBars(ScreenRect selection, int thickness = SelectionThickness)
    {
        if (selection.IsEmpty) return Array.Empty<ScreenRect>();
        var t = thickness;
        var x = selection.X - t;
        var wide = selection.Width + 2 * t;
        return new[]
        {
            new ScreenRect(x, selection.Y - t, wide, t),               // top
            new ScreenRect(x, selection.Bottom, wide, t),              // bottom
            new ScreenRect(x, selection.Y, t, selection.Height),       // left
            new ScreenRect(selection.Right, selection.Y, t, selection.Height), // right
        };
    }

    /// <summary>Top, bottom, left, right bars along the edges of a monitor, inside it.</summary>
    public static IReadOnlyList<ScreenRect> EdgeBars(ScreenRect monitor, int thickness = LimitThickness)
    {
        var t = Math.Min(thickness, Math.Min(monitor.Width, monitor.Height) / 2);
        if (t <= 0) return Array.Empty<ScreenRect>();
        return new[]
        {
            new ScreenRect(monitor.X, monitor.Y, monitor.Width, t),
            new ScreenRect(monitor.X, monitor.Bottom - t, monitor.Width, t),
            new ScreenRect(monitor.X, monitor.Y + t, t, monitor.Height - 2 * t),
            new ScreenRect(monitor.Right - t, monitor.Y + t, t, monitor.Height - 2 * t),
        };
    }
}
