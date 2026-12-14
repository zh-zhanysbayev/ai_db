using System;
using System.Windows.Threading;
using ScrollShot.Core.Capture;

namespace ScrollShot.App;

/// <summary>Connects the capture controller to the real screen: overlays, grabbing, and the settle delay.</summary>
internal sealed class CaptureHost : ICaptureHost, IDisposable
{
    private readonly OverlayManager _overlays;
    private readonly int _settleMs;

    public CaptureHost(OverlayManager overlays, int settleMs)
    {
        _overlays = overlays;
        _settleMs = Math.Clamp(settleMs, 0, 2000);
    }

    public bool OverlaysExcluded => _overlays.AllExcluded;

    public void ShowOverlay(OverlayState state) => _overlays.Show(state);

    public Frame? Grab(ScreenRect area) => ScreenGrabber.Grab(area);

    public void RunAfterSettle(Action action)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(Math.Max(1, _settleMs)) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            action();
        };
        timer.Start();
    }

    public void Dispose() => _overlays.Dispose();
}
