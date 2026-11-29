using SettingsSensei.Core.Hardware;

namespace SettingsSensei.Core.Tests;

public static class HardwareTests
{
    private static readonly Lazy<GpuCatalog> Catalog = new(() =>
        GpuCatalog.FromJson(File.ReadAllText(Assert.DataPath("hardware", "gpus.json"))));

    private const ulong Gb = 1024UL * 1024 * 1024;

    public static void CatalogLoads()
    {
        Assert.True(Catalog.Value.Models.Count > 80, "catalog should list many GPUs");
        Assert.True(Catalog.Value.Models.All(m => m.Perf > 0), "every GPU needs a performance value");
    }

    public static void MatchPrefersLongestName()
    {
        var m = Assert.NotNull(Catalog.Value.Match("NVIDIA GeForce RTX 4080 SUPER"), "match");
        Assert.Equal("RTX 4080 Super", m.Name);
        m = Assert.NotNull(Catalog.Value.Match("NVIDIA GeForce RTX 4080"), "match");
        Assert.Equal("RTX 4080", m.Name);
    }

    public static void MatchSeparatesXtFromXtx()
    {
        Assert.Equal("RX 7900 XTX", Catalog.Value.Match("AMD Radeon RX 7900 XTX")?.Name);
        Assert.Equal("RX 7900 XT", Catalog.Value.Match("AMD Radeon RX 7900 XT")?.Name);
    }

    public static void MatchUsesVramForTies()
    {
        Assert.Equal(8d, Catalog.Value.Match("NVIDIA GeForce RTX 3060", 8)?.VramGb);
        Assert.Equal(12d, Catalog.Value.Match("NVIDIA GeForce RTX 3060", 12)?.VramGb);
    }

    public static void MatchIntelNames()
    {
        Assert.Equal("Arc B580", Catalog.Value.Match("Intel(R) Arc(TM) B580 Graphics")?.Name);
        Assert.Equal("UHD Graphics", Catalog.Value.Match("Intel(R) UHD Graphics 770")?.Name);
    }

    public static void PicksDiscreteOverIntegratedAndVirtual()
    {
        var interp = new HardwareInterpreter(Catalog.Value);
        var picked = interp.PickGamingAdapter(new[]
        {
            new RawAdapter("Parsec Virtual Display Adapter", null),
            new RawAdapter("AMD Radeon(TM) Graphics", 512UL * 1024 * 1024),
            new RawAdapter("NVIDIA GeForce RTX 4070", 12 * Gb),
            new RawAdapter("Microsoft Basic Display Adapter", null),
        });
        Assert.Equal("NVIDIA GeForce RTX 4070", picked?.Name);
    }

    public static void UnknownDiscreteBeatsIntegrated()
    {
        var interp = new HardwareInterpreter(Catalog.Value);
        var picked = interp.PickGamingAdapter(new[]
        {
            new RawAdapter("Intel(R) UHD Graphics 630", 1 * Gb),
            new RawAdapter("NVIDIA GeForce RTX 6090", 48 * Gb), // not in catalog yet
        });
        Assert.Equal("NVIDIA GeForce RTX 6090", picked?.Name);
    }

    // A 1440p panel that also accepts a 4K input (or has NVIDIA DSR on): the 4K mode is not native.
    private static readonly DisplayMode[] ModesWith4kInput =
    {
        new(1920, 1080, 144), new(2560, 1440, 60), new(2560, 1440, 144), new(2560, 1440, 165), new(3840, 2160, 60),
    };

    public static void MonitorUsesEdidNativeAndWindowsRefresh()
    {
        var m = HardwareInterpreter.Monitors(new[]
        {
            new RawMonitor("LG", true, new DisplayMode(2560, 1440, 144), ModesWith4kInput) { EdidNative = new Resolution(2560, 1440) },
        })[0];
        Assert.Equal(new Resolution(2560, 1440), m.Native, "not the 4K input mode");
        Assert.Equal(144, m.RefreshHz, "same as Windows display settings");
        Assert.Equal(165, m.MaxHzAtNative);
    }

    public static void MonitorBelowNativeUsesMaxNativeRefresh()
    {
        var m = HardwareInterpreter.Monitors(new[]
        {
            new RawMonitor("LG", true, new DisplayMode(1920, 1080, 60), ModesWith4kInput) { EdidNative = new Resolution(2560, 1440) },
        })[0];
        Assert.Equal(new Resolution(2560, 1440), m.Native);
        Assert.Equal(165, m.RefreshHz);
        Assert.Equal(60, m.CurrentHz);
    }

    public static void MonitorWithoutEdidUsesDesktopResolution()
    {
        var m = HardwareInterpreter.Monitors(new[]
        {
            new RawMonitor("Display 1", true, new DisplayMode(2560, 1440, 144), ModesWith4kInput),
        })[0];
        Assert.Equal(new Resolution(2560, 1440), m.Native, "largest mode is not trusted");
        Assert.Equal(144, m.RefreshHz);
    }

    public static void PortraitMonitorKeepsLandscapeNativeAndLayout()
    {
        var m = HardwareInterpreter.Monitors(new[]
        {
            new RawMonitor("Side", false, new DisplayMode(1440, 2560, 144), new[] { new DisplayMode(1440, 2560, 144) })
            { EdidNative = new Resolution(2560, 1440), Orientation = 1, X = -1440, Y = -300 },
        })[0];
        Assert.Equal(new Resolution(2560, 1440), m.Native);
        Assert.Equal(144, m.RefreshHz);
        Assert.True(m.IsPortrait, "portrait");
        Assert.Equal(-1440, m.X);
        Assert.Equal(1440, m.PixelWidth);
        Assert.Equal(2560, m.PixelHeight);
    }

    public static void PrimaryMonitorWins()
    {
        var monitors = HardwareInterpreter.Monitors(new[]
        {
            new RawMonitor("Side", false, new DisplayMode(1920, 1080, 144), Array.Empty<DisplayMode>()),
            new RawMonitor("Main", true, new DisplayMode(3840, 2160, 120), Array.Empty<DisplayMode>()),
        });
        Assert.Equal("Main", HardwareInterpreter.PickMonitor(monitors)?.DisplayName);
    }

    public static void RamRoundsToRetailSize()
    {
        Assert.Equal(32d, HardwareInterpreter.RoundRam(31.2));
        Assert.Equal(16d, HardwareInterpreter.RoundRam(15.8));
        Assert.Equal(64d, HardwareInterpreter.RoundRam(63.9));
    }

    public static void InterpretBuildsCompleteProfile()
    {
        var scan = new ScanResult(
            "Intel(R) Core(TM) i5-12400F",
            new[] { new RawAdapter("NVIDIA GeForce RTX 3060", 12 * Gb) },
            (ulong)(15.9 * Gb),
            new[] { new RawMonitor("Display 1", true, new DisplayMode(1920, 1080, 144), Array.Empty<DisplayMode>()) });
        var p = new HardwareInterpreter(Catalog.Value).Interpret(scan);
        Assert.Equal("Intel Core i5-12400F", p.Cpu.Value);
        Assert.Equal(12d, p.VramGb.Value);
        Assert.Equal(16d, p.RamGb.Value);
        Assert.Equal(144, p.RefreshHz.Value);
        Assert.True(p.IsComplete, "profile should be complete");
    }

    public static void MissingPartsAreReported()
    {
        var scan = new ScanResult(null, Array.Empty<RawAdapter>(), null, Array.Empty<RawMonitor>());
        var p = new HardwareInterpreter(Catalog.Value).Interpret(scan);
        Assert.Equal(6, p.MissingFields.Count, "missing field count");
        Assert.Equal(ValueSource.NotFound, p.Gpu.Source);
    }

    public static void OverridesReplaceScanAndSurviveBadJson()
    {
        var scanned = new HardwareProfile { Gpu = HardwareValue<string>.FromScan("Wrong GPU") };
        var o = new HardwareOverrides { Gpu = "RTX 4070", Resolution = "2560x1440", RefreshHz = 165 };
        var p = HardwareOverrides.FromJson(o.ToJson()).ApplyTo(scanned);
        Assert.Equal("RTX 4070", p.Gpu.Value);
        Assert.Equal(ValueSource.User, p.Gpu.Source);
        Assert.Equal(new Resolution(2560, 1440), p.MonitorResolution.Value);
        Assert.True(HardwareOverrides.FromJson("{ not json").IsEmpty, "bad json gives empty overrides");
    }

    public static void ResolutionParsing()
    {
        Assert.True(Resolution.TryParse("2560 × 1440", out var r) && r.Width == 2560, "parses ×");
        Assert.True(!Resolution.TryParse("abc", out _), "rejects text");
        Assert.True(!Resolution.TryParse("100x100", out _), "rejects tiny");
    }
}
