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
}
