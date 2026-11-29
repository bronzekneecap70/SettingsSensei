namespace SettingsSensei.Core.Hardware;

/// <summary>Where a hardware value came from.</summary>
public enum ValueSource
{
    /// <summary>The scan could not find the value. The user must select it.</summary>
    NotFound,
    /// <summary>The value came from the hardware scan.</summary>
    Scanned,
    /// <summary>The user selected or typed the value.</summary>
    User,
}

/// <summary>One hardware value plus where it came from.</summary>
public sealed record HardwareValue<T>(T? Value, ValueSource Source)
{
    public static HardwareValue<T> Missing { get; } = new(default, ValueSource.NotFound);

    public bool HasValue => Source != ValueSource.NotFound && Value is not null;

    public static HardwareValue<T> FromScan(T? value) =>
        value is null ? Missing : new HardwareValue<T>(value, ValueSource.Scanned);
}

/// <summary>A screen resolution in pixels.</summary>
public readonly record struct Resolution(int Width, int Height)
{
    public long Pixels => (long)Width * Height;

    public override string ToString() => $"{Width} x {Height}";

    public static bool TryParse(string? text, out Resolution resolution)
    {
        resolution = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.ToLowerInvariant()
            .Replace('×', 'x')
            .Split('x', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], out var w) || !int.TryParse(parts[1], out var h)) return false;
        if (w < 640 || h < 480 || w > 16384 || h > 16384) return false;
        resolution = new Resolution(w, h);
        return true;
    }
}

/// <summary>The hardware that the suggestions are based on.</summary>
public sealed record HardwareProfile
{
    public HardwareValue<string> Cpu { get; init; } = HardwareValue<string>.Missing;
    public HardwareValue<string> Gpu { get; init; } = HardwareValue<string>.Missing;
    public HardwareValue<double> VramGb { get; init; } = HardwareValue<double>.Missing;
    public HardwareValue<double> RamGb { get; init; } = HardwareValue<double>.Missing;
    public HardwareValue<Resolution> MonitorResolution { get; init; } = HardwareValue<Resolution>.Missing;
    public HardwareValue<int> RefreshHz { get; init; } = HardwareValue<int>.Missing;

    /// <summary>Names of the fields that the user must still fill in.</summary>
    public IReadOnlyList<string> MissingFields
    {
        get
        {
            var missing = new List<string>();
            if (!Cpu.HasValue) missing.Add("CPU");
            if (!Gpu.HasValue) missing.Add("Graphics card");
            if (!VramGb.HasValue) missing.Add("Video memory");
            if (!RamGb.HasValue) missing.Add("RAM");
            if (!MonitorResolution.HasValue) missing.Add("Monitor resolution");
            if (!RefreshHz.HasValue) missing.Add("Refresh rate");
            return missing;
        }
    }

    public bool IsComplete => MissingFields.Count == 0;
}
