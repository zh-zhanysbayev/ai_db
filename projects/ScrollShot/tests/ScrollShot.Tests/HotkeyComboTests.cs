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
