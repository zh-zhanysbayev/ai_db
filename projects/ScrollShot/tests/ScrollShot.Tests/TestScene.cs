using ScrollShot.Core.Capture;

namespace ScrollShot.Tests;

/// <summary>A scrollable "document" of unique rows, rendered into frames. Row r has deterministic, non-uniform pixels.</summary>
internal static class TestScene
{
    public const int Width = 20;

    public static uint Pixel(int row, int x) => unchecked((uint)(row * 2654435761u + x * 40503u)) | 0xFF000000u;

    public static uint HeaderPixel(int row, int x) => unchecked((uint)((row + 100000) * 2654435761u + x * 40503u)) | 0xFF000000u;

    public static uint FooterPixel(int row, int x) => unchecked((uint)((row + 200000) * 2654435761u + x * 40503u)) | 0xFF000000u;

    /// <summary>Renders a view of the document. <paramref name="docRow"/> maps a document row to the row id used for its pixels (default: identity).</summary>
    public static Frame Render(int scroll, int height, int header = 0, int footer = 0, Func<int, int>? docRow = null, Func<int, int, uint?>? patch = null)
    {
        var pixels = new byte[Width * height * 4];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < Width; x++)
            {
                uint px;
                if (y < header) px = HeaderPixel(y, x);
                else if (y >= height - footer) px = FooterPixel(y - (height - footer), x);
                else
                {
                    var doc = scroll + y;
                    px = patch?.Invoke(doc, x) ?? Pixel(docRow?.Invoke(doc) ?? doc, x);
                }
                BitConverter.TryWriteBytes(pixels.AsSpan((y * Width + x) * 4), px);
            }
        return new Frame(Width, height, pixels);
    }

    public static uint At(Frame f, int row, int x) => BitConverter.ToUInt32(f.Pixels, (row * f.Width + x) * 4);
}
