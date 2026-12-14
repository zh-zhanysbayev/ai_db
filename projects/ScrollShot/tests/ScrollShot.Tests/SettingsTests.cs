using ScrollShot.Core;
using Xunit;

namespace ScrollShot.Tests;

public class SettingsTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "ScrollShotTests-" + Guid.NewGuid().ToString("N"), "settings.json");

    [Fact]
    public void Defaults_AreValid()
    {
        var s = new AppSettings();
        Assert.Equal("F9", s.Hotkey);
        Assert.Empty(s.Validate());
    }

    [Fact]
    public void SaveThenLoad_RoundTripsEveryValue()
    {
        var path = TempPath();
        try
        {
            new AppSettings { Hotkey = "F8", BurstPauseMs = 500, DragEndPauseMs = 900 }.Save(path);
            var loaded = AppSettings.Load(path);
            Assert.Equal("F8", loaded.Hotkey);
            Assert.Equal(500, loaded.BurstPauseMs);
            Assert.Equal(900, loaded.DragEndPauseMs);
            Assert.True(HotkeyCombo.TryParse(loaded.Hotkey, out var combo));
            Assert.Equal(0x77u, combo.VirtualKey); // the new hotkey is what startup would register
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [Fact]
    public void Load_MissingFile_WritesDefaults()
    {
        var path = TempPath();
        try
        {
            Assert.Equal("F9", AppSettings.Load(path).Hotkey);
            Assert.True(File.Exists(path));
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Ctrl+F9")]
    [InlineData("Shift+F9")]
    [InlineData("Alt+F12")]
    [InlineData("nonsense")]
    public void Validate_RejectsBadHotkeys(string hotkey) =>
        Assert.NotEmpty(new AppSettings { Hotkey = hotkey }.Validate());

    [Theory]
    [InlineData("F1")]
    [InlineData("F24")]
    [InlineData("Win+F9")]
    public void Validate_AcceptsAllowedHotkeys(string hotkey) =>
        Assert.Empty(new AppSettings { Hotkey = hotkey }.Validate());

    [Theory]
    [InlineData(99, 600)]
    [InlineData(2001, 600)]
    [InlineData(350, 199)]
    [InlineData(350, 3001)]
    public void Validate_RejectsPausesOutOfRange(int burst, int drag) =>
        Assert.NotEmpty(new AppSettings { BurstPauseMs = burst, DragEndPauseMs = drag }.Validate());

    [Fact]
    public void DiagnosticKeys_AreOffByDefault_AndReportNothing()
    {
        var s = new AppSettings();
        Assert.False(s.DiagnosticNoOverlay);
        Assert.False(s.DiagnosticNoForward);
        Assert.Empty(s.ActiveDiagnostics());
        Assert.Empty(s.Validate());
    }

    [Fact]
    public void DiagnosticKeys_AreReadFromTheFile_AndNamedInTheStartupList()
    {
        var path = TempPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ \"Hotkey\": \"F9\", \"DiagnosticNoOverlay\": true }");
            var s = AppSettings.Load(path);
            Assert.True(s.DiagnosticNoOverlay);
            Assert.False(s.DiagnosticNoForward);
            Assert.Equal(new[] { "DiagnosticNoOverlay" }, s.ActiveDiagnostics());

            File.WriteAllText(path, "{ \"DiagnosticNoOverlay\": true, \"DiagnosticNoForward\": true }");
            Assert.Equal(new[] { "DiagnosticNoOverlay", "DiagnosticNoForward" }, AppSettings.Load(path).ActiveDiagnostics());
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [Fact]
    public void FileWithoutDiagnosticKeys_LoadsWithThemOff()
    {
        var path = TempPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ \"Hotkey\": \"F8\" }");
            Assert.Empty(AppSettings.Load(path).ActiveDiagnostics());
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }

    [Fact]
    public void SuppressedOverlayManager_NeverCreatesAWindow()
    {
        // DiagnosticNoOverlay: no overlay window exists, so no display is needed to prove it.
        using var m = new ScrollShot.App.OverlayManager(suppressed: true);
        m.Show(new ScrollShot.Core.Capture.OverlayState(true, new ScrollShot.Core.Capture.ScreenRect(1, 1, 50, 50), true));
        Assert.Empty(m.Windows);
        Assert.True(m.AllExcluded);
    }

    [Fact]
    public void SampleInterval_DefaultsTo100_AndIsRangeChecked()
    {
        Assert.Equal(100, new AppSettings().SampleIntervalMs);
        Assert.Empty(new AppSettings { SampleIntervalMs = 50 }.Validate());
        Assert.Empty(new AppSettings { SampleIntervalMs = 300 }.Validate());
        Assert.NotEmpty(new AppSettings { SampleIntervalMs = 49 }.Validate());
        Assert.NotEmpty(new AppSettings { SampleIntervalMs = 301 }.Validate());
    }

    [Fact]
    public void SampleInterval_IsReadFromTheFile()
    {
        var path = TempPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ \"SampleIntervalMs\": 150 }");
            Assert.Equal(150, AppSettings.Load(path).SampleIntervalMs);
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }
}
