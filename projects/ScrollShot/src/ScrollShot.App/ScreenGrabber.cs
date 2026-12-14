using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>
/// Grabs a screen rectangle into memory with GDI BitBlt. Nothing is written to disk.
/// Graphics.CopyFromScreen is not used: it rejects SourceCopy | CaptureBlt on current .NET, and CAPTUREBLT is needed
/// so layered windows of other apps are included. Our own overlays are excluded by display affinity, not by this code.
/// </summary>
internal static class ScreenGrabber
{
    private const uint SRCCOPY = 0x00CC0020;
    private const uint CAPTUREBLT = 0x40000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr ho);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);
    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int w, int h, IntPtr hdcSrc, int xSrc, int ySrc, uint rop);

    /// <summary>Returns a BGRA frame (alpha forced to 255), or null if the area is off-screen or GDI fails.</summary>
    public static Frame? Grab(ScreenRect area)
    {
        var v = SystemInformation.VirtualScreen;
        var r = area.Intersect(new ScreenRect(v.X, v.Y, v.Width, v.Height));
        if (r.IsEmpty) return null;
        if (r != area)
            AppLog.Write($"Grab clipped to the virtual screen: wanted {area.X},{area.Y} {area.Width}x{area.Height}, got {r.X},{r.Y} {r.Width}x{r.Height} (virtual screen {v.X},{v.Y} {v.Width}x{v.Height})");

        IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, dib = IntPtr.Zero, oldObj = IntPtr.Zero;
        try
        {
            screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return Fail("GetDC");
            memDc = CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero) return Fail("CreateCompatibleDC");

            var header = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = r.Width,
                biHeight = -r.Height, // negative: top-down rows
                biPlanes = 1,
                biBitCount = 32,
            };
            dib = CreateDIBSection(screenDc, ref header, 0, out var bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || bits == IntPtr.Zero) return Fail("CreateDIBSection");

            oldObj = SelectObject(memDc, dib);
            if (!BitBlt(memDc, 0, 0, r.Width, r.Height, screenDc, r.X, r.Y, SRCCOPY | CAPTUREBLT)) return Fail("BitBlt");

            var pixels = new byte[r.Width * r.Height * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 0xFF; // GDI leaves alpha at 0
            return new Frame(r.Width, r.Height, pixels);
        }
        finally
        {
            if (oldObj != IntPtr.Zero) SelectObject(memDc, oldObj);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static Frame? Fail(string call)
    {
        AppLog.Write($"Screen grab failed: {call} (error {Marshal.GetLastWin32Error()})");
        return null;
    }
}
