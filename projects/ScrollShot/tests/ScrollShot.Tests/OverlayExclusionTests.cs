using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Threading;
using ScrollShot.App;
using ScrollShot.Core.Capture;
using Xunit;

namespace ScrollShot.Tests;

/// <summary>
/// Acceptance test: "Overlays do not appear in the captured frames".
/// Shows the real dim layer, selection outline and green limit frame on the primary monitor and grabs the real screen with the
/// app's own <see cref="ScreenGrabber"/>. Each scenario is compared with a baseline grab taken before the overlays appeared.
/// A control run with exclusion switched off proves the test is able to see an overlay at all.
/// Needs an unlocked interactive Windows 10 (build 19041+) desktop. The overlays flash on screen for about a second.
/// </summary>
[Collection("Desktop")]
public class OverlayExclusionTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public OverlayExclusionTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    // Same units as the app: physical pixels. Must be set before the first window of this process exists.
    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    static OverlayExclusionTests() => SetProcessDpiAwarenessContext(new IntPtr(-4)); // PER_MONITOR_AWARE_V2

    private const int RingPx = 4;          // outer ring of the monitor, where the green frame sits
    private const int SettleMs = 700;      // DWM needs a moment to compose the new windows

    [DesktopFact]
    public void Overlays_AreExcluded_FromCapturedFrames()
    {
        Assert.True(OverlayManager.IsExclusionSupported, "Windows 10 build 19041+ is required for this test");

        var r = RunSta(exclude: true);
        _out.WriteLine(r.ToString());

        // Excluded: the screen looks the same with the overlays up. The desktop is live (clock, caret, other windows repaint),
        // so the allowed change is the measured noise floor plus a small margin, never an absolute zero.
        Assert.True(r.AllWindowsConfirmedExcluded);
        Assert.True(r.WholeScreenChanged <= r.NoiseWhole + 0.01, $"Whole screen changed by {r.WholeScreenChanged:P2} (noise floor {r.NoiseWhole:P2}); the dim layer leaked into the capture");
        Assert.True(r.RingChanged <= r.NoiseRing + 0.01, $"Monitor edge ring changed by {r.RingChanged:P2} (noise floor {r.NoiseRing:P2}); the green frame leaked into the capture");
        Assert.True(r.InsideHoleChanged <= r.NoiseHole + 0.01, $"Selection area changed by {r.InsideHoleChanged:P2} (noise floor {r.NoiseHole:P2}); an overlay leaked into the capture area");
    }

    [DesktopFact]
    public void Control_WithoutExclusion_OverlaysAreVisibleInTheCapture()
    {
        var r = RunSta(exclude: false);
        _out.WriteLine(r.ToString());

        // Same scenario with exclusion off. The dim layer darkens everything outside the hole and the green frame covers the edges
        // (the taskbar may stay above one edge), so a large part of the screen must differ. This proves the test above can see a leak.
        Assert.False(r.AllWindowsConfirmedExcluded);
        Assert.True(r.WholeScreenChanged > r.NoiseWhole + 0.30, $"Control failed: screen changed only {r.WholeScreenChanged:P2} (noise {r.NoiseWhole:P2}), so a leaking overlay would go unnoticed");
        Assert.True(r.MaxEdgeChanged > 0.80, $"Control failed: no screen edge shows the green frame (best edge {r.MaxEdgeChanged:P2})");
    }

    private sealed record Measurement(
        double WholeScreenChanged, double RingChanged, double InsideHoleChanged,
        double NoiseWhole, double NoiseRing, double NoiseHole,
        double TopEdge, double BottomEdge, double LeftEdge, double RightEdge,
        bool AllWindowsConfirmedExcluded)
    {
        public double MaxEdgeChanged => Math.Max(Math.Max(TopEdge, BottomEdge), Math.Max(LeftEdge, RightEdge));
    }

    private static Measurement RunSta(bool exclude)
    {
        Measurement? result = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = Measure(exclude); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new Exception("Overlay scenario failed: " + error.Message, error);
        return result!;
    }

    private static Measurement Measure(bool exclude)
    {
        var screen = Screen.PrimaryScreen!.Bounds;
        int w = screen.Width, h = screen.Height;
        var area = new ScreenRect(screen.X, screen.Y, w, h);
        var hole = new ScreenRect(screen.X + w / 4, screen.Y + h / 4, w / 2, h / 2);

        using var overlays = new OverlayManager(excludeFromCapture: exclude);

        // A bright opaque backdrop under the overlays makes the test independent of the user's desktop (a dark theme would hide
        // the dimming below the change threshold) and of anything repainting underneath. It is NOT excluded: it is the "page".
        var backdrop = new System.Windows.Window
        {
            WindowStyle = System.Windows.WindowStyle.None, ResizeMode = System.Windows.ResizeMode.NoResize, ShowInTaskbar = false,
            ShowActivated = false, Topmost = true, Background = System.Windows.Media.Brushes.White, Width = 1, Height = 1,
        };
        backdrop.SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(backdrop).Handle;
            NativeMethods.AddExtendedStyle(hwnd, NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT);
            NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, area.X, area.Y, area.Width, area.Height, NativeMethods.SWP_NOACTIVATE);
        };
        bool excluded;
        Frame baseline, baseline2, withOverlays;
        try
        {
            backdrop.Show();
            Pump(SettleMs);

            // Two grabs with no overlay, a moment apart: how much the backdrop changes on its own (expected: nothing).
            baseline = Grab(area);
            Pump(SettleMs);
            baseline2 = Grab(area);

            // Everything at once: dim layer, selection hole with outline, and the green frame.
            overlays.Show(new OverlayState(Dim: true, Selection: hole, LimitReached: true));
            Pump(SettleMs);
            withOverlays = Grab(area);
            excluded = overlays.AllExcluded;
        }
        finally
        {
            overlays.Hide();   // closes every overlay window
            backdrop.Close();
        }

        Func<(int x, int y), bool> all = _ => true;
        var ring = IsInRing(w, h);
        Func<(int x, int y), bool> inHole = p => p.x >= w / 4 && p.x < w / 4 + w / 2 && p.y >= h / 4 && p.y < h / 4 + h / 2;

        double Edge(Func<(int x, int y), bool> f) => ChangedFraction(baseline, withOverlays, f, w, h);

        return new Measurement(
            WholeScreenChanged: ChangedFraction(baseline, withOverlays, all, w, h),
            RingChanged: ChangedFraction(baseline, withOverlays, ring, w, h),
            InsideHoleChanged: ChangedFraction(baseline, withOverlays, inHole, w, h),
            NoiseWhole: ChangedFraction(baseline, baseline2, all, w, h),
            NoiseRing: ChangedFraction(baseline, baseline2, ring, w, h),
            NoiseHole: ChangedFraction(baseline, baseline2, inHole, w, h),
            TopEdge: Edge(p => p.y < RingPx),
            BottomEdge: Edge(p => p.y >= h - RingPx),
            LeftEdge: Edge(p => p.x < RingPx),
            RightEdge: Edge(p => p.x >= w - RingPx),
            AllWindowsConfirmedExcluded: excluded && exclude);
    }

    private static Frame Grab(ScreenRect area)
    {
        var f = ScreenGrabber.Grab(area);
        Assert.NotNull(f);
        Assert.Equal((area.Width, area.Height), (f!.Width, f.Height));
        return f;
    }

    private static Func<(int x, int y), bool> IsInRing(int w, int h) =>
        p => p.x < RingPx || p.y < RingPx || p.x >= w - RingPx || p.y >= h - RingPx;

    private static double ChangedFraction(Frame a, Frame b, Func<(int x, int y), bool> include, int w, int h)
    {
        long total = 0, changed = 0;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (!include((x, y))) continue;
                total++;
                var i = (y * w + x) * 4;
                if (Math.Abs(a.Pixels[i] - b.Pixels[i]) > 24 ||
                    Math.Abs(a.Pixels[i + 1] - b.Pixels[i + 1]) > 24 ||
                    Math.Abs(a.Pixels[i + 2] - b.Pixels[i + 2]) > 24)
                    changed++;
            }
        return total == 0 ? 0 : (double)changed / total;
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}

[CollectionDefinition("Desktop", DisableParallelization = true)]
public class DesktopCollection { }
