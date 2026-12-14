namespace ScrollShot.Core.Capture;

/// <summary>
/// One captured frame: 32-bit BGRA pixels (alpha 255), top row first, row stride = Width * 4. Lives in memory only and is never written to disk.
/// Call <see cref="Clear"/> when done so screen content does not linger (screenshots may hold passwords or personal data).
/// </summary>
public sealed class Frame
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; private set; }

    public Frame(int width, int height, byte[] pixels)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Frame must not be empty.");
        if (pixels.Length != width * height * 4) throw new ArgumentException("Pixel buffer size does not match the frame size.", nameof(pixels));
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    /// <summary>Mean of the B, G and R channels (0-255), sampled on a coarse grid. Used to spot black (failed) grabs.</summary>
    public double MeanChannel()
    {
        if (IsCleared) return 0;
        long sum = 0, count = 0;
        for (var i = 0; i + 2 < Pixels.Length; i += 4 * 7) // every 7th pixel
        {
            sum += Pixels[i] + Pixels[i + 1] + Pixels[i + 2];
            count += 3;
        }
        return count == 0 ? 0 : (double)sum / count;
    }

    public bool IsCleared => Pixels.Length == 0;

    public void Clear()
    {
        Array.Clear(Pixels);
        Pixels = Array.Empty<byte>();
    }
}
