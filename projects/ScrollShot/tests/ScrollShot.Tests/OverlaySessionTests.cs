using System.Windows.Threading;
using ScrollShot.App;
using ScrollShot.Core.Capture;
using Xunit;

namespace ScrollShot.Tests;

/// <summary>
/// Cycle 5: overlay windows are created fresh for every camera-mode session, and the click-through styles and the capture
/// exclusion are applied each time (and repaired if lost). Reads the real window state back from Windows; needs a desktop session.
/// </summary>
[Collection("Desktop")]
public class OverlaySessionTests
{
    private static void RunSta(Action body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Exception("Overlay session test failed: " + error.Message, error);
    }

    private static readonly OverlayState Dim = new(true, null, false);
    private static readonly OverlayState Outline = new(true, new ScreenRect(200, 200, 300, 200), false);

    private static void AssertProtected(OverlayWindow w)
    {
        var d = w.ReadDiagnostics();
        Assert.True(d.Transparent, "WS_EX_TRANSPARENT missing");
        Assert.True(d.NoActivate, "WS_EX_NOACTIVATE missing");
        Assert.True(d.ToolWindow, "WS_EX_TOOLWINDOW missing");
        Assert.Equal(NativeMethods.WDA_EXCLUDEFROMCAPTURE, d.Affinity);
        Assert.True(w.Excluded);
    }

    [DesktopFact]
    public void EverySession_GetsFreshWindows_WithStylesAndExclusion()
    {
        Assert.True(OverlayManager.IsExclusionSupported);
        RunSta(() =>
        {
            using var m = new OverlayManager();
            var seen = new List<OverlayWindow>();
            for (var session = 0; session < 3; session++)
            {
                m.Show(Dim);
                Assert.Empty(m.Windows);   // camera mode alone shows nothing: no full-screen window
                m.Show(Outline);
                m.Show(new OverlayState(true, new ScreenRect(50, 50, 200, 200), false)); // the rectangle follows the pointer
                Assert.Equal(4, m.Windows.Count);
                foreach (var w in m.Windows)
                {
                    Assert.DoesNotContain(w, seen);   // never reused across sessions
                    AssertProtected(w);
                    seen.Add(w);
                }
                m.Hide();
                Assert.Empty(m.Windows);              // closed when camera mode ends
            }
        });
    }

    [DesktopFact]
    public void LostStylesAndAffinity_AreRepaired_OnTheNextShow()
    {
        RunSta(() =>
        {
            using var m = new OverlayManager();
            m.Show(Outline);
            var w = m.Windows[0];
            // Simulate the suspected failure: affinity and click-through lost while the window lives on.
            NativeMethods.SetWindowDisplayAffinity(w.Handle, 0);
            NativeMethods.RemoveExtendedStyle(w.Handle, NativeMethods.WS_EX_TRANSPARENT);
            Assert.False(w.ReadDiagnostics().Transparent);
            Assert.Equal(0u, w.ReadDiagnostics().Affinity);

            m.Show(Outline);

            AssertProtected(w);
        });
    }
}
