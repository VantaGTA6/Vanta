using System;
using System.Drawing;
using Vanta.Forms.Themes;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Explorer;

public class ThemeTests
{
    [Theory]
    [InlineData("light", true, "light")]
    [InlineData("light", false, "light")]
    [InlineData("dark", true, "dark")]
    [InlineData("dark", false, "dark")]
    [InlineData("windows", true, "light")]
    [InlineData("windows", false, "dark")]
    [InlineData("Dark", true, "dark")]
    [InlineData(" WINDOWS ", false, "dark")]
    [InlineData("something else", true, "light")]
    [InlineData(null, false, "dark")]
    public void SettingValuePicksPalette(string setting, bool windowsUsesLight, string expected) =>
        Assert.Equal(expected, Theme.Resolve(setting, windowsUsesLight));

    [Theory]
    [InlineData("windows")]
    [InlineData("dark")]
    [InlineData("light")]
    public void SavedValuesAreKeptAsTheyAre(string saved) => Assert.Equal(saved, Theme.Normalize(saved));

    [Fact]
    public void ThemeSettingKeepsItsNameAndDefaultAndNeedsNoRestart()
    {
        Assert.Equal("UI.Theme", Theme.ThemeSetting.Name);
        Assert.False(Theme.ThemeSetting.RequireRestart);
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public void TextIsReadableOnEveryBackground(string palette)
    {
        Theme t = Theme.Get(palette);
        foreach (Color back in new[] { t.Back, t.WindowBack, t.TextBack, t.ButtonBack, t.ButtonBackHovered, t.PopupBack, t.MenuHovered })
            Assert.True(Contrast(t.Fore, back) >= 7, $"text on {back}: {Contrast(t.Fore, back):0.0}");
        foreach (Color back in new[] { t.Back, t.WindowBack, t.TextBack })
            foreach (Color text in new[] { t.Muted, t.Ok, t.Bad, t.Accent })
                Assert.True(Contrast(text, back) >= 4.5, $"{text} on {back}: {Contrast(text, back):0.0}");
        Assert.True(Contrast(t.SelectionFore, t.SelectionBack) >= 4.5);
        Assert.Equal(palette == "dark", t.IsDark);
    }

    static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    static double Luminance(Color c)
    {
        static double Part(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
    }
}
