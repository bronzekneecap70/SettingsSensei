namespace SettingsSensei.Core.Hardware;

/// <summary>A graphics adapter as Windows reports it.</summary>
/// <param name="Name">Adapter name, for example "NVIDIA GeForce RTX 4070".</param>
/// <param name="VramBytes">Dedicated video memory, or null if unknown.</param>
public sealed record RawAdapter(string Name, ulong? VramBytes);

/// <summary>One display mode that a monitor supports.</summary>
public readonly record struct DisplayMode(int Width, int Height, int Hz);

/// <summary>A monitor as Windows reports it.</summary>
public sealed record RawMonitor(
    string DisplayName,
    bool IsPrimary,
    DisplayMode? Current,
    IReadOnlyList<DisplayMode> Modes)
{
    /// <summary>The panel's native resolution from its EDID, when Windows has it.</summary>
    public Resolution? EdidNative { get; init; }

    /// <summary>Top-left corner on the Windows desktop, in physical pixels (from Windows display settings).</summary>
    public int X { get; init; }
    public int Y { get; init; }

    /// <summary>0 = landscape, 1 = portrait, 2 = landscape (flipped), 3 = portrait (flipped).</summary>
    public int Orientation { get; init; }

    /// <summary>Windows device name, for example \\.\DISPLAY1.</summary>
    public string DeviceName { get; init; } = "";
}

/// <summary>Everything the Windows scan found, before any interpretation.</summary>
public sealed record ScanResult(
    string? CpuName,
    IReadOnlyList<RawAdapter> Adapters,
    ulong? TotalRamBytes,
    IReadOnlyList<RawMonitor> Monitors);

/// <summary>
/// A monitor after interpretation. <see cref="RefreshHz"/> is the rate Windows runs it at
/// (games cannot go past it); <see cref="MaxHzAtNative"/> is the highest rate in the mode list.
/// </summary>
public sealed record MonitorInfo(string DisplayName, bool IsPrimary, Resolution Native, int RefreshHz, int? CurrentHz)
{
    public int MaxHzAtNative { get; init; }

    /// <summary>Where the monitor is on the Windows desktop, in physical pixels.</summary>
    public int X { get; init; }
    public int Y { get; init; }
    public int PixelWidth { get; init; }
    public int PixelHeight { get; init; }
    public bool IsPortrait { get; init; }
    public string DeviceName { get; init; } = "";

    public override string ToString() => $"{DisplayName} ({Native}, {RefreshHz} Hz)";
}
