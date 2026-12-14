namespace ScrollShot.Core.Capture;

/// <summary>A rectangle in physical screen pixels (virtual-desktop coordinates).</summary>
public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Builds a normalized rectangle from two corners given in any order, so dragging in any direction works.</summary>
    public static ScreenRect FromCorners(int x1, int y1, int x2, int y2) =>
        new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));

    public ScreenRect Intersect(ScreenRect other)
    {
        var x = Math.Max(X, other.X);
        var y = Math.Max(Y, other.Y);
        var r = Math.Min(Right, other.Right);
        var b = Math.Min(Bottom, other.Bottom);
        return r <= x || b <= y ? new ScreenRect(x, y, 0, 0) : new ScreenRect(x, y, r - x, b - y);
    }
}
