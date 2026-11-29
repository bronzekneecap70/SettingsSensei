using SettingsSensei.Core.Hardware;

namespace SettingsSensei.Core.Tests;

public static class EdidTests
{
    /// <summary>Builds a minimal 128-byte EDID with a maker code and an optional monitor-name descriptor.</summary>
    private static byte[] Make(string maker, string? name, int descriptorSlot = 1)
    {
        var e = new byte[128];
        new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 }.CopyTo(e, 0);
        var v = ((maker[0] - 'A' + 1) << 10) | ((maker[1] - 'A' + 1) << 5) | (maker[2] - 'A' + 1);
        e[8] = (byte)(v >> 8);
        e[9] = (byte)(v & 0xFF);
        // Slot 0 holds a timing descriptor in real monitors: fill it with non-zero data.
        for (var i = 54; i < 72; i++) e[i] = 0x11;
        if (name is not null)
        {
            var start = 54 + 18 * descriptorSlot;
            e[start + 3] = 0xFC;
            var bytes = System.Text.Encoding.ASCII.GetBytes(name);
            for (var i = 0; i < 13; i++)
                e[start + 5 + i] = i < bytes.Length ? bytes[i] : (i == bytes.Length ? (byte)0x0A : (byte)0x20);
        }
        return e;
    }

    public static void ReadsMakerAndModel()
    {
        Assert.Equal("AOC 24G2SP", Edid.FriendlyName(Make("AOC", "24G2SP")));
        Assert.Equal("LG ULTRAGEAR", Edid.FriendlyName(Make("GSM", "LG ULTRAGEAR", 3)), "brand not doubled");
        Assert.Equal("Dell S2721DGF", Edid.FriendlyName(Make("DEL", "S2721DGF", 2)));
    }

    public static void PreferredResolutionReadsFirstTimingDescriptor()
    {
        var e = Make("GSM", "LG ULTRAGEAR", 3);
        // 2560 x 1440: horizontal active 0xA00, vertical active 0x5A0 (low 8 bits + upper 4 bits).
        e[54] = 0x56; e[55] = 0x5E; // pixel clock (not zero)
        e[56] = 0x00; e[58] = 0xA0;
        e[59] = 0xA0; e[61] = 0x50;
        Assert.Equal(new Resolution(2560, 1440), Edid.PreferredResolution(e));
        Assert.Equal(null, Edid.PreferredResolution(new byte[10]), "too short");
    }

    public static void UnknownMakerKeepsCode()
    {
        Assert.Equal("ZZZ Mystery 27", Edid.FriendlyName(Make("ZZZ", "Mystery 27")));
        Assert.Equal("Samsung", Edid.FriendlyName(Make("SAM", null)), "no name descriptor");
    }

    public static void RejectsBadData()
    {
        Assert.True(Edid.FriendlyName(null) is null, "null");
        Assert.True(Edid.FriendlyName(new byte[10]) is null, "too short");
        Assert.True(Edid.FriendlyName(new byte[128]) is null, "bad header");
    }
}
