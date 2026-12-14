using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ScrollShot.App;

/// <summary>
/// Step 5. Delivers a wheel step to the deepest child window under the cursor with SendMessageTimeout, on a worker thread.
/// The low-level hook only queues the job and returns at once (Windows drops hooks that answer slower than LowLevelHooksTimeout).
/// One worker keeps the steps in order. Every forward is logged.
/// </summary>
internal sealed class WheelForwarder : IDisposable
{
    public const uint TimeoutMs = 50;
    private const int ErrorTimeout = 1460;

    private readonly BlockingCollection<WheelJob> _queue = new(new ConcurrentQueue<WheelJob>(), 256);
    private readonly Thread _worker;

    public WheelForwarder()
    {
        _worker = new Thread(Run) { IsBackground = true, Name = "ScrollShot wheel forwarder" };
        _worker.Start();
    }

    /// <summary>Queues a forward and returns immediately. Drops the step (and logs it) if the worker is far behind.</summary>
    public void Post(WheelJob job)
    {
        try
        {
            if (!_queue.TryAdd(job)) AppLog.Write("Wheel forward dropped: queue full");
        }
        catch (InvalidOperationException) { } // disposed
    }

    private void Run()
    {
        foreach (var job in _queue.GetConsumingEnumerable())
        {
            try { Forward(job); }
            catch (Exception ex) { AppLog.Write($"Wheel forward error: {ex.GetType().Name}"); }
        }
    }

    private static void Forward(WheelJob job)
    {
        var child = WheelRouting.DeepestChild(job.TopLevel, job.X, job.Y, ChildAt);
        var sent = NativeMethods.SendMessageTimeout(child, NativeMethods.WM_MOUSEWHEEL,
            WheelRouting.WheelWParam(job.MouseData), WheelRouting.WheelLParam(job.X, job.Y),
            NativeMethods.SMTO_ABORTIFHUNG, TimeoutMs, out var result);
        var error = sent == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
        AppLog.Write($"Wheel forwarded (overlay was topmost under cursor) top-level {ClassOf(job.TopLevel)} 0x{job.TopLevel.ToInt64():X}, " +
                     $"child {ClassOf(child)} 0x{child.ToInt64():X}; SendMessageTimeout returned {sent.ToInt64()}, result {result.ToInt64()}, " +
                     $"last error {error}, timed out {(sent == IntPtr.Zero && error == ErrorTimeout ? "yes" : "no")}");
    }

    private static IntPtr ChildAt(IntPtr parent, int screenX, int screenY)
    {
        var pt = new NativeMethods.POINT { X = screenX, Y = screenY };
        if (!NativeMethods.ScreenToClient(parent, ref pt)) return IntPtr.Zero;
        return NativeMethods.ChildWindowFromPointEx(parent, pt, NativeMethods.CWP_SKIPINVISIBLE);
    }

    private static string ClassOf(IntPtr hwnd)
    {
        var sb = new StringBuilder(64);
        NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        _worker.Join(500);
    }
}

/// <summary>One wheel step to forward: the top-level window chosen by <see cref="WheelRouting.Choose"/>, the cursor position, and the hook's wheel data.</summary>
internal readonly record struct WheelJob(IntPtr TopLevel, int X, int Y, uint MouseData);
