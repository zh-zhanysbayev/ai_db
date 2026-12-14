using ScrollShot.Core;
using Xunit;

namespace ScrollShot.Tests;

public class HotkeyComboTests
{
    [Fact]
    public void Parses_ModifiersAndLetter()
    {
        Assert.True(HotkeyCombo.TryParse("Ctrl+Shift+S", out var c));
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, c.Modifiers);
        Assert.Equal((uint)'S', c.VirtualKey);
    }

    [Fact]
    public void Parses_FunctionKey() =>
        Assert.True(HotkeyCombo.TryParse("alt+F12", out var c) && c.VirtualKey == 0x7B);

    [Theory]
    [InlineData("")] [InlineData("S")] [InlineData("Ctrl+")] [InlineData("Ctrl+Foo")] [InlineData("Ctrl+A+B")]
    public void Rejects_Invalid(string text) => Assert.False(HotkeyCombo.TryParse(text, out _));

    // ---- Cycle 2, step 0: single key (F9) in addition to modifier combinations ----

    [Fact]
    public void Parses_SingleKey_F9()
    {
        Assert.True(HotkeyCombo.TryParse("F9", out var c));
        Assert.Equal(HotkeyModifiers.None, c.Modifiers);
        Assert.Equal(0x78u, c.VirtualKey); // VK_F9
    }

    [Theory]
    [InlineData("f9", 0x78u)] [InlineData(" F9 ", 0x78u)] [InlineData("F1", 0x70u)] [InlineData("F24", 0x87u)]
    public void Parses_SingleFunctionKey_Variants(string text, uint vk)
    {
        Assert.True(HotkeyCombo.TryParse(text, out var c));
        Assert.Equal(HotkeyModifiers.None, c.Modifiers);
        Assert.Equal(vk, c.VirtualKey);
    }

    [Theory]
    [InlineData("S")] [InlineData("5")] [InlineData("F0")] [InlineData("F25")] [InlineData("F9+F10")] [InlineData("Shift+")]
    public void Rejects_SingleKey_ThatIsNotAFunctionKey_OrIsMalformed(string text) =>
        Assert.False(HotkeyCombo.TryParse(text, out _));

    [Theory]
    [InlineData("Ctrl+Shift+S")] [InlineData("Alt+F12")] [InlineData("Win+F9")]
    public void ModifierCombos_StillParse_AfterStepZero(string text) => Assert.True(HotkeyCombo.TryParse(text, out _));

    [Theory]
    [InlineData("F9")] [InlineData("Ctrl+Shift+S")] [InlineData("Alt+F12")]
    public void ToString_RoundTrips(string text)
    {
        Assert.True(HotkeyCombo.TryParse(text, out var c));
        Assert.Equal(text, c.ToString());
        Assert.True(HotkeyCombo.TryParse(c.ToString(), out var again));
        Assert.Equal(c, again);
    }

    [Fact]
    public void Default_Setting_IsF9_AndParses()
    {
        Assert.Equal("F9", new AppSettings().Hotkey);
        Assert.True(HotkeyCombo.TryParse(AppSettings.DefaultHotkey, out var c));
        Assert.Equal(HotkeyModifiers.None, c.Modifiers);
    }

    [Fact]
    public void MissingSettingsFile_IsSeededWithF9()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "settings.json");
        try
        {
            Assert.Equal("F9", AppSettings.Load(path).Hotkey);
            Assert.Contains("\"Hotkey\": \"F9\"", File.ReadAllText(path));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Settings_RoundTrip()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            new AppSettings { Hotkey = "Alt+F2" }.Save(path);
            Assert.Equal("Alt+F2", AppSettings.Load(path).Hotkey);
        }
        finally { File.Delete(path); }
    }
}
