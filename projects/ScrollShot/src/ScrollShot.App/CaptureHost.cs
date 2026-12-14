using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>Connects the capture controller to the real screen: overlays, grabbing, timers, clipboard, notifications.</summary>
internal sealed class CaptureHost : ICaptureHost, IDisposable
{
    private readonly OverlayManager _overlays;
    private readonly Action<string> _notify;

    public CaptureHost(OverlayManager overlays, Action<string> notify)
    {
        _overlays = overlays;
        _notify = notify;
    }

    public bool OverlaysExcluded => _overlays.AllExcluded;

    public bool IsOverlay(IntPtr hwnd) => _overlays.IsOverlay(hwnd);

    public void ShowOverlay(OverlayState state) => _overlays.Show(state);

    public Frame? Grab(ScreenRect area) => ScreenGrabber.Grab(area);

    public IDisposable StartTimer(int delayMs, Action action)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(Math.Max(1, delayMs)) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            action();
        };
        timer.Start();
        return new TimerHandle(timer);
    }

    /// <summary>Clipboard.SetImage on the UI thread. The clipboard can be locked by another app for a moment, so a few retries.</summary>
    public bool CopyToClipboard(Frame image)
    {
        BitmapSource bitmap;
        try
        {
            // Alpha is always 255 in grabbed frames, so Bgr32 is exact. The pixel array is copied by Create; our frame is cleared by the caller.
            bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Bgr32, null, image.Pixels, image.Width * 4);
            bitmap.Freeze();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Bitmap creation failed: {ex.GetType().Name}");
            return false;
        }

        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetImage(bitmap);
                return true;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                Thread.Sleep(40);
            }
        }
        AppLog.Write("Clipboard is busy; copy failed");
        return false;
    }

    public double GetScale(ScreenRect area)
    {
        try
        {
            var pt = new NativeMethods.POINT { X = area.X + area.Width / 2, Y = area.Y + area.Height / 2 };
            var monitor = NativeMethods.MonitorFromPoint(pt, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (monitor != IntPtr.Zero && NativeMethods.GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out var dpiX, out _) == 0 && dpiX > 0)
                return dpiX / 96.0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
        return 1.0;
    }

    public void Notify(string text) => _notify(text);

    public void Dispose() => _overlays.Dispose();

    private sealed class TimerHandle : IDisposable
    {
        private readonly DispatcherTimer _timer;
        public TimerHandle(DispatcherTimer timer) => _timer = timer;
        public void Dispose() => _timer.Stop();
    }
}
