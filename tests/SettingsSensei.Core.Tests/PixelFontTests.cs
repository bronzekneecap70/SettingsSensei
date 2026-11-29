using SettingsSensei.Core.Art;

namespace SettingsSensei.Core.Tests;

public static class PixelFontTests
{
    public static void EveryGlyphIs5x7()
    {
        foreach (var c in PixelFont.Characters)
        {
            var g = PixelFont.Glyph(c);
            Assert.Equal(PixelFont.GlyphHeight, g.Length, $"rows of '{c}'");
            Assert.True(g.All(r => r.Length == PixelFont.GlyphWidth && r.All(p => p is '#' or '.')), $"row width of '{c}'");
        }
    }

    public static void HasAllLettersDigitsAndQuotePunctuation()
    {
        var needed = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,!?:'\"-/()%+";
        Assert.True(needed.All(PixelFont.Characters.Contains), "missing glyphs");
        foreach (var quote in SenseiQuotes.All)
            Assert.True(PixelFont.Normalize(quote).All(PixelFont.Characters.Contains), "phrase has a character without a glyph: " + quote);
    }

    public static void NormalizeUppercasesAndMapsTypography()
    {
        Assert.Equal("\"WAX ON, V-SYNC OFF.\"", PixelFont.Normalize("“Wax on, V–Sync off.”"));
        Assert.Equal("2560 X 1440", PixelFont.Normalize("2560 × 1440"));
    }

    public static void WrapBreaksAtSpacesAndKeepsBlankLines()
    {
        var lines = PixelFont.Wrap("wax on, v-sync off.\n\nsensei found everything", 12);
        Assert.Equal("WAX ON,", lines[0]);
        Assert.Equal("V-SYNC OFF.", lines[1]);
        Assert.Equal("", lines[2], "blank line kept");
        Assert.Equal("SENSEI FOUND", lines[3]);
        Assert.Equal("EVERYTHING", lines[4]);
        Assert.True(lines.All(l => l.Length <= 12), "no line too long");
    }

    public static void WrapCutsVeryLongWords()
    {
        var lines = PixelFont.Wrap("supercalifragilistic", 8);
        Assert.True(lines.All(l => l.Length <= 8), "cut long word");
        Assert.Equal("SUPERCALIFRAGILISTIC", string.Concat(lines));
    }
}
